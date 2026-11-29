using UnityEngine;
using COM3D2.MotionTimelineEditor;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// パラフィン (画面周辺の色フィルター)。MTE 由来の共有ホスト (PostEffectHub) で描く
    /// </summary>
    public class ParaffinController : MultiDataEffectControllerBase<ColorParaffinData>
    {
        public override string effectName => "パラフィン";

        private ColorParaffinEffectSettings setting
        {
            get => settings.paraffin;
            set => settings.paraffin = value;
        }

        protected override PostEffectSettingsBase<ColorParaffinData> dataSettings => setting;

        public override bool effectEnabled
        {
            get => setting.enabled;
            set
            {
                setting.enabled = value;
                // データ 0 件のまま有効化しても何も起きず戸惑うため、初回は既定データを 1 件足す
                if (value && setting.GetDataCount() == 0)
                {
                    setting.AddData(new ColorParaffinData { enabled = true });
                    _dataIndex = 0;
                }
            }
        }

        private static readonly string[] MaskModeNames = { "なし", "キャラ除外", "キャラのみ" };

        private readonly GUIComboBox<int> _maskComboBox = new GUIComboBox<int>
        {
            items = new System.Collections.Generic.List<int> { 0, 1, 2 },
            getName = (mode, _) => MaskModeNames[mode],
            buttonSize = new Vector2(100, 20),
        };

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
            setting = new ColorParaffinEffectSettings();
            effectEnabled = enabled;
            _dataIndex = 0;
            SetDirty();
        }

        public override void DrawContent(GUIView view)
        {
            var s = setting;

            DrawDataTabs(view, s, ref _dataIndex, ColorParaffinEffectModel.MAX_PARAFFIN_COUNT,
                () => new ColorParaffinData { enabled = true });

            if (s.GetDataCount() == 0)
            {
                view.DrawLabel("「追加」でパラフィンを追加してください", 300, 20);
                return;
            }

            var data = GetEditingData();

            view.DrawToggle("有効", data.enabled, 120, 20, value => { data.enabled = value; SetDirty(); });

            DrawGradientColors(view, data.color1, data.color2,
                new Color(0.68f, 0.34f, 0f, 1f), new Color(0.68f, 0.34f, 0f, 0f),
                color => { data.color1 = color; SetDirty(); },
                color => { data.color2 = color; SetDirty(); });

            DrawSlider(view, "X", -1f, 2f, 0.5f, data.centerPosition.x, v => data.centerPosition.x = v);
            DrawSlider(view, "Y", -1f, 2f, 1f, data.centerPosition.y, v => data.centerPosition.y = v);
            DrawSlider(view, "外半径", 0f, 1f, 1f, data.radiusFar, v => data.radiusFar = v);
            DrawSlider(view, "内半径", 0f, 1f, 0f, data.radiusNear, v => data.radiusNear = v);
            DrawSlider(view, "SX", 0f, 5f, 1f, data.radiusScale.x, v => data.radiusScale.x = v);
            DrawSlider(view, "SY", 0f, 5f, 1f, data.radiusScale.y, v => data.radiusScale.y = v);
            view.BeginHorizontal();
            {
                view.DrawLabel(CharacterMask.isAvailable ? "マスク" : "マスク（未対応）", 110, 20);
                _maskComboBox.currentIndex = data.maskMode;
                _maskComboBox.onSelected = (mode, _) => { data.maskMode = mode; SetDirty(); };
                _maskComboBox.DrawButton(view);
            }
            view.EndLayout();

            view.DrawHorizontalLine(Color.gray);
            view.DrawLabel("ブレンド", 120, 20);
            DrawSlider(view, "通常", 0f, 2f, 0f, data.useNormal, v => data.useNormal = v);
            DrawSlider(view, "加算", 0f, 2f, 1f, data.useAdd, v => data.useAdd = v);
            DrawSlider(view, "乗算", 0f, 2f, 0f, data.useMultiply, v => data.useMultiply = v);
            DrawSlider(view, "オーバーレイ", 0f, 2f, 0f, data.useOverlay, v => data.useOverlay = v);
            DrawSlider(view, "減算", 0f, 2f, 0f, data.useSubstruct, v => data.useSubstruct = v);

            view.DrawToggle("デバッグ表示", s.isDebugView, 250, 20, value => { s.isDebugView = value; SetDirty(); });
        }
    }
}
