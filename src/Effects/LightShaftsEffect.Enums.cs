using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    // 列挙型だけを別ファイルに置く。LightShaftsSetting をテストへリンクするとき、描画本体まで持ち込まないため
    public partial class LightShaftsEffect
    {
        // XmlSerializer は入れ子型も外側の型名を含まない XML 型名で扱うため、一意な名前を明示する
        [XmlType("LightShaftsResolution")]
        public enum Resolution
        {
            Low,
            Medium,
            High,
            VeryHigh,
        }

        [XmlType("LightShaftsShadowmapMode")]
        public enum ShadowmapMode
        {
            // 毎フレーム描き直す
            Dynamic,
            // 一度描いたものを使い回す
            Static,
        }

        /// <summary>解像度の段階をピクセル数にする</summary>
        public static int GetResolutionSize(Resolution resolution)
        {
            switch (resolution)
            {
                case Resolution.Low: return 256;
                case Resolution.Medium: return 512;
                case Resolution.High: return 1024;
                default: return 2048;
            }
        }
    }
}
