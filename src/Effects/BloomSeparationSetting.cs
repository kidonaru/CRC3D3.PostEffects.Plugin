namespace CRC3D3.PostEffects.Plugin
{
    // 全画面用の既存設定を背景に使い、キャラの発光量・抽出しきい値・広がりを独立させる。
    public class BloomSeparationSetting
    {
        public bool enabled = false;
        public bool charactersEnabled = true;
        public bool backgroundEnabled = true;
        public float characterIntensity = 2f;
        public float characterThreshold = 1.1f;
        public float characterRadius = 1f;
    }
}
