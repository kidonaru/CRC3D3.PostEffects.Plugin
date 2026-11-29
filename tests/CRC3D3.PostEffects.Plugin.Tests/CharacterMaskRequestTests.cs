using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class CharacterMaskRequestTests
    {
        [Fact]
        public void MaskRequest_NotRequestedThisFrame_IsNotRequested()
        {
            var request = new CharacterMaskRequest();
            request.Request(1, 10, false);

            Assert.True(request.IsRequested(1, 10));
            Assert.False(request.IsRequested(1, 11));
        }

        [Fact]
        public void MaskRequest_SameFrame_OrsIncludeOccluders()
        {
            var request = new CharacterMaskRequest();
            request.Request(1, 10, false);
            request.Request(1, 10, true);

            Assert.True(request.IsRequested(1, 10));
            Assert.True(request.IncludeOccluders(1, 10));

            request.Request(1, 11, false);
            Assert.False(request.IncludeOccluders(1, 11));
        }

        [Fact]
        public void MaskRequest_OtherCamera_IsIgnored()
        {
            var request = new CharacterMaskRequest();
            request.Request(1, 10, true);

            Assert.False(request.IsRequested(2, 10));
            Assert.False(request.IncludeOccluders(2, 10));
        }

        [Fact]
        public void MaskRequest_ShouldRelease_SecondFrameAfterLastRequest()
        {
            var request = new CharacterMaskRequest();
            Assert.True(request.ShouldRelease(0));

            request.Request(1, 10, false);
            Assert.False(request.ShouldRelease(10));
            Assert.False(request.ShouldRelease(11));
            Assert.True(request.ShouldRelease(12));
        }
    }
}
