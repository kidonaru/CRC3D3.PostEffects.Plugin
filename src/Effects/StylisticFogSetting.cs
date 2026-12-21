using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>「空に合わせる」で使う時間帯ごとの色と濃さ。</summary>
    public class SkyFogDensity
    {
        public const float DefaultFirst = 0f;
        public const float DefaultDayLast = 0.5f;
        public const float DefaultTwilightLast = 0.5f;
        public const float DefaultNightLast = 0.75f;

        public static readonly Color DefaultDayColor = new Color(215f / 255f, 207f / 255f, 210f / 255f);
        public static readonly Color DefaultTwilightColor = new Color(218f / 255f, 163f / 255f, 130f / 255f);
        public static readonly Color DefaultNightColor = new Color(32f / 255f, 40f / 255f, 62f / 255f);

        public float colorMix;
        public Color dayColor = DefaultDayColor;
        public Color twilightColor = DefaultTwilightColor;
        public Color nightColor = DefaultNightColor;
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

        public bool highPrecisionRamp;
        public bool exponentialSquared;
        public float sunInfluence;
        public bool sunInfluenceByTime;
        public const float DefaultDaySunInfluence = 0.5f;
        public const float DefaultTwilightSunInfluence = 0.4f;
        public const float DefaultNightSunInfluence = 0.35f;
        public float daySunInfluence = DefaultDaySunInfluence;
        public float twilightSunInfluence = DefaultTwilightSunInfluence;
        public float nightSunInfluence = DefaultNightSunInfluence;
        public float sunSpread = 8f;
        public bool autoSunColor = true;
        public Color sunColor = Color.white;
        public bool sunColorByTime;
        public static readonly Color DefaultDaySunColor = new Color(1f, 244f / 255f, 223f / 255f);
        public static readonly Color DefaultTwilightSunColor = new Color(1f, 185f / 255f, 135f / 255f);
        public static readonly Color DefaultNightSunColor = new Color(188f / 255f, 207f / 255f, 1f);
        public Color daySunColor = DefaultDaySunColor;
        public Color twilightSunColor = DefaultTwilightSunColor;
        public Color nightSunColor = DefaultNightSunColor;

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

        public float ResolveSunInfluence(TimeOfDayWeights weights)
        {
            return sunInfluenceByTime
                ? TimeOfDayBlend.Blend(daySunInfluence, twilightSunInfluence, nightSunInfluence, weights)
                : sunInfluence;
        }
    }
}
