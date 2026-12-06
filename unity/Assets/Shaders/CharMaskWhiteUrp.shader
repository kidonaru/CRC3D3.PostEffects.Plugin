// キャラマスクの上書きマテリアル。描いた画素を白 (1) にする。
// パス 0 はそのまま描く。パス 1 はカメラの深度テクスチャより奥 (背景に隠れた) 画素を捨てる
Shader "Hidden/CRC3D3/CharMaskWhite"
{
    SubShader
    {
        CGINCLUDE
        #include "UnityCG.cginc"

        float4 vert(float4 vertex : POSITION) : SV_POSITION
        {
            return UnityObjectToClipPos(vertex);
        }
        ENDCG

        Pass
        {
            // 裏面を省く形は採らない。髪や布の裏面だけが見える画素がマスクから抜ける
            Cull Off
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            fixed4 frag() : SV_Target
            {
                return fixed4(1, 1, 1, 1);
            }
            ENDCG
        }

        Pass
        {
            Cull Off
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragOccluded

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _ScaledScreenParams;

            // 背景に隠れたとみなす深度差の許容。固定分 (m) と、距離に比例する分 (20m で計 1.1cm)
            static const float BaseDepthToleranceMeters = 0.001;
            static const float RelativeDepthTolerance = 0.0005;

            // デバイス深度 (SV_POSITION.z・深度テクスチャの値) をビュー空間の距離 (m) に直す。
            // 透視投影と平行投影の両方、逆 Z の環境でも正しい値を返す
            float DeviceDepthToEyeDepth(float deviceDepth)
            {
                if (unity_OrthoParams.w > 0.5)
                {
                    #if defined(UNITY_REVERSED_Z)
                    deviceDepth = 1.0 - deviceDepth;
                    #endif
                    return lerp(_ProjectionParams.y, _ProjectionParams.z, deviceDepth);
                }
                return LinearEyeDepth(deviceDepth);
            }

            fixed4 fragOccluded(float4 pos : SV_POSITION) : SV_Target
            {
                // _ScreenParams は採らない。URP ではレンダースケールを掛ける前の大きさで、スケールが 1 以外だと深度を読む位置がずれる
                float2 screenUv = pos.xy / _ScaledScreenParams.xy;
                float sceneEye = DeviceDepthToEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, screenUv));
                float selfEye = DeviceDepthToEyeDepth(pos.z);
                float depthTolerance = BaseDepthToleranceMeters + RelativeDepthTolerance * selfEye;
                // 差の絶対値で見る形は採らない。ゲームのシェーダーがアルファで抜く髪などは深度テクスチャに無く、
                // シーンの深度より手前にあるキャラの画素までマスクから抜ける
                clip(depthTolerance - (selfEye - sceneEye));
                return fixed4(1, 1, 1, 1);
            }
            ENDCG
        }
    }
}
