// 頭部マスクの塗り分け用。_ColorMask で選んだチャンネルにだけ 1 を書く (R=8: 顔, G=4: 髪)
Shader "Hidden/CRC3D3/CharMaskChannel"
{
    Properties
    {
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Pass
        {
            // 裏面を省く形は採らない。髪の裏面だけが見える画素がマスクから抜ける
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask [_ColorMask]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return UnityObjectToClipPos(vertex);
            }

            fixed4 frag() : SV_Target
            {
                return fixed4(1, 1, 1, 1);
            }
            ENDCG
        }
    }
}
