using System;
using System.Collections.Generic;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// ゲームの値 1 つを書き換えて、後で元へ戻す。書き換える前の値と、最後に自分が書いた値を持つ。Unity には依存しない
    /// </summary>
    public sealed class ValueOverride<T>
    {
        private static readonly EqualityComparer<T> Comparer = EqualityComparer<T>.Default;

        private T _original;
        private T _lastWritten;

        /// <summary>書き換えていて、まだ元へ戻していないか</summary>
        public bool isOwned { get; private set; }

        /// <summary>
        /// value を書く。未所有なら今の値を元の値として覚える。所有中で今の値が最後に書いた値と違えば、
        /// 外 (ゲーム) が書いたとみなして元の値をその値にする。
        /// 書いた後に読み直した値を「最後に書いた値」にするので、書き込み側が値を丸めても外の書き込みと取り違えない
        /// </summary>
        public void Apply(Func<T> read, Action<T> write, T value)
        {
            var current = read();
            if (!isOwned)
            {
                _original = current;
                isOwned = true;
            }
            else if (!Comparer.Equals(current, _lastWritten))
            {
                _original = current;
            }

            // 書いてから覚える形は採らない。write が例外を投げると前回の値が残り、Release で元の値へ戻せなくなる
            _lastWritten = current;
            if (!Comparer.Equals(current, value))
            {
                try
                {
                    write(value);
                }
                finally
                {
                    // write が成功したときだけ読み直す形は採らない。値を変えてから例外を投げる write だと、
                    // 変わった後の値を外の書き込みと取り違えて Release が元へ戻さない
                    _lastWritten = read();
                }
            }
        }

        /// <summary>
        /// 所有中なら、今の値が最後に書いた値と同じときだけ元の値を書き、未所有にする。
        /// 違えば外が書いた値を残す。未所有なら何もしない。read か write が例外を投げたら所有したままにする (次の Release でやり直せる)
        /// </summary>
        public void Release(Func<T> read, Action<T> write)
        {
            if (!isOwned)
            {
                return;
            }
            if (Comparer.Equals(read(), _lastWritten))
            {
                write(_original);
            }
            isOwned = false;
        }

        /// <summary>書かずに未所有にする。書き換えた対象が破棄されたときに使う</summary>
        public void Forget()
        {
            isOwned = false;
        }
    }
}
