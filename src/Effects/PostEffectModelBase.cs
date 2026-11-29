using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>PostEffectHub が 1 枚の PostEffect マテリアルへ積むエフェクト 1 種分</summary>
    public abstract class PostEffectModelBase : IHubModelState
	{
		public PostEffectContext context { get; private set; }

		public Camera camera
		{
			get
			{
				return context.camera;
			}
		}

		public abstract bool active { get; }

		public abstract HubStage stage { get; }

		/// <summary>active なときに描画段へ申告する深度入力</summary>
		public virtual DepthInput depthInput
		{
			get
			{
				return DepthInput.None;
			}
		}

		public abstract bool isDebugView { get; }

		public abstract bool isExtraBlend { get; }

		/// <summary>PostEffect シェーダーでこのモデルを有効にするキーワード</summary>
		public abstract string keyword { get; }

		// CharacterMask の描画 (OnPreCull 契機) が必要なモデルは true を返す。
		// active は前フレームの集計に依存するため、設定値から直接判定する実装にすること
		public virtual bool needsCharacterMask
		{
			get
			{
				return false;
			}
		}

		/// <summary>頭部マスク (R=顔 / G=髪) が要るか。設定値から直接判定する</summary>
		public virtual bool needsHeadMask
		{
			get
			{
				return false;
			}
		}

		public void Init(PostEffectContext context)
		{
			this.context = context;
		}

		/// <summary>ComputeBuffer などの GPU 資源を返す。次の OnPreRender で作り直される</summary>
		public abstract void Dispose();

		/// <summary>設定からシェーダーへ渡すバッファを組む。Hub の Refresh から 1 フレームに 1 回呼ばれる</summary>
		public abstract void OnPreRender();

		public abstract void Prepare(Material material);

		public static void SetKeyword(Material material, string keyword, bool enable)
		{
			if (enable)
			{
				material.EnableKeyword(keyword);
			}
			else
			{
				material.DisableKeyword(keyword);
			}
		}
	}
}
