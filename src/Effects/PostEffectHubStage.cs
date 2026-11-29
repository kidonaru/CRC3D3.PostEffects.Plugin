using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// PostEffectHub を描画ホストの段に載せるコンポーネントの共通部。
    /// 有効/無効は Hub の Refresh が決める。Hub は描画のたびに同じ GameObject から引く
    /// </summary>
    public abstract class PostEffectHubStageBase : MonoBehaviour, INormalsOptionalConsumer
    {
        protected abstract HubStage stage { get; }

        public DepthInput depthInput
        {
            get
            {
                var hub = GetComponent<PostEffectHub>();
                return hub != null ? hub.GetDepthInput(stage) : DepthInput.None;
            }
        }

        private void OnPreCull()
        {
            var hub = GetComponent<PostEffectHub>();
            if (hub != null)
            {
                hub.OnPreCullFromStage();
            }
        }

        protected void RenderStage(RenderTexture source, RenderTexture destination)
        {
            var hub = GetComponent<PostEffectHub>();
            if (hub == null)
            {
                Graphics.Blit(source, destination);
                return;
            }
            hub.Render(stage, source, destination);
        }
    }

    /// <summary>不透明物の直後に Hub の Opaque 段のモデルを掛ける</summary>
    public sealed class PostEffectHubOpaqueStage : PostEffectHubStageBase
    {
        protected override HubStage stage => HubStage.Opaque;

        [ImageEffectOpaque]
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            RenderStage(source, destination);
        }
    }

    /// <summary>後処理の段で Hub の Post 段のモデルを掛ける</summary>
    public sealed class PostEffectHubPostStage : PostEffectHubStageBase
    {
        protected override HubStage stage => HubStage.Post;

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            RenderStage(source, destination);
        }
    }
}
