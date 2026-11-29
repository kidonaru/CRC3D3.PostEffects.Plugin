using UnityEngine;
using COM3D2.MotionTimelineEditor;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 距離フォグ (深度ベースの色フェード)。MTE 由来の共有ホスト (PostEffectHub) で描く
    /// </summary>
    public class DistanceFogController : MultiDataEffectControllerBase<DistanceFogData>
    {
        public override string effectName => "距離フォグ";

        private DistanceFogEffectSettings setting
        {
            get => settings.distanceFog;
            set => settings.distanceFog = value;
        }

        protected override PostEffectSettingsBase<DistanceFogData> dataSettings => setting;

        public override bool effectEnabled
        {
            get => setting.enabled;
            set
            {
                setting.enabled = value;
                // データ 0 件のまま有効化しても何も起きず戸惑うため、初回は既定データを 1 件足す
                if (value && setting.GetDataCount() == 0)
                {
                    setting.AddData(new DistanceFogData { enabled = true });
                    _dataIndex = 0;
                }
            }
        }

        public override void Prepare()
        {
            PostEffectHub.GetOrAdd(cameraObject);
        }

        public override void Apply()
        {
            var hub = PostEffectHub.GetOrAdd(cameraObject);
            if (hub != null)
            {
                hub.Refresh();
            }
        }

        public override void Restore()
        {
            // 参照元のように何もしない形は採らない。3 種とも OFF になっても段コンポーネントと GPU 資源が残る
            var hub = PostEffectHub.Find(cameraObject);
            if (hub != null)
            {
                hub.Refresh();
            }
        }

        public override void ResetSetting()
        {
            var enabled = effectEnabled;
            setting = new DistanceFogEffectSettings();
            effectEnabled = enabled;
            _dataIndex = 0;
            SetDirty();
        }

        public override void DrawContent(GUIView view)
        {
            var s = setting;

            DrawDataTabs(view, s, ref _dataIndex, DistanceFogEffectModel.MAX_FOG_COUNT,
                () => new DistanceFogData { enabled = true });

            if (s.GetDataCount() == 0)
            {
                view.DrawLabel("「追加」で距離フォグを追加してください", 300, 20);
                return;
            }

            var data = GetEditingData();

            view.DrawToggle("有効", data.enabled, 120, 20, value => { data.enabled = value; SetDirty(); });

            DrawGradientColors(view, data.color1, data.color2,
                new Color(1f, 1f, 1f, 1f), new Color(1f, 1f, 1f, 0f),
                color => { data.color1 = color; SetDirty(); },
                color => { data.color2 = color; SetDirty(); });

            DrawSlider(view, "開始深度", 0f, 100f, 0f, data.fogStart, v => data.fogStart = v, 0.1f);
            DrawSlider(view, "終了深度", 0f, 100f, 40f, data.fogEnd, v => data.fogEnd = v, 0.1f);
            DrawSlider(view, "指数", 0f, 5f, 1f, data.fogExp, v => data.fogExp = v);

            view.DrawHorizontalLine(Color.gray);
            view.DrawLabel("ブレンド", 120, 20);
            DrawSlider(view, "通常", 0f, 2f, 1f, data.useNormal, v => data.useNormal = v);
            DrawSlider(view, "加算", 0f, 2f, 0f, data.useAdd, v => data.useAdd = v);
            DrawSlider(view, "乗算", 0f, 2f, 0f, data.useMultiply, v => data.useMultiply = v);
            DrawSlider(view, "オーバーレイ", 0f, 2f, 0f, data.useOverlay, v => data.useOverlay = v);
            DrawSlider(view, "減算", 0f, 2f, 0f, data.useSubstruct, v => data.useSubstruct = v);

            view.DrawToggle("デバッグ表示", s.isDebugView, 250, 20, value => { s.isDebugView = value; SetDirty(); });
        }
    }
}
