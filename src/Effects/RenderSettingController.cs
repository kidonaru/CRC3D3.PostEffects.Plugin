using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 「描画設定」の行。オンオフのトグルを持たず、「階調の段差を抑える」と「法線の作り方」を並べる。
    /// effectEnabled は「階調の段差を抑える」の ON/OFF。ON の間、今の URP アセットの hdrColorBufferPrecision を
    /// 64bit にし、所有しなくなったら元へ戻す。HDR を使わない URP アセットでは色バッファが 8bit になり効かないので所有しない。
    /// ディザを選んだときだけ DitherEffect を有効にし、ポスト処理後の段の最後で掛ける。
    /// 法線の作り方は、法線を使うエフェクトが有効な間だけ効く
    /// </summary>
    public class RenderSettingController : EffectControllerBase<DitherEffect, BandingSetting>
    {
        public override string effectName => "描画設定";

        public override bool hasEnabledToggle => false;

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

        private readonly GUIComboBox<NormalSource> _normalSourceComboBox = new GUIComboBox<NormalSource>
        {
            items = MTEUtils.GetEnumValues<NormalSource>(),
            getName = (source, _) => source == NormalSource.Urp ? "URP の法線" : "深度から復元",
            buttonSize = new Vector2(160, 20),
        };

        public RenderSettingController()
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

        public override void ResetSetting()
        {
            settings.banding = new BandingSetting();
            settings.normals = new NormalsSetting();
            SetDirty();
        }

        public override void DrawContent(GUIView view)
        {
            view.DrawToggle("階調の段差を抑える", setting.enabled, 250, 20, value =>
            {
                setting.enabled = value;
                SetDirty();
            });

            if (setting.enabled)
            {
                var savedPadding = view.padding;
                view.padding = new Vector2(savedPadding.x + 15, savedPadding.y);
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
                view.padding = savedPadding;
            }

            view.BeginHorizontal();
            {
                view.DrawLabel("法線の作り方", 100, 20);
                _normalSourceComboBox.currentIndex = _normalSourceComboBox.items.IndexOf(settings.normals.source);
                _normalSourceComboBox.onSelected = (source, _) => { settings.normals.source = source; SetDirty(); };
                _normalSourceComboBox.DrawButton(view);
            }
            view.EndLayout();
        }
    }
}
