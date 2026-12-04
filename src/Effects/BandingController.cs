using COM3D2.MotionTimelineEditor;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 空のグラデーションに出る階調の段差を抑える疑似エフェクト。今の URP アセットの hdrColorBufferPrecision を
    /// 64bit にし、所有しなくなったら元へ戻す。HDR を使わない URP アセットでは色バッファが 8bit になり効かないので所有しない
    /// </summary>
    public class BandingController : EffectControllerBase
    {
        public override string effectName => "階調の段差を抑える";

        private BandingSetting setting => settings.banding;

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        private readonly OverrideTarget<UniversalRenderPipelineAsset> _target =
            new OverrideTarget<UniversalRenderPipelineAsset>(asset => asset != null);

        private readonly OverrideTarget<UniversalRenderPipelineAsset>.Item<HDRColorBufferPrecision> _precision;

        public BandingController()
        {
            _precision = _target.Add(a => a.hdrColorBufferPrecision, (a, v) => a.hdrColorBufferPrecision = v);
        }

        public override void Apply()
        {
            var asset = UniversalRenderPipeline.asset;
            if (!_target.Use(asset))
            {
                return;
            }

            if (BandingPlan.From(setting, true).ownsPrecision && asset.supportsHDR)
            {
                _precision.Apply(HDRColorBufferPrecision._64Bits);
            }
            else
            {
                _precision.Release();
            }
        }

        public override void Restore()
        {
            _target.ReleaseAll();
        }

        public override void ResetSetting()
        {
            var enabled = effectEnabled;
            settings.banding = new BandingSetting { enabled = enabled };
            SetDirty();
        }

        public override void DrawContent(GUIView view)
        {
            view.DrawToggle("精度を上げる (64bit)", setting.highPrecision, 250, 20, value =>
            {
                setting.highPrecision = value;
                SetDirty();
            });
        }
    }
}
