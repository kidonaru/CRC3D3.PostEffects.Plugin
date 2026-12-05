using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 間接光 (GI)。画面に映っている面からの照り返しを、水平線スライス + 可視性ビットマスクで集めて足す。
    /// 本プラグイン自前の実装 (シェーダーは crcposteffects バンドルの ScreenSpaceGiUrp)
    /// </summary>
    public partial class GlobalIlluminationEffect : MonoBehaviour, IDepthInputConsumer
    {
        public Shader shader;

        public Quality quality = Quality.Medium;
        public bool halfResolution = true;
        public float intensity = GlobalIlluminationParameters.DefaultIntensity;
        public float radius = GlobalIlluminationParameters.DefaultRadius;
        public CompositeMode compositeMode = CompositeMode.ReceiverTint;
        public float darkSuppression = GlobalIlluminationParameters.DefaultDarkSuppression;
        public bool excludeCharacters = false;

        /// <summary>実機確認用。true で送り側の色を一様な 1 にする。XML にも UI にも出さない</summary>
        internal static bool debugUniformSender = false;

        /// <summary>実機確認用。true で合成の代わりに、強度と暗い面の式を掛ける前の間接光をそのまま出す</summary>
        internal static bool debugShowIndirect = false;

        /// <summary>実機確認用。true で、半解像度で集めるときも色を画面と同じ大きさで持つ (以前の経路)</summary>
        internal static bool debugFullSizeColor = false;

        private const int PrefilterPass = 0;
        private const int NormalDepthPass = 1;
        private const int GatherPass = 2;
        private const int BlurHorizontalPass = 3;
        private const int BlurVerticalPass = 4;
        private const int CompositePass = 5;
        private const int PrefilterHalfPass = 6;
        private const int ColorMipCount = 6;

        private static readonly int ColorTexId = Shader.PropertyToID("_GiColorTex");
        private static readonly int NormalDepthTexId = Shader.PropertyToID("_GiNormalDepthTex");
        private static readonly int ResultTexId = Shader.PropertyToID("_GiResultTex");
        private static readonly int CharacterMaskTexId = Shader.PropertyToID("_GiCharacterMaskTex");
        private static readonly int ProjParamsId = Shader.PropertyToID("_ProjParams");
        private static readonly int RadiusId = Shader.PropertyToID("_Radius");
        private static readonly int SliceCountId = Shader.PropertyToID("_SliceCount");
        private static readonly int StepCountId = Shader.PropertyToID("_StepCount");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int DarkSuppressionId = Shader.PropertyToID("_DarkSuppression");
        private static readonly int ReceiverTintId = Shader.PropertyToID("_ReceiverTint");
        private static readonly int ColorLodBiasId = Shader.PropertyToID("_ColorLodBias");
        private static readonly int DebugUniformSenderId = Shader.PropertyToID("_DebugUniformSender");
        private static readonly int DebugShowIndirectId = Shader.PropertyToID("_DebugShowIndirect");

        // 毎フレームの警告出力は採らない。同じ原因のログが繰り返される
        private static readonly HashSet<string> _reportedReasons = new HashSet<string>();

        // 毎フレームの対応判定は採らない。環境で決まる可否のために同じ問い合わせを繰り返す
        private static bool? _formatsSupported;

        private Material _material;

        private Camera targetCamera => GetComponent<Camera>();

        public DepthInput depthInput => DepthInput.DepthNormals;

        private void OnDisable()
        {
            if (_material != null)
            {
                DestroyImmediate(_material);
                _material = null;
            }
        }

        // 遮蔽物を含めないマスクは採らない。CharacterMaskPass が背景の深度を描かず、家具の後ろにいるキャラの形で手前の家具の間接光まで消える
        private void OnPreCull()
        {
            if (excludeCharacters)
            {
                CharacterMask.Render(targetCamera, true);
            }
        }

        [ImageEffectOpaque]
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var camera = targetCamera;
            if (!CanRender(camera))
            {
                Graphics.Blit(source, destination);
                return;
            }

            if (_material == null || _material.shader != shader)
            {
                if (_material != null)
                {
                    DestroyImmediate(_material);
                }
                _material = new Material(shader);
                _material.hideFlags = HideFlags.DontSave;
            }

            UpdateMaterialProperties(camera);

            var gatherSize = GlobalIlluminationParameters.GatherSize(source.width, source.height, halfResolution);
            RenderTexture color = null;
            RenderTexture normalDepth = null;
            RenderTexture gatherA = null;
            RenderTexture gatherB = null;
            try
            {
                // 半解像度で集めるときも色を画面と同じ大きさで持つ形は採らない。画面全体の 64bit の描画とミップ生成が 1 回ずつ余分にかかる。
                // 半分の大きさにすると、近い標本 (元の LOD が 1 未満) だけ 1 段ぼけた色を読む
                var halfColor = halfResolution && !debugFullSizeColor && _material.passCount > PrefilterHalfPass;
                var colorSize = halfColor ? gatherSize : new Vector2Int(source.width, source.height);
                var colorLodBias = halfColor ? 1 : 0;
                var colorDesc = new RenderTextureDescriptor(
                    colorSize.x, colorSize.y, RenderTextureFormat.ARGBHalf, 0, ColorMipCount - colorLodBias)
                {
                    useMipMap = true,
                    autoGenerateMips = false,
                    sRGB = false,
                };
                color = RenderTexture.GetTemporary(colorDesc);
                Graphics.Blit(source, color, _material, halfColor ? PrefilterHalfPass : PrefilterPass);
                color.GenerateMips();
                _material.SetFloat(ColorLodBiasId, colorLodBias);

                normalDepth = RenderTexture.GetTemporary(
                    gatherSize.x, gatherSize.y, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                Graphics.Blit(source, normalDepth, _material, NormalDepthPass);

                _material.SetTexture(NormalDepthTexId, normalDepth);
                _material.SetTexture(ColorTexId, color);
                gatherA = RenderTexture.GetTemporary(
                    gatherSize.x, gatherSize.y, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                Graphics.Blit(source, gatherA, _material, GatherPass);

                gatherB = RenderTexture.GetTemporary(
                    gatherSize.x, gatherSize.y, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                Graphics.Blit(gatherA, gatherB, _material, BlurHorizontalPass);
                Graphics.Blit(gatherB, gatherA, _material, BlurVerticalPass);

                _material.SetTexture(ResultTexId, gatherA);
                var mask = excludeCharacters ? CharacterMask.texture : null;
                _material.SetTexture(CharacterMaskTexId, mask != null ? mask : (Texture)Texture2D.blackTexture);
                Graphics.Blit(source, destination, _material, CompositePass);
            }
            finally
            {
                _material.SetTexture(CharacterMaskTexId, null);
                _material.SetTexture(ColorTexId, null);
                _material.SetTexture(NormalDepthTexId, null);
                _material.SetTexture(ResultTexId, null);
                ReleaseTemporary(color);
                ReleaseTemporary(normalDepth);
                ReleaseTemporary(gatherA);
                ReleaseTemporary(gatherB);
            }
        }

        private bool CanRender(Camera camera)
        {
            if (shader == null || !shader.isSupported)
            {
                Report("shader", "間接光 (GI) のシェーダーが無いか、この環境で使えないため、間接光を足さずに描きます");
                return false;
            }
            if (_formatsSupported == null)
            {
                _formatsSupported = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf) &&
                    SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat);
            }
            if (!_formatsSupported.Value)
            {
                Report("format", "この環境は間接光 (GI) に要る RT の形式 (ARGBHalf・ARGBFloat) に対応していないため、間接光を足さずに描きます");
                return false;
            }
            if (camera == null || camera.orthographic)
            {
                Report("orthographic", "平行投影のカメラでは間接光 (GI) を使えないため、間接光を足さずに描きます");
                return false;
            }
            return true;
        }

        private void UpdateMaterialProperties(Camera camera)
        {
            var gpuProjection = GL.GetGPUProjectionMatrix(camera.projectionMatrix, false);
            _material.SetVector(ProjParamsId,
                new Vector4(gpuProjection.m00, gpuProjection.m11, gpuProjection.m02, gpuProjection.m12));

            var samples = GlobalIlluminationParameters.SampleCountOf(quality);
            _material.SetFloat(SliceCountId, samples.slices);
            _material.SetFloat(StepCountId, samples.steps);
            _material.SetFloat(RadiusId, GlobalIlluminationParameters.SanitizeRadius(radius));
            _material.SetFloat(IntensityId, GlobalIlluminationParameters.SanitizeIntensity(intensity));
            _material.SetFloat(DarkSuppressionId, GlobalIlluminationParameters.SanitizeDarkSuppression(darkSuppression));
            _material.SetFloat(ReceiverTintId, compositeMode == CompositeMode.ReceiverTint ? 1f : 0f);
            _material.SetFloat(DebugUniformSenderId, debugUniformSender ? 1f : 0f);
            _material.SetFloat(DebugShowIndirectId, debugShowIndirect ? 1f : 0f);
        }

        private static void ReleaseTemporary(RenderTexture rt)
        {
            if (rt != null)
            {
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static void Report(string kind, string message)
        {
            if (_reportedReasons.Add(kind))
            {
                MTEUtils.LogWarning(message);
            }
        }
    }
}
