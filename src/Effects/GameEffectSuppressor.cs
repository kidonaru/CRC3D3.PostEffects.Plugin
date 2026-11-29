using System;
using System.Collections.Generic;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>ゲームの内蔵エフェクトを止めるかの判定。Unity には依存しない</summary>
    public static class GameEffectPolicy
    {
        /// <summary>gameEffect が ON で、その項目が立っているときだけ止める</summary>
        public static bool ShouldSuppress(bool controllerEnabled, bool itemDisabled)
        {
            return controllerEnabled && itemDisabled;
        }
    }

    /// <summary>
    /// 内蔵エフェクトの項目ごとに、止めた対象と元の有効状態を覚えて戻す。Unity には依存しない。
    /// 止めている間にゲームが true を書いたのは観測して元の値を更新するが、同じ false を書いたのは区別できない
    /// </summary>
    public sealed class GameEffectSuppressor<TTarget> where TTarget : class
    {
        private readonly Dictionary<int, OverrideTracker<TTarget, bool>> _trackers =
            new Dictionary<int, OverrideTracker<TTarget, bool>>();

        private readonly Func<TTarget, bool> _isOutsideSyncTargets;
        private IReadOnlyList<TTarget> _syncTargets;

        public GameEffectSuppressor()
        {
            _isOutsideSyncTargets = target => !Contains(_syncTargets, target);
        }

        /// <summary>
        /// suppress が true なら currentTargets を止め、記録にあって currentTargets に無い対象を手放す
        /// (生きていれば元へ戻す)。false ならその項目の記録をすべて戻して空にする
        /// </summary>
        public void Sync(int item, bool suppress, IReadOnlyList<TTarget> currentTargets,
            Func<TTarget, bool> read, Action<TTarget, bool> write, Func<TTarget, bool> isAlive)
        {
            OverrideTracker<TTarget, bool> tracker;
            if (!_trackers.TryGetValue(item, out tracker))
            {
                if (!suppress)
                {
                    return;
                }
                tracker = new OverrideTracker<TTarget, bool>();
                _trackers[item] = tracker;
            }

            if (!suppress)
            {
                tracker.RestoreAll(isAlive, write);
                return;
            }

            // Sync ごとに currentTargets を捕まえるラムダは採らない。項目が立っている間は毎フレーム呼ばれ、そのたびに割り当てが出る
            _syncTargets = currentTargets;
            tracker.Release(_isOutsideSyncTargets, isAlive, write);
            _syncTargets = null;
            for (var i = 0; i < currentTargets.Count; i++)
            {
                var target = currentTargets[i];
                if (target != null && isAlive(target))
                {
                    tracker.Apply(target, read, write, false);
                }
            }
        }

        /// <summary>全項目の対象を元の値へ戻し (壊れた対象は書かない)、記録を空にする</summary>
        public void RestoreAll(Action<TTarget, bool> write, Func<TTarget, bool> isAlive)
        {
            foreach (var tracker in _trackers.Values)
            {
                tracker.RestoreAll(isAlive, write);
            }
        }

        /// <summary>その項目で今止めている対象の数</summary>
        public int CountSuppressed(int item)
        {
            OverrideTracker<TTarget, bool> tracker;
            return _trackers.TryGetValue(item, out tracker) ? tracker.count : 0;
        }

        private static bool Contains(IReadOnlyList<TTarget> targets, TTarget target)
        {
            for (var i = 0; i < targets.Count; i++)
            {
                if (EqualityComparer<TTarget>.Default.Equals(targets[i], target))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
