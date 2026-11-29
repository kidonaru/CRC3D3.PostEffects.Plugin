using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class DistanceFogEffectModel : PostEffectModelBase
	{
		// MTE 原典は 1 だったが、シェーダーのループ化に合わせて他エフェクトと同じ 4 に増量
		public static readonly int MAX_FOG_COUNT = 4;

		// シェーダー側 StructuredBuffer と 1:1 のレイアウトを保証する (既定の Auto は順序保証がない)
		[System.Serializable]
		[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
		public struct DistanceFogBuffer
		{
			public Color color1;
			public Color color2;
			public float fogStart;
			public float fogEnd;
			public float fogExp;
			public float useNormal;
			public float useAdd;
			public float useMultiply;
			public float useOverlay;
			public float useSubstruct;
		}

		private DistanceFogBuffer[] _fogBuffers = new DistanceFogBuffer[MAX_FOG_COUNT];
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
				return HubStage.Opaque;
			}
		}

		public override DepthInput depthInput
		{
			get
			{
				return DepthInput.Depth;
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
				return "DISTANCE_FOG";
			}
		}

		public DistanceFogEffectSettings settings
		{
			get
			{
				return context.fogSettings;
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
			BuildDistanceFogBuffers();

			if (_enabledCount > 0 && _computeBuffer == null)
			{
				// ストライドは構造体から導出する (固定値だと構造体変更時に SetData の検証例外になる)
				_computeBuffer = new ComputeBuffer(MAX_FOG_COUNT,
					System.Runtime.InteropServices.Marshal.SizeOf(typeof(DistanceFogBuffer)));
			}
		}

		public override void Prepare(Material material)
		{
			if (!active || _computeBuffer == null)
			{
				material.DisableKeyword(keyword);
				return;
			}

			_computeBuffer.SetData(_fogBuffers);

			material.SetBuffer(Uniforms._DistanceFogBuffer, _computeBuffer);
			material.SetInt(Uniforms._DistanceFogCount, _enabledCount);

			material.EnableKeyword(keyword);
		}

		private static class Uniforms
		{
			internal static readonly int _DistanceFogBuffer = Shader.PropertyToID("_DistanceFogBuffer");
			internal static readonly int _DistanceFogCount = Shader.PropertyToID("_DistanceFogCount");
		}

		private void BuildDistanceFogBuffers()
		{
			_enabledCount = 0;
			_enableExtraBlend = false;

			if (!settings.enabled)
			{
				_overflowWarning.ShouldWarn(0, MAX_FOG_COUNT);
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
				if (_enabledCount >= MAX_FOG_COUNT)
				{
					continue;
				}

				if (data.useAdd > 0f || data.useMultiply > 0f || data.useOverlay > 0f || data.useSubstruct > 0f)
				{
					_enableExtraBlend = true;
				}

				_fogBuffers[_enabledCount] = ConvertToBuffer(data);
				++_enabledCount;
			}

			if (_overflowWarning.ShouldWarn(requested, MAX_FOG_COUNT))
			{
				MTEUtils.LogWarning("距離フォグの有効なデータが多すぎます。先頭の {0} 件だけを掛けます", MAX_FOG_COUNT);
			}
		}

		private DistanceFogBuffer ConvertToBuffer(DistanceFogData data)
		{
			var fogStart = data.fogStart;
			var fogEnd = data.fogEnd;

			// 0割り対策
			if (fogStart == fogEnd)
			{
				fogEnd += 0.001f;
			}

			return new DistanceFogBuffer
			{
				color1 = data.color1,
				color2 = data.color2,
				fogStart = fogStart,
				fogEnd = fogEnd,
				fogExp = data.fogExp,
				useNormal = data.useNormal,
				useAdd = data.useAdd,
				useMultiply = data.useMultiply,
				useOverlay = data.useOverlay,
				useSubstruct = data.useSubstruct,
			};
		}
	}
}
