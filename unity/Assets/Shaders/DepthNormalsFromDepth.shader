// URP に無い _CameraDepthNormalsTexture を、_CameraDepthTexture から旧来と同じ符号化で作る。
// 法線は深度から復元したビュー空間位置の差分で求める (URP の法線テクスチャには背景の多くが入らないため)
Shader "Hidden/CRC3D3/DepthNormalsFromDepth"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _CameraDepthTexture_TexelSize;
            float4x4 _InvProjection;

            // EncodeFloatRG は 1 を 0 に戻すので、背景を最前面と誤読させない上限
            static const float MaxDepth01 = 1.0 - 1.0 / 65025.0;

            float RawDepth(float2 uv)
            {
                return SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
            }

            bool IsBackground(float raw)
            {
            #if defined(UNITY_REVERSED_Z)
                return raw <= 0.0;
            #else
                return raw >= 1.0;
            #endif
            }

            float3 ViewPosition(float2 uv, float raw)
            {
                float4 clip = float4(uv * 2.0 - 1.0, raw, 1.0);
                float4 view = mul(_InvProjection, clip);
                return view.xyz / view.w;
            }

            // 片側だけの差分は採らない。輪郭で前景と背景を結ぶ斜めの面ができる
            float3 NearerDelta(float3 center, float3 minus, float3 plus)
            {
                float3 forward = plus - center;
                float3 backward = center - minus;
                return abs(forward.z) < abs(backward.z) ? forward : backward;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float raw = RawDepth(uv);
                if (IsBackground(raw))
                {
                    return EncodeDepthNormal(MaxDepth01, float3(0.0, 0.0, 1.0));
                }

                float2 texel = _CameraDepthTexture_TexelSize.xy;
                float2 uvL = uv - float2(texel.x, 0.0);
                float2 uvR = uv + float2(texel.x, 0.0);
                float2 uvD = uv - float2(0.0, texel.y);
                float2 uvU = uv + float2(0.0, texel.y);

                float3 p = ViewPosition(uv, raw);
                float3 dx = NearerDelta(p, ViewPosition(uvL, RawDepth(uvL)), ViewPosition(uvR, RawDepth(uvR)));
                float3 dy = NearerDelta(p, ViewPosition(uvD, RawDepth(uvD)), ViewPosition(uvU, RawDepth(uvU)));
                float3 n = normalize(cross(dx, dy));
                // カメラは原点で -Z を向く。カメラ側を向く法線に揃える
                if (dot(n, p) > 0.0)
                {
                    n = -n;
                }

                float depth01 = min(Linear01Depth(raw), MaxDepth01);
                return EncodeDepthNormal(depth01, n);
            }
            ENDCG
        }
    }
}
