using System;
using COM3D2.MotionTimelineEditor;
using CRC;
using HarmonyLib;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// プラグインのキー設定 (既定 Alt+P) が押されている間、同じキーに割り当てられたゲームの操作
    /// (P のステータス画面など) を CRC.InputManager の GetKey / GetKeyDown / GetKeyUp で止める
    /// </summary>
    internal static class GameHotkeyGuard
    {
        private static readonly string[] PatchedMethods = { "GetKey", "GetKeyDown", "GetKeyUp" };

        private static Harmony _harmony;
        private static bool _disabledAfterFailure;

        private static Config config => ConfigManager.instance.config;

        /// <summary>
        /// パッチを当てる。2 回目以降は何もしない。メソッドが見つからなければ警告を出して、そのメソッドは素通しにする。
        /// パッチに失敗したら当てた分も外してエラーを出し、例外は投げない (遮断なしで動く)
        /// </summary>
        public static void Install()
        {
            if (_harmony != null)
            {
                return;
            }

            var harmony = new Harmony(PluginInfo.PluginGuid + ".hotkeyguard");
            try
            {
                var prefix = new HarmonyMethod(typeof(GameHotkeyGuard), nameof(Prefix));
                foreach (var name in PatchedMethods)
                {
                    var method = AccessTools.Method(typeof(InputManager), name, new[] { typeof(VirtualKeyCode) });
                    if (method == null)
                    {
                        MTEUtils.LogWarning("キー入力の遮断: InputManager.{0} が見つかりません。Alt+P がゲームにも届くことがあります", name);
                        continue;
                    }
                    harmony.Patch(method, prefix: prefix);
                }
                _harmony = harmony;
            }
            catch (Exception e)
            {
                // 例外を Initialize へ投げ返す形は採らない。初期化が途中で止まり、エフェクトとウィンドウまで動かなくなる
                harmony.UnpatchSelf();
                MTEUtils.LogError("キー入力の遮断を初期化できなかったため、遮断なしで動かします。" + e);
            }
        }

        public static void Uninstall()
        {
            if (_harmony == null)
            {
                return;
            }
            _harmony.UnpatchSelf();
            _harmony = null;
        }

        private static bool Prefix(VirtualKeyCode virtualKeyCode, ref bool __result)
        {
            try
            {
                if (!IsReserved(virtualKeyCode))
                {
                    return true;
                }
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                // 例外をゲームへ投げ返す形は採らない。ゲームの入力処理が毎フレーム止まる
                if (!_disabledAfterFailure)
                {
                    _disabledAfterFailure = true;
                    MTEUtils.LogError("キー入力の遮断: 判定に失敗しました。以後はゲームへ素通しします。" + e);
                }
                return true;
            }
        }

        private static bool IsReserved(VirtualKeyCode virtualKeyCode)
        {
            if (_disabledAfterFailure || !config.pluginEnabled ||
                !InputManager.KeyCodeTable.TryGetValue(virtualKeyCode, out var gameKey))
            {
                return false;
            }

            // 先に修飾キーを読む形は採らない。ゲームは毎フレーム全キーを問い合わせるので、無関係なキーでも Input を何度も読む
            var hasSameKey = false;
            foreach (var bind in config.keyBinds.Values)
            {
                hasSameKey |= bind != null && bind.keyCode == gameKey;
            }
            if (!hasSameKey)
            {
                return false;
            }

            var ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            var shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            var alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            foreach (var bind in config.keyBinds.Values)
            {
                if (HotkeyInputRule.IsReserved(bind, gameKey, ctrl, shift, alt))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
