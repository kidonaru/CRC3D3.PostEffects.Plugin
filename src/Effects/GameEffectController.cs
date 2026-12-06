using System;
using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// CRC の内蔵エフェクト (ブルーム・セピア・モノクロ・ノイズ・ぼかし・色相彩度) を項目ごとに止める疑似エフェクト。
    /// 自前のコンポーネントは持たず、止めた対象の元の有効状態を覚えて OFF で戻す
    /// </summary>
    public class GameEffectController : EffectControllerBase
    {
        public override string effectName => "ゲーム標準エフェクト無効化";

        private GameEffectSetting setting => settings.gameEffect;

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        private sealed class Item
        {
            public string label;
            public Func<bool> getDisabled;
            public Action<bool> setDisabled;
            public string featureTypeName;
            public bool includeVolumeBloom;
            public readonly List<UnityEngine.Object> targets = new List<UnityEngine.Object>();
            public bool wasDisabled;
        }

        private const int RefreshIntervalFrames = 30;

        private readonly Item[] _items;
        private readonly GameEffectSuppressor<UnityEngine.Object> _suppressor = new GameEffectSuppressor<UnityEngine.Object>();
        private readonly List<Volume> _knownVolumes = new List<Volume>();
        private int _nextRefreshFrame;
        private bool _refreshRequested = true;
        private Camera _lastCamera;

        public GameEffectController()
        {
            _items = new[]
            {
                // ブルームは COM3D2 版と同じ bloom.gameEffectDisabled を使う (プリセットの互換のため)
                new Item
                {
                    label = "ブルーム", featureTypeName = "URPBloomEffect", includeVolumeBloom = true,
                    getDisabled = () => settings.bloom.gameEffectDisabled,
                    setDisabled = v => settings.bloom.gameEffectDisabled = v,
                },
                new Item
                {
                    label = "セピア", featureTypeName = "URPSepiaEffect",
                    getDisabled = () => setting.sepiaDisabled, setDisabled = v => setting.sepiaDisabled = v,
                },
                new Item
                {
                    label = "モノクロ", featureTypeName = "URPMonochromeEffect",
                    getDisabled = () => setting.monochromeDisabled, setDisabled = v => setting.monochromeDisabled = v,
                },
                new Item
                {
                    label = "ノイズ", featureTypeName = "URPNoiseEffect",
                    getDisabled = () => setting.noiseDisabled, setDisabled = v => setting.noiseDisabled = v,
                },
                new Item
                {
                    label = "ぼかし", featureTypeName = "URPKawaseBlurEffect",
                    getDisabled = () => setting.blurDisabled, setDisabled = v => setting.blurDisabled = v,
                },
                new Item
                {
                    label = "色相彩度", featureTypeName = "URPHueSaturationEffect",
                    getDisabled = () => setting.hueSaturationDisabled, setDisabled = v => setting.hueSaturationDisabled = v,
                },
            };

            SceneManager.sceneLoaded += (scene, mode) => _refreshRequested = true;
        }

        public override void Apply()
        {
            var cameraGameObject = cameraObject;
            var camera = cameraGameObject != null ? cameraGameObject.GetComponent<Camera>() : null;
            if (camera != _lastCamera)
            {
                _lastCamera = camera;
                _refreshRequested = true;
            }

            var anyDisabled = false;
            var volumeBloomDisabled = false;
            for (var i = 0; i < _items.Length; i++)
            {
                var disabled = _items[i].getDisabled();
                if (disabled && !_items[i].wasDisabled)
                {
                    _refreshRequested = true;
                }
                anyDisabled |= disabled;
                volumeBloomDisabled |= disabled && _items[i].includeVolumeBloom;
            }

            // 使わない間も既知の Volume を持ち続ける形は採らない。次に立てたときの全走査で置き換わるまで、破棄済みの Volume を握り続ける
            if (!volumeBloomDisabled)
            {
                _knownVolumes.Clear();
            }

            // 項目が 1 つも立っていないフレームに探す形は採らない。全部 OFF でゲームに触らない約束を守れない
            if (anyDisabled && (_refreshRequested || Time.frameCount >= _nextRefreshFrame))
            {
                RefreshTargets(camera, volumeBloomDisabled);
            }

            for (var i = 0; i < _items.Length; i++)
            {
                var item = _items[i];
                var disabled = item.getDisabled();
                _suppressor.Sync(i, GameEffectPolicy.ShouldSuppress(effectEnabled, disabled), item.targets,
                    GameEffectSwitches.ReadActive, GameEffectSwitches.WriteActive, GameEffectSwitches.IsAlive);
                item.wasDisabled = disabled;
            }
        }

        private void RefreshTargets(Camera camera, bool volumeBloomDisabled)
        {
            if (volumeBloomDisabled)
            {
                if (_refreshRequested)
                {
                    _knownVolumes.Clear();
                    _knownVolumes.AddRange(UnityEngine.Object.FindObjectsOfType<Volume>(true));
                }
                else
                {
                    // 定期の更新でも FindObjectsOfType で走査する形は採らない。15 万個の GameObject を 1 回 20ms 前後かけて走査し、30 フレームごとに引っかかる
                    KnownVolumes.Merge(_knownVolumes, VolumeManager.instance.GetVolumes(-1), GameEffectSwitches.IsAlive);
                }
            }

            foreach (var item in _items)
            {
                item.targets.Clear();
                if (!item.getDisabled())
                {
                    continue;
                }
                GameEffectSwitches.CollectFeatures(camera, item.featureTypeName, item.targets);
                if (item.includeVolumeBloom)
                {
                    GameEffectSwitches.CollectVolumeBlooms(_knownVolumes, item.targets);
                }
            }
            _refreshRequested = false;
            _nextRefreshFrame = Time.frameCount + RefreshIntervalFrames;
        }

        public override void Restore()
        {
            _suppressor.RestoreAll(GameEffectSwitches.WriteActive, GameEffectSwitches.IsAlive);
            foreach (var item in _items)
            {
                item.targets.Clear();
                item.wasDisabled = false;
            }
            _knownVolumes.Clear();
            _refreshRequested = true;
        }

        /// <summary>無効化項目を解除する。ゲーム側の復元は次フレームの Apply で行う</summary>
        public override void ResetSetting()
        {
            foreach (var item in _items)
            {
                item.setDisabled(false);
            }
            SetDirty();
        }

        public override void DrawContent(GUIView view)
        {
            foreach (var item in _items)
            {
                var current = item;
                view.DrawToggle(current.label + "を無効化", current.getDisabled(), 200, 20, value =>
                {
                    current.setDisabled(value);
                    SetDirty();
                });
            }
        }
    }
}
