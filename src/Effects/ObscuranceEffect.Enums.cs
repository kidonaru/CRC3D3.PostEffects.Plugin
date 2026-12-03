using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    // 列挙型だけを別ファイルに置く。ObscuranceSetting をテストへリンクするとき、描画本体まで持ち込まないため
    public partial class ObscuranceEffect
    {
        // XmlSerializer は入れ子型も外側の型名を含まない XML 型名で扱うため、一意な名前を明示する
        [XmlType("ObscuranceSampleCount")]
        public enum SampleCount
        {
            Lowest,
            Low,
            Medium,
            High,
            Variable,
        }

        [XmlType("ObscuranceOcclusionSource")]
        public enum OcclusionSource
        {
            DepthTexture,
            DepthNormalsTexture,
            GBuffer,
        }

        [XmlType("ObscuranceMethod")]
        public enum Method
        {
            Kino,
            Cortao,
        }

        /// <summary>CORTAO の 1 画素あたりのサンプル数の段階。数は CortaoParameters.SampleCountOf で引く</summary>
        [XmlType("ObscuranceCortaoQuality")]
        public enum CortaoQuality
        {
            Minimal,
            VeryLow,
            Low,
            Medium,
            High,
            VeryHigh,
            Ultra,
        }
    }
}
