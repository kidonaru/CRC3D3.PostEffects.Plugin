using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// スポット / 平行光源のボリュームライト (光の筋)。光源の GameObject に付き、ライト視点の深度と
    /// エピポーラ座標系のレイマーチで光の散乱を描く。描くのは LightShaftsStage.OnRenderImage から呼ばれる Render。
    /// 光源の Light は値を読むだけで、シーンのライトとしては使わない (enabled = false のまま)
    /// </summary>
    [RequireComponent(typeof(Light))]
    public partial class LightShaftsEffect : MonoBehaviour
    {
        public Shader depthShader;
        public Shader colorFilterShader;
        public Shader coordShader;
        public Shader depthBreaksShader;
        public Shader raymarchShader;
        public Shader interpolateAlongRaysShader;
        public Shader finalInterpolationShader;

        public ShadowmapMode shadowmapMode = ShadowmapMode.Dynamic;
        // 平行光源のときの光の箱の大きさ
        public Vector3 size = new Vector3(2f, 2f, 2f);
        // スポットのときの near / far を range に対する比率で指定する
        public float spotNear = 0.1f;
        public float spotFar = 1f;
        public LayerMask cullingMask = -1;
        public LayerMask colorFilterMask = 1 << 20;

        public float brightness = 5f;
        public float brightnessColored = 5f;
        public float extinction = 0.5f;
        public float minDistFromCamera = 0f;
        public bool colored = false;
        public float colorBalance = 1f;

        public Resolution shadowmapResolution = Resolution.VeryHigh;
        public Resolution epipolarSamplesResolution = Resolution.VeryHigh;
        public Resolution epipolarLinesResolution = Resolution.VeryHigh;
        public float depthThreshold = 0.001f;
        public int interpolationStep = 8;

        public bool attenuationCurveEnabled = false;
        public AnimationCurve attenuationCurve;

        // ライト視点で描く Renderer を集め直す間隔 (フレーム)
        private const int CollectIntervalFrames = 30;

        private Light _light;
        private Camera _currentCamera;

        private Material _depthMaterial;
        private Material _coordMaterial;
        private Material _depthBreaksMaterial;
        private Material _raymarchMaterial;
        private Material _interpolateAlongRaysMaterial;
        private Material _finalInterpolationMaterial;
        // 色フィルターは元の材質ごとに色を写した複製を持つ (元の材質と Renderer は書き換えない)
        private readonly Dictionary<Material, Material> _colorFilterMaterials = new Dictionary<Material, Material>();

        private RenderTexture _shadowmap;
        private RenderTexture _colorFilter;
        private RenderTexture _coordEpi;
        private RenderTexture _depthEpi;
        private RenderTexture _interpolationEpi;
        private RenderTexture _raymarchedLightEpi;
        private RenderTexture _interpolateAlongRaysEpi;

        private Texture2D _attenuationCurveTexture;
        private bool _attenuationCurveDirty = true;

        private Mesh _spotMesh;
        private float _spotMeshNear = -1f, _spotMeshFar = -1f, _spotMeshAngle = -1f, _spotMeshRange = -1f;

        private Renderer[] _renderers;
        private int _collectedFrame = -1;
        private readonly Plane[] _frustumPlanes = new Plane[6];
        private readonly Plane[] _cameraPlanes = new Plane[6];
        private readonly Vector3[] _spotMeshVertices = new Vector3[8];
        private readonly List<Material> _sharedMaterials = new List<Material>();
        private readonly List<Material> _unusedColorFilterSources = new List<Material>();

        // 毎フレームの描画で使い回す作業用バッファ (確保を繰り返さないためのもの)
        private readonly RenderBuffer[] _coordColorBuffers = new RenderBuffer[2];
        private static readonly Vector2[] ViewportCorners =
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
        };

        private static readonly int DepthNearId = Shader.PropertyToID("_DepthNear");
        private static readonly int DepthFarId = Shader.PropertyToID("_DepthFar");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private bool _dx11Support;
        private bool _minRequirements;
        private bool _requirementsChecked;
        private ShadowmapMode _shadowmapModeOld = ShadowmapMode.Dynamic;
        private bool _shadowmapDirty = true;

        /// <summary>最後に描いた Time.frameCount (実機確認用)</summary>
        internal int lastRenderedFrame = -1;

        /// <summary>直近のライト視点の深度 RT (実機確認用。Dynamic では描画後に返しているので中身は保証しない)</summary>
        internal RenderTexture shadowmap => _shadowmap;

        private Light targetLight
        {
            get
            {
                if (_light == null)
                {
                    _light = GetComponent<Light>();
                }
                return _light;
            }
        }

        private bool directional => targetLight != null && targetLight.type == LightType.Directional;

        /// <summary>減衰カーブを差し替えたあとに呼び、次の描画で焼き直させる</summary>
        public void SetAttenuationCurveDirty()
        {
            _attenuationCurveDirty = true;
        }

        /// <summary>静的シャドウマップを描き直させる</summary>
        public void SetShadowmapDirty()
        {
            _shadowmapDirty = true;
        }

        private void OnEnable()
        {
            _requirementsChecked = false;
            _shadowmapDirty = true;
        }

        private void OnDisable()
        {
            DestroyMaterial(ref _depthMaterial);
            DestroyMaterial(ref _coordMaterial);
            DestroyMaterial(ref _depthBreaksMaterial);
            DestroyMaterial(ref _raymarchMaterial);
            DestroyMaterial(ref _interpolateAlongRaysMaterial);
            DestroyMaterial(ref _finalInterpolationMaterial);
            foreach (var material in _colorFilterMaterials.Values)
            {
                if (material != null)
                {
                    DestroyImmediate(material);
                }
            }
            _colorFilterMaterials.Clear();

            ReleaseShadowmaps();

            if (_attenuationCurveTexture != null)
            {
                DestroyImmediate(_attenuationCurveTexture);
                _attenuationCurveTexture = null;
            }
            if (_spotMesh != null)
            {
                DestroyImmediate(_spotMesh);
                _spotMesh = null;
            }
            _attenuationCurveDirty = true;
            _renderers = null;
        }

        private void ReleaseShadowmaps()
        {
            if (_shadowmapModeOld == ShadowmapMode.Static)
            {
                ReleasePersistent(ref _shadowmap);
                ReleasePersistent(ref _colorFilter);
            }
            _shadowmap = null;
            _colorFilter = null;
        }

        private static void DestroyMaterial(ref Material material)
        {
            if (material != null)
            {
                DestroyImmediate(material);
                material = null;
            }
        }

        private static void ReleasePersistent(ref RenderTexture rt)
        {
            if (rt != null)
            {
                rt.Release();
                DestroyImmediate(rt);
                rt = null;
            }
        }

        /// <summary>
        /// camera から見た光の筋を destination の上へ重ねる。destination にはすでに画面が入っていること。
        /// 描画ホストのパスの中 (_CameraDepthTexture が用意されたあと) から呼ぶ。描かなかったら false
        /// </summary>
        public bool Render(Camera camera, RenderTexture destination)
        {
            _currentCamera = camera;
            if (camera == null || !CheckMinRequirements() || !IsVisible())
            {
                return false;
            }

            var previousActive = RenderTexture.active;
            RenderTexture sceneDepth = null;
            GL.PushMatrix();
            try
            {
                InitResources();

                var lightPos = GetLightViewportPos();
                SetKeyword(
                    lightPos.x >= -1f && lightPos.x <= 1f && lightPos.y >= -1f && lightPos.y <= 1f,
                    "LIGHT_ON_SCREEN", "LIGHT_OFF_SCREEN");
                SetKeyword(false, "SHOW_SAMPLES_ON", "SHOW_SAMPLES_OFF");
                SetKeyword(directional, "DIRECTIONAL_SHAFTS", "SPOT_SHAFTS");

                var width = destination.width;
                var height = destination.height;

                UpdateShadowmap();
                RenderCoords(width, height, lightPos);
                RenderInterpolationTexture(lightPos);
                Raymarch(width, height, lightPos);
                InterpolateAlongRays(lightPos);

                // 画面の深度を写した一時 RT の深度バッファを組み、錐台を壁越しに描かない
                sceneDepth = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.R8);
                if (!DepthCopy.Blit(sceneDepth))
                {
                    return false;
                }
                DrawFinal(destination, sceneDepth, width, height, lightPos);
                lastRenderedFrame = Time.frameCount;
                return true;
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = previousActive;
                if (sceneDepth != null)
                {
                    RenderTexture.ReleaseTemporary(sceneDepth);
                }
                ReleaseResources();
            }
        }

        private void DrawFinal(RenderTexture destination, RenderTexture sceneDepth, int width, int height, Vector4 lightPos)
        {
            SetFrustumRays(_finalInterpolationMaterial);
            _finalInterpolationMaterial.SetTexture("_InterpolationEpi", _interpolationEpi);
            _finalInterpolationMaterial.SetTexture("_DepthEpi", _depthEpi);
            _finalInterpolationMaterial.SetTexture("_Shadowmap", _shadowmap);
            _finalInterpolationMaterial.SetTexture("_Coord", _coordEpi);
            _finalInterpolationMaterial.SetTexture("_RaymarchedLight", _interpolateAlongRaysEpi);
            _finalInterpolationMaterial.SetVector("_CoordTexDim", TexDim(_coordEpi));
            _finalInterpolationMaterial.SetVector("_ScreenTexDim", TexDim(width, height));
            _finalInterpolationMaterial.SetVector("_LightPos", lightPos);
            _finalInterpolationMaterial.SetFloat("_DepthThreshold", GetDepthThresholdAdjusted());

            // 光の箱がニアクリップに掛かっていると錐台メッシュが描けないので全画面クアッドへ切り替える
            var useQuad = directional || IntersectsNearPlane();
            _finalInterpolationMaterial.SetFloat(
                "_ZTest", (float)(useQuad ? CompareFunction.Always : CompareFunction.Less));
            SetKeyword(useQuad, "QUAD_SHAFTS", "FRUSTUM_SHAFTS");

            // Graphics.activeColorBuffer を描き先にする形 (参照元) は採らない。描画ホストのパスの中では画面の色ではない
            Graphics.SetRenderTarget(destination.colorBuffer, sceneDepth.depthBuffer);
            _finalInterpolationMaterial.SetPass(0);
            if (useQuad)
            {
                RenderQuad();
            }
            else
            {
                GL.LoadProjectionMatrix(GL.GetGPUProjectionMatrix(_currentCamera.projectionMatrix, true));
                GL.modelview = _currentCamera.worldToCameraMatrix;
                Graphics.DrawMeshNow(_spotMesh, transform.position, transform.rotation);
            }
        }

        private bool CheckMinRequirements()
        {
            if (_requirementsChecked)
            {
                return _minRequirements;
            }
            _requirementsChecked = true;

            _dx11Support = SystemInfo.graphicsShaderLevel >= 50;
            _minRequirements =
                SystemInfo.graphicsShaderLevel >= 30 &&
                SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGFloat) &&
                SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat) &&
                ShaderCompiles(depthShader) && ShaderCompiles(colorFilterShader) &&
                ShaderCompiles(coordShader) && ShaderCompiles(depthBreaksShader) &&
                ShaderCompiles(raymarchShader) && ShaderCompiles(interpolateAlongRaysShader) &&
                ShaderCompiles(finalInterpolationShader);

            if (!_minRequirements)
            {
                MTEUtils.LogError("光の筋: この環境では動作要件 (シェーダーモデル 3.0 と RGFloat/RFloat) を満たしていません");
            }
            return _minRequirements;
        }

        private static bool ShaderCompiles(Shader shader)
        {
            return shader != null && shader.isSupported;
        }

        private void InitResources()
        {
            InitMaterial(ref _depthMaterial, depthShader);
            InitMaterial(ref _finalInterpolationMaterial, finalInterpolationShader);
            InitMaterial(ref _coordMaterial, coordShader);
            InitMaterial(ref _raymarchMaterial, raymarchShader);
            InitMaterial(ref _depthBreaksMaterial, depthBreaksShader);
            InitMaterial(ref _interpolateAlongRaysMaterial, interpolateAlongRaysShader);
            InitEpipolarTextures();
            BakeAttenuationCurve();
            InitSpotFrustumMesh();
        }

        private void ReleaseResources()
        {
            if (shadowmapMode != ShadowmapMode.Static)
            {
                ReleaseTemporary(ref _shadowmap);
                ReleaseTemporary(ref _colorFilter);
            }
            ReleaseTemporary(ref _coordEpi);
            ReleaseTemporary(ref _depthEpi);
            ReleaseTemporary(ref _interpolationEpi);
            ReleaseTemporary(ref _raymarchedLightEpi);
            ReleaseTemporary(ref _interpolateAlongRaysEpi);
        }

        private static void ReleaseTemporary(ref RenderTexture rt)
        {
            if (rt != null)
            {
                RenderTexture.ReleaseTemporary(rt);
                rt = null;
            }
        }

        private static void InitMaterial(ref Material material, Shader shader)
        {
            if (material == null && shader != null)
            {
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
        }

        private static void InitRenderTexture(
            ref RenderTexture rt, int width, int height, int depth, RenderTextureFormat format, bool temporary)
        {
            if (temporary)
            {
                rt = RenderTexture.GetTemporary(width, height, depth, format);
                return;
            }

            if (rt != null)
            {
                if (rt.width == width && rt.height == height && rt.depth == depth && rt.format == format)
                {
                    return;
                }
                rt.Release();
                DestroyImmediate(rt);
            }
            rt = new RenderTexture(width, height, depth, format) { hideFlags = HideFlags.HideAndDontSave };
        }

        private void InitEpipolarTextures()
        {
            var samples = GetResolutionSize(epipolarSamplesResolution);
            var lines = GetResolutionSize(epipolarLinesResolution);

            InitRenderTexture(ref _coordEpi, samples, lines, 0, RenderTextureFormat.RGFloat, true);
            _coordEpi.filterMode = FilterMode.Point;
            InitRenderTexture(ref _depthEpi, samples, lines, 0, RenderTextureFormat.RFloat, true);
            _depthEpi.filterMode = FilterMode.Point;
            InitRenderTexture(ref _interpolationEpi, samples, lines, 0,
                _dx11Support ? RenderTextureFormat.RGInt : RenderTextureFormat.RGFloat, true);
            _interpolationEpi.filterMode = FilterMode.Point;
            InitRenderTexture(ref _raymarchedLightEpi, samples, lines, 24, RenderTextureFormat.ARGBFloat, true);
            _raymarchedLightEpi.filterMode = FilterMode.Point;
            InitRenderTexture(ref _interpolateAlongRaysEpi, samples, lines, 0, RenderTextureFormat.ARGBFloat, true);
            _interpolateAlongRaysEpi.filterMode = FilterMode.Point;
        }

        private void InitShadowmap()
        {
            var temporary = shadowmapMode == ShadowmapMode.Dynamic;
            if (temporary && shadowmapMode != _shadowmapModeOld)
            {
                ReleasePersistent(ref _shadowmap);
                ReleasePersistent(ref _colorFilter);
            }

            var resolution = GetResolutionSize(shadowmapResolution);
            InitRenderTexture(ref _shadowmap, resolution, resolution, 24, RenderTextureFormat.RFloat, temporary);
            _shadowmap.filterMode = FilterMode.Point;
            _shadowmap.wrapMode = TextureWrapMode.Clamp;
            if (colored)
            {
                InitRenderTexture(ref _colorFilter, resolution, resolution, 24, RenderTextureFormat.ARGB32, temporary);
            }
            _shadowmapModeOld = shadowmapMode;
        }

        /// <summary>光源から見たビュー行列 (カメラと同じく前方が -Z)</summary>
        private Matrix4x4 GetLightViewMatrix()
        {
            return Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * transform.worldToLocalMatrix;
        }

        private void GetLightClip(out Matrix4x4 projection, out float near, out float far)
        {
            if (directional)
            {
                near = 0f;
                far = size.z;
                var halfHeight = size.y * 0.5f;
                var halfWidth = halfHeight * (size.x / size.y);
                projection = Matrix4x4.Ortho(-halfWidth, halfWidth, -halfHeight, halfHeight, near, far);
            }
            else
            {
                near = spotNear * targetLight.range;
                far = spotFar * targetLight.range;
                projection = Matrix4x4.Perspective(targetLight.spotAngle, 1f, near, far);
            }
        }

        // ライト視点の深度 (と色フィルタ) を描く
        private void UpdateShadowmap()
        {
            if (shadowmapMode == ShadowmapMode.Static && !_shadowmapDirty && _shadowmap != null)
            {
                return;
            }

            InitShadowmap();
            CollectRenderers();

            Matrix4x4 projection;
            float near, far;
            GetLightClip(out projection, out near, out far);
            _depthMaterial.SetFloat(DepthNearId, near);
            _depthMaterial.SetFloat(DepthFarId, far);
            var commands = new CommandBuffer { name = "PostEffects.LightShaftsShadowmap" };
            try
            {
                // GL.GetGPUProjectionMatrix を通す形は採らない。SetViewProjectionMatrices が GPU 向けに変換するので二重になる
                commands.SetViewProjectionMatrices(GetLightViewMatrix(), projection);

                // 光源の視錐台で間引かない形は採らない。色フィルターのシェーダーは深度でクリップしないので、
                // 平行光源の後ろの物が手前の面に貼り付いて全体を覆う
                GeometryUtility.CalculateFrustumPlanes(projection * GetLightViewMatrix(), _frustumPlanes);

                commands.SetRenderTarget(_shadowmap);
                commands.ClearRenderTarget(true, true, Color.white);
                DrawRenderers(commands, cullingMask, _depthMaterial, colorFilter: false);

                if (colored)
                {
                    commands.SetRenderTarget(_colorFilter);
                    commands.ClearRenderTarget(true, true, new Color(colorBalance, colorBalance, colorBalance));
                    DrawRenderers(commands, colorFilterMask, null, colorFilter: true);
                }

                commands.SetViewProjectionMatrices(_currentCamera.worldToCameraMatrix, _currentCamera.projectionMatrix);
                Graphics.ExecuteCommandBuffer(commands);
            }
            finally
            {
                commands.Release();
            }
            _shadowmapDirty = false;
        }

        private void CollectRenderers()
        {
            if (_renderers == null || Time.frameCount - _collectedFrame >= CollectIntervalFrames)
            {
                _renderers = FindObjectsOfType<Renderer>();
                _collectedFrame = Time.frameCount;
                ReleaseOrphanColorFilterMaterials();
            }
        }

        private void ReleaseOrphanColorFilterMaterials()
        {
            _unusedColorFilterSources.Clear();
            foreach (var pair in _colorFilterMaterials)
            {
                if (pair.Key == null)
                {
                    _unusedColorFilterSources.Add(pair.Key);
                    if (pair.Value != null)
                    {
                        DestroyImmediate(pair.Value);
                    }
                }
            }
            foreach (var source in _unusedColorFilterSources)
            {
                _colorFilterMaterials.Remove(source);
            }
            _unusedColorFilterSources.Clear();
        }

        private void DrawRenderers(CommandBuffer commands, LayerMask layers, Material material, bool colorFilter)
        {
            foreach (var renderer in _renderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    renderer.forceRenderingOff || (layers & (1 << renderer.gameObject.layer)) == 0 ||
                    !GeometryUtility.TestPlanesAABB(_frustumPlanes, renderer.bounds))
                {
                    continue;
                }

                renderer.GetSharedMaterials(_sharedMaterials);
                for (var submesh = 0; submesh < _sharedMaterials.Count; submesh++)
                {
                    var source = _sharedMaterials[submesh];
                    // 半透明を遮蔽物に入れる形は採らない。参照元の置換描画 ("RenderType") も不透明だけを描いていた
                    if (source == null || source.renderQueue > (int)RenderQueue.GeometryLast)
                    {
                        continue;
                    }
                    var drawMaterial = colorFilter ? GetColorFilterMaterial(source) : material;
                    if (drawMaterial != null)
                    {
                        commands.DrawRenderer(renderer, drawMaterial, submesh, 0);
                    }
                }
            }
        }

        private Material GetColorFilterMaterial(Material source)
        {
            Material material;
            if (!_colorFilterMaterials.TryGetValue(source, out material) || material == null)
            {
                if (colorFilterShader == null)
                {
                    return null;
                }
                material = new Material(colorFilterShader) { hideFlags = HideFlags.HideAndDontSave };
                _colorFilterMaterials[source] = material;
            }
            material.SetColor(ColorId, source.HasProperty(ColorId) ? source.GetColor(ColorId) : Color.white);
            return material;
        }

        // 画面をエピポーラ線 (光源から放射状に伸びる線) の座標系へ写す
        private void RenderCoords(int width, int height, Vector4 lightPos)
        {
            SetFrustumRays(_coordMaterial);
            _coordColorBuffers[0] = _coordEpi.colorBuffer;
            _coordColorBuffers[1] = _depthEpi.colorBuffer;
            Graphics.SetRenderTarget(_coordColorBuffers, _depthEpi.depthBuffer);
            _coordMaterial.SetVector("_LightPos", lightPos);
            _coordMaterial.SetVector("_CoordTexDim", TexDim(_coordEpi));
            _coordMaterial.SetVector("_ScreenTexDim", TexDim(width, height));
            _coordMaterial.SetPass(0);
            RenderQuad();
        }

        // 深度が急に変わる位置に印を付け、そこだけレイマーチする補間用テクスチャを作る
        private void RenderInterpolationTexture(Vector4 lightPos)
        {
            Graphics.SetRenderTarget(_interpolationEpi.colorBuffer, _raymarchedLightEpi.depthBuffer);
            if (!_dx11Support)
            {
                _depthBreaksMaterial.SetPass(1);
                RenderQuad();
            }
            else
            {
                GL.Clear(true, true, new Color(0f, 0f, 0f, 1f));
            }

            _depthBreaksMaterial.SetFloat("_InterpolationStep", interpolationStep);
            _depthBreaksMaterial.SetFloat("_DepthThreshold", GetDepthThresholdAdjusted());
            _depthBreaksMaterial.SetTexture("_DepthEpi", _depthEpi);
            _depthBreaksMaterial.SetVector("_DepthEpiTexDim", TexDim(_depthEpi));
            _depthBreaksMaterial.SetPass(0);
            RenderQuadSections(lightPos);
        }

        private void Raymarch(int width, int height, Vector4 lightPos)
        {
            SetFrustumRays(_raymarchMaterial);
            Graphics.SetRenderTarget(_raymarchedLightEpi.colorBuffer, _raymarchedLightEpi.depthBuffer);
            GL.Clear(false, true, new Color(0f, 0f, 0f, 1f));

            _raymarchMaterial.SetTexture("_Coord", _coordEpi);
            _raymarchMaterial.SetTexture("_InterpolationEpi", _interpolationEpi);
            _raymarchMaterial.SetTexture("_Shadowmap", _shadowmap);
            var value = (colored ? brightnessColored / colorBalance : brightness) * targetLight.intensity;
            _raymarchMaterial.SetFloat("_Brightness", value);
            _raymarchMaterial.SetFloat("_Extinction", -extinction);
            _raymarchMaterial.SetVector("_ShadowmapDim", TexDim(_shadowmap));
            _raymarchMaterial.SetVector("_ScreenTexDim", TexDim(width, height));
            _raymarchMaterial.SetVector("_LightColor", targetLight.color.linear);
            _raymarchMaterial.SetFloat("_MinDistFromCamera", minDistFromCamera);

            SetKeyword(colored, "COLORED_ON", "COLORED_OFF");
            _raymarchMaterial.SetTexture("_ColorFilter", _colorFilter);
            SetKeyword(attenuationCurveEnabled, "ATTENUATION_CURVE_ON", "ATTENUATION_CURVE_OFF");
            _raymarchMaterial.SetTexture("_AttenuationCurveTex", _attenuationCurveTexture);

            var cookie = targetLight.cookie;
            SetKeyword(cookie != null, "COOKIE_TEX_ON", "COOKIE_TEX_OFF");
            if (cookie != null)
            {
                _raymarchMaterial.SetTexture("_Cookie", cookie);
            }

            _raymarchMaterial.SetPass(0);
            RenderQuadSections(lightPos);
        }

        // レイマーチを間引いた位置の値を、線に沿って補間で埋める
        private void InterpolateAlongRays(Vector4 lightPos)
        {
            Graphics.SetRenderTarget(_interpolateAlongRaysEpi);
            _interpolateAlongRaysMaterial.SetFloat("_InterpolationStep", interpolationStep);
            _interpolateAlongRaysMaterial.SetTexture("_InterpolationEpi", _interpolationEpi);
            _interpolateAlongRaysMaterial.SetTexture("_RaymarchedLightEpi", _raymarchedLightEpi);
            _interpolateAlongRaysMaterial.SetVector("_RaymarchedLightEpiTexDim", TexDim(_raymarchedLightEpi));
            _interpolateAlongRaysMaterial.SetPass(0);
            RenderQuadSections(lightPos);
        }

        private void BakeAttenuationCurve()
        {
            if (_attenuationCurveTexture == null)
            {
                _attenuationCurveTexture = new Texture2D(256, 1, TextureFormat.ARGB32, false, true)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                _attenuationCurveDirty = true;
            }

            if (!_attenuationCurveDirty)
            {
                return;
            }

            for (var i = 0; i < 256; i++)
            {
                var value = attenuationCurve == null
                    ? i / 255f
                    : Mathf.Clamp01(attenuationCurve.Evaluate(i / 255f));
                _attenuationCurveTexture.SetPixel(i, 0, new Color(value, value, value, value));
            }
            _attenuationCurveTexture.Apply();
            _attenuationCurveDirty = false;
        }

        // スポットの光の錐台をメッシュとして持つ (最終合成でこれを描く)
        private void InitSpotFrustumMesh()
        {
            if (_spotMesh == null)
            {
                _spotMesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            }

            var light = targetLight;
            if (_spotMeshNear == spotNear && _spotMeshFar == spotFar &&
                _spotMeshAngle == light.spotAngle && _spotMeshRange == light.range)
            {
                return;
            }

            var far = light.range * spotFar;
            var near = light.range * spotNear;
            var tan = Mathf.Tan(light.spotAngle * Mathf.Deg2Rad * 0.5f);
            var farHalf = far * tan;
            var nearHalf = near * tan;

            _spotMeshVertices[0] = new Vector3(-farHalf, -farHalf, far);
            _spotMeshVertices[1] = new Vector3(farHalf, -farHalf, far);
            _spotMeshVertices[2] = new Vector3(farHalf, farHalf, far);
            _spotMeshVertices[3] = new Vector3(-farHalf, farHalf, far);
            _spotMeshVertices[4] = new Vector3(-nearHalf, -nearHalf, near);
            _spotMeshVertices[5] = new Vector3(nearHalf, -nearHalf, near);
            _spotMeshVertices[6] = new Vector3(nearHalf, nearHalf, near);
            _spotMeshVertices[7] = new Vector3(-nearHalf, nearHalf, near);
            _spotMesh.vertices = _spotMeshVertices;

            if (_spotMesh.triangles == null || _spotMesh.triangles.Length != 36)
            {
                _spotMesh.triangles = new[]
                {
                    0, 1, 2, 0, 2, 3,
                    6, 5, 4, 7, 6, 4,
                    3, 2, 6, 3, 6, 7,
                    2, 1, 5, 2, 5, 6,
                    0, 3, 7, 0, 7, 4,
                    5, 1, 0, 5, 0, 4,
                };
            }

            _spotMeshNear = spotNear;
            _spotMeshFar = spotFar;
            _spotMeshAngle = light.spotAngle;
            _spotMeshRange = light.range;
        }

        private Bounds GetBoundsLocal()
        {
            if (directional)
            {
                return new Bounds(new Vector3(0f, 0f, size.z * 0.5f), size);
            }

            var light = targetLight;
            var center = new Vector3(0f, 0f, light.range * (spotFar + spotNear) * 0.5f);
            var depth = (spotFar - spotNear) * light.range;
            var width = Mathf.Tan(light.spotAngle * Mathf.Deg2Rad * 0.5f) * spotFar * light.range * 2f;
            return new Bounds(center, new Vector3(width, width, depth));
        }

        private Matrix4x4 GetBoundsMatrix()
        {
            var bounds = GetBoundsLocal();
            return Matrix4x4.TRS(
                transform.position + transform.forward * bounds.center.z, transform.rotation, bounds.size);
        }

        private float GetFrustumApex()
        {
            return -spotNear / (spotFar - spotNear) - 0.5f;
        }

        private Vector4 GetLightViewportPos()
        {
            // 平行光源は位置を持たないので、カメラ前方の方向ベクトルから画面上の位置を求める
            var position = directional
                ? _currentCamera.transform.position + transform.forward
                : transform.position;
            var viewport = _currentCamera.WorldToViewportPoint(position);
            return new Vector4(viewport.x * 2f - 1f, viewport.y * 2f - 1f, 0f, 0f);
        }

        private bool IsVisible()
        {
            var matrix = _currentCamera.projectionMatrix * _currentCamera.worldToCameraMatrix *
                transform.localToWorldMatrix;
            GeometryUtility.CalculateFrustumPlanes(matrix, _cameraPlanes);
            return GeometryUtility.TestPlanesAABB(_cameraPlanes, GetBoundsLocal());
        }

        private bool IntersectsNearPlane()
        {
            var near = _currentCamera.nearClipPlane - 0.001f;
            for (var i = 0; i < _spotMeshVertices.Length; i++)
            {
                if (_currentCamera.WorldToViewportPoint(transform.TransformPoint(_spotMeshVertices[i])).z < near)
                {
                    return true;
                }
            }
            return false;
        }

        private void GetFrustumRays(out Matrix4x4 frustumRays, out Vector3 cameraPosLocal)
        {
            var far = _currentCamera.farClipPlane;
            var position = _currentCamera.transform.position;
            var inverse = GetBoundsMatrix().inverse;

            frustumRays = default(Matrix4x4);
            for (var i = 0; i < ViewportCorners.Length; i++)
            {
                var ray = _currentCamera.ViewportToWorldPoint(
                    new Vector3(ViewportCorners[i].x, ViewportCorners[i].y, far)) - position;
                frustumRays.SetRow(i, inverse.MultiplyVector(ray));
            }
            cameraPosLocal = inverse.MultiplyPoint3x4(position);
        }

        private void SetFrustumRays(Material material)
        {
            Matrix4x4 frustumRays;
            Vector3 cameraPosLocal;
            GetFrustumRays(out frustumRays, out cameraPosLocal);
            material.SetVector("_CameraPosLocal", cameraPosLocal);
            material.SetMatrix("_FrustumRays", frustumRays);
            material.SetFloat("_FrustumApex", GetFrustumApex());
        }

        private float GetDepthThresholdAdjusted()
        {
            return depthThreshold / _currentCamera.farClipPlane;
        }

        // 光源が画面外にある向きの帯は描いても無駄なので飛ばす
        private void RenderQuadSections(Vector4 lightPos)
        {
            for (var i = 0; i < 4; i++)
            {
                var skip =
                    (i == 0 && lightPos.y > 1f) ||
                    (i == 1 && lightPos.x > 1f) ||
                    (i == 2 && lightPos.y < -1f) ||
                    (i == 3 && lightPos.x < -1f);
                if (skip)
                {
                    continue;
                }

                var bottom = i / 2f - 1f;
                var top = bottom + 0.5f;
                GL.Begin(GL.QUADS);
                GL.Vertex3(-1f, bottom, 0f);
                GL.Vertex3(1f, bottom, 0f);
                GL.Vertex3(1f, top, 0f);
                GL.Vertex3(-1f, top, 0f);
                GL.End();
            }
        }

        private static void RenderQuad()
        {
            GL.Begin(GL.QUADS);
            GL.TexCoord2(0f, 0f);
            GL.Vertex3(-1f, -1f, 0f);
            GL.TexCoord2(0f, 1f);
            GL.Vertex3(-1f, 1f, 0f);
            GL.TexCoord2(1f, 1f);
            GL.Vertex3(1f, 1f, 0f);
            GL.TexCoord2(1f, 0f);
            GL.Vertex3(1f, -1f, 0f);
            GL.End();
        }

        private static void SetKeyword(bool firstOn, string firstKeyword, string secondKeyword)
        {
            Shader.EnableKeyword(firstOn ? firstKeyword : secondKeyword);
            Shader.DisableKeyword(firstOn ? secondKeyword : firstKeyword);
        }

        private static Vector4 TexDim(Texture texture)
        {
            return TexDim(texture.width, texture.height);
        }

        private static Vector4 TexDim(int width, int height)
        {
            return new Vector4(width, height, 1f / width, 1f / height);
        }
    }
}
