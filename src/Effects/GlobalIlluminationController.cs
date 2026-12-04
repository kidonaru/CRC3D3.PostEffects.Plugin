using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class GlobalIlluminationController : EffectControllerBase<GlobalIlluminationEffect, GlobalIlluminationSetting>
    {
        public override string effectName => "間接光 (GI)";

        protected override GlobalIlluminationSetting setting
        {
            get => settings.globalIllumination;
            set => settings.globalIllumination = value;
        }

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        protected override void ApplySetting(GlobalIlluminationEffect component)
        {
            if (component.shader == null)
            {
                component.shader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, "ScreenSpaceGiUrp");
            }

            component.quality = setting.quality;
            component.halfResolution = setting.halfResolution;
            component.intensity = setting.intensity;
            component.radius = setting.radius;
            component.compositeMode = setting.compositeMode;
            component.darkSuppression = setting.darkSuppression;
            component.excludeCharacters = setting.excludeCharacters;
        }

        protected override void Capture(GlobalIlluminationEffect component)
        {
            var c = _capturedSetting;
            _capturedEnabled = component.enabled;
            c.quality = component.quality;
            c.halfResolution = component.halfResolution;
            c.intensity = component.intensity;
            c.radius = component.radius;
            c.compositeMode = component.compositeMode;
            c.darkSuppression = component.darkSuppression;
            c.excludeCharacters = component.excludeCharacters;
        }

        protected override void RestoreSetting(GlobalIlluminationEffect component)
        {
            var c = _capturedSetting;
            component.enabled = _capturedEnabled;
            component.quality = c.quality;
            component.halfResolution = c.halfResolution;
            component.intensity = c.intensity;
            component.radius = c.radius;
            component.compositeMode = c.compositeMode;
            component.darkSuppression = c.darkSuppression;
            component.excludeCharacters = c.excludeCharacters;
        }

        private readonly GUIComboBox<GlobalIlluminationEffect.Quality> _qualityComboBox =
            new GUIComboBox<GlobalIlluminationEffect.Quality>
            {
                items = MTEUtils.GetEnumValues<GlobalIlluminationEffect.Quality>(),
                getName = (quality, _) =>
                {
                    var samples = GlobalIlluminationParameters.SampleCountOf(quality);
                    return quality + " (" + samples.slices + "×" + samples.steps + ")";
                },
                buttonSize = new Vector2(140, 20),
            };

        private readonly GUIComboBox<GlobalIlluminationEffect.CompositeMode> _compositeComboBox =
            new GUIComboBox<GlobalIlluminationEffect.CompositeMode>
            {
                items = MTEUtils.GetEnumValues<GlobalIlluminationEffect.CompositeMode>(),
                getName = (mode, _) => mode == GlobalIlluminationEffect.CompositeMode.ReceiverTint ? "受け側の色味" : "加算",
                buttonSize = new Vector2(140, 20),
            };

        public override void DrawContent(GUIView view)
        {
            view.BeginHorizontal();
            {
                view.DrawLabel("品質", 80, 20);
                _qualityComboBox.currentIndex = _qualityComboBox.items.IndexOf(setting.quality);
                _qualityComboBox.onSelected = (quality, _) => { setting.quality = quality; SetDirty(); };
                _qualityComboBox.DrawButton(view);
            }
            view.EndLayout();

            view.DrawToggle("半解像度で計算", setting.halfResolution, 250, 20, value =>
            {
                setting.halfResolution = value;
                SetDirty();
            });

            DrawSlider(view, "強度",
                GlobalIlluminationParameters.MinIntensity, GlobalIlluminationParameters.MaxIntensity,
                GlobalIlluminationParameters.DefaultIntensity, setting.intensity, v => setting.intensity = v);

            DrawSlider(view, "半径",
                GlobalIlluminationParameters.MinRadius, GlobalIlluminationParameters.MaxRadius,
                GlobalIlluminationParameters.DefaultRadius, setting.radius, v => setting.radius = v);

            view.BeginHorizontal();
            {
                view.DrawLabel("合成", 80, 20);
                _compositeComboBox.currentIndex = _compositeComboBox.items.IndexOf(setting.compositeMode);
                _compositeComboBox.onSelected = (mode, _) => { setting.compositeMode = mode; SetDirty(); };
                _compositeComboBox.DrawButton(view);
            }
            view.EndLayout();

            DrawSlider(view, "暗い面を抑える",
                GlobalIlluminationParameters.MinDarkSuppression, GlobalIlluminationParameters.MaxDarkSuppression,
                GlobalIlluminationParameters.DefaultDarkSuppression, setting.darkSuppression, v => setting.darkSuppression = v);

            DrawExcludeCharactersToggle(view, setting.excludeCharacters, value => setting.excludeCharacters = value);
        }
    }
}
