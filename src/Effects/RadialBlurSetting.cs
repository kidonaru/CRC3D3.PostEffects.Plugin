namespace CRC3D3.PostEffects.Plugin
{
    public class RadialBlurSetting
    {
        public bool enabled = false;
        public float strength = 0.3f;
        public float centerX = 0.5f;
        public float centerY = 0.5f;
        public int sampleCount = 16;
        public bool excludeCharacters = false;
    }
}
