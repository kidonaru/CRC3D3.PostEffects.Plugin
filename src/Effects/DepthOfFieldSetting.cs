namespace CRC3D3.PostEffects.Plugin
{
    public class DepthOfFieldSetting
    {
        public bool enabled = false;
        public bool visualizeFocus = false;
        public float focalLength = 10f;
        public float focalSize = 0.05f;
        public float aperture = 11.5f;
        public float maxBlurSize = 2f;
        public bool highResolution = false;
        public bool nearBlur = false;
        public float foregroundOverlap = 1f;
        public DepthOfFieldScatter.BlurSampleCount blurSampleCount = DepthOfFieldScatter.BlurSampleCount.High;

        // DX11 ボケ (ボケの粒を点描画で重ねる。DX11 + コンピュートシェーダー対応環境でのみ有効)
        public bool useDX11Bokeh = false;
        public float dx11BokehScale = 1.2f;
        public float dx11BokehIntensity = 2.5f;
        public float dx11BokehThreshold = 0.5f;
        public float dx11SpawnHeuristic = 0.0875f;
        // 絶対パス、または Config フォルダからの相対パス
        public string dx11BokehTexturePath = "";

        // メイドの頭にフォーカスを追従させる (focalLength より優先)
        public bool maidFocus = false;
        // 準備完了メイド一覧の中のインデックス
        public int maidIndex = 0;
    }
}
