// _MainTex の RGB を描画先へ写す。描画先のアルファは書かずに残す
Shader "Hidden/CRC3D3/CopyColorKeepAlpha"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
    }
    SubShader
    {
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            ColorMask RGB

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            float4 frag(v2f_img i) : SV_Target
            {
                return float4(tex2D(_MainTex, i.uv).rgb, 1);
            }
            ENDCG
        }
    }
}
