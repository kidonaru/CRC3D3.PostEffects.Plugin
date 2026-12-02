using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// WaterMaterialRule.TagQueue に移した水の材質を、メインカメラのカリング結果から WaterMask の RT へ描く URP のパス。
    /// 深度テクスチャの後・描画ホストの不透明直後の段より前に走る (同じイベント値なので先に積むこと)
    /// </summary>
    internal sealed class WaterMaskPass : ScriptableRenderPass
    {
        private const string ProfilerTag = "PostEffects.WaterMaskPass";

        private static readonly List<ShaderTagId> WaterTags = new List<ShaderTagId>
        {
            new ShaderTagId("UniversalForward"),
            new ShaderTagId("UniversalForwardOnly"),
            new ShaderTagId("SRPDefaultUnlit"),
        };

        private static readonly RenderQueueRange TagQueueRange =
            new RenderQueueRange(WaterMaterialRule.TagQueue, WaterMaterialRule.TagQueue);

        public readonly EnqueueTicket ticket = new EnqueueTicket();

        public WaterMaskPass()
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

            var desc = renderingData.cameraData.cameraTargetDescriptor;
            RenderTexture target;
            Shader shader;
            if (!WaterMask.EnsureResources(desc.width, desc.height, out target, out shader))
            {
                return;
            }

            var renderer = renderingData.cameraData.renderer;
            var cmd = CommandBufferPool.Get(ProfilerTag);
            try
            {
                cmd.SetRenderTarget(target);
                cmd.ClearRenderTarget(false, true, Color.black);
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();

                // overrideMaterial は採らない。元の材質のテクスチャとアルファの閾値が消え、粒子の四角形ごと白くなる
                var settings = CreateDrawingSettings(WaterTags, ref renderingData, SortingCriteria.CommonOpaque);
                settings.overrideShader = shader;
                settings.overrideShaderPassIndex = 0;
                var filter = new FilteringSettings(TagQueueRange);
                context.DrawRenderers(renderingData.cullResults, ref settings, ref filter);

                // 描画先を戻さない形は採らない。URP は自分の記録と同じ描画先なら再設定を省くため、後続がマスクへ描かれる
                cmd.SetRenderTarget(renderer.cameraColorTargetHandle, renderer.cameraDepthTargetHandle);
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();

                WaterMask.MarkRendered(renderingData.cameraData.camera);
            }
            finally
            {
                CommandBufferPool.Release(cmd);
            }
        }
    }
}
