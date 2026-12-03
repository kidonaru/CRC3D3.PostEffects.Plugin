using System.Collections.Generic;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class SceneCaptureImporterTests
    {
        private static PostEffectsPreset Parse(string effects, out List<string> unresolved)
        {
            return SceneCaptureImporter.Parse("<Preset><Effects>" + effects + "</Effects></Preset>", out unresolved);
        }

        [Fact]
        public void Parse_NoEffects_ReturnsNull()
        {
            var preset = SceneCaptureImporter.Parse("<Preset><Models /></Preset>", out var unresolved);

            Assert.Null(preset);
            Assert.Empty(unresolved);
        }

        [Fact]
        public void Parse_EmptyEffects_ReturnsNull()
        {
            var preset = SceneCaptureImporter.Parse("<Preset><Effects /></Preset>", out var unresolved);

            Assert.Null(preset);
            Assert.Empty(unresolved);
        }

        [Fact]
        public void Parse_SepiaDef_EnablesOnlySepia()
        {
            var preset = Parse("<SepiaDef />", out var unresolved);

            Assert.Empty(unresolved);
            Assert.True(preset.sepia.enabled);
            Assert.False(preset.bloom.enabled);
            Assert.False(preset.paraffin.enabled);
        }

        [Fact]
        public void 取り込むとレンダースケールは無効へ戻る()
        {
            var preset = Parse("<SepiaDef />", out var unresolved);
            var settings = new EffectSettings();
            settings.renderScale.enabled = true;
            settings.renderScale.scale = 2f;

            preset.ApplyTo(settings);

            Assert.Empty(unresolved);
            Assert.False(settings.renderScale.enabled);
            Assert.Equal(new RenderScaleSetting().scale, settings.renderScale.scale);
        }

        [Fact]
        public void Parse_FieldRename_And_Vector3Split()
        {
            var preset = Parse(
                "<BloomDef><bloomThreshhold>0.5</bloomThreshhold></BloomDef>" +
                "<IsolineDef><_axis>1,2,3</_axis></IsolineDef>",
                out var unresolved);

            Assert.Empty(unresolved);
            Assert.True(preset.bloom.enabled);
            Assert.Equal(0.5f, preset.bloom.threshold);
            Assert.True(preset.isoline.enabled);
            Assert.Equal(1f, preset.isoline.axisX);
            Assert.Equal(2f, preset.isoline.axisY);
            Assert.Equal(3f, preset.isoline.axisZ);
        }

        [Fact]
        public void Parse_UnknownDefAndField_ReportedOnce()
        {
            var preset = Parse(
                "<UnknownDef><x>1</x></UnknownDef>" +
                "<BloomDef><unknownField>1</unknownField><bloomThreshhold>0.25</bloomThreshhold></BloomDef>",
                out var unresolved);

            Assert.Contains("UnknownDef", unresolved);
            Assert.Contains("BloomDef/unknownField", unresolved);
            Assert.Equal(2, unresolved.Count);
            Assert.Equal(0.25f, preset.bloom.threshold);
        }

        [Fact]
        public void Parse_BadValue_IsUnresolved()
        {
            var preset = Parse("<BloomDef><bloomThreshhold>abc</bloomThreshhold></BloomDef>", out var unresolved);

            Assert.Contains("BloomDef/bloomThreshhold", unresolved);
            Assert.Equal(new BloomSetting().threshold, preset.bloom.threshold);
        }

        [Fact]
        public void Parse_CustomConverterFailures_AreUnresolved()
        {
            var preset = Parse(
                "<BloomDef><bloomIntensity>abc</bloomIntensity><bloomThreshhold>0.5</bloomThreshhold></BloomDef>" +
                "<IsolineDef><_axis>1,x</_axis></IsolineDef>" +
                "<ColorCorrectionCurvesDef><redChannel>a,b</redChannel></ColorCorrectionCurvesDef>",
                out var unresolved);

            Assert.Contains("BloomDef/bloomIntensity", unresolved);
            Assert.Contains("IsolineDef/_axis", unresolved);
            Assert.Contains("ColorCorrectionCurvesDef/redChannel", unresolved);
            Assert.Equal(0.5f, preset.bloom.threshold);
            Assert.Equal(new BloomSetting().intensity, preset.bloom.intensity);
        }

        [Theory]
        [InlineData("NaN")]
        [InlineData("Infinity")]
        [InlineData("-Infinity")]
        public void Parse_NonFiniteFloat_IsUnresolved(string text)
        {
            var preset = Parse(
                "<BloomDef><bloomThreshhold>" + text + "</bloomThreshhold>" +
                "<bloomIntensity>" + text + "</bloomIntensity><bloomBlurIterations>3</bloomBlurIterations></BloomDef>" +
                "<IsolineDef><_axis>1," + text + ",3</_axis></IsolineDef>",
                out var unresolved);

            Assert.Contains("BloomDef/bloomThreshhold", unresolved);
            Assert.Contains("BloomDef/bloomIntensity", unresolved);
            Assert.Contains("IsolineDef/_axis", unresolved);
            Assert.Equal(new BloomSetting().threshold, preset.bloom.threshold);
            Assert.Equal(new BloomSetting().intensity, preset.bloom.intensity);
            Assert.Equal(new IsolineSetting().axisY, preset.isoline.axisY);
        }

        [Theory]
        [InlineData("-1")]
        [InlineData("2")]
        [InlineData("999")]
        public void Parse_OutOfRangeEnumInt_IsUnresolved(string text)
        {
            var preset = Parse(
                "<BloomDef><quality>" + text + "</quality></BloomDef>" +
                "<DepthOfFieldDef><blurType>" + text + "</blurType></DepthOfFieldDef>",
                out var unresolved);

            Assert.Contains("BloomDef/quality", unresolved);
            Assert.Contains("DepthOfFieldDef/blurType", unresolved);
            Assert.Equal(new BloomSetting().highQuality, preset.bloom.highQuality);
            Assert.Equal(new DepthOfFieldSetting().useDX11Bokeh, preset.depthOfField.useDX11Bokeh);
        }
    }
}
