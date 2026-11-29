using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class ColorCorrectionCurvesSetting
    {
        public bool enabled = false;
        public float saturation = 1f;

        public CurveData redCurve = CurveData.Linear();
        public CurveData greenCurve = CurveData.Linear();
        public CurveData blueCurve = CurveData.Linear();

        // 深度補正 (奥行きに応じて通常カーブと深度カーブを zCurve で補間する)
        public bool useDepthCorrection = false;
        public CurveData zCurve = CurveData.Linear();
        public CurveData depthRedCurve = CurveData.Linear();
        public CurveData depthGreenCurve = CurveData.Linear();
        public CurveData depthBlueCurve = CurveData.Linear();

        public bool selectiveCc = false;
        public Color selectiveFromColor = Color.white;
        public Color selectiveToColor = Color.white;
    }
}
