using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// GT トーンマップ (グランツーリスモ方式の HDR→LDR 変換)。MTE 由来の実装
    /// </summary>
    public class GTToneMapController : EffectControllerBase<GTToneMapEffect, GTToneMapSetting>
    {
        public override string effectName => "GTトーンマップ";

        protected override GTToneMapSetting setting
        {
            get => settings.gtToneMap;
            set => settings.gtToneMap = value;
        }

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        protected override void ApplySetting(GTToneMapEffect component)
        {
            component.ApplyData(new GTToneMapData
            {
                enabled = true,
                maxBrightness = setting.maxBrightness,
                contrast = setting.contrast,
                linearStart = setting.linearStart,
                linearLength = setting.linearLength,
                blackTightness = setting.blackTightness,
                blackOffset = setting.blackOffset,
            });
        }

        protected override void Capture(GTToneMapEffect component)
        {
            var c = _capturedSetting;
            _capturedEnabled = component.enabled;
            c.maxBrightness = component.data.maxBrightness;
            c.contrast = component.data.contrast;
            c.linearStart = component.data.linearStart;
            c.linearLength = component.data.linearLength;
            c.blackTightness = component.data.blackTightness;
            c.blackOffset = component.data.blackOffset;
        }

        protected override void RestoreSetting(GTToneMapEffect component)
        {
            var c = _capturedSetting;
            component.enabled = _capturedEnabled;
            component.ApplyData(new GTToneMapData
            {
                enabled = _capturedEnabled,
                maxBrightness = c.maxBrightness,
                contrast = c.contrast,
                linearStart = c.linearStart,
                linearLength = c.linearLength,
                blackTightness = c.blackTightness,
                blackOffset = c.blackOffset,
            });
        }

        private readonly ToneCurvePreview _preview = new ToneCurvePreview();

        // GTToneMap.shader の GTToneMap() と同式のスカラー版
        private static float EvaluateToneMap(GTToneMapSetting s, float x)
        {
            float P = s.maxBrightness;
            float a = s.contrast;
            float m = Mathf.Max(s.linearStart, 1e-4f);
            float l = Mathf.Min(s.linearLength, 0.999f); // 1 だと C2 の分母 (P-S1) が 0 になる
            float c = s.blackTightness;
            float b = s.blackOffset;

            float l0 = (P - m) * l / a;
            float Lx = m + a * (x - m);
            float Tx = m * Mathf.Pow(x / m, c) + b;
            float S1 = m + a * l0;
            float C2 = a * P / (P - S1);
            float Sx = P - (P - S1) * Mathf.Exp(-(C2 * (x - (m + l0)) / P));
            float w0 = 1f - SmoothW(x, 0f, m);
            float w2 = x >= m + l0 ? 1f : 0f;
            float w1 = 1f - w0 - w2;
            return Tx * w0 + Lx * w1 + Sx * w2;
        }

        private static float SmoothW(float x, float e0, float e1)
        {
            if (x <= e0) return 0f;
            if (x >= e1) return 1f;
            float t = (x - e0) / (e1 - e0);
            return t * t * (3f - 2f * t);
        }

        private float EvaluatePreview(float input)
        {
            return EvaluateToneMap(setting, input) / Mathf.Max(1f, setting.maxBrightness);
        }

        public override void DrawContent(GUIView view)
        {
            var s = setting;
            _preview.Draw(view, (s.maxBrightness, s.contrast, s.linearStart, s.linearLength,
                s.blackTightness, s.blackOffset), EvaluatePreview);

            DrawSlider(view, "最大輝度", 1f, 100f, 1f, setting.maxBrightness, v => setting.maxBrightness = v);
            DrawSlider(view, "コントラスト", 0f, 5f, 1f, setting.contrast, v => setting.contrast = v);
            DrawSlider(view, "線形開始", 0f, 1f, 0.22f, setting.linearStart, v => setting.linearStart = v);
            DrawSlider(view, "線形区間", 0f, 1f, 0.4f, setting.linearLength, v => setting.linearLength = v);
            DrawSlider(view, "黒の締まり", 1f, 3f, 1.33f, setting.blackTightness, v => setting.blackTightness = v);
            DrawSlider(view, "黒オフセット", 0f, 1f, 0f, setting.blackOffset, v => setting.blackOffset = v);
        }
    }
}
