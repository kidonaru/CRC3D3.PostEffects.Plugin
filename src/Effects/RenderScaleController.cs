using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 今の URP アセットの renderScale と upscalingFilter を書き換えて、描画の解像度を変える疑似エフェクト。
    /// 自前のコンポーネントは持たず、RenderScalePlan が所有する項目だけ書き、所有しなくなった項目は元へ戻す
    /// </summary>
    public class RenderScaleController : EffectControllerBase
    {
        public override string effectName => "レンダースケール";

        private RenderScaleSetting setting => settings.renderScale;

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        private readonly OverrideTarget<UniversalRenderPipelineAsset> _target =
            new OverrideTarget<UniversalRenderPipelineAsset>(asset => asset != null);

        private readonly OverrideTarget<UniversalRenderPipelineAsset>.Item<float> _scale;
        private readonly OverrideTarget<UniversalRenderPipelineAsset>.Item<UpscalingFilterSelection> _filter;

        public RenderScaleController()
        {
            _scale = _target.Add(a => a.renderScale, (a, v) => a.renderScale = v);
            _filter = _target.Add(a => a.upscalingFilter, (a, v) => a.upscalingFilter = v);
        }

        public override void Apply()
        {
            if (!_target.Use(UniversalRenderPipeline.asset))
            {
                return;
            }

            var plan = RenderScalePlan.From(setting, true);
            Sync(_scale, plan.ownsScale, plan.scale);
            Sync(_filter, plan.ownsFilter, ToUrp(plan.filter));
        }

        public override void Restore()
        {
            _target.ReleaseAll();
        }

        public override void ResetSetting()
        {
            var enabled = effectEnabled;
            settings.renderScale = new RenderScaleSetting { enabled = enabled };
            SetDirty();
        }

        private static void Sync<T>(OverrideTarget<UniversalRenderPipelineAsset>.Item<T> item, bool owns, T value)
        {
            if (owns)
            {
                item.Apply(value);
            }
            else
            {
                item.Release();
            }
        }

        private static UpscalingFilterSelection ToUrp(RenderUpscaleFilter filter)
        {
            switch (filter)
            {
                case RenderUpscaleFilter.Linear: return UpscalingFilterSelection.Linear;
                case RenderUpscaleFilter.Point: return UpscalingFilterSelection.Point;
                case RenderUpscaleFilter.Fsr: return UpscalingFilterSelection.FSR;
                default: return UpscalingFilterSelection.Auto;
            }
        }

        private readonly GUIComboBox<RenderUpscaleFilter> _filterComboBox =
            new GUIComboBox<RenderUpscaleFilter>
            {
                items = MTEUtils.GetEnumValues<RenderUpscaleFilter>(),
                getName = (filter, _) => FilterName(filter),
                buttonSize = new Vector2(160, 20),
            };

        private static string FilterName(RenderUpscaleFilter filter)
        {
            switch (filter)
            {
                case RenderUpscaleFilter.Linear: return "バイリニア";
                case RenderUpscaleFilter.Point: return "ニアレストネイバー";
                case RenderUpscaleFilter.Fsr: return "FSR 1.0";
                default: return "自動";
            }
        }

        public override void DrawContent(GUIView view)
        {
            view.DrawSliderValue(new GUIView.SliderOption
            {
                label = "倍率",
                labelWidth = 100,
                width = -1,
                min = RenderScalePlan.MinScale,
                max = RenderScalePlan.MaxScale,
                step = 0.01f,
                defaultValue = new RenderScaleSetting().scale,
                value = setting.scale,
                onChanged = value => { setting.scale = value; SetDirty(); },
            });

            if (!RenderScalePlan.From(setting, true).ownsFilter)
            {
                return;
            }

            view.BeginHorizontal();
            {
                view.DrawLabel("拡大の方法", 100, 20);
                _filterComboBox.currentIndex = _filterComboBox.items.IndexOf(setting.filter);
                _filterComboBox.onSelected = (filter, _) => { setting.filter = filter; SetDirty(); };
                _filterComboBox.DrawButton(view);
            }
            view.EndLayout();
        }
    }
}
