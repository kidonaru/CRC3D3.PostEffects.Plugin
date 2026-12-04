namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 「階調の段差を抑える」の設定から決めた、色バッファの精度を書き換えるか・ディザを掛けるか。Unity には依存しない
    /// </summary>
    public struct BandingPlan
    {
        /// <summary>URP アセットの hdrColorBufferPrecision を 64bit にする (所有する) か</summary>
        public bool ownsPrecision;

        /// <summary>ポスト処理の最後にディザを掛けるか</summary>
        public bool dither;

        /// <summary>setting から決める。enabled が false なら精度もディザも扱わない</summary>
        public static BandingPlan From(BandingSetting setting, bool enabled)
        {
            return new BandingPlan
            {
                ownsPrecision = enabled && setting.highPrecision,
                dither = enabled && setting.dither,
            };
        }
    }
}
