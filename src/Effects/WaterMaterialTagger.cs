using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>深度を書く水の材質の見分け方と、印に使うキュー</summary>
    public static class WaterMaterialRule
    {
        /// <summary>水の材質を移す先のキュー。CRC の不透明域で使われていない値 (2000・2449・2450 だけが使われている)</summary>
        public const int TagQueue = 2499;

        private const int OpaqueQueueMin = 2000;
        private const int OpaqueQueueMax = 2500;

        /// <summary>名前に water を含み (大文字小文字を問わない)、深度を書く不透明域のキューにある材質なら true。印を付け済みのものは false</summary>
        public static bool IsWater(string name, int renderQueue)
        {
            return !string.IsNullOrEmpty(name) &&
                renderQueue >= OpaqueQueueMin && renderQueue <= OpaqueQueueMax && renderQueue != TagQueue &&
                name.IndexOf("water", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    /// <summary>
    /// 水の材質のキューを WaterMaterialRule.TagQueue へ移し、元の値を覚えて戻す。
    /// 移した後に外からキューを変えられた材質は、ゲームの変更として RestoreAll まで触らない。
    /// 印の付いた材質の複製 (名前の末尾に (Instance)・(Clone)・連番が付いたもの) は、複製元の元の値で引き取る
    /// </summary>
    public sealed class WaterQueueTagger<T> where T : class
    {
        private readonly Func<T, string> _getName;
        private readonly Func<T, int> _getQueue;
        private readonly Action<T, int> _setQueue;
        private readonly Func<T, bool> _isAlive;

        private readonly Dictionary<T, int> _originals = new Dictionary<T, int>();
        private readonly HashSet<T> _excluded = new HashSet<T>();
        private readonly Dictionary<string, int> _originalsByName = new Dictionary<string, int>();
        private readonly List<T> _scratch = new List<T>();

        public WaterQueueTagger(Func<T, string> getName, Func<T, int> getQueue, Action<T, int> setQueue, Func<T, bool> isAlive)
        {
            _getName = getName;
            _getQueue = getQueue;
            _setQueue = setQueue;
            _isAlive = isAlive;
        }

        /// <summary>印を付けて元の値を覚えている材質の数</summary>
        public int count => _originals.Count;

        /// <summary>materials のうち水の材質に印を付け、新たに付けた数を返す。破棄済みの記録と、外から変えられた記録はここで外す</summary>
        public int Tag(IEnumerable<T> materials)
        {
            ForgetDeadAndChanged();
            if (materials == null)
            {
                return 0;
            }

            var tagged = 0;
            foreach (var material in materials)
            {
                if (material == null || !_isAlive(material) || _originals.ContainsKey(material) || _excluded.Contains(material))
                {
                    continue;
                }
                var name = _getName(material);
                var queue = _getQueue(material);
                if (queue == WaterMaterialRule.TagQueue)
                {
                    int copiedOriginal;
                    if (name != null && _originalsByName.TryGetValue(CopySuffix.Replace(name, ""), out copiedOriginal))
                    {
                        _originals.Add(material, copiedOriginal);
                        tagged++;
                    }
                    continue;
                }
                if (!WaterMaterialRule.IsWater(name, queue))
                {
                    continue;
                }
                _originals.Add(material, queue);
                var baseName = CopySuffix.Replace(name, "");
                if (!_originalsByName.ContainsKey(baseName))
                {
                    _originalsByName.Add(baseName, queue);
                }
                _setQueue(material, WaterMaterialRule.TagQueue);
                tagged++;
            }
            return tagged;
        }

        /// <summary>生きていて印のままの材質を元のキューへ戻し、記録と除外を空にする。何度呼んでもよい</summary>
        public void RestoreAll()
        {
            foreach (var pair in _originals)
            {
                if (_isAlive(pair.Key) && _getQueue(pair.Key) == WaterMaterialRule.TagQueue)
                {
                    _setQueue(pair.Key, pair.Value);
                }
            }
            _originals.Clear();
            _excluded.Clear();
            _originalsByName.Clear();
        }

        // 名前を見ずに 2499 の材質を全部引き取る形は採らない。元の値が 2000 か 2450 か分からず、ゲーム自身の 2499 の材質まで動かす
        private static readonly Regex CopySuffix = new Regex(@"(\s*\(Instance\)|\s*\(Clone\)|\s+\d+)+$");

        private void ForgetDeadAndChanged()
        {
            _scratch.Clear();
            foreach (var material in _originals.Keys)
            {
                if (!_isAlive(material))
                {
                    _scratch.Add(material);
                }
                else if (_getQueue(material) != WaterMaterialRule.TagQueue)
                {
                    _scratch.Add(material);
                    _excluded.Add(material);
                }
            }
            foreach (var material in _scratch)
            {
                _originals.Remove(material);
            }
            _scratch.Clear();
            _excluded.RemoveWhere(material => !_isAlive(material));
        }
    }
}
