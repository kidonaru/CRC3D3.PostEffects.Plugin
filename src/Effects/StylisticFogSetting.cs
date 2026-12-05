using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>色の指定が「空に合わせる」のときの、時間帯ごとの開始と終了の濃さ（0〜1）。</summary>
    public class SkyFogDensity
    {
        public const float DefaultFirst = 0f;
        public const float DefaultDayLast = 0.5f;
        public const float DefaultTwilightLast = 0.5f;
        public const float DefaultNightLast = 0.75f;

        public float dayFirst = DefaultFirst;
        public float dayLast = DefaultDayLast;
        public float twilightFirst = DefaultFirst;
        public float twilightLast = DefaultTwilightLast;
        public float nightFirst = DefaultFirst;
        public float nightLast = DefaultNightLast;
    }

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
        public SkyFogDensity distanceSkyDensity = new SkyFogDensity();

        public bool heightFogEnabled = false;
        public bool heightFogSkybox = true;
        public float heightFogBaseHeight = 0f;
        public float heightFogBaseDensity = 0.1f;
        public float heightFogDensityFalloff = 0.5f;
        public StylisticFogEffect.ColorSource heightColorSource = StylisticFogEffect.ColorSource.CopyOther;
        public Color heightFirstColor = new Color(1f, 1f, 1f, 0f);
        public Color heightLastColor = new Color(1f, 1f, 1f, 1f);
        public string heightRampPath = "";
        public SkyFogDensity heightSkyDensity = new SkyFogDensity();
    }
}
