using System;
using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 女性キャラの Renderer を forceRenderingOff で描画から外す。カメラの描画には手を入れない。
    /// 書き換えた Renderer と元の値を覚え、OFF で戻す
    /// </summary>
    public class MaidHideController : EffectControllerBase
    {
        private readonly OverrideTracker<Renderer, bool> _tracker = new OverrideTracker<Renderer, bool>();
        private readonly List<Renderer> _renderers = new List<Renderer>();

        private const int PruneInterval = 300;
        private int _nextPruneFrame;

        private static readonly Func<Renderer, bool> ReadHidden = renderer => renderer.forceRenderingOff;
        private static readonly Action<Renderer, bool> WriteHidden = (renderer, value) => renderer.forceRenderingOff = value;
        private static readonly Func<Renderer, bool> IsAlive = renderer => renderer != null;

        public override string effectName => "メイド非表示";

        private MaidHideSetting setting
        {
            get => settings.maidHide;
            set => settings.maidHide = value;
        }

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        // カメラの cullingMask から Charactor を外す形 (参照元) は採らない。CRC ではプレイヤーも同じレイヤーに居て一緒に消える
        public override void Apply()
        {
            var characters = GameMain.CharacterManager != null ? GameMain.CharacterManager.allCharaList : null;
            if (characters == null)
            {
                return;
            }

            foreach (var maid in characters)
            {
                if (maid == null || maid.boMAN)
                {
                    continue;
                }

                _renderers.Clear();
                maid.GetComponentsInChildren(true, _renderers);
                foreach (var renderer in _renderers)
                {
                    _tracker.Apply(renderer, ReadHidden, WriteHidden, true);
                }
            }
            _renderers.Clear();

            if (Time.frameCount >= _nextPruneFrame)
            {
                _tracker.Prune(IsAlive);
                _nextPruneFrame = Time.frameCount + PruneInterval;
            }
        }

        public override void Restore()
        {
            _tracker.RestoreAll(IsAlive, WriteHidden);
        }

        public override void ResetSetting()
        {
            var enabled = effectEnabled;
            setting = new MaidHideSetting();
            effectEnabled = enabled;
            SetDirty();
        }

        public override void DrawContent(GUIView view)
        {
            view.DrawLabel("女性キャラを描画から外します（影も消えます）", -1, 20);
        }
    }
}
