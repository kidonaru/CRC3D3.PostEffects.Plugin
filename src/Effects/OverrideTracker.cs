using System;
using System.Collections.Generic;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 書き換えた対象と、その元の値を覚えて戻す。Unity には依存しない
    /// </summary>
    public sealed class OverrideTracker<TKey, TValue>
    {
        private readonly Dictionary<TKey, TValue> _originals = new Dictionary<TKey, TValue>();
        private readonly List<TKey> _keys = new List<TKey>();
        private readonly EqualityComparer<TValue> _comparer = EqualityComparer<TValue>.Default;

        /// <summary>今記録している対象の数</summary>
        public int count => _originals.Count;

        /// <summary>
        /// key を value に書き換える。初めての対象は今の値を元の値として覚える。
        /// 記録済みでも今の値が value と違えば、外 (ゲーム) が書き換えたとみなして元の値をその値で更新する
        /// </summary>
        public void Apply(TKey key, Func<TKey, TValue> read, Action<TKey, TValue> write, TValue value)
        {
            var current = read(key);
            if (!_originals.ContainsKey(key))
            {
                _keys.Add(key);
                _originals[key] = current;
            }
            else if (!_comparer.Equals(current, value))
            {
                _originals[key] = current;
            }

            if (!_comparer.Equals(current, value))
            {
                write(key, value);
            }
        }

        /// <summary>isAlive が false の対象の記録を捨てる。値は書き戻さない</summary>
        public void Prune(Func<TKey, bool> isAlive)
        {
            for (var i = _keys.Count - 1; i >= 0; i--)
            {
                var key = _keys[i];
                if (!isAlive(key))
                {
                    _originals.Remove(key);
                    _keys.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// shouldRelease が true の対象を記録から外す。そのうち isAlive が true のものは元の値へ戻す
        /// </summary>
        public void Release(Func<TKey, bool> shouldRelease, Func<TKey, bool> isAlive, Action<TKey, TValue> write)
        {
            for (var i = _keys.Count - 1; i >= 0; i--)
            {
                var key = _keys[i];
                if (!shouldRelease(key))
                {
                    continue;
                }
                if (isAlive(key))
                {
                    write(key, _originals[key]);
                }
                _originals.Remove(key);
                _keys.RemoveAt(i);
            }
        }

        /// <summary>isAlive が true の対象だけ元の値へ戻し、記録を空にする。何度呼んでもよい</summary>
        public void RestoreAll(Func<TKey, bool> isAlive, Action<TKey, TValue> write)
        {
            foreach (var key in _keys)
            {
                if (isAlive(key))
                {
                    write(key, _originals[key]);
                }
            }
            _keys.Clear();
            _originals.Clear();
        }
    }
}
