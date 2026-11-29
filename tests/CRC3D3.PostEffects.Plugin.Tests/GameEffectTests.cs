using System.Collections.Generic;
using System.IO;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class GameEffectTests
    {
        private readonly Dictionary<string, bool> _values = new Dictionary<string, bool>();
        private readonly HashSet<string> _dead = new HashSet<string>();

        private void Sync(GameEffectSuppressor<string> suppressor, int item, bool suppress, params string[] targets)
        {
            suppressor.Sync(item, suppress, targets, k => _values[k], (k, v) => _values[k] = v, k => !_dead.Contains(k));
        }

        [Theory]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, false)]
        public void ShouldSuppress_RequiresControllerAndItem(bool controllerEnabled, bool itemDisabled, bool expected)
        {
            Assert.Equal(expected, GameEffectPolicy.ShouldSuppress(controllerEnabled, itemDisabled));
        }

        [Fact]
        public void GameEffect_MissingNewFields_DefaultToFalse()
        {
            var xml = "<?xml version=\"1.0\"?><PostEffectsPreset><gameEffect><enabled>true</enabled></gameEffect></PostEffectsPreset>";
            var loaded = PresetXml.Load(new StringReader(xml), out var error);

            Assert.Null(error);
            Assert.True(loaded.gameEffect.enabled);
            Assert.False(loaded.gameEffect.sepiaDisabled);
            Assert.False(loaded.gameEffect.monochromeDisabled);
            Assert.False(loaded.gameEffect.noiseDisabled);
            Assert.False(loaded.gameEffect.blurDisabled);
            Assert.False(loaded.gameEffect.hueSaturationDisabled);
        }

        [Fact]
        public void GameEffect_RoundTrip()
        {
            var preset = new PostEffectsPreset();
            preset.gameEffect.enabled = true;
            preset.gameEffect.sepiaDisabled = true;
            preset.gameEffect.monochromeDisabled = true;
            preset.gameEffect.noiseDisabled = true;
            preset.gameEffect.blurDisabled = true;
            preset.gameEffect.hueSaturationDisabled = true;

            var sw = new StringWriter();
            PresetXml.Save(preset, sw);
            var loaded = PresetXml.Load(new StringReader(sw.ToString()), out var error);

            Assert.Null(error);
            Assert.True(loaded.gameEffect.enabled);
            Assert.True(loaded.gameEffect.sepiaDisabled);
            Assert.True(loaded.gameEffect.monochromeDisabled);
            Assert.True(loaded.gameEffect.noiseDisabled);
            Assert.True(loaded.gameEffect.blurDisabled);
            Assert.True(loaded.gameEffect.hueSaturationDisabled);
        }

        [Fact]
        public void Suppressor_RestoresOnlyReleasedItem()
        {
            var suppressor = new GameEffectSuppressor<string>();
            _values["a"] = true;
            _values["b"] = true;
            Sync(suppressor, 0, true, "a");
            Sync(suppressor, 1, true, "b");
            Assert.False(_values["a"]);
            Assert.False(_values["b"]);

            Sync(suppressor, 1, false, "b");

            Assert.False(_values["a"]);
            Assert.True(_values["b"]);
            Assert.Equal(1, suppressor.CountSuppressed(0));
            Assert.Equal(0, suppressor.CountSuppressed(1));
        }

        [Fact]
        public void Suppressor_TargetLeftOutOfSet_IsRestoredOrDropped()
        {
            var suppressor = new GameEffectSuppressor<string>();
            _values["a"] = true;
            _values["b"] = true;
            _values["c"] = true;
            Sync(suppressor, 0, true, "a", "b", "c");
            _dead.Add("c");

            Sync(suppressor, 0, true, "a");

            Assert.False(_values["a"]);
            Assert.True(_values["b"]);
            Assert.False(_values["c"]);
            Assert.Equal(1, suppressor.CountSuppressed(0));
        }

        [Fact]
        public void Suppressor_SameValueWriteByGame_IsNotDetected()
        {
            var suppressor = new GameEffectSuppressor<string>();
            _values["a"] = true;
            Sync(suppressor, 0, true, "a");
            // 止めている間にゲームが同じ false を書いても区別できない (既知の制約)
            _values["a"] = false;
            Sync(suppressor, 0, true, "a");
            Sync(suppressor, 0, false, "a");
            Assert.True(_values["a"]);

            _values["b"] = false;
            Sync(suppressor, 0, true, "b");
            // 止めている間にゲームが true を書いたのは観測でき、止め直したうえで解除時に true へ戻す
            _values["b"] = true;
            Sync(suppressor, 0, true, "b");
            Assert.False(_values["b"]);
            Sync(suppressor, 0, false, "b");
            Assert.True(_values["b"]);
        }
    }
}
