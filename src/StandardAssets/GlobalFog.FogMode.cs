namespace CRC3D3.PostEffects.Plugin
{
    // 列挙型だけを別ファイルに置く。GlobalFogSetting をテストへリンクするとき、描画本体まで持ち込まないため
    public partial class GlobalFog
    {
        /// <summary>XML に名前で保存されるので、名前と並びを変えない</summary>
        public enum FogMode
        {
            AbsoluteYAndDistance,
            AbsoluteY,
            Distance,
            RelativeYAndDistance,
        }
    }
}
