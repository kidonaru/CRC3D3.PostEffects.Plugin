using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class ObscuranceSetting
    {
        public bool enabled = false;
        public ObscuranceEffect.Method method = ObscuranceEffect.Method.Cortao;
        public float intensity = 0.5f;
        public float radius = 0.1f;
        public Color tint = Color.gray;
        public ObscuranceEffect.SampleCount sampleCount = ObscuranceEffect.SampleCount.Medium;
        public int variableSampleCount = 24;
        public bool downsampling = false;
        public ObscuranceEffect.OcclusionSource occlusionSource = ObscuranceEffect.OcclusionSource.DepthTexture;
        public bool colorMode = true;
        public Color subTint = Color.gray;
        public Color subTint2 = Color.gray;
        public float blend = 0f;
        public bool excludeCharacters = true;
        public bool excludeWater = true;
        public ObscuranceEffect.CortaoQuality cortaoQuality = ObscuranceEffect.CortaoQuality.Medium;
        public float cortaoIntensity = CortaoParameters.DefaultIntensity;
        public float cortaoRadius = CortaoParameters.DefaultRadius;
        public float cortaoScreenRadius = CortaoParameters.DefaultScreenRadius;
        public float cortaoSlopeCompensation = CortaoParameters.DefaultSlopeCompensation;
        public float cortaoBackfaceBoost = CortaoParameters.DefaultBackfaceBoost;
    }
}
