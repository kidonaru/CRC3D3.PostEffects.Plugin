using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class AntialiasingController : EffectControllerBase<AntialiasingAsPostEffect, AntialiasingSetting>
    {
        public override string effectName => "アンチエイリアス";

        protected override AntialiasingSetting setting
        {
            get => settings.antialiasing;
            set => settings.antialiasing = value;
        }

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        private readonly CameraAntialiasingOverride _cameraOverride = new CameraAntialiasingOverride();

        public override void Apply()
        {
            var plan = AntialiasingPlan.From(setting, true);

            var component = GetOrAddComponent();
            if (component != null)
            {
                component.enabled = plan.drawsPostEffect;
                ApplySetting(component);
            }

            var cameraGameObject = cameraObject;
            _cameraOverride.Apply(cameraGameObject != null ? cameraGameObject.GetComponent<Camera>() : null, plan);
        }

        public override void Restore()
        {
            try
            {
                base.Restore();
            }
            finally
            {
                _cameraOverride.Restore();
            }
        }

        protected override void ApplySetting(AntialiasingAsPostEffect component)
        {
            if (component.ssaaShader == null)
            {
                component.ssaaShader = EffectShaders.GetShader(EffectShaders.ImageEffects, "ssaashader");
                component.dlaaShader = EffectShaders.GetShader(EffectShaders.ImageEffects, "dlaashader");
                component.nfaaShader = EffectShaders.GetShader(EffectShaders.ImageEffects, "nfaashader");
                component.shaderFXAAPreset2 = EffectShaders.GetShader(EffectShaders.ImageEffects, "shaderfxaapreset2");
                component.shaderFXAAPreset3 = EffectShaders.GetShader(EffectShaders.ImageEffects, "shaderfxaapreset3");
                component.shaderFXAAII = EffectShaders.GetShader(EffectShaders.ImageEffects, "shaderfxaaii");
                component.shaderFXAAIII = EffectShaders.GetShader(EffectShaders.ImageEffects, "shaderfxaaiii");
            }

            component.mode = setting.mode;
            component.edgeThresholdMin = setting.edgeThresholdMin;
            component.edgeThreshold = setting.edgeThreshold;
            component.edgeSharpness = setting.edgeSharpness;
            component.offsetScale = setting.offsetScale;
            component.blurRadius = setting.blurRadius;
            component.showGeneratedNormals = setting.showGeneratedNormals;
            component.dlaaSharp = setting.dlaaSharp;
        }

        protected override void Capture(AntialiasingAsPostEffect component)
        {
            var c = _capturedSetting;
            _capturedEnabled = component.enabled;
            c.mode = component.mode;
            c.edgeThresholdMin = component.edgeThresholdMin;
            c.edgeThreshold = component.edgeThreshold;
            c.edgeSharpness = component.edgeSharpness;
            c.offsetScale = component.offsetScale;
            c.blurRadius = component.blurRadius;
            c.showGeneratedNormals = component.showGeneratedNormals;
            c.dlaaSharp = component.dlaaSharp;
        }

        protected override void RestoreSetting(AntialiasingAsPostEffect component)
        {
            var c = _capturedSetting;
            component.enabled = _capturedEnabled;
            component.mode = c.mode;
            component.edgeThresholdMin = c.edgeThresholdMin;
            component.edgeThreshold = c.edgeThreshold;
            component.edgeSharpness = c.edgeSharpness;
            component.offsetScale = c.offsetScale;
            component.blurRadius = c.blurRadius;
            component.showGeneratedNormals = c.showGeneratedNormals;
            component.dlaaSharp = c.dlaaSharp;
        }

        private readonly GUIComboBox<AAMode> _modeComboBox =
            new GUIComboBox<AAMode>
            {
                items = MTEUtils.GetEnumValues<AAMode>(),
                getName = (mode, _) => mode.ToString(),
                buttonSize = new Vector2(160, 20),
            };

        private readonly GUIComboBox<AntialiasingMethod> _methodComboBox =
            new GUIComboBox<AntialiasingMethod>
            {
                items = MTEUtils.GetEnumValues<AntialiasingMethod>(),
                getName = (method, _) => MethodName(method),
                buttonSize = new Vector2(160, 20),
            };

        private readonly GUIComboBox<SmaaQuality> _smaaQualityComboBox =
            new GUIComboBox<SmaaQuality>
            {
                items = MTEUtils.GetEnumValues<SmaaQuality>(),
                getName = (quality, _) => quality.ToString(),
                buttonSize = new Vector2(160, 20),
            };

        private readonly GUIComboBox<TaaQuality> _taaQualityComboBox =
            new GUIComboBox<TaaQuality>
            {
                items = MTEUtils.GetEnumValues<TaaQuality>(),
                getName = (quality, _) => quality.ToString(),
                buttonSize = new Vector2(160, 20),
            };

        private static string MethodName(AntialiasingMethod method)
        {
            switch (method)
            {
                case AntialiasingMethod.Smaa: return "SMAA";
                case AntialiasingMethod.Taa: return "TAA";
                default: return "ポストエフェクト";
            }
        }

        public override void DrawContent(GUIView view)
        {
            view.BeginHorizontal();
            {
                view.DrawLabel("手法", 80, 20);
                _methodComboBox.currentIndex = _methodComboBox.items.IndexOf(setting.method);
                _methodComboBox.onSelected = (method, _) => { setting.method = method; SetDirty(); };
                _methodComboBox.DrawButton(view);
            }
            view.EndLayout();

            switch (setting.method)
            {
                case AntialiasingMethod.Smaa:
                    DrawSmaaContent(view);
                    return;
                case AntialiasingMethod.Taa:
                    DrawTaaContent(view);
                    return;
            }

            view.BeginHorizontal();
            {
                view.DrawLabel("方式", 80, 20);
                _modeComboBox.currentIndex = (int)setting.mode;
                _modeComboBox.onSelected = (mode, _) => { setting.mode = mode; SetDirty(); };
                _modeComboBox.DrawButton(view);
            }
            view.EndLayout();

            // 方式ごとに参照されるパラメータが違うため、効くものだけ出す
            switch (setting.mode)
            {
                case AAMode.FXAA3Console:
                    DrawSlider(view, "エッジ下限", 0f, 1f, 0.05f, setting.edgeThresholdMin,
                        v => setting.edgeThresholdMin = v);
                    DrawSlider(view, "エッジしきい値", 0f, 10f, 0.2f, setting.edgeThreshold,
                        v => setting.edgeThreshold = v);
                    DrawSlider(view, "エッジ強調", 0f, 10f, 4f, setting.edgeSharpness,
                        v => setting.edgeSharpness = v);
                    break;

                case AAMode.NFAA:
                    DrawSlider(view, "オフセット倍率", 0f, 10f, 0.2f, setting.offsetScale,
                        v => setting.offsetScale = v);
                    DrawSlider(view, "ぼかし半径", 0f, 50f, 18f, setting.blurRadius,
                        v => setting.blurRadius = v);
                    view.DrawToggle("生成法線を表示", setting.showGeneratedNormals, 250, 20, value =>
                    {
                        setting.showGeneratedNormals = value;
                        SetDirty();
                    });
                    break;

                case AAMode.DLAA:
                    view.DrawToggle("シャープ版", setting.dlaaSharp, 250, 20, value =>
                    {
                        setting.dlaaSharp = value;
                        SetDirty();
                    });
                    break;
            }
        }

        private void DrawSmaaContent(GUIView view)
        {
            view.BeginHorizontal();
            {
                view.DrawLabel("品質", 80, 20);
                _smaaQualityComboBox.currentIndex = _smaaQualityComboBox.items.IndexOf(setting.smaaQuality);
                _smaaQualityComboBox.onSelected = (quality, _) => { setting.smaaQuality = quality; SetDirty(); };
                _smaaQualityComboBox.DrawButton(view);
            }
            view.EndLayout();
        }

        private void DrawTaaContent(GUIView view)
        {
            var defaults = new AntialiasingSetting();

            view.DrawLabel("MSAA は無効になります", -1, 20, Color.yellow);

            view.BeginHorizontal();
            {
                view.DrawLabel("品質", 80, 20);
                _taaQualityComboBox.currentIndex = _taaQualityComboBox.items.IndexOf(setting.taaQuality);
                _taaQualityComboBox.onSelected = (quality, _) => { setting.taaQuality = quality; SetDirty(); };
                _taaQualityComboBox.DrawButton(view);
            }
            view.EndLayout();

            DrawSlider(view, "フレーム混合率", AntialiasingPlan.MinFrameInfluence, AntialiasingPlan.MaxFrameInfluence,
                defaults.taaFrameInfluence, setting.taaFrameInfluence, v => setting.taaFrameInfluence = v);
            DrawSlider(view, "ジッターの大きさ", 0f, 1f, defaults.taaJitterScale, setting.taaJitterScale,
                v => setting.taaJitterScale = v);
            DrawSlider(view, "ミップバイアス", -1f, 0f, defaults.taaMipBias, setting.taaMipBias,
                v => setting.taaMipBias = v);
            DrawSlider(view, "ばらつきの許容", AntialiasingPlan.MinVarianceClampScale, AntialiasingPlan.MaxVarianceClampScale,
                defaults.taaVarianceClampScale, setting.taaVarianceClampScale, v => setting.taaVarianceClampScale = v);
            DrawSlider(view, "シャープ", 0f, 1f, defaults.taaSharpening, setting.taaSharpening,
                v => setting.taaSharpening = v);
        }
    }
}
