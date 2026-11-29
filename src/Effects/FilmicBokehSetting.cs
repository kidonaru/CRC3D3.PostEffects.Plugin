namespace CRC3D3.PostEffects.Plugin
{
    public class FilmicBokehSetting
    {
        public bool enabled = false;
        public float focusDistance = 10f;
        public float fNumber = 1.4f;
        public bool useCameraFov = true;
        public float focalLength = 0.05f;
        public float focalRange = 1f;
        public FilmicBokehEffect.KernelSize kernelSize = FilmicBokehEffect.KernelSize.Medium;
        public bool useARGBHalf = true;
        public int radiusBasePixel = 6;
        public bool useHexBokeh = false;
        public float angle = 0f;
        public bool visualize = false;

        // メイドの頭にピントを合わせる
        public bool maidFocus = false;
        public int maidIndex = 0;
    }
}
