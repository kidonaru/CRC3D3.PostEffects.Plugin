using System.ComponentModel;

namespace CRC3D3.PostEffects.Plugin
{
    public class GTToneMapSetting
    {
        public bool enabled = false;
        // 切り替え式プリセットの読み込み用。移行後の XML には出力しない。
        [DefaultValue(false)] public bool useGT7;
        [DefaultValue(0f)] public float gt7Exposure;
        public float maxBrightness = 1f;
        public float contrast = 1f;
        public float linearStart = 0.22f;
        public float linearLength = 0.4f;
        public float blackTightness = 1.33f;
        public float blackOffset = 0f;
    }
}
