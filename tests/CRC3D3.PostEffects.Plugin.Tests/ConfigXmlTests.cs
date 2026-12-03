using System.IO;
using COM3D2.MotionTimelineEditor;
using CRC3D3.PostEffects.Plugin;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class ConfigXmlTests
    {
        [Fact]
        public void SaveThenLoad_RoundTripsFlagAndKeyBind()
        {
            var config = new Config { pluginEnabled = false };
            config.keyBinds[KeyBindType.PluginToggle] = new KeyBind("Ctrl+Shift+F5");
            var sw = new StringWriter();
            ConfigXml.Save(config, sw);
            var loaded = ConfigXml.Load(new StringReader(sw.ToString()), out var error);
            Assert.Null(error);
            Assert.False(loaded.pluginEnabled);
            Assert.Equal("Ctrl+Shift+F5", loaded.GetKeyName(KeyBindType.PluginToggle));
        }

        [Fact]
        public void Load_BrokenXml_FallsBackToDefault()
        {
            var loaded = ConfigXml.Load(new StringReader("<Config><pluginEnabled>tr"), out var error);
            Assert.NotNull(error);
            Assert.True(loaded.pluginEnabled);
        }

        [Fact]
        public void Load_UnknownElements_AreIgnored()
        {
            // 参照元にあって CRC 版に無い項目 (sceneCaptureCompat) があっても、他の項目は読める
            var xml = "<?xml version=\"1.0\"?><Config><sceneCaptureCompat>true</sceneCaptureCompat><pluginEnabled>false</pluginEnabled></Config>";
            var loaded = ConfigXml.Load(new StringReader(xml), out var error);
            Assert.Null(error);
            Assert.False(loaded.pluginEnabled);
        }

        [Theory]
        [InlineData("<keyBind><key>PluginToggle</key></keyBind>")]
        [InlineData("<keyBind><key>PluginToggle</key><value>NoSuchKey</value></keyBind>")]
        public void Load_MissingOrBrokenKeyBindValue_KeepsDefaultKey(string keyBindXml)
        {
            // 唯一のウィンドウ起動キーなので、値が欠けた・読めないときは既定の Alt+P を残す
            var xml = "<?xml version=\"1.0\"?><Config>" + keyBindXml + "</Config>";
            var loaded = ConfigXml.Load(new StringReader(xml), out var error);
            Assert.Null(error);
            Assert.Equal("Alt+P", loaded.GetKeyName(KeyBindType.PluginToggle));
        }

        [Fact]
        public void Load_EmptyKeyBindValue_UnbindsKey()
        {
            // 空文字はキーを割り当てないという明示の指定として扱う
            var xml = "<?xml version=\"1.0\"?><Config><keyBind><key>PluginToggle</key><value></value></keyBind></Config>";
            var loaded = ConfigXml.Load(new StringReader(xml), out var error);
            Assert.Null(error);
            Assert.Equal("", loaded.GetKeyName(KeyBindType.PluginToggle));
        }

        [Fact]
        public void Load_MissingElements_KeepDefaults()
        {
            var loaded = ConfigXml.Load(new StringReader("<?xml version=\"1.0\"?><Config />"), out var error);
            Assert.Null(error);
            Assert.True(loaded.pluginEnabled);
            Assert.Equal("Alt+P", loaded.GetKeyName(KeyBindType.PluginToggle));
            Assert.Equal(Config.DefaultStartupPresetName, loaded.startupPresetName);
            Assert.Equal(NormalSource.Urp, loaded.normalSource);
        }

        [Fact]
        public void SaveThenLoad_RoundTripsDepthNormalSource()
        {
            var config = new Config { normalSource = NormalSource.Depth };
            var sw = new StringWriter();
            ConfigXml.Save(config, sw);
            Assert.Contains("<normalSource>Depth</normalSource>", sw.ToString());
            var loaded = ConfigXml.Load(new StringReader(sw.ToString()), out var error);
            Assert.Null(error);
            Assert.Equal(NormalSource.Depth, loaded.normalSource);
        }
    }
}
