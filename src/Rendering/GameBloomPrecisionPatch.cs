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
        private static GraphicsFormat _cameraFormat;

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
                harmony.Patch(method,
                    prefix: new HarmonyMethod(typeof(GameBloomPrecisionPatch), nameof(Prefix)),
                    transpiler: new HarmonyMethod(typeof(GameBloomPrecisionPatch), nameof(Transpiler)));
                _harmony = harmony;
                MTEUtils.LogDebug("ゲームのブルーム: 色バッファの写しの確保 1 か所を差し替えました");
            }
            catch (Exception e)
            {
                // 例外を Initialize へ投げ返す形は採らない。初期化が途中で止まり、エフェクトとウィンドウまで動かなくなる
                harmony.UnpatchSelf();
                MTEUtils.LogError("ゲームのブルーム: パッチに失敗しました。ゲームのブルームが ON の間は、64bit でも階調の段が残ります。{0}", e);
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
            foreach (var instruction in instructions)
            {
                if (IsDefaultTemporaryRT(instruction))
                {
                    // 命令を作り直す形は採らない。分岐先のラベルと例外ブロックが外れる
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(GameBloomPrecisionPatch), nameof(GetColorCopyRT));
                }
                yield return instruction;
            }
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
