// カメラの深度テクスチャ (_CameraDepthTexture) を描画先の深度バッファへ写す。色は書かない
Shader "Hidden/CRC3D3/CopyDepth"
{
    SubShader
    {
        Pass
        {
            Cull Off
            ZWrite On
            ZTest Always
            ColorMask 0

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            fixed4 frag(v2f_img i, out float depth : SV_Depth) : SV_Target
            {
                depth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv);
                return 0;
            }
            ENDCG
        }
    }
}
