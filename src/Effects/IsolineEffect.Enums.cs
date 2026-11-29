using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    // 列挙型だけを別ファイルに置く。IsolineSetting をテストへリンクするとき、描画本体まで持ち込まないため
    public partial class IsolineEffect
    {
        // XmlSerializer は入れ子型も外側の型名を含まない XML 型名で扱うため、一意な名前を明示する
        [XmlType("IsolineModulationMode")]
        public enum ModulationMode
        {
            None,
            Frac,
            Sin,
            Noise,
        }
    }
}
