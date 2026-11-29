using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class LightShaftsSetting
    {
        public bool enabled = false;

        // ライトの配置と設定 (本プラグインには光源を扱う画面が無いので専用の光源を自前で持つ)
        public bool directional = false;
        public Vector3 position = new Vector3(0f, 4f, 0f);
        public Vector3 eulerAngles = new Vector3(90f, 180f, 0f);
        public Color color = Color.white;
        public float intensity = 0.95f;
        public float range = 10f;
        public float spotAngle = 30f;

        public Vector3 size = new Vector3(2f, 2f, 2f);
        public float spotNear = 0.1f;
        public float spotFar = 1f;

        public float brightness = 5f;
        public float brightnessColored = 5f;
        public float extinction = 0.5f;
        public float minDistFromCamera = 0f;
        public bool colored = false;
        public float colorBalance = 1f;

        public LightShaftsEffect.ShadowmapMode shadowmapMode = LightShaftsEffect.ShadowmapMode.Dynamic;
        public LightShaftsEffect.Resolution shadowmapResolution = LightShaftsEffect.Resolution.High;
        public LightShaftsEffect.Resolution epipolarSamplesResolution = LightShaftsEffect.Resolution.High;
        public LightShaftsEffect.Resolution epipolarLinesResolution = LightShaftsEffect.Resolution.High;
        public float depthThreshold = 0.001f;
        public int interpolationStep = 8;

        public bool attenuationCurveEnabled = false;
        public CurveData attenuationCurve = CurveData.Linear();
    }
}
