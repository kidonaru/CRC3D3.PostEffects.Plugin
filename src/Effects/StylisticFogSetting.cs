using System.ComponentModel;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class StylisticFogSetting
    {
        public bool enabled = false;

        public bool distanceFogEnabled = true;
        public bool distanceFogSkybox = false;
        public float distanceFogEndDistance = 100f;
        public StylisticFogEffect.ColorSource distanceColorSource = StylisticFogEffect.ColorSource.Gradient;
        public Color distanceFirstColor = new Color(1f, 1f, 1f, 0f);
        public Color distanceLastColor = new Color(1f, 1f, 1f, 1f);
        // 絶対パス、または Config フォルダからの相対パス
        public string distanceRampPath = "";
        [DefaultValue(1f)] public float distanceSkyNightDensity = 1f;

        public bool heightFogEnabled = false;
        public bool heightFogSkybox = true;
        public float heightFogBaseHeight = 0f;
        public float heightFogBaseDensity = 0.1f;
        public float heightFogDensityFalloff = 0.5f;
        public StylisticFogEffect.ColorSource heightColorSource = StylisticFogEffect.ColorSource.CopyOther;
        public Color heightFirstColor = new Color(1f, 1f, 1f, 0f);
        public Color heightLastColor = new Color(1f, 1f, 1f, 1f);
        public string heightRampPath = "";
        [DefaultValue(1f)] public float heightSkyNightDensity = 1f;
    }
}
