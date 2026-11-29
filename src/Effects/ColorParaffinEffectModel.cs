using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class ColorParaffinEffectModel : PostEffectModelBase
	{
		public static readonly int MAX_PARAFFIN_COUNT = 4;

		// シェーダー側 StructuredBuffer と 1:1 のレイアウトを保証する (既定の Auto は順序保証がない)
		[System.Serializable]
		[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
		public struct ParaffinBuffer
		{
			public Color color1;
			public Color color2;
			public Vector2 centerPosition;
			public float radiusFar;
			public float radiusNear;
			public Vector2 radiusScale;
			public float useNormal;
			public float useAdd;
			public float useMultiply;
			public float useOverlay;
			public float useSubstruct;
			public float maskMode;
		}

		private ParaffinBuffer[] _paraffinBuffers = new ParaffinBuffer[MAX_PARAFFIN_COUNT];
		private int _enabledCount = 0;
		private bool _enableExtraBlend = false;
		private ComputeBuffer _computeBuffer = null;
		private readonly OverflowWarning _overflowWarning = new OverflowWarning();

		public override bool active
		{
			get
			{
				return settings.enabled && _enabledCount > 0;
			}
		}

		public override HubStage stage
		{
			get
			{
				return HubStage.Post;
			}
		}

		public override bool isDebugView
		{
			get
			{
				return settings.isDebugView;
			}
		}

		public override bool isExtraBlend
		{
			get
			{
				return _enableExtraBlend;
			}
		}

		public override string keyword
		{
			get
			{
				return "PARAFFIN";
			}
		}

		// 有効データにマスク指定があるときだけ CharacterMask の描画を要求する
		public override bool needsCharacterMask
		{
			get
			{
				if (!settings.enabled)
				{
					return false;
				}
				for (int i = 0; i < settings.dataList.Count; i++)
				{
					var data = settings.dataList[i];
					if (data.enabled && data.maskMode != 0)
					{
						return true;
					}
				}
				return false;
			}
		}

		public ColorParaffinEffectSettings settings
		{
			get
			{
				return context.paraffinSettings;
			}
		}

		public override void Dispose()
		{
			if (_computeBuffer != null)
			{
				_computeBuffer.Release();
				_computeBuffer = null;
			}
			_enabledCount = 0;
			_enableExtraBlend = false;
		}

		public override void OnPreRender()
		{
			BuildParaffinBuffers();

			if (_enabledCount > 0 && _computeBuffer == null)
			{
				// ストライドは構造体から導出する (MTE 原典の固定値 24 は実サイズ 22 float と不一致で、
				// Unity 2022.3 は SetData がストライド検証で例外になるため修正)
				_computeBuffer = new ComputeBuffer(MAX_PARAFFIN_COUNT,
					System.Runtime.InteropServices.Marshal.SizeOf(typeof(ParaffinBuffer)));
			}
		}

		public override void Prepare(Material material)
		{
			if (!active || _computeBuffer == null)
			{
				material.DisableKeyword(keyword);
				return;
			}

			_computeBuffer.SetData(_paraffinBuffers);

			material.SetBuffer(Uniforms._ParaffinBuffer, _computeBuffer);
			material.SetInt(Uniforms._ParaffinCount, _enabledCount);
			// マスク未描画フレームは黒 (=マスクなし相当) にフォールバック
			var maskTexture = CharacterMask.texture;
			material.SetTexture(Uniforms._CharMaskTex, maskTexture != null ? (Texture)maskTexture : Texture2D.blackTexture);

			material.EnableKeyword(keyword);
		}

		private static class Uniforms
		{
			internal static readonly int _ParaffinBuffer = Shader.PropertyToID("_ParaffinBuffer");
			internal static readonly int _ParaffinCount = Shader.PropertyToID("_ParaffinCount");
			internal static readonly int _CharMaskTex = Shader.PropertyToID("_CharMaskTex");
		}

		private void BuildParaffinBuffers()
		{
			_enabledCount = 0;
			_enableExtraBlend = false;

			if (!settings.enabled)
			{
				_overflowWarning.ShouldWarn(0, MAX_PARAFFIN_COUNT);
				return;
			}

			var requested = 0;
			for (int i = 0; i < settings.dataList.Count; i++)
			{
				var data = settings.dataList[i];
				if (!data.enabled)
				{
					continue;
				}

				++requested;
				if (_enabledCount >= MAX_PARAFFIN_COUNT)
				{
					continue;
				}

				if (data.useNormal > 0f || data.useMultiply > 0f || data.useOverlay > 0f || data.useSubstruct > 0f)
				{
					_enableExtraBlend = true;
				}

				_paraffinBuffers[_enabledCount] = ConvertToBuffer(data);
				++_enabledCount;
			}

			if (_overflowWarning.ShouldWarn(requested, MAX_PARAFFIN_COUNT))
			{
				MTEUtils.LogWarning("パラフィンの有効なデータが多すぎます。先頭の {0} 件だけを掛けます", MAX_PARAFFIN_COUNT);
			}
		}

        private Vector2 AdjustUV(Vector2 scale, Vector2 pos)
        {
            var centeredUV = pos - new Vector2(0.5f, 0.5f);
            centeredUV.x *= scale.x;
            centeredUV.y *= scale.y;
            return centeredUV + new Vector2(0.5f, 0.5f);
        }

		private ParaffinBuffer ConvertToBuffer(ColorParaffinData data)
		{
			var buffer = new ParaffinBuffer();

			float screenAspect = (float)Screen.width / Screen.height;
			var aspectScale = new Vector2(screenAspect, 1f);

			if (data.radiusScale.x > 0f)
			{
				aspectScale.x /= data.radiusScale.x;
			}
			else
			{
				aspectScale.x *= 10000f;
			}

			if (data.radiusScale.y > 0f)
			{
				aspectScale.y /= data.radiusScale.y;
			}
			else
			{
				aspectScale.y *= 10000f;
			}

			buffer.color1 = data.color1;
			buffer.color2 = data.color2;
			buffer.centerPosition = AdjustUV(aspectScale, data.centerPosition);
			buffer.radiusFar = data.radiusFar;
			buffer.radiusNear = data.radiusNear;
			buffer.radiusScale = aspectScale;
			// マスクが描けない間に保存値をそのまま渡す形は採らない。キャラのみ (2) で効果が消える
			buffer.maskMode = CharacterMask.isAvailable ? data.maskMode : 0;
			buffer.useNormal = data.useNormal;
			buffer.useAdd = data.useAdd;
			buffer.useMultiply = data.useMultiply;
			buffer.useOverlay = data.useOverlay;
			buffer.useSubstruct = data.useSubstruct;

			return buffer;
		}
	}
}
