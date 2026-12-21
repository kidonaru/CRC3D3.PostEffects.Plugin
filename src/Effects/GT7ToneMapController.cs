using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class GT7ToneMapController : EffectControllerBase<GT7ToneMapEffect, GT7ToneMapSetting>
    {
        public override string effectName => "GT7トーンマップ";

        protected override GT7ToneMapSetting setting
        {
            get => settings.gt7ToneMap;
            set => settings.gt7ToneMap = value;
        }

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        private GT7ToneMapSetting _previous;
        private readonly ToneCurvePreview _preview = new ToneCurvePreview();
        private static readonly GT7ToneMapSetting Defaults = new GT7ToneMapSetting();

        protected override void ApplySetting(GT7ToneMapEffect component)
        {
            component.settings = setting;
        }

        protected override void Capture(GT7ToneMapEffect component)
        {
            _capturedEnabled = component.enabled;
            _previous = component.settings;
        }

        protected override void RestoreSetting(GT7ToneMapEffect component)
        {
            component.settings = _previous;
            component.enabled = _capturedEnabled;
        }

        public override void DrawContent(GUIView view)
        {
            var s = setting;
            var curve = new GT7Curve(s);
            _preview.Draw(view, (curve.inputScale, curve.peak, curve.mid, curve.start,
                curve.width, curve.toe), curve.Evaluate);

            DrawSlider(view, "露出補正 (EV)", -5f, 5f, Defaults.exposure, s.exposure, v => s.exposure = v);
            DrawSlider(view, "最大輝度 (nit)", 100f, 1000f, Defaults.peakNits, s.peakNits, v => s.peakNits = Mathf.Round(v), fieldType: FloatFieldType.Int);
            DrawSlider(view, "アルファ", 0f, 0.99f, Defaults.alpha, s.alpha, v => s.alpha = v);
            DrawSlider(view, "グレーポイント", 0.01f, 1f, Defaults.grayPoint, s.grayPoint, v => s.grayPoint = v, fieldType: FloatFieldType.F3);
            DrawSlider(view, "線形区間", 0.01f, 0.99f, Defaults.linearSection, s.linearSection, v => s.linearSection = v, fieldType: FloatFieldType.F3);
            DrawSlider(view, "黒の締まり", 1f, 3f, Defaults.toeStrength, s.toeStrength, v => s.toeStrength = v);
            DrawSlider(view, "色補正の混合率", 0f, 1f, Defaults.blendRatio, s.blendRatio, v => s.blendRatio = v);
            DrawSlider(view, "彩度低下の開始", 0f, 1.99f, Defaults.fadeStart, s.fadeStart, v =>
            {
                s.fadeStart = v;
                s.fadeEnd = Mathf.Max(s.fadeEnd, v + 0.01f);
            });
            DrawSlider(view, "彩度低下の終了", 0.01f, 2f, Defaults.fadeEnd, s.fadeEnd, v =>
            {
                s.fadeEnd = v;
                s.fadeStart = Mathf.Min(s.fadeStart, v - 0.01f);
            });
        }
    }
}
