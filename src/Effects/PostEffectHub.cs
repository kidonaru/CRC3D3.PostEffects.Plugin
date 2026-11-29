using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CRC3D3.PostEffects.Plugin
{
	/// <summary>
	/// MTE 由来の 3 エフェクト (パラフィン/距離フォグ/リムライト) の共有ホスト。
	/// 1 枚の PostEffect マテリアルへキーワード切替でエフェクトを積み、
	/// 描画は段コンポーネント (PostEffectHubOpaqueStage / PostEffectHubPostStage) から呼ばれる
	/// </summary>
	[RequireComponent(typeof(Camera))]
	public class PostEffectHub : MonoBehaviour
	{
		public PostEffectContext context = new PostEffectContext();

		private readonly List<PostEffectModelBase> _models = new List<PostEffectModelBase>();

		// 値が null のキーは、読込に失敗した段 (資源を返すまで読み直さない)
		private readonly Dictionary<HubStage, Material> _materials = new Dictionary<HubStage, Material>();

		private int _refreshedFrame = -1;

		private readonly ActivationEdges _activationEdges = new ActivationEdges();

		private static PostEffectHub _current;

		void Awake()
		{
			_models.Add(new ColorParaffinEffectModel());
			_models.Add(new DistanceFogEffectModel());
			_models.Add(new RimlightEffectModel());
			context.camera = GetComponent<Camera>();
			foreach (var model in _models)
			{
				model.Init(context);
			}
		}

		void OnDisable()
		{
			Deactivate();
		}

		void OnDestroy()
		{
			Deactivate();
		}

		/// <summary>
		/// go に Hub と段コンポーネント 2 つを (無ければ無効状態で) 付けて Hub を返す。go が null なら null。
		/// 別のカメラに前の Hub が残っていれば、その Hub を止める
		/// </summary>
		public static PostEffectHub GetOrAdd(GameObject go)
		{
			if (go == null)
			{
				return null;
			}

			var hub = go.GetComponent<PostEffectHub>();
			if (hub == null)
			{
				hub = go.AddComponent<PostEffectHub>();
			}
			AddStageIfMissing<PostEffectHubOpaqueStage>(go);
			AddStageIfMissing<PostEffectHubPostStage>(go);

			if (_current != null && _current != hub)
			{
				_current.Deactivate();
			}
			_current = hub;
			return hub;
		}

		/// <summary>go に付いている Hub。無ければ null</summary>
		public static PostEffectHub Find(GameObject go)
		{
			return go != null ? go.GetComponent<PostEffectHub>() : null;
		}

		private static void AddStageIfMissing<T>(GameObject go) where T : PostEffectHubStageBase
		{
			if (go.GetComponent<T>() == null)
			{
				go.AddComponent<T>().enabled = false;
			}
		}

		public static Material LoadMaterial(string shaderName)
		{
			var shader = EffectShaders.GetShader(EffectShaders.PostEffects, shaderName);
			if (shader == null)
			{
				return null;
			}
			var material = new Material(shader);
			material.hideFlags = HideFlags.HideAndDontSave;
			return material;
		}

		/// <summary>
		/// モデルを今の設定で組み直し、段コンポーネントの有効/無効を決める。1 フレームに 1 回だけ働く。
		/// 両段とも要らなくなったら GPU 資源を返す
		/// </summary>
		public void Refresh()
		{
			if (_refreshedFrame == Time.frameCount)
			{
				return;
			}
			_refreshedFrame = Time.frameCount;

			if (!PostEffectManager.instance.isApplying)
			{
				Deactivate();
				return;
			}

			for (var i = 0; i < _models.Count; i++)
			{
				var model = _models[i];
				model.Init(context);
				model.OnPreRender();
				// 段が無効→有効に変わるときだけ解除する形は採らない。同じ段の別モデルが有効な間は、OFF→ON しても故障扱いが残る
				if (_activationEdges.Rise(i, model.active))
				{
					LegacyEffectHost.instance.ClearFault(GetStage(model.stage));
				}
			}

			var opaqueActive = HubStageInput.IsActive(_models, HubStage.Opaque);
			var postActive = HubStageInput.IsActive(_models, HubStage.Post);
			SetStageEnabled(GetStage(HubStage.Opaque), opaqueActive);
			SetStageEnabled(GetStage(HubStage.Post), postActive);

			if (!opaqueActive && !postActive)
			{
				ReleaseResources();
			}
		}

		/// <summary>段コンポーネントを無効にし、モデルの GPU 資源とマテリアルを返す</summary>
		public void Deactivate()
		{
			SetStageEnabled(GetStage(HubStage.Opaque), false);
			SetStageEnabled(GetStage(HubStage.Post), false);
			ReleaseResources();
		}

		private PostEffectHubStageBase GetStage(HubStage stage)
		{
			return stage == HubStage.Opaque
				? (PostEffectHubStageBase)GetComponent<PostEffectHubOpaqueStage>()
				: GetComponent<PostEffectHubPostStage>();
		}

		private static void SetStageEnabled(PostEffectHubStageBase stage, bool enabled)
		{
			if (stage != null)
			{
				stage.enabled = enabled;
			}
		}

		private void ReleaseResources()
		{
			foreach (var model in _models)
			{
				model.Dispose();
			}
			foreach (var material in _materials.Values)
			{
				if (material != null)
				{
					DestroyImmediate(material);
				}
			}
			_materials.Clear();
			_activationEdges.Reset();
			HeadMask.Release();
		}

		/// <summary>stage の active なモデルが要る深度入力</summary>
		public DepthInput GetDepthInput(HubStage stage)
		{
			return HubStageInput.Collect(_models, stage);
		}

		/// <summary>段コンポーネントの OnPreCull から呼ぶ。CharacterMask は Camera.Render を伴うため描画前にしか描けない</summary>
		public void OnPreCullFromStage()
		{
			if (!PostEffectManager.instance.isApplying)
			{
				return;
			}

			foreach (var model in _models)
			{
				model.Init(context);
				if (model.needsCharacterMask)
				{
					CharacterMask.Render(context.camera);
					break;
				}
			}
		}

		/// <summary>stage のモデルを source に掛けて destination へ書く。マテリアルが無ければ素通しする</summary>
		public void Render(HubStage stage, RenderTexture source, RenderTexture destination)
		{
			var material = GetMaterial(stage);
			if (material == null)
			{
				Graphics.Blit(source, destination);
				return;
			}

			var available = DepthNormalsSupplier.IsSupplied(context.camera) ? DepthInput.DepthNormals : DepthInput.Depth;
			var isExtraBlend = false;
			foreach (var model in _models)
			{
				if (model.stage != stage)
				{
					continue;
				}
				// 法線を作れなかったフレームに段ごと飛ばす形は採らない。同じ段の法線の要らないモデルまで消える
				if (!HubStageInput.CanDraw(model, stage, available))
				{
					material.DisableKeyword(model.keyword);
					continue;
				}
				model.Prepare(material);
				isExtraBlend |= model.isExtraBlend;
			}

			PostEffectModelBase.SetKeyword(material, "DEBUG_VIEW", HubStageInput.IsDebugView(_models, stage, available));
			PostEffectModelBase.SetKeyword(material, "EXTRA_BLEND", isExtraBlend);

			var headMask = NeedsHeadMask(stage, available) ? BuildHeadMask(source.width, source.height) : null;
			try
			{
				material.SetTexture(Uniforms._HeadMaskTex, headMask != null ? (Texture)headMask : Texture2D.blackTexture);
				Graphics.Blit(source, destination, material);
			}
			finally
			{
				material.SetTexture(Uniforms._HeadMaskTex, Texture2D.blackTexture);
				if (headMask != null)
				{
					RenderTexture.ReleaseTemporary(headMask);
				}
			}
		}

		private bool NeedsHeadMask(HubStage stage, DepthInput available)
		{
			foreach (var model in _models)
			{
				if (model.stage == stage && model.active && model.needsHeadMask && HubStageInput.CanDraw(model, stage, available))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// 頭部スロットの Renderer を R=顔 / G=髪 に塗り分けた width x height の一時 RT を描いて返す。
		/// 呼び出し側が ReleaseTemporary すること。マテリアルが無ければ null
		/// </summary>
		private RenderTexture BuildHeadMask(int width, int height)
		{
			var face = HeadMask.faceMaterial;
			var hair = HeadMask.hairMaterial;
			var camera = context.camera;
			if (face == null || hair == null || camera == null)
			{
				return null;
			}

			List<Renderer> faceRenderers, hairRenderers;
			HeadMask.CollectRenderers(out faceRenderers, out hairRenderers);

			var rt = RenderTexture.GetTemporary(width, height, 24, CharacterMask.preferredRGFormat, RenderTextureReadWrite.Linear);
			rt.name = "PostEffectsHeadMask";
			var previousActive = RenderTexture.active;
			var buffer = new CommandBuffer { name = "PostEffects.HeadMask" };
			GL.PushMatrix();
			try
			{
				var view = camera.worldToCameraMatrix;
				// GL.GetGPUProjectionMatrix を通す形は採らない。SetViewProjectionMatrices が GPU 向けに変換するので二重になり、深度の比較が逆になる
				var projection = camera.projectionMatrix;
				buffer.SetRenderTarget(rt);
				buffer.ClearRenderTarget(true, true, Color.black);
				buffer.SetViewProjectionMatrices(view, projection);
				// 顔を先に描く形は採らない。ColorMask は他のチャンネルを消さないので、髪が手前の画素にも R が残る
				DrawRenderers(buffer, hairRenderers, hair, camera);
				DrawRenderers(buffer, faceRenderers, face, camera);
				Graphics.ExecuteCommandBuffer(buffer);
			}
			catch
			{
				RenderTexture.ReleaseTemporary(rt);
				throw;
			}
			finally
			{
				buffer.Release();
				GL.PopMatrix();
				RenderTexture.active = previousActive;
			}
			return rt;
		}

		private static readonly List<Material> HeadMaskMaterials = new List<Material>();

		private static void DrawRenderers(CommandBuffer buffer, List<Renderer> renderers, Material material, Camera camera)
		{
			foreach (var renderer in renderers)
			{
				if (!HeadMask.IsDrawable(renderer, camera))
				{
					continue;
				}
				renderer.GetSharedMaterials(HeadMaskMaterials);
				var submeshCount = HeadMaskMaterials.Count;
				for (var sub = 0; sub < submeshCount; sub++)
				{
					buffer.DrawRenderer(renderer, material, sub, 0);
				}
			}
		}

		private Material GetMaterial(HubStage stage)
		{
			Material material;
			if (!_materials.TryGetValue(stage, out material))
			{
				material = LoadMaterial("PostEffect");
				_materials[stage] = material;
			}
			return material;
		}

		private static class Uniforms
		{
			internal static readonly int _HeadMaskTex = Shader.PropertyToID("_HeadMaskTex");
		}
	}
}
