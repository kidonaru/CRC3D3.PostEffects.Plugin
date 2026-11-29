using COM3D2.MotionTimelineEditor;

namespace CRC3D3.PostEffects.Plugin
{
    public class SepiaController : EffectControllerBase<SepiaToneEffect, SepiaSetting>
    {
        public override string effectName => "セピア";

        protected override SepiaSetting setting
        {
            get => settings.sepia;
            set => settings.sepia = value;
        }

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        protected override void ApplySetting(SepiaToneEffect component)
        {
            if (component.shader == null)
            {
                component.shader = EffectShaders.GetShader(EffectShaders.ImageEffects, "sepiatoneshader");
            }
            component.excludeCharacters = setting.excludeCharacters;
        }

        protected override void Capture(SepiaToneEffect component)
        {
            _capturedEnabled = component.enabled;
            _capturedSetting.excludeCharacters = component.excludeCharacters;
        }

        protected override void RestoreSetting(SepiaToneEffect component)
        {
            component.enabled = _capturedEnabled;
            component.excludeCharacters = _capturedSetting.excludeCharacters;
        }

        public override void DrawContent(GUIView view)
        {
            DrawExcludeCharactersToggle(view, setting.excludeCharacters, value => setting.excludeCharacters = value);
        }
    }
}
