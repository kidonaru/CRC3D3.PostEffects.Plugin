namespace CRC3D3.PostEffects.Plugin
{
    public class GameEffectSetting
    {
        public bool enabled = false;
        // 以下は CRC の内蔵エフェクトを止める項目。COM3D2 版に無いので、読んだプリセットに無ければ「触らない」
        public bool sepiaDisabled = false;
        public bool monochromeDisabled = false;
        public bool noiseDisabled = false;
        public bool blurDisabled = false;
        public bool hueSaturationDisabled = false;
    }
}
