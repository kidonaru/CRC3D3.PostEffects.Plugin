using System;
using System.Collections.Generic;
using System.Reflection;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// URP が呼ばなくなった OnPreCull / OnPreRender をカメラ描画の開始時に呼び、OnRenderImage は段階別の LegacyEffectPass で呼び直す。
    /// 有効なエフェクトがあるフレームだけパスを積み、描画中に例外を投げたコンポーネントは故障として飛ばす
    /// </summary>
    public sealed class LegacyEffectHost
    {
        public static LegacyEffectHost instance { get; } = new LegacyEffectHost();

        private readonly LegacyEffectPass _opaquePass = new LegacyEffectPass(EffectStage.AfterOpaque);
        private readonly LegacyEffectPass _postPass = new LegacyEffectPass(EffectStage.AfterPostProcess);
        private readonly OutlineDepthPass _outlineDepthPass = new OutlineDepthPass();
        private readonly CharacterMaskPass _maskPass = new CharacterMaskPass();
        private readonly WaterMaskPass _waterMaskPass = new WaterMaskPass();

        private readonly List<MonoBehaviour> _cameraComponents = new List<MonoBehaviour>();
        private readonly HashSet<Component> _faulted = new HashSet<Component>();
        private readonly Assembly _assembly = typeof(LegacyEffectHost).Assembly;

        private static readonly Func<MonoBehaviour, Type> TypeOf = c => c.GetType();
        private static readonly Func<MonoBehaviour, bool> IsEnabled = c => c != null && c.isActiveAndEnabled;
        private readonly Func<MonoBehaviour, bool> _isFaulted;

        private bool _installed = false;

        /// <summary>最後にパスを積んだ Time.frameCount (実機確認用)</summary>
        internal int lastEnqueuedFrame = -1;

        /// <summary>実機確認用。有効なエフェクトの申告に足す深度入力。None 以外ならその段のパスをエフェクトが無くても積む</summary>
        internal DepthInput debugForceOpaqueInput = DepthInput.None;
        internal DepthInput debugForcePostInput = DepthInput.None;

        private static readonly Func<MonoBehaviour, DepthInput> InputOf =
            c => c is IDepthInputConsumer consumer ? consumer.depthInput : DepthInput.None;

        private LegacyEffectHost()
        {
            _isFaulted = IsFaulted;
        }

        /// <summary>beginCameraRendering を購読する。二重に呼んでも 1 回だけ購読する</summary>
        public void Install()
        {
            if (_installed)
            {
                return;
            }
            RenderPipelineManager.beginContextRendering += OnBeginContextRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            _installed = true;
        }

        // 起動時の 1 回だけ購読する案は採らない。後から購読したゲームの鏡 (Mirror_2DandOculus) が、
        // 同じ beginCameraRendering の中で同じレンダラーを RenderSingleCamera で回し、積んだパスを先に消費する。
        // メインカメラの描画には何も残らず、鏡が有効な間はエフェクトが全部効かない
        private void OnBeginContextRendering(ScriptableRenderContext context, List<Camera> cameras)
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        /// <summary>購読を解除し、一時 RT を返し、故障の記録を消す</summary>
        public void Uninstall()
        {
            if (_installed)
            {
                RenderPipelineManager.beginContextRendering -= OnBeginContextRendering;
                RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
                _installed = false;
            }
            _opaquePass.ReleaseTemporaries();
            _postPass.ReleaseTemporaries();
            LegacyEffectPass.ReleaseKeepAlphaMaterial();
            ResetRequestedInputs();
            DepthNormalsSupplier.ReleaseAll();
            DepthCopy.Release();
            WaterMask.Release();
            _opaquePass.components.Clear();
            _postPass.components.Clear();
            _faulted.Clear();
        }

        public bool IsFaulted(Component component)
        {
            return component != null && _faulted.Contains(component);
        }

        /// <summary>component を故障として記録し、以後の描画から外す。エラーログは初回だけ出す</summary>
        public void MarkFaulted(Component component, Exception e)
        {
            if (component == null || !_faulted.Add(component))
            {
                return;
            }
            MTEUtils.LogException(e);
            MTEUtils.LogError("エフェクトの描画で例外が出たため、OFF→ON するまで飛ばします: {0}", component.GetType().Name);
        }

        public void ClearFault(Component component)
        {
            if (component != null)
            {
                _faulted.Remove(component);
            }
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            try
            {
                // LateUpdate から呼ぶ形は採らない。pluginEnabled=false で LateUpdate が止まると、水の材質のキューが戻らない
                WaterMask.Tick();
                Prepare(camera);
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private void ResetRequestedInputs()
        {
            _opaquePass.SetRequestedInput(DepthInput.None);
            _postPass.SetRequestedInput(DepthInput.None);
            _maskPass.SetIncludeOccluders(false);
        }

        private void Prepare(Camera camera)
        {
            // 早期 return の後で解除する形は採らない。エフェクトが無いフレームに前回の深度要求と深度法線が残る
            ResetRequestedInputs();
            DepthNormalsSupplier.Release();

            var forced = debugForceOpaqueInput != DepthInput.None || debugForcePostInput != DepthInput.None;
            var manager = PostEffectManager.instance;
            if (!manager.isApplying || (!HasEnabledController(manager) && !forced))
            {
                return;
            }

            var mainCamera = GameMain.MainCamera;
            if (mainCamera == null || camera != mainCamera.camera)
            {
                return;
            }

            camera.GetComponents(_cameraComponents);
            EffectChainPlanner.Plan(_cameraComponents, EffectStage.AfterOpaque, TypeOf, IsEnabled, _isFaulted, _assembly, _opaquePass.components);
            EffectChainPlanner.Plan(_cameraComponents, EffectStage.AfterPostProcess, TypeOf, IsEnabled, _isFaulted, _assembly, _postPass.components);
            _cameraComponents.Clear();

            var enqueueOpaque = _opaquePass.components.Count > 0 || debugForceOpaqueInput != DepthInput.None;
            var enqueuePost = _postPass.components.Count > 0 || debugForcePostInput != DepthInput.None;
            if (!enqueueOpaque && !enqueuePost)
            {
                return;
            }

            _opaquePass.SetRequestedInput(DepthInputPlanner.Collect(_opaquePass.components, InputOf) | Normalize(debugForceOpaqueInput));
            _postPass.SetRequestedInput(DepthInputPlanner.Collect(_postPass.components, InputOf) | Normalize(debugForcePostInput));

            CallHooks(isPreCull: true);
            CallHooks(isPreCull: false);

            var renderer = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
            var enqueued = false;
            if ((_opaquePass.requestedInput | _postPass.requestedInput) != DepthInput.None)
            {
                Enqueue(renderer, _outlineDepthPass, _outlineDepthPass.ticket, camera);
            }
            if (CharacterMask.IsRequested(camera))
            {
                _maskPass.SetIncludeOccluders(CharacterMask.IncludeOccluders(camera));
                Enqueue(renderer, _maskPass, _maskPass.ticket, camera);
                enqueued = true;
            }
            if (enqueueOpaque && WaterMask.IsRequested(camera))
            {
                Enqueue(renderer, _waterMaskPass, _waterMaskPass.ticket, camera);
                enqueued = true;
            }
            if (enqueueOpaque)
            {
                Enqueue(renderer, _opaquePass, _opaquePass.ticket, camera);
                enqueued = true;
            }
            if (enqueuePost)
            {
                Enqueue(renderer, _postPass, _postPass.ticket, camera);
                enqueued = true;
            }
            if (enqueued)
            {
                lastEnqueuedFrame = Time.frameCount;
            }
        }

        private static void Enqueue(ScriptableRenderer renderer, ScriptableRenderPass pass, EnqueueTicket ticket, Camera camera)
        {
            // 積むだけで実行を許す形は採らない。URP はカリングで打ち切った描画のパスを捨てずに次の描画へ持ち越すため、
            // 別のカメラの描画や、同じパスの 2 回目として実行される
            ticket.Issue(camera.GetInstanceID(), Time.frameCount);
            renderer.EnqueuePass(pass);
        }

        private static DepthInput Normalize(DepthInput input)
        {
            return (input & DepthInput.Normals) != 0 ? input | DepthInput.Depth : input;
        }

        private static bool HasEnabledController(PostEffectManager manager)
        {
            foreach (var controller in manager.controllers)
            {
                if (controller.effectEnabled)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>OnPreCull または OnPreRender を、不透明側、ポスト処理側の順に呼ぶ。各段階内ではコンポーネント順を保つ</summary>
        private void CallHooks(bool isPreCull)
        {
            CallHooks(_opaquePass.components, isPreCull);
            CallHooks(_postPass.components, isPreCull);
        }

        private void CallHooks(List<MonoBehaviour> components, bool isPreCull)
        {
            for (var i = 0; i < components.Count; i++)
            {
                var component = components[i];
                var entry = LegacyEffectInvoker.Get(component.GetType());
                var hook = isPreCull ? entry.preCull : entry.preRender;
                if (hook == null)
                {
                    continue;
                }

                try
                {
                    hook(component);
                }
                catch (Exception e)
                {
                    MarkFaulted(component, e);
                    components.RemoveAt(i);
                    i--;
                }
            }
        }
    }
}
