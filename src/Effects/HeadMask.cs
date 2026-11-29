using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 表示中の女性キャラの頭部スロットの Renderer を顔系と髪系に分けて集め、リムライトの顔除外マスク
    /// (R=顔 / G=髪) を描く共有ヘルパ。レイヤーやキャラの状態には触らない
    /// </summary>
    public static class HeadMask
    {
        private const string ShaderAsset = "charmaskchannelurp";

        // 顔面に付くスロット (顔・目・歯・鼻・めがね・顔アクセ)
        private static readonly TBody.SlotID[] FaceSlots =
        {
            TBody.SlotID.head, TBody.SlotID.eye,
            TBody.SlotID.accHa, TBody.SlotID.accHana, TBody.SlotID.megane,
            TBody.SlotID.accFace,
        };

        // 髪と頭部装飾のスロット (髪・帽子・カチューシャ・耳/髪アクセ等)
        private static readonly TBody.SlotID[] HairSlots =
        {
            TBody.SlotID.hairF, TBody.SlotID.hairR, TBody.SlotID.hairS,
            TBody.SlotID.hairT, TBody.SlotID.hairAho,
            TBody.SlotID.headset, TBody.SlotID.accHead,
            TBody.SlotID.accHat,
            TBody.SlotID.accMiMiR, TBody.SlotID.accMiMiL,
            TBody.SlotID.accKami_1_, TBody.SlotID.accKami_2_, TBody.SlotID.accKami_3_,
            TBody.SlotID.accKamiSubR, TBody.SlotID.accKamiSubL,
            TBody.SlotID.hairS_2, TBody.SlotID.hairT_2,
            TBody.SlotID.accHead_2, TBody.SlotID.accHat_2,
        };

        // ColorMask の値 (R=8, G=4)
        private const float FaceChannel = 8f;
        private const float HairChannel = 4f;

        // 毎フレームの列挙は避け、この間隔でだけ再収集する (装備・メイド数変化の追従は最大この遅延)
        private const int CollectIntervalFrames = 30;

        private static readonly int ColorMaskId = Shader.PropertyToID("_ColorMask");

        private static readonly List<Renderer> _faceRenderers = new List<Renderer>();
        private static readonly List<Renderer> _hairRenderers = new List<Renderer>();
        private static readonly List<Renderer> _collectTemp = new List<Renderer>();
        private static int _lastCollectFrame = -1;
        private static bool _slotErrorLogged;

        private static Material _faceMaterial;
        private static Material _hairMaterial;

        /// <summary>頭部マスクを描けるか。塗り分け用のシェーダーが読めて、この GPU で使えるときだけ true</summary>
        public static bool isAvailable
        {
            get
            {
                var shader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, ShaderAsset);
                return shader != null && shader.isSupported;
            }
        }

        /// <summary>顔用 (R に書く) マテリアル。シェーダーが使えなければ null</summary>
        internal static Material faceMaterial => EnsureMaterial(ref _faceMaterial, FaceChannel);

        /// <summary>髪用 (G に書く) マテリアル。シェーダーが使えなければ null</summary>
        internal static Material hairMaterial => EnsureMaterial(ref _hairMaterial, HairChannel);

        /// <summary>
        /// 顔系・髪系の Renderer を返す。30 フレームごとに集め直し、間は同じ List を返す。
        /// 破棄・非表示になった Renderer が混ざりうるので、描く直前に IsDrawable で確かめること
        /// </summary>
        public static void CollectRenderers(out List<Renderer> face, out List<Renderer> hair)
        {
            face = _faceRenderers;
            hair = _hairRenderers;

            if (_lastCollectFrame >= 0 && Time.frameCount - _lastCollectFrame < CollectIntervalFrames)
            {
                return;
            }
            _lastCollectFrame = Time.frameCount;
            _faceRenderers.Clear();
            _hairRenderers.Clear();

            var characters = GameMain.CharacterManager != null ? GameMain.CharacterManager.allCharaList : null;
            if (characters == null)
            {
                return;
            }

            foreach (var maid in characters)
            {
                if (maid == null || maid.boMAN || !maid.Visible || maid.body0 == null)
                {
                    continue;
                }
                CollectSlotRenderers(maid, FaceSlots, _faceRenderers);
                CollectSlotRenderers(maid, HairSlots, _hairRenderers);
            }
            _collectTemp.Clear();
        }

        /// <summary>renderer を今 camera で描いてよいか (破棄・無効・非アクティブ・描画停止・カリングマスク外でない)</summary>
        public static bool IsDrawable(Renderer renderer, Camera camera)
        {
            return renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy &&
                !renderer.forceRenderingOff && (camera.cullingMask & (1 << renderer.gameObject.layer)) != 0;
        }

        /// <summary>塗り分け用マテリアルを破棄する。次に使うときに作り直す</summary>
        public static void Release()
        {
            DestroyMaterial(ref _faceMaterial);
            DestroyMaterial(ref _hairMaterial);
            _faceRenderers.Clear();
            _hairRenderers.Clear();
            _lastCollectFrame = -1;
        }

        private static void CollectSlotRenderers(Maid maid, TBody.SlotID[] slots, List<Renderer> results)
        {
            foreach (var slotId in slots)
            {
                TBodySkin slot;
                try
                {
                    slot = maid.body0.GetSlot((int)slotId);
                }
                catch (System.Exception e)
                {
                    // 握りつぶす形は採らない。想定外の異常に気付けなくなるので、初回だけ記録する
                    if (!_slotErrorLogged)
                    {
                        _slotErrorLogged = true;
                        MTEUtils.LogWarning("頭部スロットの取得に失敗しました: {0}", e.Message);
                    }
                    continue;
                }

                if (slot == null || !slot.boVisible || slot.obj == null)
                {
                    continue;
                }

                _collectTemp.Clear();
                slot.obj.GetComponentsInChildren(false, _collectTemp);
                results.AddRange(_collectTemp);
            }
        }

        private static Material EnsureMaterial(ref Material material, float channel)
        {
            if (material != null)
            {
                return material;
            }
            var shader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, ShaderAsset);
            if (shader == null || !shader.isSupported)
            {
                return null;
            }
            material = new Material(shader);
            material.hideFlags = HideFlags.HideAndDontSave;
            material.SetFloat(ColorMaskId, channel);
            return material;
        }

        private static void DestroyMaterial(ref Material material)
        {
            if (material != null)
            {
                Object.DestroyImmediate(material);
                material = null;
            }
        }
    }
}
