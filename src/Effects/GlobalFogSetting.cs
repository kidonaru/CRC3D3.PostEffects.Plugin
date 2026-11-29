using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class GlobalFogSetting
    {
        public bool enabled = false;
        // 既定値は GlobalFog エフェクト自身の初期値に合わせてある
        public GlobalFog.FogMode fogMode = GlobalFog.FogMode.AbsoluteYAndDistance;
        public float startDistance = 200f;
        public float globalDensity = 1f;
        public float heightScale = 100f;
        public float height = 0f;
        public Color fogColor = Color.grey;
    }
}
