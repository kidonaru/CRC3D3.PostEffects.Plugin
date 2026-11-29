using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class VignettingSetting
    {
        public bool enabled = false;
        // COM3D2 版でゲーム標準のビネットを強制無効化する項目。CRC にはゲーム標準のビネットが無く、
        // COM3D2 版のプリセットを読めるよう XML の項目だけを残している (読み書きはするが何もしない)
        public bool gameEffectDisabled = false;
        // 既定値は COM3D2 がメインカメラの Vignetting に設定している値に合わせてある
        public VignettingEffect.AberrationMode mode = VignettingEffect.AberrationMode.Simple;
        public float intensity = -3.98f;
        public float blur = 0.82f;
        public float blurSpread = 4.19f;
        public float chromaticAberration = -0.75f;
        public float axialAberration = 1.18f;
        public float luminanceDependency = 0.494f;
        public float blurDistance = 1.71f;
    }
}
