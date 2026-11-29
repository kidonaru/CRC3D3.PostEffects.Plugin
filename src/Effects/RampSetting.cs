using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class RampSetting
    {
        public bool enabled = false;
        public Color color1 = Color.blue;
        public Color color2 = Color.red;
        public float angle = 90f;
        public float opacity = 1f;
        public RampEffect.BlendMode blendMode = RampEffect.BlendMode.Overlay;
        public bool excludeCharacters = false;
    }
}
