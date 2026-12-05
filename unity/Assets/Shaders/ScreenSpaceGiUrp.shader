// 画面に映っている面からの照り返し（間接光）を足す。
// 手法は Therrien・Levesque・Gilet "Screen Space Indirect Lighting with Visibility Bitmask"（arXiv 2301.11376）の
// 水平線スライス + 可視性ビットマスクで、式は論文から自前で書いた。
Shader "Hidden/CRC3D3/ScreenSpaceGi"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _GiColorTex ("Linear Color (mips)", 2D) = "black" {}
        _GiNormalDepthTex ("View Normal + Distance", 2D) = "black" {}
        _GiResultTex ("Indirect + Distance", 2D) = "black" {}
        _GiCharacterMaskTex ("Character Mask (R)", 2D) = "black" {}
        _ProjParams ("GPU Projection (m00, m11, m02, m12)", Vector) = (1, 1, 0, 0)
        _Radius ("Radius (m)", Float) = 5
        _SliceCount ("Slice Count", Float) = 4
        _StepCount ("Step Count Per Side", Float) = 8
        _Intensity ("Intensity", Float) = 1
        _DarkSuppression ("Dark Suppression", Float) = 1
        _ReceiverTint ("Receiver Tint (1) / Additive (0)", Float) = 1
        _ColorLodBias ("Mip Levels Dropped From Linear Color", Float) = 0
        _DebugUniformSender ("Debug Uniform Sender", Float) = 0
        _DebugShowIndirect ("Debug Show Indirect", Float) = 0
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    Texture2D _MainTex;
    float4 _MainTex_TexelSize;
    Texture2D _GiColorTex;
    Texture2D _GiNormalDepthTex;
    float4 _GiNormalDepthTex_TexelSize;
    Texture2D _GiResultTex;
    float4 _GiResultTex_TexelSize;
    Texture2D _GiCharacterMaskTex;
    Texture2D _CameraDepthTexture;
    Texture2D _CameraDepthNormalsTexture;

    // RT のフィルタ設定に頼るのは採らない。C# 側の作り方しだいで法線と距離が補間され、輪郭で値が混ざる
    SamplerState sampler_PointClamp;
    SamplerState sampler_TrilinearClamp;

    float4 _ProjParams;
    float _Radius;
    float _SliceCount;
    float _StepCount;
    float _Intensity;
    float _DarkSuppression;
    float _ReceiverTint;
    float _ColorLodBias;
    float _DebugUniformSender;
    float _DebugShowIndirect;

    static const float SkyDistance = 10000.0;
    static const float SkyThreshold = 5000.0;
    static const float Thickness = 0.5;
    static const float MaxScreenRadius = 0.4;
    static const int BlurRadius = 4;
    static const float BlurSigmaScale = 0.6;
    static const float BlurSigmaOffset = 0.5;
    static const float BlurDepthRelativeTolerance = 0.02;
    static const float BlurDepthAbsoluteTolerance = 0.01;
    static const float BlurNormalExponent = 16.0;
    static const float TintMax = 2.0;
    static const float DarkReference = 0.2;
    static const float Gamma = 2.2;
    static const float ColorMipMax = 5.0;
    static const float SectorCount = 32.0;
    static const float3 LumaWeights = float3(0.2126, 0.7152, 0.0722);
    static const float Bayer4x4[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    float4 LoadNormalDepth(float2 uv)
    {
        return _GiNormalDepthTex.SampleLevel(sampler_PointClamp, uv, 0);
    }

    /// 画面の uv にある面のビュー空間の −Z（正の距離）。背景と SkyThreshold 以遠は SkyDistance
    float SceneDistance(float2 uv)
    {
        float raw = _CameraDepthTexture.SampleLevel(sampler_PointClamp, uv, 0).r;
    #if defined(UNITY_REVERSED_Z)
        bool background = raw <= 0.0;
    #else
        bool background = raw >= 1.0;
    #endif
        float z = background ? SkyDistance : LinearEyeDepth(raw);
        return z >= SkyThreshold ? SkyDistance : z;
    }

    // z は正の距離。ビュー空間は -Z 向き、uv の y は上
    float3 ViewPos(float2 uv, float z)
    {
        float2 ndc = uv * 2.0 - 1.0;
        return float3((ndc.x + _ProjParams.z) * z / _ProjParams.x, (ndc.y + _ProjParams.w) * z / _ProjParams.y, -z);
    }

    float Bayer4(float2 pix)
    {
        uint2 p = uint2(pix) & 3u;
        return (Bayer4x4[p.y * 4u + p.x] + 0.5) / 16.0;
    }

    float IGN(float2 pix)
    {
        return frac(52.9829189 * frac(dot(pix, float2(0.06711056, 0.00583715))));
    }

    // 視線からの角度 th までの cos(th - n)·|sin th| の積分（GTAO と同じ式）
    float CumCos(float th, float n)
    {
        float a = (cos(n) + 2.0 * th * sin(n) - cos(2.0 * th - n)) * 0.25;
        return th >= 0 ? a : -a;
    }

    float4 FragPrefilter(v2f_img i) : SV_Target
    {
        float3 src = _MainTex.SampleLevel(sampler_PointClamp, i.uv, 0).rgb;
        float3 linearColor = _DebugUniformSender > 0.5 ? float3(1.0, 1.0, 1.0) : pow(max(src, 0.0), Gamma);
        return float4(linearColor, 1.0);
    }

    /// 出力が入力の半分の大きさのとき、入力の 2×2 画素をリニアにしてから平均する（全画面の Prefilter のミップ 1 と同じ値）
    float4 FragPrefilterHalf(v2f_img i) : SV_Target
    {
        if (_DebugUniformSender > 0.5)
        {
            return float4(1.0, 1.0, 1.0, 1.0);
        }
        float2 d = 0.5 * _MainTex_TexelSize.xy;
        float3 sum = pow(max(_MainTex.SampleLevel(sampler_PointClamp, i.uv + float2(-d.x, -d.y), 0).rgb, 0.0), Gamma)
            + pow(max(_MainTex.SampleLevel(sampler_PointClamp, i.uv + float2(d.x, -d.y), 0).rgb, 0.0), Gamma)
            + pow(max(_MainTex.SampleLevel(sampler_PointClamp, i.uv + float2(-d.x, d.y), 0).rgb, 0.0), Gamma)
            + pow(max(_MainTex.SampleLevel(sampler_PointClamp, i.uv + float2(d.x, d.y), 0).rgb, 0.0), Gamma);
        return float4(sum * 0.25, 1.0);
    }

    float4 FragNormalDepth(v2f_img i) : SV_Target
    {
        float z = SceneDistance(i.uv);
        if (z >= SkyThreshold)
        {
            return float4(0.0, 0.0, 1.0, SkyDistance);
        }
        float3 n = normalize(DecodeViewNormalStereo(_CameraDepthNormalsTexture.SampleLevel(sampler_PointClamp, i.uv, 0)));
        if (dot(n, ViewPos(i.uv, z)) > 0.0)
        {
            n = -n;
        }
        return float4(n, z);
    }

    float4 FragGather(v2f_img i) : SV_Target
    {
        float2 uv = i.uv;
        float2 texel = _GiNormalDepthTex_TexelSize.xy;
        float4 center = LoadNormalDepth(uv);
        float z = center.w;
        if (z >= SkyThreshold)
        {
            return float4(0.0, 0.0, 0.0, z);
        }

        float3 P = ViewPos(uv, z);
        float3 N = center.xyz;
        float3 V = normalize(-P);
        float2 pix = uv / texel;
        uint slices = (uint)_SliceCount;
        uint steps = (uint)_StepCount;

        float2 radiusUV = 0.5 * _Radius * _ProjParams.xy / z;
        radiusUV *= min(1.0, MaxScreenRadius / max(radiusUV.x, radiusUV.y));
        float noiseA = Bayer4(pix);
        float noiseB = IGN(pix);
        float3 gi = 0;

        [loop]
        for (uint s = 0; s < slices; s++)
        {
            float phi = UNITY_PI * (s + noiseA) / slices;
            float2 omega = float2(cos(phi), sin(phi));
            float3 dir = float3(omega, 0.0);
            float3 orthoDir = dir - dot(dir, V) * V;
            float3 axis = normalize(cross(dir, V));
            float3 projN = N - axis * dot(N, axis);
            float projLen = max(length(projN), 1e-4);
            float n = (float)sign(dot(orthoDir, projN)) * acos(saturate(dot(projN, V) / projLen));
            float cLo = CumCos(n - UNITY_HALF_PI, n);
            float cHi = CumCos(n + UNITY_HALF_PI, n);
            float sliceW = projLen * (cHi - cLo);
            uint occ = 0u;

            [unroll]
            for (int side = 0; side < 2; side++)
            {
                float sd = side == 0 ? 1.0 : -1.0;
                [loop]
                for (uint k = 0; k < steps; k++)
                {
                    float t = (k + noiseB) / steps;
                    t = t * t;
                    float2 off = omega * (radiusUV * t + texel * (k + 1));
                    float2 suv = uv + sd * off;
                    if (any(suv < 0.0) || any(suv > 1.0))
                    {
                        break;
                    }
                    float4 snd = LoadNormalDepth(suv);
                    float3 dF = ViewPos(suv, snd.w) - P;
                    float3 dB = dF - V * Thickness;
                    float2 frontBackAngles = sd * acos(clamp(float2(dot(normalize(dF), V), dot(normalize(dB), V)), -1.0, 1.0));
                    float2 cl = clamp(frontBackAngles, n - UNITY_HALF_PI, n + UNITY_HALF_PI);
                    float2 sectorRange = saturate((float2(CumCos(cl.x, n), CumCos(cl.y, n)) - cLo) / max(cHi - cLo, 1e-4));
                    float2 mm = float2(min(sectorRange.x, sectorRange.y), max(sectorRange.x, sectorRange.y));
                    uint startBit = min((uint)(mm.x * SectorCount), 31u);
                    uint cnt = (uint)max(0.0, ceil((mm.y - mm.x) * SectorCount));
                    uint mask = 0u;
                    if (cnt > 0u)
                    {
                        mask = cnt >= 32u ? 0xFFFFFFFFu : ((1u << cnt) - 1u);
                    }
                    mask <<= startBit;
                    uint newBits = mask & ~occ;
                    if (newBits != 0u && snd.w < SkyThreshold)
                    {
                        float3 ld = normalize(dF);
                        float facing = saturate(dot(snd.xyz, -ld));
                        float lod = max(min(log2(max(1.0, length(off / texel) / steps)), ColorMipMax) - _ColorLodBias, 0.0);
                        float3 sender = _GiColorTex.SampleLevel(sampler_TrilinearClamp, suv, lod).rgb;
                        gi += countbits(newBits) / SectorCount * sender * sliceW * facing;
                    }
                    occ |= mask;
                }
            }
        }
        gi = saturate(gi / slices);
        return float4(gi, z);
    }

    float4 Blur(float2 uv, float2 direction)
    {
        float4 c = _MainTex.SampleLevel(sampler_PointClamp, uv, 0);
        if (c.a >= SkyThreshold)
        {
            return c;
        }
        float2 dirTexel = _MainTex_TexelSize.xy * direction;
        float3 cn = LoadNormalDepth(uv).xyz;
        float sigma = BlurRadius * BlurSigmaScale + BlurSigmaOffset;
        float3 sum = c.rgb;
        float wsum = 1.0;

        [unroll]
        for (int k = -BlurRadius; k <= BlurRadius; k++)
        {
            if (k == 0)
            {
                continue;
            }
            float2 suv = uv + dirTexel * k;
            float4 sm = _MainTex.SampleLevel(sampler_PointClamp, suv, 0);
            float3 sn = LoadNormalDepth(suv).xyz;
            float w = exp(-(float)(k * k) / (2.0 * sigma * sigma))
                    * exp(-abs(sm.a - c.a) / (c.a * BlurDepthRelativeTolerance + BlurDepthAbsoluteTolerance))
                    * pow(saturate(dot(cn, sn)), BlurNormalExponent);
            sum += sm.rgb * w;
            wsum += w;
        }
        return float4(sum / wsum, c.a);
    }

    float4 FragBlurHorizontal(v2f_img i) : SV_Target
    {
        return Blur(i.uv, float2(1.0, 0.0));
    }

    float4 FragBlurVertical(v2f_img i) : SV_Target
    {
        return Blur(i.uv, float2(0.0, 1.0));
    }

    float4 FragComposite(v2f_img i) : SV_Target
    {
        float2 uv = i.uv;
        float4 src = _MainTex.SampleLevel(sampler_PointClamp, uv, 0);
        float z = SceneDistance(uv);
        if (z >= SkyThreshold)
        {
            return _DebugShowIndirect > 0.5 ? float4(0.0, 0.0, 0.0, src.a) : src;
        }

        float2 texel = _GiResultTex_TexelSize.xy;
        float2 lp = uv / texel - 0.5;
        float2 f = frac(lp);
        float2 base = (floor(lp) + 0.5) * texel;
        float3 acc = 0;
        float wacc = 0;

        [unroll]
        for (int k = 0; k < 4; k++)
        {
            float2 o = float2(k & 1, k >> 1);
            float4 sm = _GiResultTex.SampleLevel(sampler_PointClamp, base + o * texel, 0);
            float bw = (o.x > 0 ? f.x : 1 - f.x) * (o.y > 0 ? f.y : 1 - f.y);
            float w = sm.a >= SkyThreshold ? 0 : bw / (1e-3 + abs(sm.a - z) / z);
            acc += sm.rgb * w;
            wacc += w;
        }
        float3 gi = wacc > 1e-6 ? acc / wacc : 0;
        gi *= 1.0 - _GiCharacterMaskTex.SampleLevel(sampler_PointClamp, uv, 0).r;
        if (_DebugShowIndirect > 0.5)
        {
            return float4(gi, src.a);
        }

        float3 c = pow(max(src.rgb, 0.0), Gamma);
        gi *= _Intensity;
        gi *= lerp(1.0, saturate(max(c.r, max(c.g, c.b)) / DarkReference), _DarkSuppression);
        float3 tint = _ReceiverTint > 0.5 ? min(c / max(dot(c, LumaWeights), 1e-3), TintMax) : 1.0;
        // ガンマ変換の往復結果をそのまま返す案は採らない。RGB111110Float への書き戻しの丸めで、強度 0 でも入力より暗くなる
        float3 result = max(pow(c + gi * tint, 1.0 / Gamma), src.rgb);
        return float4(result, src.a);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            Name "Prefilter"
            CGPROGRAM
            #pragma target 5.0
            #pragma vertex vert_img
            #pragma fragment FragPrefilter
            ENDCG
        }

        Pass
        {
            Name "NormalDepth"
            CGPROGRAM
            #pragma target 5.0
            #pragma vertex vert_img
            #pragma fragment FragNormalDepth
            ENDCG
        }

        Pass
        {
            Name "Gather"
            CGPROGRAM
            #pragma target 5.0
            #pragma vertex vert_img
            #pragma fragment FragGather
            ENDCG
        }

        Pass
        {
            Name "BlurHorizontal"
            CGPROGRAM
            #pragma target 5.0
            #pragma vertex vert_img
            #pragma fragment FragBlurHorizontal
            ENDCG
        }

        Pass
        {
            Name "BlurVertical"
            CGPROGRAM
            #pragma target 5.0
            #pragma vertex vert_img
            #pragma fragment FragBlurVertical
            ENDCG
        }

        Pass
        {
            Name "Composite"
            CGPROGRAM
            #pragma target 5.0
            #pragma vertex vert_img
            #pragma fragment FragComposite
            ENDCG
        }

        // 既存のパスの間に入れる形は採らない。C# 側がパスを番号で指定していて、後ろのパスが別の処理になる
        Pass
        {
            Name "PrefilterHalf"
            CGPROGRAM
            #pragma target 5.0
            #pragma vertex vert_img
            #pragma fragment FragPrefilterHalf
            ENDCG
        }
    }
}
