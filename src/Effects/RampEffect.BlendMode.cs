using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    // 列挙型だけを別ファイルに置く。RampSetting をテストへリンクするとき、キャラマスクに依存する本体まで持ち込まないため
    public partial class RampEffect
    {
        // XmlSerializer は入れ子型も外側の型名を含まない XML 型名で扱うため、
        // 他エフェクトの BlendMode と衝突しないよう明示的に名前を付ける (衝突すると Config 保存が丸ごと失敗する)
        [XmlType("RampBlendMode")]
        public enum BlendMode
        {
            Multiply,
            Screen,
            Overlay,
            HardLight,
            SoftLight,
        }
    }
}
