using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>1 つの描画位置 (EffectStage) で、旧来の OnRenderImage を順に呼び直す URP のパス</summary>
    public sealed class LegacyEffectPass : ScriptableRenderPass
    {
        private const string ProfilerTag = "PostEffects.LegacyEffectPass";

        public readonly EffectStage stage;

        /// <summary>このフレームに呼ぶコンポーネント。LegacyEffectHost が積む直前に詰める</summary>
        public readonly List<MonoBehaviour> components = new List<MonoBehaviour>();

        public readonly EnqueueTicket ticket = new EnqueueTicket();

        private const string KeepAlphaShaderAsset = "CopyColorKeepAlphaUrp";
        private static Material _keepAlphaMaterial;

        private RenderTexture _tempA;
        private RenderTexture _tempB;

        /// <summary>このフレームに URP へ頼んだ深度入力。LegacyEffectHost が積む前に SetRequestedInput で決める</summary>
        public DepthInput requestedInput { get; private set; }

        /// <summary>実機確認用。設定するとエフェクトを呼ぶ直前 (context.Submit の後) に呼ばれる</summary>
        internal static System.Action<LegacyEffectPass> debugProbe { get; set; }

        public LegacyEffectPass(EffectStage stage)
        {
            this.stage = stage;
            // スカイボックスと同じイベント値は採らない。同値のパスとの描画順が積んだ順に依存する
            renderPassEvent = stage == EffectStage.AfterOpaque
                ? RenderPassEvent.AfterRenderingSkybox + 1
                : RenderPassEvent.AfterRenderingPostProcessing;
        }

        /// <summary>このフレームの深度法線を URP の法線プリパスから作るか。SetRequestedInput で決める</summary>
        public bool useUrpNormals { get; private set; }

        /// <summary>
        /// input を記録し、要る分だけ URP に頼む。深度が要れば深度テクスチャを、
        /// 法線が要り Config の normalSource が Urp なら法線テクスチャも頼む
        /// </summary>
        public void SetRequestedInput(DepthInput input)
        {
            requestedInput = input;
            useUrpNormals = (input & DepthInput.Normals) != 0 &&
                ConfigManager.instance.config.normalSource == NormalSource.Urp;

            var passInput = ScriptableRenderPassInput.None;
            if ((input & DepthInput.Depth) != 0)
            {
                passInput |= ScriptableRenderPassInput.Depth;
            }
            // DBuffer のために毎フレーム走る法線プリパスを当てにする形は採らない。DBuffer を使わない設定・場面では法線が作られない
            if (useUrpNormals)
            {
                passInput |= ScriptableRenderPassInput.Normal;
            }
            ConfigureInput(passInput);
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (!ticket.TryConsume(renderingData.cameraData.camera.GetInstanceID(), Time.frameCount))
            {
                return;
            }
            if (components.Count == 0 && debugProbe == null && requestedInput == DepthInput.None)
            {
                return;
            }

            var renderer = renderingData.cameraData.renderer;
            var colorTarget = renderer.cameraColorTargetHandle;

            var desc = renderingData.cameraData.cameraTargetDescriptor;
            desc.msaaSamples = 1;
            desc.depthBufferBits = 0;
            ReleaseTemporaries();
            _tempA = RenderTexture.GetTemporary(desc);
            _tempB = RenderTexture.GetTemporary(desc);

            var cmd = CommandBufferPool.Get(ProfilerTag);
            try
            {
                cmd.Blit(colorTarget, _tempA);
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();
                // 各エフェクトは Graphics.Blit で即時に描くため、ここまでの記録を先に GPU へ流しておく
                context.Submit();

                debugProbe?.Invoke(this);

                var normalsReady = (requestedInput & DepthInput.Normals) == 0 ||
                    DepthNormalsSupplier.Supply(renderingData.cameraData.camera, desc, useUrpNormals);

                var src = _tempA;
                var dst = _tempB;
                var host = LegacyEffectHost.instance;
                foreach (var component in components)
                {
                    if (component == null || (!normalsReady && NeedsNormals(component)))
                    {
                        continue;
                    }

                    var entry = LegacyEffectInvoker.Get(component.GetType());
                    try
                    {
                        entry.renderImage(component, src, dst);
                    }
                    catch (System.Exception e)
                    {
                        // 入れ替えない。後続は直前に成功した結果を入力に取る
                        host.MarkFaulted(component, e);
                        continue;
                    }

                    var swap = src;
                    src = dst;
                    dst = swap;
                }

                // 4 チャンネルとも写す形は採らない。DoF などはアルファを作業用に使い (CoC)、64bit の色バッファでは
                // それが撮影画像のアルファに残ってキャラが透ける
                var keepAlpha = KeepAlphaMaterial();
                if (keepAlpha != null)
                {
                    cmd.Blit(src, colorTarget, keepAlpha);
                }
                else
                {
                    cmd.Blit(src, colorTarget);
                }
                // 即時の Graphics.Blit と cmd.Blit は描画先を変えたままにする。
                // URP は自分の記録と同じ描画先なら再設定を省くため、戻さないと後続の描画が別の RT へ向かう
                cmd.SetRenderTarget(colorTarget, renderer.cameraDepthTargetHandle);
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();
            }
            finally
            {
                CommandBufferPool.Release(cmd);
            }
        }

        /// <summary>RGB だけを書く書き戻し用の材質。シェーダーが読めなければ null</summary>
        private static Material KeepAlphaMaterial()
        {
            if (_keepAlphaMaterial == null)
            {
                var shader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, KeepAlphaShaderAsset);
                if (shader != null)
                {
                    _keepAlphaMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
                }
            }
            return _keepAlphaMaterial;
        }

        /// <summary>書き戻し用の材質を破棄する。何度呼んでもよく、次の描画で作り直す</summary>
        public static void ReleaseKeepAlphaMaterial()
        {
            if (_keepAlphaMaterial != null)
            {
                UnityEngine.Object.DestroyImmediate(_keepAlphaMaterial);
                _keepAlphaMaterial = null;
            }
        }

        private static bool NeedsNormals(MonoBehaviour component)
        {
            return component is IDepthInputConsumer consumer && !(component is INormalsOptionalConsumer) &&
                (consumer.depthInput & DepthInput.Normals) != 0;
        }

        // Execute 内で返す形は採らない。書き戻しの Blit が GPU で実行される前に、別の確保で中身が上書きされうる
        public override void OnCameraCleanup(CommandBuffer cmd)
        {
            ReleaseTemporaries();
        }

        /// <summary>一時 RT を返す。返却後は null にするので、何度呼んでも 1 回だけ返る</summary>
        public void ReleaseTemporaries()
        {
            if (_tempA != null)
            {
                RenderTexture.ReleaseTemporary(_tempA);
                _tempA = null;
            }
            if (_tempB != null)
            {
                RenderTexture.ReleaseTemporary(_tempB);
                _tempB = null;
            }
        }
    }
}
