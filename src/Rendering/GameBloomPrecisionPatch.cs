using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using COM3D2.MotionTimelineEditor;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// ゲームのブルーム (レンダラー機能 URPBloomEffect) は、合成の前に色バッファを既定の形式 (8bit) の一時 RT へ写すので、
    /// 色バッファを 64bit にしても画面が 1/255 刻みに丸められ、ディザで消えない段が残る。
    /// 色バッファが 64bit のときだけ、その写しを色バッファと同じ形式で確保させる。32bit のときはゲームの処理のまま
    /// </summary>
    internal static class GameBloomPrecisionPatch
    {
        private static readonly MethodInfo DefaultTemporaryRT = AccessTools.Method(
            typeof(CommandBuffer), nameof(CommandBuffer.GetTemporaryRT), new[] { typeof(int), typeof(int), typeof(int) });

        private static Harmony _harmony;

        /// <summary>
        /// 今の Draw の呼び出しのカメラの色バッファの形式。Prefix が書き、同じ Draw の中の GetColorCopyRT が読む。
        /// URP がレンダーパスの Execute をメインスレッドで 1 つずつ呼び、Draw は再入しない前提
        /// </summary>
        private static GraphicsFormat _cameraFormat;

        /// <summary>直近の Transpiler が差し替えた呼び出しの数</summary>
        private static int _replaced;

        /// <summary>
        /// パッチを当てる。2 回目以降は何もしない。対象のメソッドが無い・写しの確保が 1 か所でない・パッチに失敗したら
        /// 警告かエラーを出し、例外は投げない (ゲームのブルームが ON の間は 64bit でも段が残る)
        /// </summary>
        public static void Install()
        {
            if (_harmony != null)
            {
                return;
            }

            var harmony = new Harmony(PluginInfo.PluginGuid + ".gamebloomprecision");
            try
            {
                // typeof(URPBloomEffect) は採らない。ゲームの更新で型が消えると Install の JIT で TypeLoadException になり、初期化ごと止まる
                var bloomType = AccessTools.TypeByName("URPBloomEffect");
                var passType = bloomType != null ? AccessTools.Inner(bloomType, "CustomRenderPass") : null;
                var method = passType != null ? AccessTools.Method(passType, "Draw") : null;
                if (method == null)
                {
                    MTEUtils.LogWarning("ゲームのブルーム: 描画のメソッドが見つかりません。ゲームのブルームが ON の間は、64bit でも階調の段が残ります");
                    return;
                }
                var copies = PatchProcessor.GetOriginalInstructions(method).Count(IsDefaultTemporaryRT);
                if (copies != 1)
                {
                    MTEUtils.LogWarning("ゲームのブルーム: 色バッファの写しの確保が {0} か所あり、1 か所ではないのでパッチを当てません。ゲームのブルームが ON の間は、64bit でも階調の段が残ります", copies);
                    return;
                }
                _replaced = 0;
                harmony.Patch(method,
                    prefix: new HarmonyMethod(typeof(GameBloomPrecisionPatch), nameof(Prefix)),
                    transpiler: new HarmonyMethod(typeof(GameBloomPrecisionPatch), nameof(Transpiler)));
                _harmony = harmony;
                if (_replaced == 1)
                {
                    MTEUtils.LogDebug("ゲームのブルーム: 色バッファの写しの確保 1 か所を差し替えました");
                }
                else
                {
                    MTEUtils.LogWarning("ゲームのブルーム: ほかのパッチを通った後の写しの確保が {0} か所で、差し替えませんでした。ゲームのブルームが ON の間は、64bit でも階調の段が残ります", _replaced);
                }
            }
            catch (Exception e)
            {
                // 例外を Initialize へ投げ返す形は採らない。初期化が途中で止まり、エフェクトとウィンドウまで動かなくなる
                MTEUtils.LogError("ゲームのブルーム: パッチに失敗しました。ゲームのブルームが ON の間は、64bit でも階調の段が残ります。{0}", e);
                TryUnpatch(harmony);
            }
        }

        /// <summary>パッチを外す。外せなかったらエラーを出し、当てたままとして扱う (例外は投げない)</summary>
        public static void Uninstall()
        {
            if (_harmony != null && TryUnpatch(_harmony))
            {
                _harmony = null;
            }
        }

        private static bool TryUnpatch(Harmony harmony)
        {
            try
            {
                harmony.UnpatchSelf();
                return true;
            }
            catch (Exception e)
            {
                // 例外を呼び出し元へ返す形は採らない。プラグインの初期化と後始末の残りが止まる
                MTEUtils.LogError("ゲームのブルーム: パッチを外せませんでした。{0}", e);
                return false;
            }
        }

        private static bool IsDefaultTemporaryRT(CodeInstruction instruction)
        {
            return instruction.Calls(DefaultTemporaryRT);
        }

        private static void Prefix(ref RenderingData renderingData)
        {
            _cameraFormat = renderingData.cameraData.cameraTargetDescriptor.graphicsFormat;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            var matches = list.Count(IsDefaultTemporaryRT);
            _replaced = 0;
            // 元の命令列での数だけを信じる案は採らない。先に当たったほかのプラグインの transpiler が呼び出しを消す・増やすことがある
            if (matches != 1)
            {
                return list;
            }
            foreach (var instruction in list)
            {
                if (IsDefaultTemporaryRT(instruction))
                {
                    // 命令を作り直す形は採らない。分岐先のラベルと例外ブロックが外れる
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(GameBloomPrecisionPatch), nameof(GetColorCopyRT));
                }
            }
            _replaced = 1;
            return list;
        }

        /// <summary>
        /// ゲームのブルームが呼ぶ GetTemporaryRT(nameID, width, height) の代わり。
        /// 色バッファが 64bit なら同じ形式で、ほかは元の呼び出しのまま (既定の形式・Point・深度なし) 確保する
        /// </summary>
        private static void GetColorCopyRT(CommandBuffer cmd, int nameID, int width, int height)
        {
            if (_cameraFormat == GraphicsFormat.R16G16B16A16_SFloat)
            {
                cmd.GetTemporaryRT(nameID, width, height, 0, FilterMode.Point, _cameraFormat);
                return;
            }
            cmd.GetTemporaryRT(nameID, width, height);
        }
    }
}
