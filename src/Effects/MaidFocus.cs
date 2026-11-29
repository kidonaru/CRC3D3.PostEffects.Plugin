using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>被写界深度系の「メイドにピントを合わせる」で使う、ピント位置の取得</summary>
    public static class MaidFocus
    {
        /// <summary>
        /// 準備のできたメイドのうち maidIndex 番目 (範囲外は端に丸める) の頭のボーンを返す。
        /// メイドが居ない・頭が取れないときは null (呼び出し側は固定距離のピントに戻る)
        /// </summary>
        public static Transform GetHeadTransform(int maidIndex)
        {
            var maids = MTEUtils.GetReadyMaidList();
            if (maids.Count == 0)
            {
                return null;
            }

            var maid = maids[Mathf.Clamp(maidIndex, 0, maids.Count - 1)];
            if (maid == null || maid.body0 == null)
            {
                return null;
            }
            return maid.body0.trsHead;
        }

        /// <summary>ピントの対象を選ぶ GUI に出すメイドの名前 (姓 名)。maid が null なら「未選択」</summary>
        public static string GetDisplayName(Maid maid)
        {
            if (maid == null)
            {
                return "未選択";
            }
            var status = maid.status;
            return status == null ? "" : (status.lastName + " " + status.firstName).Trim();
        }
    }
}
