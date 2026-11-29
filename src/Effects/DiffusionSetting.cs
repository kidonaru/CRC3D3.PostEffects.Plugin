namespace CRC3D3.PostEffects.Plugin
{
    public class DiffusionSetting
    {
        public bool enabled = false;
        public float intensity = 0.5f;
        public float threshold = 0.5f;
        public float blurSize = 3f;
        public DiffusionEffect.BlendMode blendMode = DiffusionEffect.BlendMode.Screen;
        public bool excludeCharacters = false;
    }
}
