using System;
using System.Collections.Generic;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 書き換える対象 (カメラ・URP アセットなど) 1 つと、その上の項目ごとの ValueOverride をまとめて持つ。
    /// 対象が別のインスタンスに変わったら、古い対象の項目を元へ戻して (破棄済みなら書かずに) 手放す。Unity には依存しない
    /// </summary>
    public sealed class OverrideTarget<TTarget> where TTarget : class
    {
        private readonly Func<TTarget, bool> _isAlive;
        private readonly List<IItem> _items = new List<IItem>();

        /// <param name="isAlive">対象がまだ使えるか。Unity の Object なら破棄済みを false にする</param>
        public OverrideTarget(Func<TTarget, bool> isAlive)
        {
            _isAlive = isAlive;
        }

        /// <summary>今の対象。Use で渡したもの (null もありうる)</summary>
        public TTarget current { get; private set; }

        /// <summary>対象の値 1 つを項目として登録する。read と write は対象を受け取る</summary>
        public Item<T> Add<T>(Func<TTarget, T> read, Action<TTarget, T> write)
        {
            var item = new Item<T>(this, read, write);
            _items.Add(item);
            return item;
        }

        /// <summary>
        /// target を今の対象にする。前の対象と別のインスタンスなら、前の対象の全項目を手放す。
        /// target が null でなく、まだ使えれば true を返す (false のときは項目を Apply しない)
        /// </summary>
        public bool Use(TTarget target)
        {
            if (!ReferenceEquals(target, current))
            {
                ReleaseAll();
                current = target;
            }
            return target != null && _isAlive(target);
        }

        /// <summary>
        /// 全項目を手放す。対象が生きていれば項目ごとに元へ戻し、破棄済みなら書かずに忘れる。何度呼んでもよい。
        /// 1 つの項目の書き戻しが例外を投げても、残りの項目は手放してから最初の例外を投げ直す (失敗した項目は所有したままで、次の呼び出しでやり直す)
        /// </summary>
        public void ReleaseAll()
        {
            Exception first = null;
            foreach (var item in _items)
            {
                try
                {
                    item.Release();
                }
                catch (Exception e)
                {
                    if (first == null)
                    {
                        first = e;
                    }
                }
            }
            if (first != null)
            {
                throw first;
            }
        }

        private interface IItem
        {
            void Release();
        }

        /// <summary>対象の上の値 1 つ。書き換えと書き戻しは今の対象 (OverrideTarget.current) に対して行う</summary>
        public sealed class Item<T> : IItem
        {
            private readonly OverrideTarget<TTarget> _owner;
            private readonly Func<TTarget, T> _read;
            private readonly Action<TTarget, T> _write;
            private readonly ValueOverride<T> _override = new ValueOverride<T>();

            // Apply / Release のたびに対象を捕まえるラムダを作る形は採らない。有効な間は毎フレーム呼ばれ、そのたびに割り当てが出る
            private readonly Func<T> _readBound;
            private readonly Action<T> _writeBound;
            private TTarget _bound;

            internal Item(OverrideTarget<TTarget> owner, Func<TTarget, T> read, Action<TTarget, T> write)
            {
                _owner = owner;
                _read = read;
                _write = write;
                _readBound = () => _read(_bound);
                _writeBound = v => _write(_bound, v);
            }

            /// <summary>書き換えていて、まだ元へ戻していないか</summary>
            public bool isOwned => _override.isOwned;

            /// <summary>今の対象へ value を書く。対象が null・破棄済みなら何もしない</summary>
            public void Apply(T value)
            {
                var target = _owner.current;
                if (target == null || !_owner._isAlive(target))
                {
                    return;
                }
                _bound = target;
                try
                {
                    _override.Apply(_readBound, _writeBound, value);
                }
                finally
                {
                    _bound = null;
                }
            }

            /// <summary>
            /// 所有中なら手放す。対象が生きていれば元の値を書き (外が書いた値は残す)、破棄済みなら書かずに忘れる
            /// </summary>
            public void Release()
            {
                if (!_override.isOwned)
                {
                    return;
                }
                var target = _owner.current;
                if (target == null || !_owner._isAlive(target))
                {
                    _override.Forget();
                    return;
                }
                _bound = target;
                try
                {
                    _override.Release(_readBound, _writeBound);
                }
                finally
                {
                    _bound = null;
                }
            }
        }
    }
}
