using UnityEngine;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class BloomEffectFormatTests
    {
        [Theory]
        [InlineData(RenderTextureFormat.ARGBHalf, true, RenderTextureFormat.ARGB64)]
        [InlineData(RenderTextureFormat.ARGBHalf, false, RenderTextureFormat.Default)]
        [InlineData(RenderTextureFormat.RGB111110Float, true, RenderTextureFormat.Default)]
        [InlineData(RenderTextureFormat.ARGB32, true, RenderTextureFormat.Default)]
        public void LDRの作業バッファは入力がARGBHalfかつARGB64が使えるときだけARGB64になる(
            RenderTextureFormat source, bool argb64Supported, RenderTextureFormat expected)
        {
            Assert.Equal(expected, BloomEffect.LdrWorkFormat(source, argb64Supported));
        }
    }
}
