// 8bit へ書き出す前の色に ±1/255 の三角分布のノイズを足し、なだらかなグラデーションの階調の段差を目立たなくする。
// ノイズは画素の座標だけで決まり、フレームでは動かない（静止画とスクリーンショットで毎回同じになる）
Shader "Hidden/CRC3D3/Dither"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            Name "Dither"
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            Texture2D _MainTex;
            SamplerState sampler_PointClamp;

            static const float Step8Bit = 1.0 / 255.0;
            static const uint3 FirstChannelSeeds = uint3(1u, 2u, 3u);
            static const uint3 SecondChannelSeeds = uint3(4u, 5u, 6u);
            static const float UniformScale = 1.0 / 16777216.0;

            /// 32bit 整数のハッシュ（Chris Wellons の lowbias32、パブリックドメイン）を成分ごとに掛ける
            uint3 Hash(uint3 x)
            {
                x ^= x >> 16;
                x *= 0x7feb352du;
                x ^= x >> 15;
                x *= 0x846ca68bu;
                x ^= x >> 16;
                return x;
            }

            /// 画素の座標と種から作る (0, 1) の一様乱数。中央値が 0.5 になるよう上位 24bit の区間の中点を返す
            float3 Uniform01(uint2 pixel, uint3 seed)
            {
                uint3 h = Hash(pixel.x + Hash(pixel.y + Hash(seed)));
                return ((h >> 8) + 0.5) * UniformScale;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float4 src = _MainTex.SampleLevel(sampler_PointClamp, i.uv, 0);
                uint2 pixel = uint2(i.pos.xy);
                float3 triangular = Uniform01(pixel, FirstChannelSeeds) + Uniform01(pixel, SecondChannelSeeds) - 1.0;
                // 振幅を一定にする案は採らない。0 と 1 の近くでクランプが片側だけを削り、黒が浮き白が沈む
                float3 amplitude = saturate(min(src.rgb, 1.0 - src.rgb) / Step8Bit);
                return float4(src.rgb + triangular * amplitude * Step8Bit, src.a);
            }
            ENDCG
        }
    }
}
