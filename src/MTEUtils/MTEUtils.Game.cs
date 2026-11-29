using System.Collections.Generic;

namespace COM3D2.MotionTimelineEditor
{
    // ゲーム本体の型 (Maid / GameMain) に触るメンバーだけをここへ分けている。
    // MTEUtils.cs を単体テストへ直リンクしたときに Assembly-CSharp への依存を持ち込まないため
    public static partial class MTEUtils
    {
        /// <summary>
        /// ボーン等の参照が揃っていて安全に触れる状態か。
        /// プロパティ適用中（IsAllProcPropBusy）でも true を返すため、
        /// 適用中の一時的な脱落で一覧が揺れると困る場面（GetReadyMaidList 等）ではこちらを使う
        /// </summary>
        public static bool IsBodyReady(this Maid maid)
        {
            return (maid != null && maid.body0 != null && maid.body0.m_Bones != null &&
                    maid.body0.trsEyeL != null && maid.body0.trsEyeR != null);
        }

        public static List<Maid> GetReadyMaidList()
        {
            var result = new List<Maid>();
            var charaList = GameMain.CharacterManager?.allCharaList;
            if (charaList == null)
            {
                return result;
            }

            // CRC の allCharaList は男性も含む。COM3D2 の GetMaid / GetStockMaid と同じくメイドだけを返す
            foreach (var maid in charaList)
            {
                if (maid != null && !maid.boMAN && maid.Visible && maid.IsBodyReady() && !result.Contains(maid))
                {
                    result.Add(maid);
                }
            }
            return result;
        }
    }
}
