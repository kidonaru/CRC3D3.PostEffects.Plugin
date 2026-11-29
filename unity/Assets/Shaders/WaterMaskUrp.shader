// 水のマスク。DrawingSettings.overrideShader で元の材質のプロパティを保ったまま描き、
// 元と同じアルファで抜いたうえで、カメラの深度と一致した画素 (最前面に見えている水) だけを白 (1) にする
Shader "Hidden/CRC3D3/WaterMask"
{
    SubShader
    {
        Pass
        {
            // 深度テストは採らない。マスクの RT は深度を持たず、カメラの深度との一致はフラグメントで見る
            Cull Off
            ZWrite Off
            ZTest Always

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            // 元の材質 (MyURP/MyURPShader) のプロパティ
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float _Cutoff;
            float _UVScrollEnable;
            float4 _UVScrollSpeed;

            // 深度一致の許容差。固定分 (m) と、距離に比例する分 (20m で計 1.1cm)
            static const float BaseDepthToleranceMeters = 0.001;
            static const float RelativeDepthTolerance = 0.0005;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                if (_UVScrollEnable > 0.5)
                {
                    o.uv += _UVScrollSpeed.xy * _Time.y;
                }
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float alpha = tex2D(_MainTex, i.uv).a * _Color.a * i.color.a;
                clip(alpha - _Cutoff);

                // 一律の許容差は採らない。遠くで深度の誤差が広がり、近くでは水のすぐ奥の地面まで通る
                float2 screenUv = i.pos.xy / _ScreenParams.xy;
                float sceneEye = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, screenUv));
                float selfEye = LinearEyeDepth(i.pos.z);
                float depthTolerance = BaseDepthToleranceMeters + RelativeDepthTolerance * selfEye;
                clip(depthTolerance - abs(sceneEye - selfEye));
                return fixed4(1, 1, 1, 1);
            }
            ENDCG
        }
    }
}
