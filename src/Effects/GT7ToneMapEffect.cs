using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    internal readonly struct GT7Curve
    {
        private const float ReferenceNits = 100f;
        private const float InputWhiteNits = 250f;

        public readonly float inputScale, peak, mid, start, width, toe;

        public GT7Curve(GT7ToneMapSetting s)
        {
            inputScale = (InputWhiteNits / ReferenceNits) * Mathf.Pow(2f, Mathf.Clamp(s.exposure, -5f, 5f));
            peak = Mathf.Clamp(s.peakNits, 100f, 1000f) / ReferenceNits;
            start = peak * Mathf.Clamp(s.linearSection, 0.01f, 0.99f);
            mid = Mathf.Clamp(s.grayPoint, 0.01f, start);
            width = (peak - start) / (1f - Mathf.Clamp(s.alpha, 0f, 0.99f));
            toe = Mathf.Clamp(s.toeStrength, 1f, 3f);
        }

        public float Evaluate(float input)
        {
            float x = Mathf.GammaToLinearSpace(input) * inputScale;
            float mapped = x < start
                ? Mathf.Lerp(mid * Mathf.Pow(x / mid, toe), x, Mathf.SmoothStep(0f, 1f, x / mid))
                : start + width * (1f - Mathf.Exp((start - x) / width));
            return Mathf.LinearToGammaSpace(Mathf.Clamp01(mapped / peak));
        }
    }

    [RequireComponent(typeof(Camera))]
    public class GT7ToneMapEffect : MonoBehaviour
    {
        public GT7ToneMapSetting settings;
        private Material _material;

        private void OnDestroy()
        {
            Destroy(_material);
        }

        [ImageEffectTransformsToLDR]
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (_material == null)
            {
                var shader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, "GT7ToneMap");
                if (shader != null)
                {
                    _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                }
            }
            if (_material == null || settings == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var curve = new GT7Curve(settings);
            _material.SetFloat("_InputScale", curve.inputScale);
            _material.SetFloat("_Peak", curve.peak);
            _material.SetFloat("_Mid", curve.mid);
            _material.SetFloat("_Start", curve.start);
            _material.SetFloat("_Width", curve.width);
            _material.SetFloat("_Toe", curve.toe);
            _material.SetFloat("_Blend", Mathf.Clamp01(settings.blendRatio));

            float p = Mathf.Pow(curve.peak / 100f, 0.1593017578125f);
            float whitePQ = Mathf.Pow((0.8359375f + 18.8515625f * p) / (1f + 18.6875f * p), 78.84375f);
            _material.SetFloat("_FadeStart", settings.fadeStart * whitePQ);
            _material.SetFloat("_FadeEnd", Mathf.Max(settings.fadeEnd, settings.fadeStart + 0.01f) * whitePQ);
            Graphics.Blit(source, destination, _material);
        }
    }
}
