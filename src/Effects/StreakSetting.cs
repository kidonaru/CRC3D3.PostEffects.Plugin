using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class StreakSetting
    {
        public bool enabled = false;
        public float threshold = 1f;
        public float softKnee = 0.5f;
        public float stretch = 0.75f;
        public float intensity = 0.3f;
        public bool streakVertical = false;
        public bool streak2Way = false;
        public Color tint = new Color(0.55f, 0.55f, 0.55f);
        public StreakEffect.BlendMode blendMode = StreakEffect.BlendMode.Screen;
    }
}
