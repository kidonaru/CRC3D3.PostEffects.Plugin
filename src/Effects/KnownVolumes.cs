using System;
using System.Collections.Generic;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>覚えている Volume の一覧を、シーンを走査せずに今の状態へ寄せる。Unity には依存しない</summary>
    public static class KnownVolumes
    {
        /// <summary>
        /// known から壊れたものを外し、registered のうち生きていて known に無いものを足す。
        /// registered に無い既知のもの (非アクティブになったもの) は残す。known に重複は作らない
        /// </summary>
        public static void Merge<TVolume>(List<TVolume> known, IReadOnlyList<TVolume> registered, Func<TVolume, bool> isAlive)
            where TVolume : class
        {
            for (var i = known.Count - 1; i >= 0; i--)
            {
                if (!isAlive(known[i]))
                {
                    known.RemoveAt(i);
                }
            }
            for (var i = 0; i < registered.Count; i++)
            {
                var volume = registered[i];
                if (isAlive(volume) && !known.Contains(volume))
                {
                    known.Add(volume);
                }
            }
        }
    }
}
