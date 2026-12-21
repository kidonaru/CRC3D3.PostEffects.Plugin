Shader "Hidden/CRC3D3/StylisticFog"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _FogColorTexture0 ("Ramp", 2D) = "white" {}
        _FogColorTexture1 ("Height Ramp", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _FogColorTexture0, _FogColorTexture1;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4x4 _InverseViewMatrix;
            float4 _ProjectionScale;
            float4 _SunDirection, _SunColor;
            float _FogEndDistance, _Height, _BaseDensity, _DensityFalloff;
            int _ApplyDistToSkybox, _ApplyHeightToSkybox, _FogPass, _ExpSquared;

            float HeightAmount(float distance, float vertical)
            {
                float h = _DensityFalloff * vertical * distance;
                float integral = abs(h) < 0.001 ? 0.693147 : (1 - exp2(clamp(-h, -80, 80))) / h;
                float density = _BaseDensity * _DensityFalloff * exp2(clamp((_Height - _InverseViewMatrix._m13) * _DensityFalloff, -80, 80));
                return saturate(density * distance * integral);
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float4 src = tex2D(_MainTex, i.uv);
                float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv);
                bool sky = Linear01Depth(raw) >= 0.99999;
                bool useDistance = _FogPass != 1 && (!sky || _ApplyDistToSkybox != 0);
                bool useHeight = _FogPass != 0 && (!sky || _ApplyHeightToSkybox != 0);
                if (!useDistance && !useHeight) return src;

                float2 xy = (i.uv * 2 - 1 + _ProjectionScale.zw) / _ProjectionScale.xy;
                float3 ray = mul((float3x3)_InverseViewMatrix, float3(xy, -1));
                float rayLength = length(ray);
                float3 direction = ray / rayLength;
                float distance = LinearEyeDepth(raw) * rayLength;
                float t = distance / max(_FogEndDistance, 0.0001);
                float d = useDistance ? (_ExpSquared ? 1 - exp(-2.995732 * t * t) : saturate(t)) : 0;
                float h = useHeight ? HeightAmount(distance, direction.y) : 0;
                float4 fog = tex2D(_FogColorTexture0, float2(_FogPass == 3 ? d : saturate(d + h), 0.5));
                fog.rgb = GammaToLinearSpace(fog.rgb);
                if (_FogPass == 3)
                {
                    float4 b = tex2D(_FogColorTexture1, float2(h, 0.5));
                    b.rgb = GammaToLinearSpace(b.rgb);
                    float weight = !useDistance ? 1 : !useHeight ? 0 : saturate(b.a / max(fog.a, 0.00001));
                    fog = lerp(fog, b, weight);
                }

                float3 color = fog.rgb;
                if (_SunDirection.w > 0)
                {
                    float sun = pow(saturate(dot(direction, _SunDirection.xyz)), _SunColor.w);
                    color = lerp(color, GammaToLinearSpace(_SunColor.rgb), sun * _SunDirection.w);
                }
                float3 result = lerp(GammaToLinearSpace(src.rgb), color, saturate(fog.a));
                return float4(LinearToGammaSpace(result), src.a);
            }
            ENDCG
        }
    }
}
