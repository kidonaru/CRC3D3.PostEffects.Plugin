namespace CRC3D3.PostEffects.Plugin
{
    public class HalftoneSetting
    {
        public bool enabled = false;
        public float dotSize = 6f;
        public float angle = 45f;
        public float smoothness = 0.1f;
        public HalftoneEffect.Mode mode = HalftoneEffect.Mode.Mono;
        public bool excludeCharacters = false;
    }
}
