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
    /// CRC の内蔵エフェクト (メインカメラのレンダラー機能と Volume の Bloom) を探し、有効状態を読み書きする。
    /// 触るのは実行時のインスタンスのフラグだけで、アセットのファイルは書き換えない
    /// </summary>
    public static class GameEffectSwitches
    {
        private static PropertyInfo _rendererFeaturesProperty;
        private static bool _rendererFeaturesWarned;

        /// <summary>メインカメラのレンダラー機能のうち、型名が typeName のものを targets へ足す</summary>
        public static void CollectFeatures(Camera camera, string typeName, List<UnityEngine.Object> targets)
        {
            var features = GetRendererFeatures(camera);
            if (features == null)
            {
                return;
            }
            foreach (var feature in features)
            {
                if (feature != null && feature.GetType().Name == typeName)
                {
                    targets.Add(feature);
                }
            }
        }

        /// <summary>volumes それぞれの今のプロファイルにある URP の Bloom を targets へ足す。volumes は生きているものに限る</summary>
        public static void CollectVolumeBlooms(IReadOnlyList<Volume> volumes, List<UnityEngine.Object> targets)
        {
            for (var i = 0; i < volumes.Count; i++)
            {
                var volume = volumes[i];
                // volume.profile を読む形は採らない。共有プロファイルの複製が作られてゲームの持ち物が変わる
                var profile = volume.HasInstantiatedProfile() ? volume.profile : volume.sharedProfile;
                if (profile == null)
                {
                    continue;
                }
                foreach (var component in profile.components)
                {
                    if (component is Bloom && !targets.Contains(component))
                    {
                        targets.Add(component);
                    }
                }
            }
        }

        public static bool ReadActive(UnityEngine.Object target)
        {
            var feature = target as ScriptableRendererFeature;
            if (feature != null)
            {
                return feature.isActive;
            }
            var component = target as VolumeComponent;
            return component != null && component.active;
        }

        public static void WriteActive(UnityEngine.Object target, bool active)
        {
            var feature = target as ScriptableRendererFeature;
            if (feature != null)
            {
                feature.SetActive(active);
                return;
            }
            var component = target as VolumeComponent;
            if (component != null)
            {
                component.active = active;
            }
        }

        public static bool IsAlive(UnityEngine.Object target)
        {
            return target != null;
        }

        private static List<ScriptableRendererFeature> GetRendererFeatures(Camera camera)
        {
            if (camera == null)
            {
                return null;
            }
            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            var renderer = data != null ? data.scriptableRenderer : null;
            if (renderer == null)
            {
                return null;
            }

            if (_rendererFeaturesProperty == null)
            {
                _rendererFeaturesProperty = typeof(ScriptableRenderer).GetProperty(
                    "rendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            }
            var features = _rendererFeaturesProperty != null
                ? _rendererFeaturesProperty.GetValue(renderer) as List<ScriptableRendererFeature>
                : null;
            if (features == null && !_rendererFeaturesWarned)
            {
                _rendererFeaturesWarned = true;
                MTEUtils.LogWarning("ゲーム標準エフェクト無効化: レンダラー機能の一覧を読めませんでした");
            }
            return features;
        }
    }
}
