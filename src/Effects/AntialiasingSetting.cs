namespace CRC3D3.PostEffects.Plugin
{
    public class AntialiasingSetting
    {
        public bool enabled = false;
        public AAMode mode = AAMode.FXAA3Console;
        public float edgeThresholdMin = 0.05f;
        public float edgeThreshold = 0.2f;
        public float edgeSharpness = 4f;
        public float offsetScale = 0.2f;
        public float blurRadius = 18f;
        public bool showGeneratedNormals = false;
        public bool dlaaSharp = false;
    }
}
