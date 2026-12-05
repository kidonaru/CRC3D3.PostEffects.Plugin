using UnityEngine;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class BloomEffectStoredRangeTests
    {
        [Theory]
        [InlineData(RenderTextureFormat.ARGBHalf)]
        [InlineData(RenderTextureFormat.ARGBFloat)]
        public void 符号つきの浮動小数の形式は負の値も1を超える値も保つ(RenderTextureFormat format)
        {
            var range = BloomEffect.StoredRange(format);

            Assert.True(range.x < -60000f);
            Assert.True(range.y > 60000f);
        }

        [Fact]
        public void 符号なしの浮動小数の形式は負の値だけを切り詰める()
        {
            var range = BloomEffect.StoredRange(RenderTextureFormat.RGB111110Float);

            Assert.Equal(0f, range.x);
            Assert.True(range.y > 60000f);
        }

        [Theory]
        [InlineData(RenderTextureFormat.ARGB32)]
        [InlineData(RenderTextureFormat.Default)]
        [InlineData(RenderTextureFormat.ARGB64)]
        public void 整数の形式は0から1に切り詰める(RenderTextureFormat format)
        {
            Assert.Equal(new Vector2(0f, 1f), BloomEffect.StoredRange(format));
        }
    }
}
