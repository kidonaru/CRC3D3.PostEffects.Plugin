using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    // 列挙型だけを別ファイルに置く。HalftoneSetting をテストへリンクするとき、キャラマスクに依存する本体まで持ち込まないため
    public partial class HalftoneEffect
    {
        // XmlSerializer の XML 型名衝突対策 (RampEffect.BlendMode の注記と同じ)
        [XmlType("HalftoneMode")]
        public enum Mode
        {
            Mono,
            Cmyk,
        }
    }
}
