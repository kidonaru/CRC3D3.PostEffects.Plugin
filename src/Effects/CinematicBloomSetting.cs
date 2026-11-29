namespace CRC3D3.PostEffects.Plugin
{
    public class CinematicBloomSetting
    {
        public BloomSeparationSetting separation = new BloomSeparationSetting();
        public bool enabled = false;
        public float threshold = 1.1f;
        public float softKnee = 0.5f;
        public float radius = 1f;
        public float intensity = 2f;
        public float maxIntensity = 2f;
        public bool highQuality = true;
        public bool antiFlicker = false;
        public bool useDirtTexture = false;
        public float dirtIntensity = 0f;
        // 絶対パス、または Config フォルダからの相対パス
        public string dirtTexturePath = "";
    }
}
