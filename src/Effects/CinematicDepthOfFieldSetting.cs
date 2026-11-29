namespace CRC3D3.PostEffects.Plugin
{
    public class CinematicDepthOfFieldSetting
    {
        public bool enabled = false;
        public bool visualizeFocus = false;
        public CinematicDepthOfFieldEffect.TweakMode tweakMode = CinematicDepthOfFieldEffect.TweakMode.Explicit;
        public CinematicDepthOfFieldEffect.QualityPreset filteringQuality = CinematicDepthOfFieldEffect.QualityPreset.High;
        public CinematicDepthOfFieldEffect.ApertureShape apertureShape = CinematicDepthOfFieldEffect.ApertureShape.Circular;
        public float apertureOrientation = 0f;

        public float focusFocusPlane = 20f;
        public float focusRange = 35f;
        public float focusNearPlane = 3f;
        public float focusNearFalloff = 3f;
        public float focusFarPlane = 6f;
        public float focusFarFalloff = 6f;
        public float focusNearBlurRadius = 18f;
        public float focusFarBlurRadius = 20f;

        public bool antiFlicker = false;
        public bool useBokehTexture = false;
        public float bokehScale = 1f;
        public float bokehIntensity = 50f;
        public float bokehThreshold = 2f;
        public float bokehSpawnHeuristic = 0.15f;
        // 絶対パス、または Config フォルダからの相対パス
        public string bokehTexturePath = "";

        // メイドの頭にピントを合わせる (ピント面と範囲モードのみ)
        public bool maidFocus = false;
        public int maidIndex = 0;
    }
}
