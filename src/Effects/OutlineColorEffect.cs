using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// キャラの輪郭パスを、画面の深度を写したマスクへ描き直し、輪郭線の色を周りの色へにじませる。
    /// 輪郭の頂点処理・テクスチャ・線幅は元の材質に任せ、既存の材質は変えない
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class OutlineColorEffect : MonoBehaviour, IDepthInputConsumer
    {
        public Shader shader;
        public float intensity = 0.6f;
        public float sampleRadius = 2f;
        public float saturation = 1f;
        public Color tint = Color.white;
        public float tintStrength = 0f;
        public bool showMask = false;

        private const string OutlinePassName = "Outline";

        // 着替え・モデル追加に追従しつつ、シーン全体の検索を毎フレーム行わない
        private const float RendererRefreshInterval = 0.5f;

        private Camera _camera;
        private Material _material;
        private Renderer[] _renderers;
        private readonly System.Collections.Generic.List<Material> _sharedMaterials =
            new System.Collections.Generic.List<Material>();
        private float _nextRendererRefresh;
        private bool _reportedFailure;

        /// <summary>最後に描いた輪郭のサブメッシュ数 (実機確認用)</summary>
        internal int lastDrawCount;

        private static readonly int MaskTex = Shader.PropertyToID("_MaskTex");
        private static readonly int Intensity = Shader.PropertyToID("_Intensity");
        private static readonly int SampleRadius = Shader.PropertyToID("_SampleRadius");
        private static readonly int Saturation = Shader.PropertyToID("_Saturation");
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int TintStrength = Shader.PropertyToID("_TintStrength");
        private static readonly int OutlineWidth = Shader.PropertyToID("_OutlineWidth");

        public DepthInput depthInput => DepthInput.Depth;

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            _renderers = null;
            _reportedFailure = false;
        }

        private void OnDisable()
        {
            if (_material != null)
            {
                DestroyImmediate(_material);
                _material = null;
            }
            _renderers = null;
        }

        // マスクと同じ不透明の段で合成し、その後の半透明物は通常どおり上に描く
        [ImageEffectOpaque]
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (shader == null || !shader.isSupported || _camera == null || (!showMask && intensity <= 0f))
            {
                Graphics.Blit(source, destination);
                return;
            }

            var mask = RenderTexture.GetTemporary(source.width, source.height, 24,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            mask.name = "PostEffectsOutlineMask";
            try
            {
                if (!DepthCopy.Blit(mask) || !DrawOutlines(mask) || (!showMask && lastDrawCount == 0))
                {
                    Graphics.Blit(source, destination);
                    return;
                }
                Composite(source, destination, mask);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(mask);
            }
        }

        // 輪郭を mask の色へ描く。mask の深度には画面の深度が入っている前提。失敗したら false
        private bool DrawOutlines(RenderTexture mask)
        {
            if (_renderers == null || Time.unscaledTime >= _nextRendererRefresh)
            {
                _renderers = FindObjectsOfType<Renderer>();
                _nextRendererRefresh = Time.unscaledTime + RendererRefreshInterval;
            }

            var previousActive = RenderTexture.active;
            var commands = new CommandBuffer { name = "PostEffects.OutlineMask" };
            GL.PushMatrix();
            try
            {
                commands.SetRenderTarget(mask);
                // 深度も消す形は採らない。写した画面の深度で本体の内側と壁越しの輪郭を落とす
                commands.ClearRenderTarget(false, true, Color.clear);
                // GL.GetGPUProjectionMatrix を通す形は採らない。SetViewProjectionMatrices が GPU 向けに変換するので二重になり、深度の比較が逆になる
                commands.SetViewProjectionMatrices(_camera.worldToCameraMatrix, _camera.projectionMatrix);

                var drawCount = 0;
                foreach (var renderer in _renderers)
                {
                    if (!IsDrawable(renderer))
                    {
                        continue;
                    }
                    renderer.GetSharedMaterials(_sharedMaterials);
                    for (var submesh = 0; submesh < _sharedMaterials.Count; submesh++)
                    {
                        var material = _sharedMaterials[submesh];
                        if (!SupportsOutline(material))
                        {
                            continue;
                        }
                        commands.DrawRenderer(renderer, material, submesh, material.FindPass(OutlinePassName));
                        drawCount++;
                    }
                }

                Graphics.ExecuteCommandBuffer(commands);
                lastDrawCount = drawCount;
                return true;
            }
            catch (Exception e)
            {
                if (!_reportedFailure)
                {
                    _reportedFailure = true;
                    Debug.LogError("輪郭の色にじみ: 輪郭のマスクを描けませんでした。" + e);
                }
                return false;
            }
            finally
            {
                commands.Release();
                GL.PopMatrix();
                RenderTexture.active = previousActive;
            }
        }

        private bool IsDrawable(Renderer renderer)
        {
            return renderer != null && renderer.enabled && !renderer.forceRenderingOff &&
                renderer.shadowCastingMode != ShadowCastingMode.ShadowsOnly &&
                renderer.gameObject.activeInHierarchy &&
                (CharacterMask.characterLayerMask & (1 << renderer.gameObject.layer)) != 0 &&
                (_camera.cullingMask & (1 << renderer.gameObject.layer)) != 0;
        }

        // renderQueue で不透明だけに絞る形 (参照元) は採らない。CRC は半透明のキューの材質の輪郭も描く
        private static bool SupportsOutline(Material material)
        {
            return material != null && material.shader != null && material.shader.isSupported &&
                material.FindPass(OutlinePassName) >= 0 &&
                material.HasProperty(OutlineWidth) && material.GetFloat(OutlineWidth) > 0f;
        }

        private void Composite(RenderTexture source, RenderTexture destination, RenderTexture mask)
        {
            if (_material != null && _material.shader != shader)
            {
                DestroyImmediate(_material);
                _material = null;
            }
            if (_material == null)
            {
                _material = new Material(shader) { hideFlags = HideFlags.DontSave };
            }
            _material.SetTexture(MaskTex, mask);
            _material.SetFloat(Intensity, Mathf.Clamp01(intensity));
            _material.SetFloat(SampleRadius, Mathf.Max(0f, sampleRadius));
            _material.SetFloat(Saturation, Mathf.Max(0f, saturation));
            _material.SetColor(Tint, tint);
            _material.SetFloat(TintStrength, Mathf.Clamp01(tintStrength));
            Graphics.Blit(source, destination, _material, showMask ? 1 : 0);
            _material.SetTexture(MaskTex, null);
        }
    }
}
