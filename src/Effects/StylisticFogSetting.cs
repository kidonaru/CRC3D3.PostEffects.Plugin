using System;
using System.ComponentModel;
using System.Xml.Serialization;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>色の指定が「空に合わせる」のときの、時間帯ごとの開始と終了の濃さ（0〜1）。</summary>
    public class SkyFogDensity
    {
        public const float DefaultFirst = 0f;
        public const float DefaultLast = 1f;

        public float dayFirst = DefaultFirst;
        public float dayLast = DefaultLast;
        public float twilightFirst = DefaultFirst;
        public float twilightLast = DefaultLast;
        public float nightFirst = DefaultFirst;
        public float nightLast = DefaultLast;

        public bool IsDefault()
        {
            return dayFirst == DefaultFirst && dayLast == DefaultLast &&
                twilightFirst == DefaultFirst && twilightLast == DefaultLast &&
                nightFirst == DefaultFirst && nightLast == DefaultLast;
        }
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
        // 夜の濃さの倍率を消す形は採らない。v0.1.0 からのプリセットにある値を読めなくなる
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
        public SkyFogDensity heightSkyDensity = new SkyFogDensity();
        [DefaultValue(1f)] public float heightSkyNightDensity = 1f;

        private bool _distanceSkyDensitySpecifiedOrMigrated;
        private bool _heightSkyDensitySpecifiedOrMigrated;

        /// <summary>
        /// XmlSerializer が distanceSkyDensity の要素を書くか決めるのに読み、要素を読んだときに true を書く。
        /// 色の指定が「空に合わせる」なら既定値でも書く（要素が無いと、読み直したときに古い形として移し直されるため）
        /// </summary>
        [XmlIgnore]
        public bool distanceSkyDensitySpecified
        {
            get => distanceColorSource == StylisticFogEffect.ColorSource.Sky || !distanceSkyDensity.IsDefault();
            set => _distanceSkyDensitySpecifiedOrMigrated = value;
        }

        [XmlIgnore]
        public bool heightSkyDensitySpecified
        {
            get => heightColorSource == StylisticFogEffect.ColorSource.Sky || !heightSkyDensity.IsDefault();
            set => _heightSkyDensitySpecifiedOrMigrated = value;
        }

        /// <summary>
        /// 時間帯ごとの濃さを持たない古い XML（濃さを開始色・終了色のアルファと夜の濃さの倍率で表していた形）を、時間帯ごとの濃さへ移す。
        /// XML から読んだ直後に呼ぶ前提。何度呼んでも結果は同じ
        /// </summary>
        public void MigrateLegacySkyDensity()
        {
            MigrateLegacySkyDensity(distanceColorSource, distanceFirstColor, distanceLastColor,
                distanceSkyDensity, ref distanceSkyNightDensity, ref _distanceSkyDensitySpecifiedOrMigrated);
            MigrateLegacySkyDensity(heightColorSource, heightFirstColor, heightLastColor,
                heightSkyDensity, ref heightSkyNightDensity, ref _heightSkyDensitySpecifiedOrMigrated);
        }

        private static void MigrateLegacySkyDensity(
            StylisticFogEffect.ColorSource source,
            Color firstColor,
            Color lastColor,
            SkyFogDensity density,
            ref float legacyNightScale,
            ref bool densitySpecifiedOrMigrated)
        {
            var nightScale = float.IsNaN(legacyNightScale) || float.IsInfinity(legacyNightScale)
                ? 1f
                : Math.Max(0f, Math.Min(1f, legacyNightScale));
            // 移すときだけ倍率を既定へ戻す形は採らない。新旧の要素が両方ある XML で、もう使わない倍率が保存し直しても残る
            legacyNightScale = 1f;

            if (densitySpecifiedOrMigrated)
            {
                return;
            }

            if (source == StylisticFogEffect.ColorSource.Sky)
            {
                density.dayFirst = firstColor.a;
                density.dayLast = lastColor.a;
                density.twilightFirst = firstColor.a;
                density.twilightLast = lastColor.a;
                density.nightFirst = firstColor.a * nightScale;
                density.nightLast = lastColor.a * nightScale;
            }

            densitySpecifiedOrMigrated = true;
        }
    }
}
