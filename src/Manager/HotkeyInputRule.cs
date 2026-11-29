using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// プラグインのキー設定と同じ組み合わせが押されている間、同じキーに割り当てられたゲームの操作を止めるための判断
    /// </summary>
    public static class HotkeyInputRule
    {
        /// <summary>
        /// gameKey が bind に取られているかを返す。ctrl・shift・alt は今押されている修飾キー。
        /// 修飾キーだけのキー設定 (keyCode が None) はゲームのどのキーも取らない
        /// </summary>
        public static bool IsReserved(KeyBind bind, KeyCode gameKey, bool ctrl, bool shift, bool alt)
        {
            return bind != null && bind.keyCode != KeyCode.None && bind.keyCode == gameKey &&
                bind.ctrl == ctrl && bind.shift == shift && bind.alt == alt;
        }
    }
}
