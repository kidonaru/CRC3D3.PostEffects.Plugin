// キャラ・背景に分けたブルームを、全画面の描画 1 回で重ねる（標準ブルーム用）。
// SeparatedBloom の切り出し → ブルーム本体の合成 → SeparatedBloomCompositeUrp を領域ごとの全画面の描画で順に行うのと同じ結果になる
Shader "Hidden/CRC3D3/SeparatedBloomDirect"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _MaskTex ("Character Mask (R)", 2D) = "black" {}
        _CharacterBloomTex ("Character Bloom", 2D) = "black" {}
        _BackgroundBloomTex ("Background Bloom", 2D) = "black" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex, _MaskTex, _CharacterBloomTex, _BackgroundBloomTex;
    float4 _MainTex_TexelSize;
    float _Characters;
    float _CharacterIntensity;
    float _BackgroundIntensity;
    float _ScreenBlend;
    float2 _RegionRange;

    float Mask(float2 uv)
    {
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
        #endif
        return saturate(tex2Dlod(_MaskTex, float4(uv, 0, 0)).r);
    }

    /// _Characters が 1 ならキャラの画素だけ、0 なら背景の画素だけを残した元の絵
    float4 Region(float2 uv)
    {
        float mask = Mask(uv);
        return tex2Dlod(_MainTex, float4(uv, 0, 0)) * lerp(1 - mask, mask, _Characters);
    }

    // 縮めてからマスクを掛ける形は採らない。輪郭で隣の領域の明るい画素が混ざり、切り出してから縮めた結果と食い違う
    float4 FragDownsampleMax(v2f_img i) : SV_Target
    {
        float2 d = 0.5 * _MainTex_TexelSize.xy;
        return max(
            max(Region(i.uv + float2(-d.x, -d.y)), Region(i.uv + float2(d.x, -d.y))),
            max(Region(i.uv + float2(-d.x, d.y)), Region(i.uv + float2(d.x, d.y))));
    }

    float4 FragDownsampleAverage(v2f_img i) : SV_Target
    {
        float2 d = 0.5 * _MainTex_TexelSize.xy;
        return 0.25 * (Region(i.uv + float2(-d.x, -d.y)) + Region(i.uv + float2(d.x, -d.y))
            + Region(i.uv + float2(-d.x, d.y)) + Region(i.uv + float2(d.x, d.y)));
    }

    // 合成した値をそのまま重ねる形は採らない。領域ごとに一時 RT へ書いていたときは RT の形式が負の値や 1 を超える値を切り詰めていて、
    // 符号なしの色バッファで明るい画素の Screen 合成が負になると結果が食い違う
    float3 Blend(float3 color, float3 bloom)
    {
        float3 blended = _ScreenBlend > 0.5 ? 1 - (1 - bloom) * (1 - color) : bloom + color;
        return clamp(blended, _RegionRange.x, _RegionRange.y);
    }

    float4 FragComposite(v2f_img i) : SV_Target
    {
        float4 source = tex2D(_MainTex, i.uv);
        float mask = Mask(i.uv);
        float3 characters = Blend(source.rgb * mask, tex2D(_CharacterBloomTex, i.uv).rgb * _CharacterIntensity);
        float3 background = Blend(source.rgb * (1 - mask), tex2D(_BackgroundBloomTex, i.uv).rgb * _BackgroundIntensity);

        // 背景の画素で単純に足す形は Screen では採らない。明るい画素ほど白飛びし、分離しないときの見た目と食い違う
        // 背景を飽和せずに Screen 合成する形は採らない。背景が 1 を超えるとキャラの光が減算となり、背景が暗くなる
        float3 screened = background + characters * (1 - saturate(background));
        float3 outside = _ScreenBlend > 0.5 ? screened : characters + background;
        return float4(lerp(outside, characters, mask), source.a);
    }
    ENDCG

    SubShader
    {
        ZTest Always Cull Off ZWrite Off

        Pass
        {
            Name "DownsampleMax"
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragDownsampleMax
            ENDCG
        }

        Pass
        {
            Name "DownsampleAverage"
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragDownsampleAverage
            ENDCG
        }

        Pass
        {
            Name "Composite"
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragComposite
            ENDCG
        }
    }
}
