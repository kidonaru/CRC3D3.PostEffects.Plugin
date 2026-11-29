using COM3D2.MotionTimelineEditor;

namespace CRC3D3.PostEffects.Plugin
{
    public class WhiteBalanceController : EffectControllerBase<WhiteBalanceEffect, WhiteBalanceSetting>
    {
        public override string effectName => "ホワイトバランス";

        protected override WhiteBalanceSetting setting
        {
            get => settings.whiteBalance;
            set => settings.whiteBalance = value;
        }

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        protected override void ApplySetting(WhiteBalanceEffect component)
        {
            if (component.shader == null)
            {
                component.shader = EffectShaders.GetShader(EffectShaders.PostEffects, "WhiteBalance");
            }

            component.temperature = setting.timeOfDayEnabled && TimeOfDaySource.TryGetWeights(out var weights)
                ? TimeOfDayBlend.Blend(setting.temperature, setting.twilightTemperature, setting.nightTemperature, weights)
                : setting.temperature;
            component.tint = setting.tint;
        }

        protected override void Capture(WhiteBalanceEffect component)
        {
            _capturedEnabled = component.enabled;
            _capturedSetting.temperature = component.temperature;
            _capturedSetting.tint = component.tint;
        }

        protected override void RestoreSetting(WhiteBalanceEffect component)
        {
            component.enabled = _capturedEnabled;
            component.temperature = _capturedSetting.temperature;
            component.tint = _capturedSetting.tint;
        }

        public override void DrawContent(GUIView view)
        {
            view.DrawToggle("時間帯で変える", setting.timeOfDayEnabled, 250, 20, value =>
            {
                setting.timeOfDayEnabled = value;
                SetDirty();
            });

            if (setting.timeOfDayEnabled)
            {
                DrawSlider(view, "色温度（昼）", -100f, 100f, 0f, setting.temperature, v => setting.temperature = v);
                DrawSlider(view, "色温度（朝夕）", -100f, 100f, 0f, setting.twilightTemperature, v => setting.twilightTemperature = v);
                DrawSlider(view, "色温度（夜）", -100f, 100f, 0f, setting.nightTemperature, v => setting.nightTemperature = v);
            }
            else
            {
                DrawSlider(view, "色温度", -100f, 100f, 0f, setting.temperature, v => setting.temperature = v);
            }
            DrawSlider(view, "ティント", -100f, 100f, 0f, setting.tint, v => setting.tint = v);
        }
    }
}
