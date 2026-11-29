using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class BloomSetting
    {
        // レンズフレアのブラー反復回数の許容範囲。GUI の範囲にも使う
        public const int MIN_HOLLYWOOD_FLARE_BLUR_ITERATIONS = 0;
        public const int MAX_HOLLYWOOD_FLARE_BLUR_ITERATIONS = 10;

        public BloomSeparationSetting separation = new BloomSeparationSetting
        {
            characterIntensity = 2.1375f,
            characterThreshold = 0.7f,
            characterRadius = 3.48f,
        };
        public bool enabled = false;
        // ゲーム標準のブルーム (CRC の URPBloomEffect と Volume の Bloom) を止める。gameEffect が ON のときだけ効く
        public bool gameEffectDisabled = false;
        public BloomEffect.HDRBloomMode hdr = BloomEffect.HDRBloomMode.Auto;
        // 既定値は COM3D2 のゲームがメインカメラの Bloom に設定していた値
        public BloomEffect.BloomScreenBlendMode screenBlendMode = BloomEffect.BloomScreenBlendMode.Screen;
        public bool highQuality = true;
        public float intensity = 2.1375f;
        public float threshold = 0.7f;
        public Color thresholdColor = Color.white;
        public int blurIterations = 3;
        public float blurSpread = 3.48f;

        // レンズフレア
        public BloomEffect.LensFlareStyle lensFlareMode = BloomEffect.LensFlareStyle.Anamorphic;
        public float lensFlareIntensity = 0f;
        public float lensFlareSaturation = 0.75f;
        public float lensFlareThreshold = 0.3f;
        public float flareRotation = 0f;
        public float hollyStretchWidth = 2.5f;
        public int hollywoodFlareBlurIterations = 2;
        public Color flareColorA = new Color(0.4f, 0.4f, 0.8f, 0.75f);
        public Color flareColorB = new Color(0.4f, 0.8f, 0.8f, 0.75f);
        public Color flareColorC = new Color(0.8f, 0.4f, 0.8f, 0.75f);
        public Color flareColorD = new Color(0.8f, 0.4f, 0f, 0.75f);
    }
}
