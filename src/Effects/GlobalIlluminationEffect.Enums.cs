using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    // 列挙型だけを別ファイルに置く。GlobalIlluminationSetting をテストへリンクするとき、描画本体まで持ち込まないため
    public partial class GlobalIlluminationEffect
    {
        /// <summary>収集の品質の段階。値はコンボの位置と同じ連番で、スライス数と歩数は GlobalIlluminationParameters.SampleCountOf で引く</summary>
        [XmlType("GlobalIlluminationQuality")]
        public enum Quality
        {
            Low,
            Medium,
            High,
        }

        /// <summary>間接光を画面へ足す方法</summary>
        [XmlType("GlobalIlluminationCompositeMode")]
        public enum CompositeMode
        {
            /// <summary>受け側の色味（色 ÷ 輝度）を掛けてから足す</summary>
            ReceiverTint,
            Additive,
        }
    }
}
