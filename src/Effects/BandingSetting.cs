namespace CRC3D3.PostEffects.Plugin
{
    public class BandingSetting
    {
        public bool enabled = false;
        /// <summary>URP の色バッファを 64bit (ARGBHalf) にして、空のグラデーションの段を細かくする</summary>
        public bool highPrecision = true;
        /// <summary>ポスト処理の最後にディザを掛けて、残った段を見えなくする</summary>
        public bool dither = true;
    }
}
