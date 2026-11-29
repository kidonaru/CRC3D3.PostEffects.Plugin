using System.Collections.Generic;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>Hub 系エフェクトを掛ける描画段。参照元の CameraEvent に当たる</summary>
    public enum HubStage
    {
        /// <summary>不透明物の直後 (参照元の BeforeImageEffectsOpaque)</summary>
        Opaque,
        /// <summary>後処理の段の先頭 (参照元の BeforeImageEffects)</summary>
        Post,
    }

    /// <summary>Hub が段ごとの有効判定に使う、モデルの状態</summary>
    public interface IHubModelState
    {
        HubStage stage { get; }
        bool active { get; }
        DepthInput depthInput { get; }
        bool isDebugView { get; }
    }

    /// <summary>段ごとに、active なモデルだけを集計する</summary>
    public static class HubStageInput
    {
        /// <summary>stage の active なモデルが要る深度入力の和</summary>
        public static DepthInput Collect(IEnumerable<IHubModelState> models, HubStage stage)
        {
            var result = DepthInput.None;
            foreach (var model in models)
            {
                if (model.stage == stage && model.active)
                {
                    result |= model.depthInput;
                }
            }
            return result;
        }

        /// <summary>stage に active なモデルが 1 つでもあるか</summary>
        public static bool IsActive(IEnumerable<IHubModelState> models, HubStage stage)
        {
            foreach (var model in models)
            {
                if (model.stage == stage && model.active)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>model を stage で描けるか。active で、要る深度入力がすべて available にあること</summary>
        public static bool CanDraw(IHubModelState model, HubStage stage, DepthInput available)
        {
            return model.stage == stage && model.active && (model.depthInput & ~available) == 0;
        }

        /// <summary>stage で描けるモデル (CanDraw) のどれかがデバッグ表示を求めているか</summary>
        public static bool IsDebugView(IEnumerable<IHubModelState> models, HubStage stage, DepthInput available)
        {
            foreach (var model in models)
            {
                if (CanDraw(model, stage, available) && model.isDebugView)
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>番号ごとの有効状態を覚え、無効→有効に変わった呼び出しを知らせる</summary>
    public sealed class ActivationEdges
    {
        private readonly List<bool> _active = new List<bool>();

        /// <summary>index の前回の値が false (初回を含む) で、今回 active が true なら true</summary>
        public bool Rise(int index, bool active)
        {
            while (_active.Count <= index)
            {
                _active.Add(false);
            }
            var rose = active && !_active[index];
            _active[index] = active;
            return rose;
        }

        /// <summary>すべての番号を無効だったことにする</summary>
        public void Reset()
        {
            _active.Clear();
        }
    }

    /// <summary>データ数の上限超えを、超えている間に 1 回だけ知らせる</summary>
    public sealed class OverflowWarning
    {
        private bool _warned;

        /// <summary>enabledCount が max を超えた最初の呼び出しで true。max 以下に戻ると再び知らせられる</summary>
        public bool ShouldWarn(int enabledCount, int max)
        {
            if (enabledCount <= max)
            {
                _warned = false;
                return false;
            }
            if (_warned)
            {
                return false;
            }
            _warned = true;
            return true;
        }
    }
}
