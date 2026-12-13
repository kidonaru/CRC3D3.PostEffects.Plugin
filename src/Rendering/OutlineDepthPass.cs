using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    internal sealed class OutlineDepthPass : ScriptableRenderPass
    {
        private static readonly int CameraDepth = Shader.PropertyToID("_CameraDepthTexture");
        private static readonly ShaderTagId Outline = new ShaderTagId("Outline");

        public readonly EnqueueTicket ticket = new EnqueueTicket();

        public OutlineDepthPass()
        {
            renderPassEvent = RenderPassEvent.AfterRenderingSkybox + 1;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (!ticket.TryConsume(renderingData.cameraData.camera.GetInstanceID(), Time.frameCount))
            {
                return;
            }

            // プリパスの深度には不透明物の後に描く輪郭がない。カラー形式の深度コピーには既に含まれる。
            var depth = Shader.GetGlobalTexture(CameraDepth) as RenderTexture;
            if (depth == null || depth.format != RenderTextureFormat.Depth)
            {
                return;
            }

            var renderer = renderingData.cameraData.renderer;
            var drawing = CreateDrawingSettings(Outline, ref renderingData, renderingData.cameraData.defaultOpaqueSortFlags);
            var filter = new FilteringSettings(RenderQueueRange.opaque, -1, OutlineRenderObjectsFeature.k_OutlineBit);
            var cmd = CommandBufferPool.Get("PostEffects.OutlineDepthPass");
            try
            {
                cmd.SetRenderTarget(depth);
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();
                context.DrawRenderers(renderingData.cullResults, ref drawing, ref filter);
            }
            finally
            {
                cmd.SetRenderTarget(renderer.cameraColorTargetHandle, renderer.cameraDepthTargetHandle);
                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }
        }
    }
}
