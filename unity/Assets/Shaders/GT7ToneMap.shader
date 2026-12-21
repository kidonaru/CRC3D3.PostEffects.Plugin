Shader "Hidden/CRC3D3/GT7ToneMap"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _InputScale;
            float _Peak;
            float _Mid;
            float _Start;
            float _Width;
            float _Toe;
            float _Blend;
            float _FadeStart;
            float _FadeEnd;
            static const float m1 = 0.1593017578125;
            static const float m2 = 78.84375;
            static const float c1 = 0.8359375;
            static const float c2 = 18.8515625;
            static const float c3 = 18.6875;

            float3 ToPQ(float3 rgb)
            {
                const float3x3 rgbToLms = float3x3(
                    1688, 2146, 262,
                    683, 2951, 462,
                    99, 309, 3688) / 4096.0;
                float3 p = pow(mul(rgbToLms, rgb) / 100.0, m1);
                return pow((c1 + c2 * p) / (1 + c3 * p), m2);
            }

            float3 FromPQ(float3 pq)
            {
                const float3x3 lmsToRgb = float3x3(
                    3.43661, -2.50645, 0.0698454,
                    -0.79133, 1.9836, -0.192271,
                    -0.0259499, -0.0989137, 1.12486);
                float3 p = pow(saturate(pq), 1.0 / m2);
                float3 lms = 100.0 * pow(max(p - c1, 0) / (c2 - c3 * p), 1.0 / m1);
                return max(mul(lmsToRgb, lms), 0);
            }

            float3 Curve(float3 x)
            {
                float3 toe = _Mid * pow(x / _Mid, _Toe);
                float3 shoulder = _Start + _Width * (1 - exp(min(0, _Start - x) / _Width));
                return lerp(lerp(toe, x, smoothstep(0, _Mid, x)), shoulder, step(_Start, x));
            }

            float3 ToneMap(float3 rgb)
            {
                float3 mapped = Curve(rgb);
                float3 src = ToPQ(rgb);
                float3 dst = ToPQ(mapped);
                float intensity = (src.x + src.y) * 0.5;
                float mappedIntensity = (dst.x + dst.y) * 0.5;
                float chroma = 1 - smoothstep(_FadeStart, _FadeEnd, intensity);
                float3 adjusted = FromPQ(mappedIntensity + chroma * (src - intensity));
                return saturate(lerp(mapped, adjusted, _Blend) / _Peak);
            }

            float4 frag(v2f_img i) : SV_Target
            {
                const float3x3 to2020 = float3x3(
                    0.627404, 0.329283, 0.043313,
                    0.069097, 0.919540, 0.011363,
                    0.016391, 0.088013, 0.895596);
                const float3x3 to709 = float3x3(
                    1.660491, -0.587641, -0.072850,
                    -0.124550, 1.132900, -0.008350,
                    -0.018151, -0.100579, 1.118730);
                float4 src = tex2D(_MainTex, i.uv);
                float3 rgb = float3(GammaToLinearSpaceExact(src.r), GammaToLinearSpaceExact(src.g), GammaToLinearSpaceExact(src.b));
                float3 mapped = ToneMap(max(0, mul(to2020, rgb)) * _InputScale);
                rgb = saturate(mul(to709, mapped));
                return float4(LinearToGammaSpaceExact(rgb.r), LinearToGammaSpaceExact(rgb.g), LinearToGammaSpaceExact(rgb.b), src.a);
            }
            ENDCG
        }
    }
}
