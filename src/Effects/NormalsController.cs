using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 深度法線の作り方を選ぶ行。オンオフを持たず、値は描画ホストのパス (LegacyEffectPass) が毎フレーム読む
    /// </summary>
    public class NormalsController : EffectControllerBase
    {
        public override string effectName => "法線の作り方";

        public override bool hasEnabledToggle => false;

        public override bool effectEnabled
        {
            get => false;
            set { }
        }

        private readonly GUIComboBox<NormalSource> _sourceComboBox = new GUIComboBox<NormalSource>
        {
            items = MTEUtils.GetEnumValues<NormalSource>(),
            getName = (source, _) => source == NormalSource.Urp ? "URP の法線" : "深度から復元",
            buttonSize = new Vector2(160, 20),
        };

        public override void Apply() { }

        public override void Restore() { }

        public override void ResetSetting()
        {
            settings.normals = new NormalsSetting();
            SetDirty();
        }

        public override void DrawContent(GUIView view)
        {
            view.BeginHorizontal();
            {
                _sourceComboBox.currentIndex = _sourceComboBox.items.IndexOf(settings.normals.source);
                _sourceComboBox.onSelected = (source, _) => { settings.normals.source = source; SetDirty(); };
                _sourceComboBox.DrawButton(view);
            }
            view.EndLayout();
        }
    }
}
