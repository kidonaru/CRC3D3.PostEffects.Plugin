using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class OutlineColorSetting
    {
        public bool enabled = false;
        public float intensity = 0.6f;
        public float sampleRadius = 2f;
        public float saturation = 1f;
        public Color tint = Color.white;
        public float tintStrength = 0f;
        public bool showMask = false;
    }
}
