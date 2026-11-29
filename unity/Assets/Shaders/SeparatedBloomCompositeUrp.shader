// キャラ・背景に分けて掛けたブルームの結果を 1 枚に重ねる。
// キャラの画素はキャラ側の結果だけを使い、背景の光をキャラの上に乗せない。
// 背景の画素は、背景側の結果にキャラから外へ広がった光を、ブルーム本体と同じ合成 (_ScreenBlend) で重ねる
Shader "Hidden/CRC3D3/SeparatedBloomComposite"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
    }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _MaskTex, _CharacterTex, _BackgroundTex;
            float4 _MainTex_TexelSize;
            float _ScreenBlend;

            float4 frag(v2f_img i) : SV_Target
            {
                float2 uvMask = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uvMask.y = 1 - uvMask.y;
                #endif
                float mask = saturate(tex2D(_MaskTex, uvMask).r);
                float3 characters = tex2D(_CharacterTex, i.uv).rgb;
                float3 background = tex2D(_BackgroundTex, i.uv).rgb;

                // 背景の画素で単純に足す形は Screen では採らない。明るい画素ほど白飛びし、分離しないときの見た目と食い違う
                // 背景を飽和せずに Screen 合成する形は採らない。背景が 1 を超えるとキャラの光が減算となり、背景が暗くなる
                float3 screened = background + characters * (1 - saturate(background));
                float3 outside = _ScreenBlend > 0.5 ? screened : characters + background;
                float3 color = lerp(outside, characters, mask);
                return float4(color, tex2D(_MainTex, i.uv).a);
            }
            ENDCG
        }
    }
}
