using System;
using System.Collections.Generic;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>エフェクトが描画時に読む深度系のテクスチャ</summary>
    [Flags]
    public enum DepthInput
    {
        None = 0,
        /// <summary>_CameraDepthTexture</summary>
        Depth = 1,
        /// <summary>_CameraDepthNormalsTexture (プラグインが深度と URP の法線から作る)</summary>
        Normals = 2,
        DepthNormals = Depth | Normals,
    }

    /// <summary>
    /// 今の設定で要る深度入力を描画ホストへ申告するエフェクトのコンポーネント。
    /// カメラの depthTextureMode を書き換える代わりにこれを実装する
    /// </summary>
    public interface IDepthInputConsumer
    {
        DepthInput depthInput { get; }
    }

    /// <summary>
    /// 法線を申告していても、法線を作れなかったフレームに描画ホストが飛ばさないコンポーネント。
    /// 法線の要らない分だけを自分で描く (DepthNormalsSupplier.IsSupplied で確かめる)
    /// </summary>
    public interface INormalsOptionalConsumer : IDepthInputConsumer
    {
    }

    public static class DepthInputPlanner
    {
        /// <summary>
        /// components それぞれが要る入力の和を返す。法線は深度から作るので、Normals を含むときは Depth も立てる
        /// </summary>
        public static DepthInput Collect<T>(IList<T> components, Func<T, DepthInput> inputOf)
        {
            var result = DepthInput.None;
            for (var i = 0; i < components.Count; i++)
            {
                result |= inputOf(components[i]);
            }
            if ((result & DepthInput.Normals) != 0)
            {
                result |= DepthInput.Depth;
            }
            return result;
        }
    }
}
