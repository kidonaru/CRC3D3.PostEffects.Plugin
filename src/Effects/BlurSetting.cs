namespace CRC3D3.PostEffects.Plugin
{
    public class BlurSetting
    {
        public bool enabled = false;
        public int downsample = 1;
        public float blurSize = 3f;
        public int blurIterations = 2;
        public bool sgxGauss = false;
    }
}
