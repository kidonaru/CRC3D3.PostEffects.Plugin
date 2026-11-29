using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    // 列挙型だけを別ファイルに置く。FilmicBokehSetting をテストへリンクするとき、描画本体まで持ち込まないため
    public partial class FilmicBokehEffect
    {
        // XmlSerializer は入れ子型も外側の型名を含まない XML 型名で扱うため明示的に名前を付ける
        [XmlType("FilmicBokehKernelSize")]
        public enum KernelSize
        {
            Small,
            Medium,
            Large,
            VeryLarge,
        }
    }
}
