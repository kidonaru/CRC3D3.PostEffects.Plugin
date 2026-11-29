namespace CRC3D3.PostEffects.Plugin
{
    public class TiltShiftHdrSetting
    {
        public bool enabled = false;
        public TiltShiftHdr.TiltShiftMode mode = TiltShiftHdr.TiltShiftMode.TiltShiftMode;
        public TiltShiftHdr.TiltShiftQuality quality = TiltShiftHdr.TiltShiftQuality.Normal;
        public float blurArea = 1f;
        public float maxBlurSize = 5f;
        public int downsample = 0;
    }
}
