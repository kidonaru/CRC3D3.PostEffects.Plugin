using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// RGB ごとのトーンカーブ・彩度・特定色の置き換えによる色補正。深度補正を使うと、奥行きに応じて通常のカーブと
    /// 深度用のカーブを補間する。旧 Standard Assets の ColorCorrectionCurves と同じ公開フィールドを持つ
    /// (シェーダーは imageeffects バンドルの simplecolorcorrectioncurvesshader・colorcorrectioncurvesshader・
    /// colorcorrectionselectiveshader)
    /// </summary>
    public class ColorCorrectionCurves : MonoBehaviour, IDepthInputConsumer
    {
        private const int CurveResolution = 256;

        public AnimationCurve redChannel = Linear();
        public AnimationCurve greenChannel = Linear();
        public AnimationCurve blueChannel = Linear();

        public bool useDepthCorrection = false;
        public AnimationCurve zCurve = Linear();
        public AnimationCurve depthRedChannel = Linear();
        public AnimationCurve depthGreenChannel = Linear();
        public AnimationCurve depthBlueChannel = Linear();

        public float saturation = 1f;

        public bool selectiveCc = false;
        public Color selectiveFromColor = Color.white;
        public Color selectiveToColor = Color.white;

        public ColorCorrectionMode mode = ColorCorrectionMode.Simple;

        public Shader simpleColorCorrectionCurvesShader;
        public Shader colorCorrectionCurvesShader;
        public Shader colorCorrectionSelectiveShader;

        private Material _simpleMaterial;
        private Material _depthMaterial;
        private Material _selectiveMaterial;

        // 行 0〜2 が R・G・B のカーブ
        private Texture2D _rgbChannelTexture;
        private Texture2D _rgbDepthChannelTexture;
        private Texture2D _zCurveTexture;
        private bool _texturesBuilt;

        /// <summary>深度補正を使うときだけ深度を読む</summary>
        public DepthInput depthInput => useDepthCorrection ? DepthInput.Depth : DepthInput.None;

        private static AnimationCurve Linear()
        {
            return new AnimationCurve(new Keyframe(0f, 0f, 1f, 1f), new Keyframe(1f, 1f, 1f, 1f));
        }

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _simpleMaterial);
            ImageEffectMaterials.Release(ref _depthMaterial);
            ImageEffectMaterials.Release(ref _selectiveMaterial);
        }

        private void OnDestroy()
        {
            DestroyTexture(ref _rgbChannelTexture);
            DestroyTexture(ref _rgbDepthChannelTexture);
            DestroyTexture(ref _zCurveTexture);
        }

        private static void DestroyTexture(ref Texture2D texture)
        {
            if (texture != null)
            {
                DestroyImmediate(texture);
                texture = null;
            }
        }

        private static Texture2D EnsureTexture(ref Texture2D texture, int height)
        {
            if (texture == null)
            {
                texture = new Texture2D(CurveResolution, height, TextureFormat.ARGB32, false, true)
                {
                    hideFlags = HideFlags.DontSave,
                    wrapMode = TextureWrapMode.Clamp,
                };
            }
            return texture;
        }

        /// <summary>
        /// カーブをテクスチャへ焼き直す。カーブを差し替えた後に呼ぶ (描画のたびには焼かない)。
        /// null のカーブは直線として扱う
        /// </summary>
        public void UpdateParameters()
        {
            var rgb = EnsureTexture(ref _rgbChannelTexture, 4);
            var rgbDepth = EnsureTexture(ref _rgbDepthChannelTexture, 4);
            var z = EnsureTexture(ref _zCurveTexture, 1);

            for (var x = 0; x < CurveResolution; x++)
            {
                var t = x / (CurveResolution - 1f);
                SetGray(rgb, x, 0, Evaluate(redChannel, t));
                SetGray(rgb, x, 1, Evaluate(greenChannel, t));
                SetGray(rgb, x, 2, Evaluate(blueChannel, t));
                SetGray(z, x, 0, Evaluate(zCurve, t));
                SetGray(rgbDepth, x, 0, Evaluate(depthRedChannel, t));
                SetGray(rgbDepth, x, 1, Evaluate(depthGreenChannel, t));
                SetGray(rgbDepth, x, 2, Evaluate(depthBlueChannel, t));
            }

            rgb.Apply();
            rgbDepth.Apply();
            z.Apply();
            _texturesBuilt = true;
        }

        private static float Evaluate(AnimationCurve curve, float t)
        {
            return Mathf.Clamp01(curve != null ? curve.Evaluate(t) : t);
        }

        private static void SetGray(Texture2D texture, int x, int y, float value)
        {
            texture.SetPixel(x, y, new Color(value, value, value));
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var curveMaterial = useDepthCorrection
                ? ImageEffectMaterials.Ensure(ref _depthMaterial, colorCorrectionCurvesShader)
                : ImageEffectMaterials.Ensure(ref _simpleMaterial, simpleColorCorrectionCurvesShader);
            // 深度補正と選択的色補正を両方掛けることは採らない。参照元の GUI が深度補正中は選択的色補正を止めていた
            var selectiveMaterial = selectiveCc && !useDepthCorrection
                ? ImageEffectMaterials.Ensure(ref _selectiveMaterial, colorCorrectionSelectiveShader)
                : null;
            if (curveMaterial == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            if (!_texturesBuilt)
            {
                UpdateParameters();
            }

            curveMaterial.SetTexture("_RgbTex", _rgbChannelTexture);
            curveMaterial.SetFloat("_Saturation", saturation);
            if (useDepthCorrection)
            {
                curveMaterial.SetTexture("_ZCurve", _zCurveTexture);
                curveMaterial.SetTexture("_RgbDepthTex", _rgbDepthChannelTexture);
            }

            if (selectiveMaterial == null)
            {
                Graphics.Blit(source, destination, curveMaterial);
                return;
            }

            var corrected = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
            try
            {
                Graphics.Blit(source, corrected, curveMaterial);
                selectiveMaterial.SetColor("selColor", selectiveFromColor);
                selectiveMaterial.SetColor("targetColor", selectiveToColor);
                Graphics.Blit(corrected, destination, selectiveMaterial);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(corrected);
            }
        }
    }
}
