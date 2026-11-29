// キャラマスクの遮蔽物。深度だけを書き、後から描くキャラのうち隠れた画素をマスクから外す
Shader "Hidden/CRC3D3/CharMaskOccluder"
{
    SubShader
    {
        Pass
        {
            Cull Back
            ZWrite On
            ZTest LEqual
            ColorMask 0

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
                return 0;
            }
            ENDCG
        }
    }
}
