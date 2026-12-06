using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    /// <summary>
    /// ゲームのブルームの無効化で、既知の Volume の一覧と GameEffectSuppressor を組み合わせたときに、
    /// どの Bloom が止まり、どれが元へ戻るか
    /// </summary>
    public class KnownVolumesTests
    {
        private const int BloomItem = 0;

        private readonly List<string> _known = new List<string>();
        private readonly List<string> _registered = new List<string>();
        private readonly Dictionary<string, string> _profileBloom = new Dictionary<string, string>();
        private readonly Dictionary<string, bool> _active = new Dictionary<string, bool>();
        private readonly HashSet<string> _dead = new HashSet<string>();
        private readonly GameEffectSuppressor<string> _suppressor = new GameEffectSuppressor<string>();

        private bool IsAlive(string target)
        {
            return !_dead.Contains(target);
        }

        private void AddVolume(string volume, string bloom, bool registered)
        {
            _profileBloom[volume] = bloom;
            _active[bloom] = true;
            if (registered)
            {
                _registered.Add(volume);
            }
        }

        private void FullScan(params string[] sceneVolumes)
        {
            _known.Clear();
            _known.AddRange(sceneVolumes);
            Sync(true);
        }

        private void PeriodicRefresh()
        {
            KnownVolumes.Merge(_known, _registered, IsAlive);
            Sync(true);
        }

        private void Sync(bool suppress)
        {
            var targets = _known.Select(v => _profileBloom[v]).Distinct().ToList();
            _suppressor.Sync(BloomItem, suppress, targets, k => _active[k], (k, v) => _active[k] = v, IsAlive);
        }

        [Fact]
        public void Merge_DropsDestroyedAndAddsUnknownRegistered_WithoutDuplicates()
        {
            var known = new List<string> { "alive", "destroyed", "both" };
            _dead.Add("destroyed");
            _dead.Add("registeredButDestroyed");

            KnownVolumes.Merge(known, new[] { "both", "new", "registeredButDestroyed" }, IsAlive);

            Assert.Equal(new[] { "alive", "both", "new" }, known.OrderBy(v => v));
        }

        [Fact]
        public void DeactivatedVolume_StaysSuppressed()
        {
            AddVolume("v1", "b1", registered: true);
            FullScan("v1");
            Assert.False(_active["b1"]);

            _registered.Remove("v1");
            PeriodicRefresh();

            Assert.False(_active["b1"]);
        }

        [Fact]
        public void VolumeInactiveAtFullScan_IsSuppressedAndKeptAfterEnableAndDisable()
        {
            AddVolume("v1", "b1", registered: false);
            FullScan("v1");
            Assert.False(_active["b1"]);

            _registered.Add("v1");
            PeriodicRefresh();
            _registered.Remove("v1");
            PeriodicRefresh();

            Assert.False(_active["b1"]);
        }

        [Fact]
        public void VolumeEnabledAfterFullScan_IsSuppressedOnPeriodicRefresh()
        {
            FullScan();
            AddVolume("v2", "b2", registered: true);
            Assert.True(_active["b2"]);

            PeriodicRefresh();

            Assert.False(_active["b2"]);
        }

        [Fact]
        public void ProfileSwap_RestoresPreviousBloomAndSuppressesNewOne()
        {
            AddVolume("v1", "b1", registered: true);
            FullScan("v1");
            _profileBloom["v1"] = "b2";
            _active["b2"] = true;

            PeriodicRefresh();

            Assert.True(_active["b1"]);
            Assert.False(_active["b2"]);
        }

        [Fact]
        public void DestroyedVolume_RestoresItsBloom()
        {
            AddVolume("v1", "b1", registered: true);
            AddVolume("v2", "b2", registered: true);
            FullScan("v1", "v2");
            _dead.Add("v1");
            _registered.Remove("v1");

            PeriodicRefresh();

            Assert.True(_active["b1"]);
            Assert.False(_active["b2"]);
        }

        [Fact]
        public void ItemReleased_RestoresAllBlooms()
        {
            AddVolume("v1", "b1", registered: true);
            AddVolume("v2", "b2", registered: false);
            FullScan("v1", "v2");

            Sync(false);

            Assert.True(_active["b1"]);
            Assert.True(_active["b2"]);
        }

        [Fact]
        public void RestoreAll_RestoresAllBlooms()
        {
            AddVolume("v1", "b1", registered: true);
            AddVolume("v2", "b2", registered: false);
            FullScan("v1", "v2");

            _suppressor.RestoreAll((k, v) => _active[k] = v, IsAlive);

            Assert.True(_active["b1"]);
            Assert.True(_active["b2"]);
        }
    }
}
