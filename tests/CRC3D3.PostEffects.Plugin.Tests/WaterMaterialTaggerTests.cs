using System.Collections.Generic;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class WaterMaterialTaggerTests
    {
        private sealed class FakeMaterial
        {
            public string name;
            public int renderQueue;
            public bool alive = true;
        }

        private static WaterQueueTagger<FakeMaterial> CreateTagger()
        {
            return new WaterQueueTagger<FakeMaterial>(
                m => m.name, m => m.renderQueue, (m, q) => m.renderQueue = q, m => m.alive);
        }

        [Theory]
        [InlineData("ParticleWater_Jet", 2450, true)]
        [InlineData("WATER", 2000, true)]
        [InlineData("crc_Pool_Trans_Water", 3000, false)]
        [InlineData("crc_Pool_Water", 1999, false)]
        [InlineData("crc_Pool_Water", 2500, true)]
        [InlineData("crc_Pool_Water", 2501, false)]
        [InlineData("crc_SquarePark_009", 2450, false)]
        [InlineData("x_water", WaterMaterialRule.TagQueue, false)]
        [InlineData(null, 2450, false)]
        [InlineData("", 2450, false)]
        public void IsWater_MatchesNameAndOpaqueQueue(string name, int queue, bool expected)
        {
            Assert.Equal(expected, WaterMaterialRule.IsWater(name, queue));
        }

        [Fact]
        public void Tag_MovesOnlyWaterToTagQueue_AndCountsNewOnes()
        {
            var jet = new FakeMaterial { name = "ParticleWater_Jet", renderQueue = 2450 };
            var pool = new FakeMaterial { name = "crc_Pool_Water", renderQueue = 2000 };
            var stone = new FakeMaterial { name = "crc_Stone", renderQueue = 2000 };
            var tagger = CreateTagger();

            Assert.Equal(2, tagger.Tag(new[] { jet, pool, stone }));
            Assert.Equal(WaterMaterialRule.TagQueue, jet.renderQueue);
            Assert.Equal(WaterMaterialRule.TagQueue, pool.renderQueue);
            Assert.Equal(2000, stone.renderQueue);
            Assert.Equal(2, tagger.count);

            Assert.Equal(0, tagger.Tag(new[] { jet, pool, stone }));
        }

        [Fact]
        public void Tag_EmptyOrNull_ReturnsZero()
        {
            var tagger = CreateTagger();
            Assert.Equal(0, tagger.Tag(new FakeMaterial[0]));
            Assert.Equal(0, tagger.Tag(null));
            Assert.Equal(0, tagger.count);
        }

        [Fact]
        public void RestoreAll_ReturnsEachOriginalQueue_AndIsIdempotent()
        {
            var jet = new FakeMaterial { name = "ParticleWater_Jet", renderQueue = 2450 };
            var pool = new FakeMaterial { name = "crc_Pool_Water", renderQueue = 2000 };
            var tagger = CreateTagger();
            tagger.Tag(new[] { jet, pool });

            tagger.RestoreAll();
            tagger.RestoreAll();

            Assert.Equal(2450, jet.renderQueue);
            Assert.Equal(2000, pool.renderQueue);
            Assert.Equal(0, tagger.count);
        }

        [Fact]
        public void Tag_SkipsDeadMaterials_AndDropsDeadRecords()
        {
            var dead = new FakeMaterial { name = "ParticleWater_Jet", renderQueue = 2450, alive = false };
            var jet = new FakeMaterial { name = "ParticleWater_Grain", renderQueue = 2450 };
            var tagger = CreateTagger();

            Assert.Equal(1, tagger.Tag(new[] { dead, jet }));
            Assert.Equal(2450, dead.renderQueue);

            jet.alive = false;
            tagger.Tag(new FakeMaterial[0]);
            Assert.Equal(0, tagger.count);
        }

        [Fact]
        public void ExternallyChangedQueue_IsNotRetakenNorRestored()
        {
            var jet = new FakeMaterial { name = "ParticleWater_Jet", renderQueue = 2450 };
            var tagger = CreateTagger();
            tagger.Tag(new[] { jet });

            jet.renderQueue = 2449;
            Assert.Equal(0, tagger.Tag(new[] { jet }));
            Assert.Equal(0, tagger.Tag(new[] { jet }));
            Assert.Equal(2449, jet.renderQueue);

            tagger.RestoreAll();
            Assert.Equal(2449, jet.renderQueue);
        }

        [Theory]
        [InlineData("ParticleWater_Jet (Instance)")]
        [InlineData("ParticleWater_Jet(Clone)")]
        [InlineData("ParticleWater_Jet 1")]
        public void CopyOfTaggedMaterial_IsAdoptedWithOriginalQueue_AndRestored(string copyName)
        {
            var jet = new FakeMaterial { name = "ParticleWater_Jet", renderQueue = 2450 };
            var pool = new FakeMaterial { name = "crc_Pool_Water", renderQueue = 2000 };
            var tagger = CreateTagger();
            tagger.Tag(new[] { jet, pool });

            var copy = new FakeMaterial { name = copyName, renderQueue = WaterMaterialRule.TagQueue };
            Assert.Equal(1, tagger.Tag(new[] { jet, pool, copy }));

            tagger.RestoreAll();
            Assert.Equal(2450, copy.renderQueue);
            Assert.Equal(2000, pool.renderQueue);
        }

        [Fact]
        public void CopyOfNumberedMaterial_IsAdopted()
        {
            var pool = new FakeMaterial { name = "crc_Pool_Water 1", renderQueue = 2000 };
            var tagger = CreateTagger();
            tagger.Tag(new[] { pool });

            var copy = new FakeMaterial { name = "crc_Pool_Water 1 (Instance)", renderQueue = WaterMaterialRule.TagQueue };
            Assert.Equal(1, tagger.Tag(new[] { copy }));
            tagger.RestoreAll();
            Assert.Equal(2000, copy.renderQueue);
        }

        [Fact]
        public void UnknownMaterialAtTagQueue_IsLeftAlone()
        {
            var stranger = new FakeMaterial { name = "crc_Other_Water", renderQueue = WaterMaterialRule.TagQueue };
            var tagger = CreateTagger();

            Assert.Equal(0, tagger.Tag(new[] { stranger }));
            tagger.RestoreAll();
            Assert.Equal(WaterMaterialRule.TagQueue, stranger.renderQueue);
        }

        [Fact]
        public void RestoreAll_ClearsExclusions_SoNextTagRetakes()
        {
            var jet = new FakeMaterial { name = "ParticleWater_Jet", renderQueue = 2450 };
            var tagger = CreateTagger();
            tagger.Tag(new[] { jet });
            jet.renderQueue = 2449;
            tagger.Tag(new[] { jet });

            tagger.RestoreAll();

            Assert.Equal(1, tagger.Tag(new[] { jet }));
            Assert.Equal(WaterMaterialRule.TagQueue, jet.renderQueue);
        }
    }
}
