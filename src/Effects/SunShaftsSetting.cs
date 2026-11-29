using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class SunShaftsSetting
    {
        public bool enabled = false;
        public SunShaftsResolution resolution = SunShaftsResolution.Normal;
        public ShaftsScreenBlendMode screenBlendMode = ShaftsScreenBlendMode.Screen;
        public bool useDepthTexture = true;
        public Color sunColor = Color.white;
        public float maxRadius = 0.75f;
        public float sunShaftBlurRadius = 2.5f;
        public int radialBlurIterations = 2;
        public float sunShaftIntensity = 1.15f;
        public float useSkyBoxAlpha = 0.75f;

        // 光源の位置。追従時はメインライトの向きとカメラからの距離で決まる
        public bool followMainLight = true;
        public float lightDistance = 50f;
        public float sunPosX = 0f;
        public float sunPosY = 20f;
        public float sunPosZ = 0f;
    }
}
