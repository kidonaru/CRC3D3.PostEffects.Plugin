namespace CRC3D3.PostEffects.Plugin
{
    public class ColorCorrectionLutSetting
    {
        public bool enabled = false;
        public float contribution = 1f;
        // 絶対パス、または Config フォルダからの相対パス。未指定なら無変換テーブル
        public string lutTexturePath = "";
    }
}
