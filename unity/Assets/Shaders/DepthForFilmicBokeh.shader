// フィルミックボケの _DepthTex を、参照元のサブカメラ (SceneCapture/RenderDepthCutoutShader) と同じ符号化で
// _CameraDepthTexture から作る。符号化は EncodeFloatRGBA(Linear01Depth)
Shader "Hidden/CRC3D3/DepthForFilmicBokeh"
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

            // EncodeFloatRGBA は 1 を 0 に戻すので、背景を最前面と誤読させない上限
            static const float MaxDepth01 = 1.0 - 1.0 / 65025.0;

            float4 frag(v2f_img i) : SV_Target
            {
                float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv);
            #if defined(UNITY_REVERSED_Z)
                bool background = raw <= 0.0;
            #else
                bool background = raw >= 1.0;
            #endif
                // 参照元どおり背景を 0 (最前面) にすることは採らない。空が手前のボケとして前景に滲む
                float depth01 = background ? MaxDepth01 : min(Linear01Depth(raw), MaxDepth01);
                return EncodeFloatRGBA(depth01);
            }
            ENDCG
        }
    }
}
