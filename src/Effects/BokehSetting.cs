namespace CRC3D3.PostEffects.Plugin
{
    public class BokehSetting
    {
        public bool enabled = false;
        public float focusDistance = 10f;
        public float fNumber = 1.4f;
        public bool useCameraFov = true;
        public float focalLength = 0.05f;
        public float focalRange = 1f;
        public BokehEffect.KernelSize kernelSize = BokehEffect.KernelSize.Medium;
        public bool useARGBHalf = true;
        public int radiusBasePixel = 6;
        public bool visualize = false;

        // メイドの頭にピントを合わせる
        public bool maidFocus = false;
        public int maidIndex = 0;
    }
}
