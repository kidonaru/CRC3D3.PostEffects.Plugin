using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// キャラ (CharacterMask.characterLayerMask) を白、それ以外を黒にしたマスクを、メインカメラのカリング結果から描く URP のパス。
    /// 遮蔽物を含めるフレームは、カメラの深度テクスチャより奥にあるキャラの画素を捨てる。
    /// 深度テクスチャの後・描画ホストの不透明直後の段より前に走り (同じイベント値なので先に積むこと)、描いたマスクは CharacterMask.texture で読める
    /// </summary>
    internal sealed class CharacterMaskPass : ScriptableRenderPass
    {
        private const string ProfilerTag = "PostEffects.CharacterMaskPass";

        private const int PlainPass = 0;
        private const int DepthTestedPass = 1;

        // 輪郭・影・深度のパスを含める形は採らない。輪郭の分だけマスクが太り、同じ物を複数回描く
        private static readonly List<ShaderTagId> CharacterTags = new List<ShaderTagId>
        {
            new ShaderTagId("UniversalForward"),
        };

        /// <summary>最後にマスクを描いた Time.frameCount (実機確認用)</summary>
        internal static int lastExecutedFrame = -1;

        private bool _includeOccluders;

        public readonly EnqueueTicket ticket = new EnqueueTicket();

        public CharacterMaskPass()
        {
            // スカイボックスと同じイベント値は採らない。深度プリパスが無い構成では URP の CopyDepth がこの値で走り、
            // 先に積んだこのパスが深度テクスチャのできる前に実行される
            renderPassEvent = RenderPassEvent.AfterRenderingSkybox + 1;
        }

        /// <summary>
        /// このフレームに背景に隠れたキャラの画素をマスクから外すかを決め、要る分だけ URP に深度テクスチャを頼む。
        /// 積まないフレームも含めて毎フレーム呼ぶこと (前のフレームの申告が残らないように)
        /// </summary>
        public void SetIncludeOccluders(bool includeOccluders)
        {
            _includeOccluders = includeOccluders;
            ConfigureInput(includeOccluders ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None);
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
            if (!CharacterMask.EnsureResources(desc.width, desc.height, out target, out white))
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
                // 遮蔽物をマスクの深度へ描き直す形は採らない。場面の不透明物を毎フレームもう一度描くことになる
                var whiteSettings = CreateDrawingSettings(CharacterTags, ref renderingData, SortingCriteria.CommonOpaque);
                whiteSettings.overrideMaterial = white;
                whiteSettings.overrideMaterialPassIndex = _includeOccluders ? DepthTestedPass : PlainPass;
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
