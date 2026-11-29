using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    // 列挙型だけを別ファイルに置く。CinematicDepthOfFieldSetting をテストへリンクするとき、描画本体まで持ち込まないため
    public partial class CinematicDepthOfFieldEffect
    {
        // XmlSerializer は入れ子型も外側の型名を含まない XML 型名で扱うため明示的に名前を付ける
        [XmlType("CinematicDofTweakMode")]
        public enum TweakMode
        {
            // ピント面と範囲で指定する
            Range,
            // 近景側・遠景側の境界を個別に指定する
            Explicit,
        }

        [XmlType("CinematicDofApertureShape")]
        public enum ApertureShape
        {
            Circular,
            Hexagonal,
            Octogonal,
        }

        [XmlType("CinematicDofQualityPreset")]
        public enum QualityPreset
        {
            Low,
            Medium,
            High,
        }
    }
}
