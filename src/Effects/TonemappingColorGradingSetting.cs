using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class TonemappingColorGradingSetting
    {
        public bool enabled = false;

        public bool eyeAdaptationEnabled = false;
        public float eyeAdaptationMiddleGrey = 0.5f;
        public float eyeAdaptationMin = -0.1f;
        public float eyeAdaptationMax = 0.1f;
        public float eyeAdaptationSpeed = 1.5f;

        public bool tonemappingEnabled = false;
        public TonemappingColorGradingEffect.Tonemapper tonemapper = TonemappingColorGradingEffect.Tonemapper.Neutral;
        public float tonemappingExposure = 1f;
        public CurveData tonemappingCurve = CurveData.Linear();
        public float neutralBlackIn = 0.02f;
        public float neutralWhiteIn = 10f;
        public float neutralBlackOut = 0f;
        public float neutralWhiteOut = 10f;
        public float neutralWhiteLevel = 5.3f;
        public float neutralWhiteClip = 10f;

        public bool colorGradingEnabled = false;
        public Color shadows = Color.white;
        public Color midtones = Color.white;
        public Color highlights = Color.white;
        public float temperatureShift = 0f;
        public float tint = 0f;
        public float hue = 0f;
        public float saturation = 1f;
        public float vibrance = 0f;
        public float colorGradingValue = 1f;
        public float colorGradingContrast = 1f;
        public float colorGradingGain = 1f;
        public float colorGradingGamma = 1f;
        public bool useDithering = false;

        public bool channelMixerEnabled = false;
        public Vector3 channelMixerRed = new Vector3(1f, 0f, 0f);
        public Vector3 channelMixerGreen = new Vector3(0f, 1f, 0f);
        public Vector3 channelMixerBlue = new Vector3(0f, 0f, 1f);

        public bool curvesEnabled = false;
        public CurveData masterCurve = CurveData.Linear();
        public CurveData redCurve = CurveData.Linear();
        public CurveData greenCurve = CurveData.Linear();
        public CurveData blueCurve = CurveData.Linear();

        public bool userLutEnabled = false;
        public float userLutContribution = 0f;
        // 絶対パス、または Config フォルダからの相対パス
        public string userLutPath = "";
    }
}
