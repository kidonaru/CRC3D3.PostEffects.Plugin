using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// キャラ (CharacterMask.characterLayerMask) を白、それ以外を黒にしたマスクを、メインカメラのカリング結果から描く URP のパス。
    /// 描画ホストの不透明直後の段より前に走り、描いたマスクは CharacterMask.texture で読める
    /// </summary>
    internal sealed class CharacterMaskPass : ScriptableRenderPass
    {
        private const string ProfilerTag = "PostEffects.CharacterMaskPass";

        // 輪郭・影・深度のパスを含める形は採らない。輪郭の分だけマスクが太り、同じ物を複数回描く
        private static readonly List<ShaderTagId> CharacterTags = new List<ShaderTagId>
        {
            new ShaderTagId("UniversalForward"),
        };

        private static readonly List<ShaderTagId> OccluderTags = new List<ShaderTagId>
        {
            new ShaderTagId("UniversalForward"),
            new ShaderTagId("UniversalForwardOnly"),
            new ShaderTagId("SRPDefaultUnlit"),
        };

        /// <summary>最後にマスクを描いた Time.frameCount (実機確認用)</summary>
        internal static int lastExecutedFrame = -1;

        /// <summary>このフレームに遮蔽物の深度を先に描くか。LegacyEffectHost が積む前に決める</summary>
        public bool includeOccluders;

        public readonly EnqueueTicket ticket = new EnqueueTicket();

        public CharacterMaskPass()
        {
            renderPassEvent = RenderPassEvent.AfterRenderingSkybox;
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (!ticket.TryConsume(renderingData.cameraData.camera.GetInstanceID(), Time.frameCount))
            {
                return;
            }

            var desc = renderingData.cameraData.cameraTargetDescriptor;
            RenderTexture target;
            Material white;
            Material occluder;
            if (!CharacterMask.EnsureResources(desc.width, desc.height, out target, out white, out occluder))
            {
                return;
            }

            var renderer = renderingData.cameraData.renderer;
            var cmd = CommandBufferPool.Get(ProfilerTag);
            try
            {
                cmd.SetRenderTarget(target);
                cmd.ClearRenderTarget(true, true, Color.black, 1f);
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();

                var characterMask = CharacterMask.characterLayerMask;
                if (includeOccluders)
                {
                    var occluderSettings = CreateDrawingSettings(OccluderTags, ref renderingData, SortingCriteria.CommonOpaque);
                    occluderSettings.overrideMaterial = occluder;
                    occluderSettings.overrideMaterialPassIndex = 0;
                    var occluderFilter = new FilteringSettings(RenderQueueRange.opaque, ~characterMask);
                    context.DrawRenderers(renderingData.cullResults, ref occluderSettings, ref occluderFilter);
                }

                var whiteSettings = CreateDrawingSettings(CharacterTags, ref renderingData, SortingCriteria.CommonOpaque);
                whiteSettings.overrideMaterial = white;
                whiteSettings.overrideMaterialPassIndex = 0;
                var whiteFilter = new FilteringSettings(RenderQueueRange.all, characterMask);
                context.DrawRenderers(renderingData.cullResults, ref whiteSettings, ref whiteFilter);

                // 半透明まで含める形は採らない。renderingLayerMask が全ビットの背景パーティクルまで白くなる
                var mobFilter = new FilteringSettings(RenderQueueRange.opaque, ~characterMask,
                    CharacterMask.characterRenderingLayer);
                context.DrawRenderers(renderingData.cullResults, ref whiteSettings, ref mobFilter);

                // 描画先を戻さない形は採らない。URP は自分の記録と同じ描画先なら再設定を省くため、後続がマスクへ描かれる
                cmd.SetRenderTarget(renderer.cameraColorTargetHandle, renderer.cameraDepthTargetHandle);
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();

                CharacterMask.MarkRendered(renderingData.cameraData.camera);
                lastExecutedFrame = Time.frameCount;
            }
            finally
            {
                CommandBufferPool.Release(cmd);
            }
        }
    }
}
