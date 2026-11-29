// キャラマスクの上書きマテリアル。描いた画素を白 (1) にする
Shader "Hidden/CRC3D3/CharMaskWhite"
{
    SubShader
    {
        Pass
        {
            // 裏面を省く形は採らない。髪や布の裏面だけが見える画素がマスクから抜ける
            Cull Off
            ZWrite On
            ZTest LEqual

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
