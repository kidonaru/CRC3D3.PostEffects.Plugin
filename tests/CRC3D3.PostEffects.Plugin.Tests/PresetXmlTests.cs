using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class PresetXmlTests
    {
        [Theory]
        [InlineData("", 0f, 0.6f)]
        [InlineData("<exposure>0.2</exposure>", 0.2f, 0.6f)]
        [InlineData("<linearSection>0.444</linearSection>", 0f, 0.444f)]
        public void GT7の露出補正と線形区間は省略した項目だけ既定値を使う(string fields, float exposure, float linearSection)
        {
            var xml = $"<PostEffectsPreset><gt7ToneMap><enabled>true</enabled>{fields}</gt7ToneMap></PostEffectsPreset>";
            var preset = PresetXml.Load(new StringReader(xml), out var error);
            Assert.Null(error);
            Assert.Equal(exposure, preset.gt7ToneMap.exposure);
            Assert.Equal(linearSection, preset.gt7ToneMap.linearSection);
        }

        [Fact]
        public void 旧プリセットのGTトーンマップは従来の方式を使う()
        {
            const string xml = "<PostEffectsPreset><gtToneMap><enabled>true</enabled><contrast>1.2</contrast></gtToneMap></PostEffectsPreset>";
            var preset = PresetXml.Load(new StringReader(xml), out var error);
            Assert.Null(error);
            Assert.True(preset.gtToneMap.enabled);
            Assert.False(preset.gt7ToneMap.enabled);
            Assert.Equal(1.2f, preset.gtToneMap.contrast);
        }

        [Theory]
        [InlineData("true", "true", false, true)]
        [InlineData("true", "false", true, false)]
        [InlineData("false", "true", false, false)]
        public void 切り替え式のGT7プリセットを独立した設定に移す(string enabled, string useGT7, bool gtOn, bool gt7On)
        {
            var xml = $"<PostEffectsPreset><gtToneMap><enabled>{enabled}</enabled><useGT7>{useGT7}</useGT7>" +
                "<gt7Exposure>-0.75</gt7Exposure><linearStart>0.64</linearStart></gtToneMap></PostEffectsPreset>";
            var preset = PresetXml.Load(new StringReader(xml), out var error);
            Assert.Null(error);
            Assert.Equal(gtOn, preset.gtToneMap.enabled);
            Assert.Equal(gt7On, preset.gt7ToneMap.enabled);
            Assert.Equal(-0.75f, preset.gt7ToneMap.exposure);
            Assert.Equal(0.64f, preset.gtToneMap.linearStart);
            var saved = SaveToString(preset);
            Assert.DoesNotContain("<useGT7>", saved);
            Assert.DoesNotContain("<gt7Exposure>", saved);
        }

        [Fact]
        public void GTとGT7を個別に保存し復元できる()
        {
            var source = new EffectSettings();
            source.gtToneMap.linearStart = 0.64f;
            source.gt7ToneMap = new GT7ToneMapSetting
            {
                enabled = true, exposure = -0.5f, peakNits = 320f, alpha = 0.4f,
                grayPoint = 0.456f, linearSection = 0.511f, toeStrength = 1.4f,
                blendRatio = 0.8f, fadeStart = 0.9f, fadeEnd = 1.3f
            };
            var preset = new PostEffectsPreset();
            preset.CaptureFrom(source);
            var target = new EffectSettings();
            target.gtToneMap.enabled = true;
            PresetXml.Load(new StringReader(SaveToString(preset)), out var error).ApplyTo(target);
            Assert.Null(error);
            Assert.False(target.gtToneMap.enabled);
            Assert.Equal(0.64f, target.gtToneMap.linearStart);
            var gt7 = target.gt7ToneMap;
            Assert.True(gt7.enabled);
            Assert.Equal(-0.5f, gt7.exposure);
            Assert.Equal(320f, gt7.peakNits);
            Assert.Equal(0.4f, gt7.alpha);
            Assert.Equal(0.456f, gt7.grayPoint);
            Assert.Equal(0.511f, gt7.linearSection);
            Assert.Equal(1.4f, gt7.toeStrength);
            Assert.Equal(0.8f, gt7.blendRatio);
            Assert.Equal(0.9f, gt7.fadeStart);
            Assert.Equal(1.3f, gt7.fadeEnd);
        }

        private static StylisticFogSetting RoundTripFog(PostEffectsPreset preset)
        {
            var loaded = PresetXml.Load(new StringReader(SaveToString(preset)), out var error);
            Assert.Null(error);
            return loaded.stylisticFog;
        }

        [Fact]
        public void 旧プリセットでは従来のフォグを使う()
        {
            const string xml = "<PostEffectsPreset><stylisticFog><enabled>true</enabled></stylisticFog></PostEffectsPreset>";
            var fog = PresetXml.Load(new StringReader(xml), out var error).stylisticFog;
            Assert.Null(error);
            Assert.True(fog.enabled);
            Assert.False(fog.sunColorByTime);
            Assert.False(fog.sunInfluenceByTime);
            Assert.Equal(0f, fog.distanceSkyDensity.colorMix);
            Assert.Equal(0f, fog.heightSkyDensity.colorMix);
            Assert.False(fog.highPrecisionRamp);
            Assert.False(fog.exponentialSquared);
            Assert.Equal(0f, fog.sunInfluence);
        }

        [Fact]
        public void 旧プリセットで光の色だけ時間帯別でも影響度は一律になる()
        {
            const string xml = "<PostEffectsPreset><stylisticFog><sunInfluence>0.25</sunInfluence>" +
                "<sunColorByTime>true</sunColorByTime></stylisticFog></PostEffectsPreset>";
            var fog = PresetXml.Load(new StringReader(xml), out var error).stylisticFog;
            Assert.Null(error);
            Assert.True(fog.sunColorByTime);
            Assert.Equal(0.25f, fog.ResolveSunInfluence(new TimeOfDayWeights { night = 1f }));
        }

        [Fact]
        public void 固定色でも時間帯別の影響度を保存できオフにすると一律の値に戻る()
        {
            var preset = new PostEffectsPreset();
            var fog = preset.stylisticFog;
            fog.autoSunColor = false;
            fog.sunInfluence = 0.25f;
            fog.sunInfluenceByTime = true;
            fog.daySunInfluence = 0.7f;
            fog.twilightSunInfluence = 0.6f;
            fog.nightSunInfluence = 0f;
            var loaded = RoundTripFog(preset);
            Assert.False(loaded.sunColorByTime);
            Assert.Equal(0.7f, loaded.ResolveSunInfluence(default));
            Assert.Equal(0f, loaded.ResolveSunInfluence(new TimeOfDayWeights { night = 1f }));
            var transition = new TimeOfDayWeights { twilight = 1f, night = 1f };
            Assert.Equal(0.3f, loaded.ResolveSunInfluence(transition), 4);
            loaded.sunInfluenceByTime = false;
            Assert.Equal(0.25f, loaded.ResolveSunInfluence(transition));
        }

        [Fact]
        public void 距離と高さのフォグで別々に指定色を保存できる()
        {
            var preset = new PostEffectsPreset();
            var distance = preset.stylisticFog.distanceSkyDensity;
            distance.colorMix = 0.8f;
            distance.dayColor = UnityEngine.Color.red;
            distance.twilightColor = UnityEngine.Color.green;
            distance.nightColor = UnityEngine.Color.blue;
            preset.stylisticFog.heightSkyDensity.colorMix = 0.2f;
            var loaded = RoundTripFog(preset);
            Assert.Equal(0.8f, loaded.distanceSkyDensity.colorMix);
            Assert.Equal(distance.dayColor, loaded.distanceSkyDensity.dayColor);
            Assert.Equal(distance.twilightColor, loaded.distanceSkyDensity.twilightColor);
            Assert.Equal(distance.nightColor, loaded.distanceSkyDensity.nightColor);
            Assert.Equal(0.2f, loaded.heightSkyDensity.colorMix);
        }

        [Fact]
        public void フォグの精度と減衰と太陽光を保存して読み戻せる()
        {
            var preset = new PostEffectsPreset();
            var fog = preset.stylisticFog;
            fog.highPrecisionRamp = true;
            fog.exponentialSquared = true;
            fog.sunInfluence = 0.6f;
            fog.sunSpread = 12f;
            fog.autoSunColor = false;
            fog.sunColor = new UnityEngine.Color(1f, 0.6f, 0.4f);
            var loaded = RoundTripFog(preset);
            Assert.True(loaded.highPrecisionRamp);
            Assert.True(loaded.exponentialSquared);
            Assert.Equal(0.6f, loaded.sunInfluence);
            Assert.Equal(12f, loaded.sunSpread);
            Assert.False(loaded.autoSunColor);
            Assert.Equal(fog.sunColor, loaded.sunColor);
        }

        [Fact]
        public void 時間帯別の太陽光の色と元の固定色を保存して読み戻せる()
        {
            var preset = new PostEffectsPreset();
            var fog = preset.stylisticFog;
            fog.autoSunColor = false;
            fog.sunColor = UnityEngine.Color.gray;
            fog.sunColorByTime = true;
            fog.daySunColor = UnityEngine.Color.red;
            fog.twilightSunColor = UnityEngine.Color.green;
            fog.nightSunColor = UnityEngine.Color.blue;
            var loaded = RoundTripFog(preset);
            Assert.True(loaded.sunColorByTime);
            Assert.Equal(fog.daySunColor, loaded.daySunColor);
            Assert.Equal(fog.twilightSunColor, loaded.twilightSunColor);
            Assert.Equal(fog.nightSunColor, loaded.nightSunColor);
            Assert.False(loaded.autoSunColor);
            Assert.Equal(fog.sunColor, loaded.sunColor);
        }

        [Fact]
        public void フォグの色の指定の空に合わせるが保存して読み戻せる()
        {
            var preset = new PostEffectsPreset();
            preset.stylisticFog.distanceColorSource = StylisticFogEffect.ColorSource.Sky;
            var sw = new StringWriter();
            PresetXml.Save(preset, sw);
            Assert.Contains("<distanceColorSource>Sky</distanceColorSource>", sw.ToString());
            var loaded = PresetXml.Load(new StringReader(sw.ToString()), out var error);
            Assert.Null(error);
            Assert.Equal(StylisticFogEffect.ColorSource.Sky, loaded.stylisticFog.distanceColorSource);
        }

        [Fact]
        public void 環境遮蔽の水に適用しないを持たない古いプリセットは水に適用しない()
        {
            const string xml = "<?xml version=\"1.0\"?><PostEffectsPreset><obscurance><enabled>true</enabled></obscurance></PostEffectsPreset>";
            var loaded = PresetXml.Load(new StringReader(xml), out var error);
            Assert.Null(error);
            Assert.True(loaded.obscurance.excludeWater);
        }

        [Fact]
        public void 手法とカラーモードを持たないプリセットの環境遮蔽はCORTAOとカラーモードで読み込まれる()
        {
            const string xml = "<?xml version=\"1.0\"?><PostEffectsPreset><obscurance><enabled>true</enabled><intensity>0.8</intensity></obscurance></PostEffectsPreset>";
            var loaded = PresetXml.Load(new StringReader(xml), out var error);
            Assert.Null(error);
            Assert.Equal(ObscuranceEffect.Method.Cortao, loaded.obscurance.method);
            Assert.True(loaded.obscurance.colorMode);
            Assert.Equal(0.8f, loaded.obscurance.intensity);
            Assert.Equal(ObscuranceEffect.CortaoQuality.Medium, loaded.obscurance.cortaoQuality);
            Assert.Equal(CortaoParameters.DefaultRadius, loaded.obscurance.cortaoRadius);
        }

        [Fact]
        public void 環境遮蔽の手法とカラーモードとCORTAOの設定が保存して読み戻せる()
        {
            var preset = new PostEffectsPreset();
            var o = preset.obscurance;
            o.method = ObscuranceEffect.Method.Kino;
            o.colorMode = false;
            o.cortaoQuality = ObscuranceEffect.CortaoQuality.Ultra;
            o.cortaoIntensity = 1.5f;
            o.cortaoRadius = 0.8f;
            o.cortaoScreenRadius = 0.3f;
            o.cortaoSlopeCompensation = 2f;
            o.cortaoBackfaceBoost = 0.25f;
            var sw = new StringWriter();
            PresetXml.Save(preset, sw);
            var loaded = PresetXml.Load(new StringReader(sw.ToString()), out var error).obscurance;
            Assert.Null(error);
            Assert.Equal(ObscuranceEffect.Method.Kino, loaded.method);
            Assert.False(loaded.colorMode);
            Assert.Equal(ObscuranceEffect.CortaoQuality.Ultra, loaded.cortaoQuality);
            Assert.Equal(1.5f, loaded.cortaoIntensity);
            Assert.Equal(0.8f, loaded.cortaoRadius);
            Assert.Equal(0.3f, loaded.cortaoScreenRadius);
            Assert.Equal(2f, loaded.cortaoSlopeCompensation);
            Assert.Equal(0.25f, loaded.cortaoBackfaceBoost);
        }

        [Fact]
        public void 環境遮蔽の水に適用しないのオフが保存して読み戻せる()
        {
            var preset = new PostEffectsPreset();
            preset.obscurance.excludeWater = false;
            var sw = new StringWriter();
            PresetXml.Save(preset, sw);
            var loaded = PresetXml.Load(new StringReader(sw.ToString()), out var error);
            Assert.Null(error);
            Assert.False(loaded.obscurance.excludeWater);
        }

        private static void AssertDensity(SkyFogDensity actual,
            float dayFirst, float dayLast, float twilightFirst, float twilightLast, float nightFirst, float nightLast)
        {
            Assert.Equal(dayFirst, actual.dayFirst, 4);
            Assert.Equal(dayLast, actual.dayLast, 4);
            Assert.Equal(twilightFirst, actual.twilightFirst, 4);
            Assert.Equal(twilightLast, actual.twilightLast, 4);
            Assert.Equal(nightFirst, actual.nightFirst, 4);
            Assert.Equal(nightLast, actual.nightLast, 4);
        }

        [Fact]
        public void 空に合わせるときの時間帯ごとの濃さが保存して読み戻せる()
        {
            var preset = new PostEffectsPreset();
            preset.stylisticFog.distanceColorSource = StylisticFogEffect.ColorSource.Sky;
            preset.stylisticFog.distanceSkyDensity = new SkyFogDensity
            {
                dayFirst = 0.1f, dayLast = 0.9f,
                twilightFirst = 0.2f, twilightLast = 0.7f,
                nightFirst = 0.05f, nightLast = 0.3f,
            };
            preset.stylisticFog.heightSkyDensity.nightLast = 0.4f;
            var loaded = PresetXml.Load(new StringReader(SaveToString(preset)), out var error);
            Assert.Null(error);
            AssertDensity(loaded.stylisticFog.distanceSkyDensity, 0.1f, 0.9f, 0.2f, 0.7f, 0.05f, 0.3f);
            AssertDensity(loaded.stylisticFog.heightSkyDensity, 0f, 0.5f, 0f, 0.5f, 0f, 0.4f);
        }

        [Fact]
        public void 濃さの要素を持たないプリセットは既定の濃さで読み込まれる()
        {
            var xml = "<?xml version=\"1.0\"?><PostEffectsPreset><stylisticFog>" +
                "<distanceColorSource>Sky</distanceColorSource>" +
                "<distanceLastColor><r>1</r><g>1</g><b>1</b><a>0.6</a></distanceLastColor>" +
                "<distanceSkyNightDensity>0.5</distanceSkyNightDensity>" +
                "</stylisticFog></PostEffectsPreset>";
            var loaded = PresetXml.Load(new StringReader(xml), out var error);
            Assert.Null(error);
            AssertDensity(loaded.stylisticFog.distanceSkyDensity, 0f, 0.5f, 0f, 0.5f, 0f, 0.75f);
            AssertDensity(loaded.stylisticFog.heightSkyDensity, 0f, 0.5f, 0f, 0.5f, 0f, 0.75f);
        }

        [Fact]
        public void 中身が空のプリセットは例外を投げず理由を返す()
        {
            var xml = "<?xml version=\"1.0\"?><PostEffectsPreset " +
                "xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:nil=\"true\" />";
            var loaded = PresetXml.Load(new StringReader(xml), out var error);
            Assert.Null(loaded);
            Assert.NotNull(error);
        }

        [Fact]
        public void 既定のエフェクト設定ではスタイリッシュフォグをプリセットから省く()
        {
            var preset = new PostEffectsPreset();
            preset.CaptureFrom(new EffectSettings());
            Assert.Null(preset.stylisticFog);
        }

        [Fact]
        public void 空に合わせる濃さを持つ設定はプリセットの取り込みと書き戻しで変わらない()
        {
            var source = new EffectSettings();
            source.stylisticFog.distanceColorSource = StylisticFogEffect.ColorSource.Sky;
            source.stylisticFog.distanceSkyDensity.nightLast = 0.25f;
            var preset = new PostEffectsPreset();
            preset.CaptureFrom(source);
            var loaded = PresetXml.Load(new StringReader(SaveToString(preset)), out var error);
            Assert.Null(error);
            var target = new EffectSettings();
            loaded.ApplyTo(target);
            Assert.Equal(StylisticFogEffect.ColorSource.Sky, target.stylisticFog.distanceColorSource);
            AssertDensity(target.stylisticFog.distanceSkyDensity, 0f, 0.5f, 0f, 0.5f, 0f, 0.25f);
        }

        [Fact]
        public void フォグの色の指定の既存の値の番号は変わらない()
        {
            Assert.Equal(0, (int)StylisticFogEffect.ColorSource.Gradient);
            Assert.Equal(1, (int)StylisticFogEffect.ColorSource.CopyOther);
            Assert.Equal(2, (int)StylisticFogEffect.ColorSource.TextureRamp);
        }

        [Fact]
        public void ホワイトバランスの時間帯の値が保存して読み戻せる()
        {
            var preset = new PostEffectsPreset();
            preset.whiteBalance.timeOfDayEnabled = true;
            preset.whiteBalance.twilightTemperature = 30f;
            preset.whiteBalance.nightTemperature = -20f;
            var sw = new StringWriter();
            PresetXml.Save(preset, sw);
            var loaded = PresetXml.Load(new StringReader(sw.ToString()), out var error);
            Assert.Null(error);
            Assert.True(loaded.whiteBalance.timeOfDayEnabled);
            Assert.Equal(30f, loaded.whiteBalance.twilightTemperature);
            Assert.Equal(-20f, loaded.whiteBalance.nightTemperature);
        }

        [Fact]
        public void 時間帯の値を持たない古いプリセットは時間帯で変えない()
        {
            var xml = "<?xml version=\"1.0\"?><PostEffectsPreset><whiteBalance><enabled>true</enabled><temperature>12</temperature><tint>0</tint></whiteBalance></PostEffectsPreset>";
            var loaded = PresetXml.Load(new StringReader(xml), out var error);
            Assert.Null(error);
            Assert.False(loaded.whiteBalance.timeOfDayEnabled);
            Assert.Equal(12f, loaded.whiteBalance.temperature);
        }

        [Fact]
        public void 時間帯の値が既定のままなら要素を書き出さない()
        {
            var preset = new PostEffectsPreset();
            preset.whiteBalance.enabled = true;
            preset.whiteBalance.temperature = 12f;
            var sw = new StringWriter();
            PresetXml.Save(preset, sw);
            var xml = sw.ToString();
            Assert.Contains("<temperature>12</temperature>", xml);
            Assert.DoesNotContain("timeOfDayEnabled", xml);
            Assert.DoesNotContain("twilightTemperature", xml);
            Assert.DoesNotContain("nightTemperature", xml);
        }

        // テストアセンブリの場所から、本体の csproj があるフォルダまで遡る
        private static string RepoRoot
        {
            get
            {
                var dir = new DirectoryInfo(AppContext.BaseDirectory);
                while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CRC3D3.PostEffects.Plugin.csproj")))
                {
                    dir = dir.Parent;
                }
                Assert.NotNull(dir);
                return dir.FullName;
            }
        }

        [Fact]
        public void SaveThenLoad_RoundTripsEnabledAndValue()
        {
            var preset = new PostEffectsPreset();
            preset.sepia.enabled = true;
            preset.vignetting.intensity = 0.37f;
            var sw = new StringWriter();
            PresetXml.Save(preset, sw);
            var loaded = PresetXml.Load(new StringReader(sw.ToString()), out var error);
            Assert.Null(error);
            Assert.True(loaded.sepia.enabled);
            Assert.Equal(0.37f, loaded.vignetting.intensity);
        }

        [Fact]
        public void Load_MissingFields_KeepsDefaults()
        {
            var loaded = PresetXml.Load(new StringReader("<?xml version=\"1.0\"?><PostEffectsPreset />"), out var error);
            Assert.Null(error);
            Assert.False(loaded.sepia.enabled);
            Assert.Equal(new PostEffectsPreset().vignetting.intensity, loaded.vignetting.intensity);
        }

        [Fact]
        public void CaptureFrom_DefaultSettings_OmitsAllEffectsFromXml()
        {
            var preset = new PostEffectsPreset();
            preset.CaptureFrom(new EffectSettings());
            var sw = new StringWriter();
            PresetXml.Save(preset, sw);
            Assert.DoesNotContain("<sepia>", sw.ToString());
            Assert.DoesNotContain("<vignetting>", sw.ToString());
        }

        [Fact]
        public void CaptureThenApply_RoundTripsChangedEffects_AndResetsOthersToDefault()
        {
            var source = new EffectSettings();
            source.sepia.enabled = true;
            source.vignetting.intensity = 0.37f;
            var preset = new PostEffectsPreset();
            preset.CaptureFrom(source);
            var sw = new StringWriter();
            PresetXml.Save(preset, sw);
            Assert.DoesNotContain("<casSharpen>", sw.ToString());

            var loaded = PresetXml.Load(new StringReader(sw.ToString()), out var error);
            Assert.Null(error);
            var target = new EffectSettings();
            target.casSharpen.enabled = true;
            loaded.ApplyTo(target);

            Assert.True(target.sepia.enabled);
            Assert.Equal(0.37f, target.vignetting.intensity);
            // プリセットは全体の状態を表すので、記述の無いエフェクトは既定値へ戻る
            Assert.False(target.casSharpen.enabled);
        }

        [Fact]
        public void HubEffects_DataList_RoundTrip()
        {
            var source = new EffectSettings();
            var seed = 0;
            FillDataList(source.paraffin.dataList, ref seed);
            FillDataList(source.distanceFog.dataList, ref seed);
            FillDataList(source.rimlight.dataList, ref seed);

            var preset = new PostEffectsPreset();
            preset.CaptureFrom(source);
            var loaded = PresetXml.Load(new StringReader(SaveToString(preset)), out var error);
            Assert.Null(error);
            var target = new EffectSettings();
            loaded.ApplyTo(target);

            AssertDataListEqual(source.paraffin.dataList, target.paraffin.dataList);
            AssertDataListEqual(source.distanceFog.dataList, target.distanceFog.dataList);
            AssertDataListEqual(source.rimlight.dataList, target.rimlight.dataList);
        }

        [Fact]
        public void LightShaftsSetting_RoundTrip()
        {
            var source = new EffectSettings();
            var s = source.lightShafts;
            s.enabled = true;
            s.directional = true;
            s.position = new UnityEngine.Vector3(1f, 2f, 3f);
            s.shadowmapMode = LightShaftsEffect.ShadowmapMode.Static;
            s.shadowmapResolution = LightShaftsEffect.Resolution.Low;
            s.epipolarSamplesResolution = LightShaftsEffect.Resolution.Medium;
            s.epipolarLinesResolution = LightShaftsEffect.Resolution.VeryHigh;
            s.attenuationCurveEnabled = true;
            s.attenuationCurve.keys[1].value = 0.25f;

            var preset = new PostEffectsPreset();
            preset.CaptureFrom(source);
            var xml = SaveToString(preset);
            var loaded = PresetXml.Load(new StringReader(xml), out var error);
            Assert.Null(error);
            var target = new EffectSettings();
            loaded.ApplyTo(target);

            var t = target.lightShafts;
            Assert.True(t.enabled);
            Assert.True(t.directional);
            Assert.Equal(new UnityEngine.Vector3(1f, 2f, 3f), t.position);
            Assert.Equal(LightShaftsEffect.ShadowmapMode.Static, t.shadowmapMode);
            Assert.Equal(LightShaftsEffect.Resolution.Low, t.shadowmapResolution);
            Assert.Equal(LightShaftsEffect.Resolution.Medium, t.epipolarSamplesResolution);
            Assert.Equal(LightShaftsEffect.Resolution.VeryHigh, t.epipolarLinesResolution);
            Assert.True(t.attenuationCurveEnabled);
            Assert.Equal(2, t.attenuationCurve.keys.Count);
            Assert.Equal(0.25f, t.attenuationCurve.keys[1].value);
            Assert.Contains("<shadowmapMode>Static</shadowmapMode>", xml);
        }

        // 公開フィールドをすべて、既定値とも、もう一方のデータとも違う値にする
        // (bool と maskMode は値の幅が狭いので、もう一方のデータと違うことだけを満たす)
        private static void FillDataList<T>(System.Collections.Generic.List<T> list, ref int seed) where T : new()
        {
            for (var index = 0; index < 2; index++)
            {
                var data = new T();
                foreach (var field in typeof(T).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    var v = 0.11f + 0.07f * seed++;
                    object value;
                    if (field.FieldType == typeof(bool))
                    {
                        var defaultValue = (bool)field.GetValue(data);
                        value = index == 0 ? !defaultValue : defaultValue;
                    }
                    else if (field.FieldType == typeof(int))
                    {
                        value = index + 1;
                    }
                    else if (field.FieldType == typeof(float))
                    {
                        value = v;
                    }
                    else if (field.FieldType == typeof(UnityEngine.Color))
                    {
                        value = new UnityEngine.Color(v, v + 0.01f, v + 0.02f, v + 0.03f);
                    }
                    else if (field.FieldType == typeof(UnityEngine.Vector2))
                    {
                        value = new UnityEngine.Vector2(v, v + 0.01f);
                    }
                    else if (field.FieldType == typeof(UnityEngine.Vector3))
                    {
                        value = new UnityEngine.Vector3(v, v + 0.01f, v + 0.02f);
                    }
                    else
                    {
                        throw new InvalidOperationException("テストが値を入れられない型です: " + field.Name);
                    }
                    field.SetValue(data, value);
                }
                list.Add(data);
            }
        }

        private static void AssertDataListEqual<T>(System.Collections.Generic.List<T> expected, System.Collections.Generic.List<T> actual)
        {
            Assert.Equal(expected.Count, actual.Count);
            for (var i = 0; i < expected.Count; i++)
            {
                foreach (var field in typeof(T).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    Assert.True(Equals(field.GetValue(expected[i]), field.GetValue(actual[i])),
                        typeof(T).Name + "[" + i + "]." + field.Name + ": " + field.GetValue(expected[i]) + " != " + field.GetValue(actual[i]));
                }
            }
        }

        private static string[] SamplePresetPaths =>
            Directory.GetFiles(Path.Combine(RepoRoot, "assets", "PostEffects", "Presets"), "*.xml");

        private static string SaveToString(PostEffectsPreset preset)
        {
            var sw = new StringWriter();
            PresetXml.Save(preset, sw);
            return sw.ToString();
        }

        private static PostEffectsPreset LoadFile(string path)
        {
            using var reader = new StreamReader(path);
            var preset = PresetXml.Load(reader, out var error);
            Assert.True(error == null, path + ": " + error);
            return preset;
        }

        [Fact]
        public void SamplePresets_PortedEffectElements_RoundTrip()
        {
            var compared = 0;
            foreach (var path in SamplePresetPaths)
            {
                var original = XDocument.Load(path).Root;
                var rewritten = XDocument.Parse(SaveToString(LoadFile(path))).Root;
                foreach (var element in original.Elements())
                {
                    if (typeof(PostEffectsPreset).GetField(element.Name.LocalName) == null)
                    {
                        continue;
                    }
                    compared += AssertElementPreserved(element, rewritten.Element(element.Name), Path.GetFileName(path));
                }
            }
            Assert.True(compared > 0, "比較した値が 0 件");
        }

        // 元の要素の子孫がすべて書き直し後にもあり、葉の値が同じであることを確かめ、比べた葉の数を返す
        private static int AssertElementPreserved(XElement expected, XElement actual, string context)
        {
            var where = context + " " + string.Join("/", expected.AncestorsAndSelf().Reverse().Select(e => e.Name.LocalName));
            Assert.True(actual != null, where + " が書き直しで消えた");

            var count = 0;
            foreach (var attribute in expected.Attributes())
            {
                var actualAttribute = actual.Attribute(attribute.Name);
                Assert.True(actualAttribute != null, where + "@" + attribute.Name + " が書き直しで消えた");
                AssertSameValue(attribute.Value, actualAttribute.Value, where + "@" + attribute.Name);
                count++;
            }

            if (!expected.HasElements)
            {
                AssertSameValue(expected.Value, actual.Value, where);
                return count + 1;
            }

            foreach (var group in expected.Elements().GroupBy(e => e.Name))
            {
                var actualChildren = actual.Elements(group.Key).ToList();
                var index = 0;
                foreach (var child in group)
                {
                    count += AssertElementPreserved(child, index < actualChildren.Count ? actualChildren[index] : null, context);
                    index++;
                }
            }
            return count;
        }

        // float として読める値は数値で、それ以外は文字列で比べる
        private static void AssertSameValue(string expected, string actual, string where)
        {
            if (float.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out var expectedNumber))
            {
                Assert.True(float.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var actualNumber), where);
                Assert.True(expectedNumber == actualNumber, where + ": " + expected + " → " + actual);
            }
            else
            {
                Assert.True(expected == actual, where + ": " + expected + " → " + actual);
            }
        }

        [Fact]
        public void AssertElementPreserved_DetectsChangedAttribute()
        {
            var expected = XElement.Parse("<curve><key time=\"0.5\" value=\"1\" /></curve>");
            var actual = XElement.Parse("<curve><key time=\"0.5\" value=\"2\" /></curve>");
            Assert.ThrowsAny<Exception>(() => AssertElementPreserved(expected, actual, "test"));
        }

        [Fact]
        public void SamplePresets_PortedEffects_SurviveCaptureApply()
        {
            foreach (var path in SamplePresetPaths)
            {
                var loaded = LoadFile(path);
                var expected = SaveToString(loaded);

                var settings = new EffectSettings();
                loaded.ApplyTo(settings);
                var captured = new PostEffectsPreset();
                captured.CaptureFrom(settings);
                var restored = new EffectSettings();
                captured.ApplyTo(restored);

                var actual = new PostEffectsPreset();
                foreach (var field in typeof(PostEffectsPreset).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    field.SetValue(actual, typeof(EffectSettings).GetField(field.Name).GetValue(restored));
                }
                Assert.True(expected == SaveToString(actual), Path.GetFileName(path));
            }
        }

        [Theory]
        [InlineData("grayscale")]
        [InlineData("contrast")]
        [InlineData("fisheye")]
        [InlineData("motionBlur")]
        [InlineData("noiseAndGrain")]
        [InlineData("tiltShiftHdr")]
        [InlineData("bloom")]
        [InlineData("cinematicBloom")]
        [InlineData("filmicBloom")]
        [InlineData("streak")]
        [InlineData("diffusion")]
        [InlineData("colorCorrectionLut")]
        [InlineData("tonemappingColorGrading")]
        [InlineData("cinematicLensAberrations")]
        [InlineData("filmicMedianFilter")]
        [InlineData("filmicLetterBox")]
        [InlineData("ramp")]
        [InlineData("analogGlitch")]
        [InlineData("digitalGlitch")]
        [InlineData("halftone")]
        [InlineData("kuwahara")]
        [InlineData("radialBlur")]
        [InlineData("screenOverlay")]
        [InlineData("antialiasing")]
        [InlineData("blur")]
        [InlineData("bokeh")]
        [InlineData("isoline")]
        [InlineData("stylisticFog")]
        [InlineData("cinematicDepthOfField")]
        [InlineData("edgeDetect")]
        [InlineData("obscurance")]
        [InlineData("filmicBokeh")]
        [InlineData("globalFog")]
        [InlineData("sunShafts")]
        [InlineData("crease")]
        [InlineData("colorCorrectionCurves")]
        [InlineData("depthOfField")]
        [InlineData("paraffin")]
        [InlineData("distanceFog")]
        [InlineData("rimlight")]
        [InlineData("maidHide")]
        [InlineData("outlineColor")]
        [InlineData("lightShafts")]
        [InlineData("gameEffect")]
        [InlineData("renderScale")]
        [InlineData("globalIllumination")]
        public void Preset_HasFieldForPortedEffect(string id)
        {
            Assert.NotNull(typeof(PostEffectsPreset).GetField(id));
        }

        [Fact]
        public void Load_BrokenXml_ReturnsNullWithError()
        {
            var loaded = PresetXml.Load(new StringReader("<PostEffectsPreset><sepia>"), out var error);
            Assert.Null(loaded);
            Assert.NotNull(error);
        }

        [Fact]
        public void 手法を持たない古いプリセットのアンチエイリアスはポストエフェクトで読み込まれる()
        {
            const string xml = "<?xml version=\"1.0\"?><PostEffectsPreset><antialiasing><enabled>true</enabled><mode>NFAA</mode></antialiasing></PostEffectsPreset>";
            var loaded = PresetXml.Load(new StringReader(xml), out var error);

            Assert.Null(error);
            Assert.Equal(AntialiasingMethod.PostEffect, loaded.antialiasing.method);
            Assert.Equal(AAMode.NFAA, loaded.antialiasing.mode);
            Assert.Equal(TaaQuality.High, loaded.antialiasing.taaQuality);
            Assert.Equal(0.1f, loaded.antialiasing.taaFrameInfluence);
        }

        [Fact]
        public void アンチエイリアスの手法とSMAAとTAAの設定が保存して読み戻せる()
        {
            var preset = new PostEffectsPreset();
            var a = preset.antialiasing;
            a.enabled = true;
            a.method = AntialiasingMethod.Taa;
            a.smaaQuality = SmaaQuality.Medium;
            a.taaQuality = TaaQuality.Low;
            a.taaFrameInfluence = 0.3f;
            a.taaJitterScale = 0.6f;
            a.taaMipBias = -0.4f;
            a.taaVarianceClampScale = 1.5f;

            var sw = new StringWriter();
            PresetXml.Save(preset, sw);
            Assert.Contains("<method>Taa</method>", sw.ToString());
            // 消した要素 taaSharpening が残っている XML も読める
            var xml = sw.ToString().Replace("<method>Taa</method>", "<method>Taa</method><taaSharpening>0.4</taaSharpening>");
            var loaded = PresetXml.Load(new StringReader(xml), out var error).antialiasing;

            Assert.Null(error);
            Assert.Equal(AntialiasingMethod.Taa, loaded.method);
            Assert.Equal(SmaaQuality.Medium, loaded.smaaQuality);
            Assert.Equal(TaaQuality.Low, loaded.taaQuality);
            Assert.Equal(0.3f, loaded.taaFrameInfluence);
            Assert.Equal(0.6f, loaded.taaJitterScale);
            Assert.Equal(-0.4f, loaded.taaMipBias);
            Assert.Equal(1.5f, loaded.taaVarianceClampScale);
        }

        [Fact]
        public void レンダースケールを持たないプリセットはレンダースケールが無効で読み込まれる()
        {
            const string xml = "<?xml version=\"1.0\"?><PostEffectsPreset><sepia><enabled>true</enabled></sepia></PostEffectsPreset>";
            var loaded = PresetXml.Load(new StringReader(xml), out var error);

            Assert.Null(error);
            Assert.False(loaded.renderScale.enabled);
            Assert.Equal(1.5f, loaded.renderScale.scale);
            Assert.Equal(RenderUpscaleFilter.Auto, loaded.renderScale.filter);
        }

        [Fact]
        public void レンダースケールの設定が保存して読み戻せる()
        {
            var preset = new PostEffectsPreset();
            preset.renderScale.enabled = true;
            preset.renderScale.scale = 0.75f;
            preset.renderScale.filter = RenderUpscaleFilter.Fsr;

            var sw = new StringWriter();
            PresetXml.Save(preset, sw);
            Assert.Contains("<filter>Fsr</filter>", sw.ToString());
            var loaded = PresetXml.Load(new StringReader(sw.ToString()), out var error).renderScale;

            Assert.Null(error);
            Assert.True(loaded.enabled);
            Assert.Equal(0.75f, loaded.scale);
            Assert.Equal(RenderUpscaleFilter.Fsr, loaded.filter);
        }

        [Fact]
        public void レンダースケールはプリセットへの取り込みと適用で往復し既定のままなら書き出さない()
        {
            var source = new EffectSettings();
            source.renderScale.enabled = true;
            source.renderScale.scale = 2f;
            source.renderScale.filter = RenderUpscaleFilter.Point;
            var preset = new PostEffectsPreset();
            preset.CaptureFrom(source);
            var sw = new StringWriter();
            PresetXml.Save(preset, sw);

            var target = new EffectSettings();
            PresetXml.Load(new StringReader(sw.ToString()), out var error).ApplyTo(target);

            Assert.Null(error);
            Assert.True(target.renderScale.enabled);
            Assert.Equal(2f, target.renderScale.scale);
            Assert.Equal(RenderUpscaleFilter.Point, target.renderScale.filter);

            var defaults = new PostEffectsPreset();
            defaults.CaptureFrom(new EffectSettings());
            var defaultXml = new StringWriter();
            PresetXml.Save(defaults, defaultXml);
            Assert.DoesNotContain("<renderScale>", defaultXml.ToString());
        }

        [Fact]
        public void 間接光を持たないプリセットは間接光が無効の既定値で読み込まれる()
        {
            const string xml = "<?xml version=\"1.0\"?><PostEffectsPreset><obscurance><enabled>true</enabled></obscurance></PostEffectsPreset>";
            var loaded = PresetXml.Load(new StringReader(xml), out var error).globalIllumination;

            Assert.Null(error);
            Assert.False(loaded.enabled);
            Assert.Equal(GlobalIlluminationEffect.Quality.Medium, loaded.quality);
            Assert.True(loaded.halfResolution);
            Assert.Equal(GlobalIlluminationParameters.DefaultIntensity, loaded.intensity);
            Assert.Equal(GlobalIlluminationParameters.DefaultRadius, loaded.radius);
            Assert.Equal(GlobalIlluminationEffect.CompositeMode.ReceiverTint, loaded.compositeMode);
            Assert.Equal(GlobalIlluminationParameters.DefaultDarkSuppression, loaded.darkSuppression);
            Assert.False(loaded.excludeCharacters);
        }

        [Fact]
        public void 間接光の全項目がプリセットへの取り込みと保存と適用で往復し既定のままなら書き出さない()
        {
            var source = new EffectSettings();
            var g = source.globalIllumination;
            g.enabled = true;
            g.quality = GlobalIlluminationEffect.Quality.High;
            g.halfResolution = false;
            g.intensity = 2.5f;
            g.radius = 7.5f;
            g.compositeMode = GlobalIlluminationEffect.CompositeMode.Additive;
            g.darkSuppression = 0.25f;
            g.excludeCharacters = true;
            var preset = new PostEffectsPreset();
            preset.CaptureFrom(source);
            var xml = SaveToString(preset);
            Assert.Contains("<quality>High</quality>", xml);
            Assert.Contains("<compositeMode>Additive</compositeMode>", xml);

            var target = new EffectSettings();
            PresetXml.Load(new StringReader(xml), out var error).ApplyTo(target);

            Assert.Null(error);
            var t = target.globalIllumination;
            Assert.True(t.enabled);
            Assert.Equal(GlobalIlluminationEffect.Quality.High, t.quality);
            Assert.False(t.halfResolution);
            Assert.Equal(2.5f, t.intensity);
            Assert.Equal(7.5f, t.radius);
            Assert.Equal(GlobalIlluminationEffect.CompositeMode.Additive, t.compositeMode);
            Assert.Equal(0.25f, t.darkSuppression);
            Assert.True(t.excludeCharacters);

            var defaults = new PostEffectsPreset();
            defaults.CaptureFrom(new EffectSettings());
            Assert.DoesNotContain("<globalIllumination>", SaveToString(defaults));
        }

        [Fact]
        public void 階調の段差と法線の作り方を持つ古いプリセットも読めて保存し直すと消える()
        {
            const string xml = "<?xml version=\"1.0\"?><PostEffectsPreset><sepia><enabled>true</enabled></sepia>" +
                "<banding><enabled>true</enabled><dither>true</dither></banding><normals><source>Urp</source></normals></PostEffectsPreset>";
            var loaded = PresetXml.Load(new StringReader(xml), out var error);
            Assert.Null(error);
            Assert.True(loaded.sepia.enabled);

            var xmlOut = SaveToString(loaded);
            Assert.DoesNotContain("<banding>", xmlOut);
            Assert.DoesNotContain("<normals>", xmlOut);
        }
    }
}
