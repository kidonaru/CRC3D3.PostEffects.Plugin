using System;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class DepthInputPlannerTests
    {
        private static readonly Func<DepthInput, DepthInput> Self = x => x;

        [Fact]
        public void Collect_NoConsumers_ReturnsNone()
        {
            Assert.Equal(DepthInput.None, DepthInputPlanner.Collect(new[] { DepthInput.None, DepthInput.None }, Self));
            Assert.Equal(DepthInput.None, DepthInputPlanner.Collect(Array.Empty<DepthInput>(), Self));
        }

        [Fact]
        public void Collect_DepthAndNormals_ReturnsUnion()
        {
            var inputs = new[] { DepthInput.Depth, DepthInput.None, DepthInput.DepthNormals };
            Assert.Equal(DepthInput.DepthNormals, DepthInputPlanner.Collect(inputs, Self));
        }

        [Fact]
        public void Collect_NormalsOnly_AddsDepth()
        {
            Assert.Equal(DepthInput.DepthNormals, DepthInputPlanner.Collect(new[] { DepthInput.Normals }, Self));
        }
    }
}
