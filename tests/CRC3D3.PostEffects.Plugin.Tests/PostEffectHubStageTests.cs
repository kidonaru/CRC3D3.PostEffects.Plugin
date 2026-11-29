using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class PostEffectHubStageTests
    {
        private sealed class FakeModel : IHubModelState
        {
            public FakeModel(HubStage stage, bool active, DepthInput depthInput, bool isDebugView = false)
            {
                this.stage = stage;
                this.active = active;
                this.depthInput = depthInput;
                this.isDebugView = isDebugView;
            }

            public HubStage stage { get; }
            public bool active { get; }
            public DepthInput depthInput { get; }
            public bool isDebugView { get; }
        }

        [Fact]
        public void HubStage_NoActiveModel_IsNotActive()
        {
            var models = new IHubModelState[]
            {
                new FakeModel(HubStage.Post, false, DepthInput.None),
                new FakeModel(HubStage.Opaque, false, DepthInput.Depth),
                new FakeModel(HubStage.Opaque, false, DepthInput.DepthNormals),
            };

            Assert.False(HubStageInput.IsActive(models, HubStage.Opaque));
            Assert.False(HubStageInput.IsActive(models, HubStage.Post));
            Assert.Equal(DepthInput.None, HubStageInput.Collect(models, HubStage.Opaque));
            Assert.Equal(DepthInput.None, HubStageInput.Collect(models, HubStage.Post));
        }

        [Fact]
        public void HubStage_ActiveModelInOtherStage_DoesNotCount()
        {
            var models = new IHubModelState[]
            {
                new FakeModel(HubStage.Post, true, DepthInput.None),
                new FakeModel(HubStage.Opaque, false, DepthInput.Depth),
            };

            Assert.False(HubStageInput.IsActive(models, HubStage.Opaque));
            Assert.True(HubStageInput.IsActive(models, HubStage.Post));
        }

        [Fact]
        public void HubStage_Collect_OrsActiveModelInputsOfThatStage()
        {
            var models = new IHubModelState[]
            {
                new FakeModel(HubStage.Opaque, true, DepthInput.Depth),
                new FakeModel(HubStage.Opaque, true, DepthInput.DepthNormals),
                new FakeModel(HubStage.Opaque, false, DepthInput.DepthNormals),
            };

            Assert.Equal(DepthInput.DepthNormals, HubStageInput.Collect(models, HubStage.Opaque));
            Assert.Equal(DepthInput.None, HubStageInput.Collect(models, HubStage.Post));
        }

        [Fact]
        public void HubStage_DebugView_IgnoresInactiveModels()
        {
            var models = new IHubModelState[]
            {
                new FakeModel(HubStage.Opaque, false, DepthInput.DepthNormals, isDebugView: true),
                new FakeModel(HubStage.Opaque, true, DepthInput.Depth, isDebugView: false),
            };

            Assert.False(HubStageInput.IsDebugView(models, HubStage.Opaque, DepthInput.DepthNormals));
        }

        [Fact]
        public void HubStage_NormalsUnavailable_SkipsOnlyNormalsModels()
        {
            var fog = new FakeModel(HubStage.Opaque, true, DepthInput.Depth);
            var rim = new FakeModel(HubStage.Opaque, true, DepthInput.DepthNormals, isDebugView: true);
            var models = new IHubModelState[] { fog, rim };

            Assert.True(HubStageInput.CanDraw(fog, HubStage.Opaque, DepthInput.Depth));
            Assert.False(HubStageInput.CanDraw(rim, HubStage.Opaque, DepthInput.Depth));
            Assert.True(HubStageInput.CanDraw(rim, HubStage.Opaque, DepthInput.DepthNormals));
            Assert.False(HubStageInput.CanDraw(fog, HubStage.Post, DepthInput.DepthNormals));
            Assert.False(HubStageInput.IsDebugView(models, HubStage.Opaque, DepthInput.Depth));
            Assert.True(HubStageInput.IsDebugView(models, HubStage.Opaque, DepthInput.DepthNormals));
        }

        [Fact]
        public void ActivationEdges_RisesOncePerActivation()
        {
            var edges = new ActivationEdges();

            Assert.True(edges.Rise(0, true));
            Assert.False(edges.Rise(0, true));
            Assert.True(edges.Rise(1, true));
            Assert.False(edges.Rise(0, false));
            Assert.True(edges.Rise(0, true));
            edges.Reset();
            Assert.True(edges.Rise(0, true));
        }

        [Fact]
        public void OverflowWarning_WarnsOncePerOverflow()
        {
            var warning = new OverflowWarning();

            Assert.False(warning.ShouldWarn(4, 4));
            Assert.True(warning.ShouldWarn(5, 4));
            Assert.False(warning.ShouldWarn(5, 4));
            Assert.False(warning.ShouldWarn(4, 4));
            Assert.True(warning.ShouldWarn(5, 4));
        }
    }
}
