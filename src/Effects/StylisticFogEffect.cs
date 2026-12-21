using System.Xml.Serialization;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 距離フォグと高さフォグを、色のグラデーション (またはランプテクスチャ) 付きで掛ける後処理。
    /// 2.5 のゲームアセンブリに型が存在しないため、SceneCapture 同梱実装を自己完結な形で
    /// 移植したもの (シェーダーは cinematic バンドル)
    /// </summary>
    public partial class StylisticFogEffect : MonoBehaviour, IDepthInputConsumer
    {
        // シェーダーのパス番号と 1:1 で対応する
        private enum FogPass
        {
            DistanceOnly = 0,
            HeightOnly = 1,
            BothSharedColor = 2,
            BothSeparateColor = 3,
            None = -1,
        }

        private const int DistanceRampWidth = 1024;
        private const int HeightRampWidth = 256;

        public Shader shader;

        public bool highPrecisionRamp;
        public bool exponentialSquared;
        public float sunInfluence;
        public float sunSpread = 8f;
        public bool autoSunColor = true;
        public Color sunColor = Color.white;

        public bool distanceFogEnabled = true;
        public bool distanceFogSkybox = false;
        public float distanceFogEndDistance = 100f;
        public ColorSource distanceColorSource = ColorSource.Gradient;
        public Color distanceFirstColor = new Color(1f, 1f, 1f, 0f);
        public Color distanceLastColor = new Color(1f, 1f, 1f, 1f);
        public Texture2D distanceColorRamp;

        public bool heightFogEnabled = false;
        public bool heightFogSkybox = true;
        public float heightFogBaseHeight = 0f;
        public float heightFogBaseDensity = 0.1f;
        public float heightFogDensityFalloff = 0.5f;
        public ColorSource heightColorSource = ColorSource.CopyOther;
        public Color heightFirstColor = new Color(1f, 1f, 1f, 0f);
        public Color heightLastColor = new Color(1f, 1f, 1f, 1f);
        public Texture2D heightColorRamp;

        private Camera _camera;
        private Material _material;
        private Shader _advancedShader;
        private Texture2D _distanceGradientTexture;
        private Texture2D _heightGradientTexture;
        // 焼き済みグラデーションの元になった色。変化したときだけ焼き直す
        private Color _bakedDistanceFirst, _bakedDistanceLast;
        private Color _bakedHeightFirst, _bakedHeightLast;

        private Camera targetCamera
        {
            get
            {
                if (_camera == null)
                {
                    _camera = GetComponent<Camera>();
                }
                return _camera;
            }
        }

        /// <summary>深度だけを読む (カメラの depthTextureMode は描画ホストが ConfigureInput で代わりに頼む)</summary>
        public DepthInput depthInput => DepthInput.Depth;

        private void OnDisable()
        {
            if (_material != null)
            {
                DestroyImmediate(_material);
                _material = null;
            }
            DestroyBaked(ref _distanceGradientTexture);
            DestroyBaked(ref _heightGradientTexture);
        }

        private static void DestroyBaked(ref Texture2D texture)
        {
            if (texture != null)
            {
                DestroyImmediate(texture);
                texture = null;
            }
        }

        // ポスト処理後の段で掛けることは採らない。深度に入らない半透明 (プレイヤーの透けた影など) の上へ奥の距離のフォグが重なる
        [ImageEffectOpaque]
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var light = sunInfluence > 0f ? SunShaftsController.FindMainLight() : null;
            var advanced = light != null || (distanceFogEnabled && exponentialSquared);
            if (advanced && _advancedShader == null)
            {
                _advancedShader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, "StylisticFogUrp");
            }
            var activeShader = advanced ? _advancedShader : shader;
            if (activeShader == null || !activeShader.isSupported)
            {
                Graphics.Blit(source, destination);
                return;
            }

            if (_material == null || _material.shader != activeShader)
            {
                if (_material != null)
                {
                    DestroyImmediate(_material);
                }
                _material = new Material(activeShader);
                _material.hideFlags = HideFlags.DontSave;
            }

            var pass = SetMaterialUniforms();
            if (pass == FogPass.None)
            {
                Graphics.Blit(source, destination);
                return;
            }

            if (advanced)
            {
                SetAdvancedUniforms(pass, light);
            }
            Graphics.Blit(source, destination, _material, advanced ? 0 : (int)pass);
        }

        private void SetAdvancedUniforms(FogPass pass, Transform light)
        {
            var projection = GL.GetGPUProjectionMatrix(targetCamera.projectionMatrix, false);
            _material.SetVector("_ProjectionScale",
                new Vector4(projection.m00, projection.m11, projection.m02, projection.m12));
            _material.SetInt("_FogPass", (int)pass);
            _material.SetInt("_ExpSquared", exponentialSquared ? 1 : 0);
            var direction = TimeOfDaySource.skyLightDirection;
            if (light != null && (direction == Vector3.zero || RenderSettings.skybox == null))
            {
                direction = -light.forward;
            }
            var sun = autoSunColor && light != null ? light.GetComponent<Light>() : null;
            var color = sun != null ? sun.color : sunColor;
            _material.SetVector("_SunDirection", new Vector4(direction.x, direction.y, direction.z,
                light != null ? Mathf.Clamp01(sunInfluence) : 0f));
            _material.SetVector("_SunColor", new Vector4(color.r, color.g, color.b, Mathf.Clamp(sunSpread, 1f, 64f)));
        }

        private FogPass SetMaterialUniforms()
        {
            if (!distanceFogEnabled && !heightFogEnabled)
            {
                return FogPass.None;
            }

            // 両方が CopyOther だと参照先が無くなるので距離側をグラデーションに倒す
            var distanceSource = distanceColorSource;
            var heightSource = heightColorSource;
            if (distanceSource == ColorSource.CopyOther && heightSource == ColorSource.CopyOther)
            {
                distanceSource = ColorSource.Gradient;
            }

            var shareColor = distanceSource == ColorSource.CopyOther || heightSource == ColorSource.CopyOther;
            FogPass pass;
            if (distanceFogEnabled && heightFogEnabled)
            {
                pass = shareColor ? FogPass.BothSharedColor : FogPass.BothSeparateColor;
            }
            else
            {
                pass = distanceFogEnabled ? FogPass.DistanceOnly : FogPass.HeightOnly;
            }

            _material.SetMatrix("_InverseViewMatrix", targetCamera.cameraToWorldMatrix);
            _material.SetInt("_ApplyDistToSkybox", distanceFogSkybox ? 1 : 0);
            _material.SetInt("_ApplyHeightToSkybox", heightFogSkybox ? 1 : 0);
            _material.SetFloat("_FogEndDistance", distanceFogEndDistance);
            _material.SetFloat("_Height", heightFogBaseHeight);
            _material.SetFloat("_BaseDensity", heightFogBaseDensity);
            _material.SetFloat("_DensityFalloff", heightFogDensityFalloff);

            if (shareColor)
            {
                // 片方が CopyOther なので、CopyOther でない側の色設定を両方に使う
                var useDistance = distanceSource != ColorSource.CopyOther;
                _material.SetTexture("_FogColorTexture0",
                    useDistance ? GetDistanceColorTexture(distanceSource) : GetHeightColorTexture(heightSource));
                return pass;
            }

            if (distanceFogEnabled)
            {
                _material.SetTexture("_FogColorTexture0", GetDistanceColorTexture(distanceSource));
            }
            if (heightFogEnabled)
            {
                // 高さフォグ単体のときは 0 番、距離フォグと併用なら 1 番のスロットを使う
                _material.SetTexture(pass == FogPass.HeightOnly ? "_FogColorTexture0" : "_FogColorTexture1",
                    GetHeightColorTexture(heightSource));
            }
            return pass;
        }

        private Texture GetDistanceColorTexture(ColorSource source)
        {
            // 画像が読めないときに null を渡すことは採らない。シェーダーの既定の灰色で画面全体が一様に曇る
            if (source == ColorSource.TextureRamp && distanceColorRamp != null)
            {
                return distanceColorRamp;
            }
            return BakeGradient(ref _distanceGradientTexture, DistanceRampWidth,
                distanceFirstColor, distanceLastColor, ref _bakedDistanceFirst, ref _bakedDistanceLast);
        }

        private Texture GetHeightColorTexture(ColorSource source)
        {
            if (source == ColorSource.TextureRamp && heightColorRamp != null)
            {
                return heightColorRamp;
            }
            return BakeGradient(ref _heightGradientTexture, HeightRampWidth,
                heightFirstColor, heightLastColor, ref _bakedHeightFirst, ref _bakedHeightLast);
        }

        // 開始色→終了色の線形グラデーションを 1 ラインのテクスチャに焼く
        private Texture2D BakeGradient(
            ref Texture2D texture, int width, Color first, Color last, ref Color bakedFirst, ref Color bakedLast)
        {
            var format = highPrecisionRamp ? TextureFormat.RGBAHalf : TextureFormat.ARGB32;
            if (texture != null && texture.format != format)
            {
                DestroyBaked(ref texture);
            }
            if (texture != null && bakedFirst == first && bakedLast == last)
            {
                return texture;
            }

            if (texture == null)
            {
                texture = new Texture2D(width, 1, format, false, false)
                {
                    name = "StylisticFog Ramp",
                    hideFlags = HideFlags.DontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    anisoLevel = 0,
                };
            }

            var colors = new Color[width];
            for (var i = 0; i < width; i++)
            {
                colors[i] = Color.Lerp(first, last, i / (width - 1f));
            }
            texture.SetPixels(colors);
            texture.Apply();

            bakedFirst = first;
            bakedLast = last;
            return texture;
        }
    }
}
