using COM3D2.MotionTimelineEditor;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 空のグラデーションに出る階調の段差を抑える疑似エフェクト。今の URP アセットの hdrColorBufferPrecision を
    /// 64bit にし、所有しなくなったら元へ戻す。HDR を使わない URP アセットでは色バッファが 8bit になり効かないので所有しない。
    /// ディザを選んだときだけ DitherEffect を有効にし、ポスト処理後の段の最後で掛ける
    /// </summary>
    public class BandingController : EffectControllerBase<DitherEffect, BandingSetting>
    {
        public override string effectName => "階調の段差を抑える";

        protected override BandingSetting setting
        {
            get => settings.banding;
            set => settings.banding = value;
        }

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        private readonly OverrideTarget<UniversalRenderPipelineAsset> _target =
            new OverrideTarget<UniversalRenderPipelineAsset>(asset => asset != null);

        private readonly OverrideTarget<UniversalRenderPipelineAsset>.Item<HDRColorBufferPrecision> _precision;

        /// <summary>ディザのシェーダーをこの有効期間に取りに行ったか。Restore で戻し、再び有効にしたときに取り直す</summary>
        private bool _shaderRequested;

        public BandingController()
        {
            _precision = _target.Add(a => a.hdrColorBufferPrecision, (a, v) => a.hdrColorBufferPrecision = v);
        }

        public override void Apply()
        {
            var plan = BandingPlan.From(setting, true);
            ApplyPrecision(plan.ownsPrecision);

            if (plan.dither)
            {
                base.Apply();
            }
            else
            {
                RestoreDither();
            }
        }

        public override void Restore()
        {
            RestoreDither();
            _target.ReleaseAll();
        }

        private void RestoreDither()
        {
            base.Restore();
            _shaderRequested = false;
        }

        private void ApplyPrecision(bool owns)
        {
            var asset = UniversalRenderPipeline.asset;
            if (!_target.Use(asset))
            {
                return;
            }

            if (owns && asset.supportsHDR)
            {
                _precision.Apply(HDRColorBufferPrecision._64Bits);
            }
            else
            {
                _precision.Release();
            }
        }

        protected override void ApplySetting(DitherEffect component)
        {
            // shader が null の間は毎回取りに行く形は採らない。取得に失敗すると毎フレーム辞書のキーの文字列を作り、割り当てが続く
            if (component.shader == null && !_shaderRequested)
            {
                _shaderRequested = true;
                component.shader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, "DitherUrp");
            }
        }

        protected override void Capture(DitherEffect component)
        {
            _capturedEnabled = component.enabled;
        }

        protected override void RestoreSetting(DitherEffect component)
        {
            component.enabled = _capturedEnabled;
        }

        public override void DrawContent(GUIView view)
        {
            view.DrawToggle("精度を上げる (64bit)", setting.highPrecision, 250, 20, value =>
            {
                setting.highPrecision = value;
                SetDirty();
            });
            view.DrawToggle("ディザ", setting.dither, 250, 20, value =>
            {
                setting.dither = value;
                SetDirty();
            });
        }
    }
}
