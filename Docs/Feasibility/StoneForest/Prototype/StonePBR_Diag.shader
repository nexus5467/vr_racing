// 诊断用原型：从 StonePBR 复制，加 _DbgMode 开关观察三平面混合的内部状态。
// 目的：定位柱面 45° 竖条接缝的成因（权重突变 / 两路投影 mip 不一致 / 贴图亮度差）。
// 这个文件只用于诊断，不进生产材质，验完删。
Shader "VRRacing/StonePBR_Diag"
{
    Properties
    {
        [MainTexture] _AlbedoTex("Rock Albedo", 2D) = "white" {}
        _NormalTex("Rock Normal (Linear RGB)", 2D) = "bump" {}

        [MainColor] _BaseColor("Cold Tint", Color) = (0.50, 0.545, 0.575, 1)
        _TintStrength("Cold Tint Strength", Range(0, 1)) = 0.78
        _Brightness("Brightness", Range(0.25, 2.5)) = 1.0

        _TileBase("Base Tile (1/m)", Float) = 0.125
        _TileDetail("Detail Tile (1/m)", Float) = 1.15
        _DetailStrength("Detail Strength", Range(0, 1)) = 0.40
        _DetailMean("Detail Mean Luma", Range(0.05, 0.9)) = 0.34

        _MacroScale("Macro Scale (1/m)", Float) = 0.010
        _MacroStrength("Macro Variation", Range(0, 1)) = 0.45

        _NormalStrength("Normal Strength", Range(0, 4)) = 1.30
        _BlendSharpness("Triplanar Sharpness", Range(1, 16)) = 6.0

        _StrataFreq("Strata Frequency (1/m)", Float) = 0.055
        _StrataStrength("Strata Strength", Range(0, 1)) = 0.18

        _CourseH("Course Height (m)", Float) = 3.2
        _CourseTint("Course Tone Variation", Range(0, 1)) = 0.30
        _CourseAO("Course Joint AO", Range(0, 1)) = 0.50
        _CourseBevel("Course Bevel", Range(0, 2)) = 0.70
        _CourseFadeNear("Course Fade Near (m)", Float) = 70
        _CourseFadeFar("Course Fade Far (m)", Float) = 240

        _DustColor("Dust Color", Color) = (0.60, 0.58, 0.52, 1)
        _DustAmount("Dust Amount", Range(0, 1)) = 0.30

        _SmoothnessMin("Smoothness Min", Range(0, 1)) = 0.02
        _SmoothnessMax("Smoothness Max", Range(0, 1)) = 0.15
        _RecessAO("Recess Occlusion", Range(0, 1)) = 0.45

        // ---- 诊断专用 ----
        // 0=生产三平面 1=权重 2=仅X 3=仅Z 4=统一LOD 5=方位角
        // 6=柱面投影(全局柱心) 7=法线对齐平面投影 9=三平面+高锐度
        _DbgMode("Dbg Mode", Float) = 0
        _UnifyMip("Unify Mip", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_AlbedoTex);   SAMPLER(sampler_AlbedoTex);
        TEXTURE2D(_NormalTex);   SAMPLER(sampler_NormalTex);

        // 全局（非 per-material）：柱面投影用的柱心与半径
        float4 _PillarCenter;
        float4 _PillarParams;   // x = radius, y = 角度偏移

        CBUFFER_START(UnityPerMaterial)
            float4 _AlbedoTex_ST;
            float4 _NormalTex_ST;
            half4  _BaseColor;
            half4  _DustColor;
            float  _TintStrength;
            float  _Brightness;
            float  _TileBase;
            float  _TileDetail;
            float  _DetailStrength;
            float  _DetailMean;
            float  _MacroScale;
            float  _MacroStrength;
            float  _NormalStrength;
            float  _BlendSharpness;
            float  _StrataFreq;
            float  _StrataStrength;
            float  _CourseH;
            float  _CourseTint;
            float  _CourseAO;
            float  _CourseBevel;
            float  _CourseFadeNear;
            float  _CourseFadeFar;
            float  _DustAmount;
            float  _SmoothnessMin;
            float  _SmoothnessMax;
            float  _RecessAO;
            float  _DbgMode;
            float  _UnifyMip;
        CBUFFER_END

        float Hash31(float3 p)
        {
            p = frac(p * 0.3183099 + float3(0.1, 0.2, 0.3));
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float VNoise(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
            float n000 = Hash31(i + float3(0, 0, 0));
            float n100 = Hash31(i + float3(1, 0, 0));
            float n010 = Hash31(i + float3(0, 1, 0));
            float n110 = Hash31(i + float3(1, 1, 0));
            float n001 = Hash31(i + float3(0, 0, 1));
            float n101 = Hash31(i + float3(1, 0, 1));
            float n011 = Hash31(i + float3(0, 1, 1));
            float n111 = Hash31(i + float3(1, 1, 1));
            float nx00 = lerp(n000, n100, f.x);
            float nx10 = lerp(n010, n110, f.x);
            float nx01 = lerp(n001, n101, f.x);
            float nx11 = lerp(n011, n111, f.x);
            return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
        }

        float FBm2(float3 p)
        {
            float a = VNoise(p);
            float b = VNoise(p * 2.03 + 11.7);
            return a * 0.667 + b * 0.333;
        }

        float CourseFace(float c)
        {
            return smoothstep(0.0, 0.02, c) * smoothstep(1.0, 0.98, c);
        }

        float3 TriBlend(float3 n, float sharp)
        {
            float3 b = pow(abs(n), sharp);
            b /= max(dot(b, float3(1, 1, 1)), 1e-4);
            return b;
        }

        // ---- 候选 UV：柱面投影（绕 _PillarCenter 的竖直轴） ----
        float2 CylUV(float3 p)
        {
            float3 d = p - _PillarCenter.xyz;
            float ang = atan2(d.z, d.x) + _PillarParams.y;
            return float2(ang * _PillarParams.x, p.y);
        }

        // ---- 候选 UV：法线对齐的切平面投影（无需柱心） ----
        float2 AlignUV(float3 p, float3 n)
        {
            float3 hN = normalize(float3(n.x, 0.0, n.z) + float3(1e-4, 0.0, 1e-4));
            float3 T = normalize(cross(float3(0, 1, 0), hN));
            return float2(dot(p, T), p.y);
        }

        float3 TriAlbedoG(float3 p, float3 b, float scale, float unify)
        {
            float3 px, py, pz;
            if (unify > 0.5)
            {
                float3 dpx = ddx(p), dpy = ddy(p);
                float2 gxx = dpx.zy * scale, gxy = dpy.zy * scale;
                float2 gyx = dpx.xz * scale, gyy = dpy.xz * scale;
                float2 gzx = dpx.xy * scale, gzy = dpy.xy * scale;
                float m = max(max(max(length(gxx), length(gxy)),
                                  max(length(gzx), length(gzy))),
                              max(length(gyx), length(gyy)));
                float2 cx = float2(m, 0.0), cy = float2(0.0, m);
                px = SAMPLE_TEXTURE2D_GRAD(_AlbedoTex, sampler_AlbedoTex, p.zy * scale, cx, cy).rgb;
                py = SAMPLE_TEXTURE2D_GRAD(_AlbedoTex, sampler_AlbedoTex, p.xz * scale, cx, cy).rgb;
                pz = SAMPLE_TEXTURE2D_GRAD(_AlbedoTex, sampler_AlbedoTex, p.xy * scale, cx, cy).rgb;
            }
            else
            {
                px = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, p.zy * scale).rgb;
                py = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, p.xz * scale).rgb;
                pz = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, p.xy * scale).rgb;
            }
            return px * b.x + py * b.y + pz * b.z;
        }

        float3 TriNormal(float3 p, float3 n, float3 b, float scale)
        {
            float3 tx = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, p.zy * scale).xyz * 2.0 - 1.0;
            tx = float3(tx.xy + n.zy, abs(tx.z) * n.x);
            float3 ty = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, p.xz * scale).xyz * 2.0 - 1.0;
            ty = float3(ty.xy + n.xz, abs(ty.z) * n.y);
            float3 tz = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, p.xy * scale).xyz * 2.0 - 1.0;
            tz = float3(tz.xy + n.xy, abs(tz.z) * n.z);
            return normalize(tx.zyx * b.x + ty.xzy * b.y + tz.xyz * b.z);
        }

        // 单平面 UV 下的法线扰动：用 (T, up, n) 重建切线基
        float3 PlaneNormal(float2 uv, float3 n, float3 T, float scale)
        {
            float3 up = float3(0, 1, 0);
            float3 t = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv * scale).xyz * 2.0 - 1.0;
            float3 B = cross(n, T);
            return normalize(t.x * T + t.y * up + t.z * n);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogCoord   : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogCoord = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Luma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);

                float3 p  = i.positionWS;
                float3 n0 = normalize(i.normalWS);
                float sharp = (_DbgMode > 8.5) ? 16.0 : _BlendSharpness;
                float3 b  = TriBlend(n0, sharp);

                // ---- 诊断直出 ----
                if (_DbgMode > 0.5 && _DbgMode < 1.5) return half4(b, 1);
                if (_DbgMode > 1.5 && _DbgMode < 2.5) return half4(TriAlbedoG(p, float3(1,0,0), _TileBase, 0).rgb, 1);
                if (_DbgMode > 2.5 && _DbgMode < 3.5) return half4(TriAlbedoG(p, float3(0,0,1), _TileBase, 0).rgb, 1);
                if (_DbgMode > 4.5 && _DbgMode < 5.5)
                {
                    float az = atan2(n0.z, n0.x) * 0.15915494 + 0.5;
                    return half4(az, az, az, 1);
                }
                float unify      = (_DbgMode > 3.5 && _DbgMode < 4.5) ? 1.0 : _UnifyMip;
                bool  cylMode    = (_DbgMode > 5.5 && _DbgMode < 6.5);
                bool  alignMode  = (_DbgMode > 6.5 && _DbgMode < 7.5);

                float3 alb, det, nPert;
                if (cylMode || alignMode)
                {
                    float2 uv;
                    float3 T;
                    if (cylMode)
                    {
                        uv = CylUV(p);
                        float3 d = p - _PillarCenter.xyz;
                        T = normalize(float3(-d.z, 0.0, d.x));
                    }
                    else
                    {
                        uv = AlignUV(p, n0);
                        T = normalize(cross(float3(0, 1, 0), normalize(float3(n0.x, 0, n0.z) + float3(1e-4, 0, 1e-4))));
                    }
                    float3 aS = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, uv * _TileBase).rgb;
                    float3 aD = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, uv * _TileDetail).rgb;
                    // 顶面仍用 Y 平面投影参与混合，保证柱顶不像被抹平
                    float3 aY = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, p.xz * _TileBase).rgb;
                    float3 dY = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, p.xz * _TileDetail).rgb;
                    alb = lerp(aS, aY, saturate(b.y));
                    det = lerp(aD, dY, saturate(b.y));
                    nPert = PlaneNormal(uv, n0, T, _TileBase);
                }
                else
                {
                    alb = TriAlbedoG(p, b, _TileBase, unify);
                    det = TriAlbedoG(p, b, _TileDetail, unify);
                    nPert = TriNormal(p, n0, b, _TileBase);
                }

                float  dl  = Luma(det);
                float  detailMul = 1.0 + (dl - _DetailMean) * _DetailStrength * 2.0;
                alb *= saturate(detailMul);

                float lum = Luma(alb);
                float3 cold = _BaseColor.rgb * (0.35 + lum * 1.85);
                float3 col  = lerp(alb, cold, _TintStrength) * _Brightness;

                float macro = FBm2(p * _MacroScale);
                col *= lerp(1.0 - _MacroStrength, 1.0 + _MacroStrength * 0.6, macro);

                float warp = (VNoise(p * 0.0035) - 0.5) * 22.0;

                float camD  = distance(p, GetCameraPositionWS());
                float cfade = 1.0 - smoothstep(_CourseFadeNear, _CourseFadeFar, camD);
                float cH    = max(_CourseH, 0.01);
                float cy0   = (p.y + warp * 0.55) / cH;
                float cid0  = floor(cy0);
                float cjit  = Hash31(float3(cid0 * 0.53, cid0 * 2.11, 3.7));
                float cy    = cy0 + (cjit - 0.5) * 0.28;
                float cf    = frac(cy);
                float cface = CourseFace(cf);
                float joint = (1.0 - cface) * cfade;
                float cid   = floor(cy);
                float chash = Hash31(float3(cid * 0.37, cid * 1.91, 5.7));
                col *= lerp(1.0, 0.78 + 0.44 * chash, _CourseTint * cfade);
                col *= 1.0 - joint * _CourseAO * lerp(1.15, 0.85, cf);

                float sy   = (p.y + warp) * _StrataFreq;
                float lf   = frac(sy);
                float seam = smoothstep(0.0, 0.05, lf) * smoothstep(1.0, 0.95, lf);
                col *= lerp(1.0 - _StrataStrength, 1.0, seam);

                float recess = saturate((0.20 - lum) * 3.2);
                col *= 1.0 - recess * _RecessAO * 0.5;

                float up = saturate(n0.y);
                col = lerp(col, col * 0.60 + _DustColor.rgb * 0.40, pow(up, 2.5) * _DustAmount);

                float3 n = normalize(n0 + (nPert - n0) * _NormalStrength);

                float eC = 1.0 / (cH * 4.0);
                float fA = CourseFace(frac(cy + eC));
                float fB = CourseFace(frac(cy - eC));
                n = normalize(n + float3(0.0, -(fA - fB) * _CourseBevel * cfade, 0.0));

                float smoothness = lerp(_SmoothnessMin, _SmoothnessMax, saturate(lum * 1.6 + macro * 0.4));

                SurfaceData surf = (SurfaceData)0;
                surf.albedo     = col;
                surf.alpha      = 1.0;
                surf.metallic   = 0.0;
                surf.smoothness = smoothness;
                surf.normalTS   = half3(0, 0, 1);
                surf.occlusion  = 1.0;
                surf.specular   = 0.0;

                InputData inputData = (InputData)0;
                inputData.positionWS            = p;
                inputData.normalWS              = n;
                inputData.viewDirectionWS       = SafeNormalize(GetCameraPositionWS() - p);
                inputData.shadowCoord           = TransformWorldToShadowCoord(p);
                inputData.fogCoord              = i.fogCoord;
                inputData.bakedGI               = SampleSH(n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);

                half4 color = UniversalFragmentPBR(inputData, surf);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V DepthVert(A input) { V o; o.positionCS = TransformObjectToHClip(input.positionOS.xyz); return o; }
            half4 DepthFrag(V input) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
