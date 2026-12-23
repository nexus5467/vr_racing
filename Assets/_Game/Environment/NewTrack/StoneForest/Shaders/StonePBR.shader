// 风化石 PBR（三平面世界空间投影）
// 目标：干掉 MegaStone 的"海绵感"——用真实扫描岩石贴图提供高频细节与硬棱。
// 约束：石柱/石环 FBX 完全没有 UV、没有切线，导入后子节点 scale=100，
//       所以所有采样必须走 **world space 三平面**，法线自己从世界坐标重建。
//   · 反照率：两套尺度（基频 + 细节亮度倍频）打破平铺感
//   · 法线：真实法线贴图三平面 + Whiteout blend，按世界法线重建切线基
//   · 冷灰青：贴图本身偏暖棕，用亮度映射统一到场景的冷灰青
//   · 保留：大尺度色块变化、沉积层理、朝上落尘、凹陷自遮蔽
Shader "VRRacing/StonePBR"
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

        // 砌块错缝：横向石缝 + 每层色差 + 缝口倒角。这是"人工雕刻/砌筑"的观感来源。
        // 用世界 Y 做层号，柱子是竖直的所以正好；远处按距离淡出，避免摩尔纹。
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

        // 柱面投影：由 PillarCylinderUV 组件逐根柱子写入（MaterialPropertyBlock）。
        // w = 柱半径（米）；w<=0.05 时自动退回三平面，所以环等其他物体共用本 shader 不受影响。
        [HideInInspector] _PillarCenter("Pillar Axis Center (xyz) / Radius (w)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _PillarAngle("Pillar Seam Azimuth (rad)", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_AlbedoTex);   SAMPLER(sampler_AlbedoTex);
        TEXTURE2D(_NormalTex);   SAMPLER(sampler_NormalTex);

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
            float4 _PillarCenter;
            float  _PillarAngle;
        CBUFFER_END

        // ---------- 便宜的 3D value noise（只用来做大尺度色块变化，不用来做表面细节） ----------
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

        // 砌缝剖面：1 = 石面，0 = 缝底（缝宽只占层高的 4%，才像凿出来的）
        float CourseFace(float c)
        {
            return smoothstep(0.0, 0.02, c) * smoothstep(1.0, 0.98, c);
        }

        // ---------- 三平面 ----------
        float3 TriBlend(float3 n)
        {
            float3 b = pow(abs(n), _BlendSharpness);
            b /= max(dot(b, float3(1, 1, 1)), 1e-4);
            return b;
        }

        float3 TriAlbedo(float3 p, float3 b, float scale)
        {
            float3 px = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, p.zy * scale).rgb;
            float3 py = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, p.xz * scale).rgb;
            float3 pz = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, p.xy * scale).rgb;
            return px * b.x + py * b.y + pz * b.z;
        }

        // Whiteout blend 三平面法线：贴图存的是线性 RGB 编码法线（*2-1 解码）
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

        // 柱面 UV：绕柱轴环绕，u = 方位角 × 半径（保证世界空间纹理密度均匀）。
        // 接缝落在 _PillarAngle 指定的方位上（安装时逐根柱子朝"背对赛道"方向写），从路面看不到。
        float2 CylUV(float3 p, float3 c, float radius, float seamAz)
        {
            float3 d = p - c;
            float a = atan2(d.z, d.x) - seamAz;
            a = frac((a + 3.14159265) / 6.28318531) * 6.28318531 - 3.14159265;
            return float2(a * radius, p.y);
        }

        // 单平面 UV 的法线扰动：切线基 (T, cross(n,T), n)
        float3 PlaneNormal(float2 uv, float3 n, float3 T, float scale)
        {
            float3 t = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv * scale).xyz * 2.0 - 1.0;
            float3 B = cross(n, T);
            return normalize(t.x * T + t.y * B + t.z * n);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../../../../NEW_R10/Shaders/R146Air.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 pillarData : TEXCOORD1; // 离线烘焙的柱轴心(xyz)+半径(w)，替代 MaterialPropertyBlock 恢复 SRP Batcher
                float2 pillarMeta : TEXCOORD2; // x = seamAngleRad，y = 1 表示已烘焙
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogCoord   : TEXCOORD2;
                float4 pillarData : TEXCOORD3;
                float2 pillarMeta : TEXCOORD4;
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
                o.pillarData = input.pillarData;
                o.pillarMeta = input.pillarMeta;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 p    = i.positionWS;
                float3 n0   = normalize(i.normalWS);
                float3 b    = TriBlend(n0);
                float3 camP = GetCameraPositionWS();
                float  camD = distance(p, camP);

                // 优先读取离线烘焙进顶点的柱轴心/半径（无 MPB，完整走 SRP Batcher 与静态合批）；
                // 未烘焙的旧网格自动回退到 MaterialPropertyBlock 的 _PillarCenter/_PillarAngle。
                bool   useBakedPillar = i.pillarMeta.y > 0.5 && i.pillarData.w > 0.05;
                float4 pillarCenter   = useBakedPillar ? i.pillarData : _PillarCenter;
                float  pillarAngle    = useBakedPillar ? i.pillarMeta.x : _PillarAngle;

                // ---------- 反照率：基频 + 近中景细节亮度倍频（远景跳过细节采样降 VR 带宽与闪烁） ----------
                float  cylR      = pillarCenter.w;
                bool   cyled     = cylR > 0.05;
                float2 cuv       = float2(0, 0);
                float3 cT        = float3(1, 0, 0);
                float  yw        = saturate(b.y);
                float  detFade   = 1.0 - smoothstep(110.0, 160.0, camD);
                float3 alb;
                if (cyled)
                {
                    float3 d = p - pillarCenter.xyz;
                    cuv = CylUV(p, pillarCenter.xyz, cylR, pillarAngle);
                    float rl = length(d.xz);
                    if (rl > 1e-3) cT = float3(-d.z, 0.0, d.x) / rl;
                    yw = smoothstep(0.55, 1.0, b.y);
                    float3 aS = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, cuv * _TileBase).rgb;
                    float3 aY = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, p.xz * _TileBase).rgb;
                    alb = lerp(aS, aY, yw);

                    if (detFade > 0.001 && _DetailStrength > 0.001)
                    {
                        float3 dS = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, cuv * _TileDetail).rgb;
                        float3 dY = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, p.xz * _TileDetail).rgb;
                        float3 det = lerp(dS, dY, yw);
                        float  dl  = dot(det, float3(0.2126, 0.7152, 0.0722));
                        float  detailMul = 1.0 + (dl - _DetailMean) * _DetailStrength * 2.0 * detFade;
                        alb *= saturate(detailMul);
                    }
                }
                else
                {
                    alb = TriAlbedo(p, b, _TileBase);
                    if (detFade > 0.001 && _DetailStrength > 0.001)
                    {
                        float3 det = TriAlbedo(p, b, _TileDetail);
                        float  dl  = dot(det, float3(0.2126, 0.7152, 0.0722));
                        float  detailMul = 1.0 + (dl - _DetailMean) * _DetailStrength * 2.0 * detFade;
                        alb *= saturate(detailMul);
                    }
                }

                float lum = dot(alb, float3(0.2126, 0.7152, 0.0722));

                // ---------- 统一到冷灰青：保留亮度结构，丢掉暖棕 ----------
                float3 cold = _BaseColor.rgb * (0.35 + lum * 1.85);
                float3 col  = lerp(alb, cold, _TintStrength) * _Brightness;

                // ---------- 大尺度色块变化（打破贴图平铺感） ----------
                float macro = FBm2(p * _MacroScale);
                col *= lerp(1.0 - _MacroStrength, 1.0 + _MacroStrength * 0.6, macro);

                // 层理/砌缝共用的弯曲扰动（让缝不是死平的一条直线）
                float warp = (VNoise(p * 0.0035) - 0.5) * 22.0;

                // ---------- 砌块错缝：横向石缝 + 每层色差 + 缝口 AO（远景跳过） ----------
                float cfade = 1.0 - smoothstep(_CourseFadeNear, _CourseFadeFar, camD);
                float cH    = max(_CourseH, 0.01);
                float cy    = 0.0;
                if (cfade > 0.001)
                {
                    float cy0   = (p.y + warp * 0.55) / cH;
                    float cid0  = floor(cy0);
                    float cjit  = Hash31(float3(cid0 * 0.53, cid0 * 2.11, 3.7));
                    cy          = cy0 + (cjit - 0.5) * 0.28;
                    float cf    = frac(cy);
                    float cface = CourseFace(cf);
                    float joint = (1.0 - cface) * cfade;
                    float cid   = floor(cy);
                    float chash = Hash31(float3(cid * 0.37, cid * 1.91, 5.7));
                    col *= lerp(1.0, 0.78 + 0.44 * chash, _CourseTint * cfade);
                    col *= 1.0 - joint * _CourseAO * lerp(1.15, 0.85, cf);
                }

                // ---------- 沉积层理：只留很轻的层次分隔 ----------
                float sy   = (p.y + warp+.079*p.x-.041*p.z) * _StrataFreq;
                float lf   = frac(sy);
                float seam = smoothstep(0.0, 0.05, lf) * smoothstep(1.0, 0.95, lf);
                col *= lerp(1.0 - _StrataStrength, 1.0, seam);

                // ---------- 贴图自身的暗缝再压一档（凹陷自遮蔽） ----------
                float recess = saturate((0.20 - lum) * 3.2);
                col *= 1.0 - recess * _RecessAO * 0.5;

                // ---------- 朝上的面落尘土 ----------
                float up = saturate(n0.y);
                col = lerp(col, col * 0.60 + _DustColor.rgb * 0.40, pow(up, 2.5) * _DustAmount);

                // ---------- 法线：真实贴图起伏（远景 >260m 跳过法线采样降 VR 带宽与闪烁） ----------
                float normFade = 1.0 - smoothstep(180.0, 260.0, camD);
                float3 n = n0;
                if (normFade > 0.001 && _NormalStrength > 0.001)
                {
                    float3 nPert;
                    if (cyled)
                    {
                        float3 nS = PlaneNormal(cuv, n0, cT, _TileBase);
                        nPert = normalize(lerp(nS, n0, saturate(b.y * 1.5)));
                    }
                    else
                    {
                        nPert = TriNormal(p, n0, b, _TileBase);
                    }
                    n = normalize(n0 + (nPert - n0) * (_NormalStrength * normFade));
                }

                // 砌缝倒角：缝上下沿的法线往 ∓Y 掰一点，光打上去能看到一道棱
                if (cfade > 0.001 && _CourseBevel > 0.001)
                {
                    float eC = 1.0 / (cH * 4.0);
                    float fA = CourseFace(frac(cy + eC));
                    float fB = CourseFace(frac(cy - eC));
                    n = normalize(n + float3(0.0, -(fA - fB) * _CourseBevel * cfade, 0.0));
                }

                // ---------- 粗糙度 ----------
                float smoothness = lerp(_SmoothnessMin, _SmoothnessMax, saturate(lum * 1.6 + macro * 0.4));

                SurfaceData surf = (SurfaceData)0;
                // Limestone channels run downhill. Moss collects on ledges and in sheltered joints.
                float2 axis=float2(.67*p.x+.79*p.z,p.y);
                float flutes=R146Noise(axis*float2(.287,.019)+warp*.17);
                float veins=R146Noise(axis*float2(1.47,.098)+flutes);
                float wash=smoothstep(.42,.92,flutes*.73+veins*.32);
                float shelter=saturate(up*.64+recess*.19+.39*flutes+.22*veins);
                float moss=smoothstep(.59,.91,shelter)*(1-smoothstep(49,158,p.y)*.65);
                col*=lerp(half3(.98,.966,.92),half3(.52,.606,.67),wash*(1-up));
                col=lerp(col,col*half3(.46,.68,.36)+half3(.014,.027,.008),moss*.71);
                surf.albedo     = col;
                surf.alpha      = 1.0;
                surf.metallic   = 0.0;
                surf.smoothness = smoothness;
                surf.normalTS   = half3(0, 0, 1);   // 法线已在世界空间改好
                surf.occlusion  = 1.0;
                surf.specular   = 0.0;

                InputData inputData = (InputData)0;
                inputData.positionWS            = p;
                inputData.normalWS              = n;
                inputData.viewDirectionWS       = SafeNormalize(camP - p);
                inputData.shadowCoord           = TransformWorldToShadowCoord(p);
                inputData.fogCoord              = i.fogCoord;
                inputData.bakedGI               = SampleSH(n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);

                half4 color = UniversalFragmentPBR(inputData, surf);
                color.rgb=R146Day(color.rgb,p,n0,camD,.81);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct V
            {
                float4 positionCS : SV_POSITION;
            };

            V ShadowVert(A input)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirWS = normalize(_LightPosition - posWS);
            #else
                float3 lightDirWS = _LightDirection;
            #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, lightDirWS));
            #if UNITY_REVERSED_Z
                posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = posCS;
                return o;
            }

            half4 ShadowFrag(V input) : SV_Target { return 0; }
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
            #pragma multi_compile_instancing

            struct A
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct V
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            V DepthVert(A input)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }
            half4 DepthFrag(V input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
