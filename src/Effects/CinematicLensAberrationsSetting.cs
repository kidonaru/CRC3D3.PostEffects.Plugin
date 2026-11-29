using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class CinematicLensAberrationsSetting
    {
        public bool enabled = false;

        public bool distortionEnabled = false;
        public float distortionAmount = 0f;
        public float distortionCenterX = 0f;
        public float distortionCenterY = 0f;
        public float distortionAmountX = 1f;
        public float distortionAmountY = 1f;
        public float distortionScale = 1f;

        public bool vignetteEnabled = false;
        public Color vignetteColor = Color.black;
        public float vignetteCenterX = 0.5f;
        public float vignetteCenterY = 0.5f;
        public float vignetteIntensity = 1.4f;
        public float vignetteSmoothness = 0.8f;
        public float vignetteRoundness = 1f;
        public float vignetteBlur = 0f;
        public float vignetteDesaturate = 0f;

        public bool chromaticAberrationEnabled = false;
        public Color chromaticAberrationColor = Color.green;
        public float chromaticAberrationAmount = 0f;
    }
}
