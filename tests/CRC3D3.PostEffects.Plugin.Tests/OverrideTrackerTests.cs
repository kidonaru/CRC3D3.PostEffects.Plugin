using System.Collections.Generic;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class OverrideTrackerTests
    {
        private readonly Dictionary<string, bool> _values = new Dictionary<string, bool>();

        private void Apply(OverrideTracker<string, bool> tracker, string key, bool value)
        {
            tracker.Apply(key, k => _values[k], (k, v) => _values[k] = v, value);
        }

        [Fact]
        public void Prune_DropsDeadKeys_KeepsAliveOriginals()
        {
            var tracker = new OverrideTracker<string, bool>();
            _values["alive"] = false;
            _values["dead"] = false;
            Apply(tracker, "alive", true);
            Apply(tracker, "dead", true);

            tracker.Prune(key => key == "alive");

            Assert.Equal(1, tracker.count);
            RestoreAll(tracker, _ => true);
            Assert.False(_values["alive"]);
            Assert.True(_values["dead"]);
        }

        private void RestoreAll(OverrideTracker<string, bool> tracker, System.Func<string, bool> isAlive)
        {
            tracker.RestoreAll(isAlive, (key, v) => _values[key] = v);
        }

        [Fact]
        public void Apply_Twice_KeepsFirstOriginal()
        {
            var tracker = new OverrideTracker<string, bool>();
            _values["a"] = false;
            Apply(tracker, "a", true);
            Apply(tracker, "a", true);
            Assert.True(_values["a"]);

            RestoreAll(tracker, _ => true);

            Assert.False(_values["a"]);
        }

        [Fact]
        public void Apply_OriginalTrue_RestoresTrue()
        {
            var tracker = new OverrideTracker<string, bool>();
            _values["a"] = true;
            Apply(tracker, "a", true);

            RestoreAll(tracker, _ => true);

            Assert.True(_values["a"]);
        }

        [Fact]
        public void Apply_ObservedChange_UpdatesOriginal()
        {
            var tracker = new OverrideTracker<string, bool>();
            _values["a"] = true;
            Apply(tracker, "a", false);
            // 適用中に外から書き換えられた値を、新しい元の値として覚える
            _values["a"] = true;
            Apply(tracker, "a", false);
            Assert.False(_values["a"]);

            _values["a"] = false;
            RestoreAll(tracker, _ => true);

            Assert.True(_values["a"]);
        }

        [Fact]
        public void RestoreAll_SkipsDeadKeys_AndIsIdempotent()
        {
            var tracker = new OverrideTracker<string, bool>();
            _values["alive"] = false;
            _values["dead"] = false;
            Apply(tracker, "alive", true);
            Apply(tracker, "dead", true);
            Assert.Equal(2, tracker.count);

            RestoreAll(tracker, key => key == "alive");

            Assert.False(_values["alive"]);
            Assert.True(_values["dead"]);
            Assert.Equal(0, tracker.count);

            _values["alive"] = true;
            RestoreAll(tracker, _ => true);
            Assert.True(_values["alive"]);
        }
    }
}
