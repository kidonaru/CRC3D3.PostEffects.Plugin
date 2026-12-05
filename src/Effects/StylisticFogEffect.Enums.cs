using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    // 列挙型だけを別ファイルに置く。StylisticFogSetting をテストへリンクするとき、描画本体まで持ち込まないため
    public partial class StylisticFogEffect
    {
        // XmlSerializer は入れ子型も外側の型名を含まない XML 型名で扱うため明示的に名前を付ける
        [XmlType("StylisticFogColorSource")]
        public enum ColorSource
        {
            // 開始色→終了色のグラデーションを焼いて使う
            Gradient,
            // もう一方のフォグの色設定を流用する
            CopyOther,
            // 指定したランプテクスチャをそのまま使う
            TextureRamp,
            // ゲームの空のフォグ色を使う。濃さ（アルファ）は時間帯ごとに SkyFogDensity で指定する
            Sky,
        }
    }
}
