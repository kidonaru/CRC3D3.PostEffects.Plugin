using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class FilmicBloomSetting
    {
        public BloomSeparationSetting separation = new BloomSeparationSetting();
        public bool enabled = false;
        public float threshold = 1.1f;
        public float softKnee = 0.5f;
        public float radius = 1f;
        public float intensity = 2f;
        public bool highQuality = true;
        public bool antiFlicker = false;
        public bool useDirtTexture = false;
        public float dirtIntensity = 0f;
        // 絶対パス、または Config フォルダからの相対パス
        public string dirtTexturePath = "";

        public float streakThreshold = 1f;
        public float streakSoftKnee = 0.5f;
        public float streakStretch = 0.75f;
        public float streakIntensity = 0.3f;
        public bool streakVertical = false;
        public bool streak2Way = false;
        public Color streakTint = new Color(0.55f, 0.55f, 0.55f);
        public FilmicBloomEffect.BlendMode blendMode = FilmicBloomEffect.BlendMode.Screen;
    }
}
