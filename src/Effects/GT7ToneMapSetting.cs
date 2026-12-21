namespace CRC3D3.PostEffects.Plugin
{
    public class GT7ToneMapSetting
    {
        public bool enabled;
        public float exposure = 0.2f;
        public float peakNits = 250f;
        public float alpha = 0.25f;
        public float grayPoint = 0.538f;
        public float linearSection = 0.444f;
        public float toeStrength = 1.28f;
        public float blendRatio = 0.6f;
        public float fadeStart = 0.98f;
        public float fadeEnd = 1.16f;
    }
}
