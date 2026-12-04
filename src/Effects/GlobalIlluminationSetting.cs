namespace CRC3D3.PostEffects.Plugin
{
    public class GlobalIlluminationSetting
    {
        public bool enabled = false;
        public GlobalIlluminationEffect.Quality quality = GlobalIlluminationEffect.Quality.Medium;
        /// <summary>収集とぼかしを縦横半分の解像度で行う</summary>
        public bool halfResolution = true;
        /// <summary>一様な光に囲まれた面が受ける量を 1 とする倍率。0〜4</summary>
        public float intensity = GlobalIlluminationParameters.DefaultIntensity;
        /// <summary>照り返しを拾う距離 (m)。0.1〜20</summary>
        public float radius = GlobalIlluminationParameters.DefaultRadius;
        public GlobalIlluminationEffect.CompositeMode compositeMode = GlobalIlluminationEffect.CompositeMode.ReceiverTint;
        /// <summary>暗い面の照り返しを抑える強さ。0 で抑えない、1 で最大。0〜1</summary>
        public float darkSuppression = GlobalIlluminationParameters.DefaultDarkSuppression;
        public bool excludeCharacters = false;
    }
}
