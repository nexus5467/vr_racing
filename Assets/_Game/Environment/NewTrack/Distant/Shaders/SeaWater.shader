// 冷灰青海面（原型用）：深海色 + 菲涅尔天空反射 + 多向正弦涌浪法线 + 太阳镜面高光
// 约束：场景整体是冷灰青浓雾基调，水面不能偏蓝或偏绿，要跟着雾色走。
// 用的是解析法线（不用贴图、不用切线），一个平面几何即可，VR 开销可忽略。
Shader "VRRacing/SeaWater"
{
    Properties
    {
        [MainColor] _DeepColor("Deep Color", Color) = (0.030, 0.052, 0.060, 1)
        _ShallowColor("Shallow / Grazing Color", Color) = (0.145, 0.190, 0.200, 1)
        _SkyColor("Sky Reflection", Color) = (0.620, 0.680, 0.700, 1)
        _SkyStrength("Sky Reflection Strength", Range(0, 2)) = 1.0

        _RippleStrength("Ripple Slope", Range(0, 1)) = 0.28
        _RippleScale("Ripple Scale", Range(0.2, 4)) = 1.0
        _ScrollSpeed("Scroll Speed", Range(0, 2)) = 0.35

        _SunColor("Sun Specular", Color) = (0.90, 0.86, 0.76, 1)
        _GlintPow("Glint Power", Range(8, 900)) = 220
        _GlintStrength("Glint Strength", Range(0, 8)) = 2.2

        _FresnelPow("Fresnel Power", Range(1, 10)) = 5.0
        _HorizonFade("Horizon Fade (m)", Float) = 900
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry-10"
        }
        LOD 100

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            // 水面可能从上下两侧被看到（俯视赛道 / 贴水飞行），单面剔除会在
            // 一部分角度上直接"消失"，所以两面都画。
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            // 单通道实例化立体渲染（OpenXR m_renderMode = SinglePassInstanced）
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_R160Bank); SAMPLER(sampler_R160Bank);
            float _R160Shore;
            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _SkyColor;
                half4 _SunColor;
                float _SkyStrength;
                float _RippleStrength;
                float _RippleScale;
                float _ScrollSpeed;
                float _GlintPow;
                float _GlintStrength;
                float _FresnelPow;
                float _HorizonFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                return o;
            }

            // 单向正弦涌浪，把梯度累加到 g，把高度累加到 h
            void AddWave(inout float2 g, inout float h, float2 p, float2 dir, float lambda,
                         float amp, float speed, float t)
            {
                float k  = 6.2831853 / max(lambda, 0.01);
                float ph = dot(p, dir) * k + t * speed;
                h += amp * sin(ph);
                g += dir * (k * amp * cos(ph));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 p  = i.positionWS;
                float  t  = _Time.y * _ScrollSpeed;
                float2 xz = p.xz * _RippleScale;

                // 五层涌浪：90 / 41 / 19 / 8.5 / 3.7 m
                // 顶层大涌浪给"整体起伏"，小波长给"细碎反光"。
                float2 g = 0;
                float  h = 0;
                AddWave(g, h, xz, float2( 0.94,  0.34), 90.0, 0.36, 0.22, t);
                AddWave(g, h, xz, float2(-0.42,  0.91), 41.0, 0.19, 0.34, t);
                AddWave(g, h, xz, float2( 0.61, -0.79), 19.0, 0.095, 0.55, t);
                AddWave(g, h, xz, float2(-0.88, -0.47),  8.5, 0.048, 0.90, t);
                AddWave(g, h, xz, float2( 0.26,  0.97),  3.7, 0.022, 1.45, t);
                g *= _RippleStrength;

                float3 n = normalize(float3(-g.x, 1.0, -g.y));

                float3 V = SafeNormalize(GetCameraPositionWS() - p);
                float  ndv = saturate(dot(n, V));

                // 菲涅尔：正视看到的是水本身（深暗），掠射看到的是天（浅灰）
                float fres = pow(1.0 - ndv, _FresnelPow);

                // 远处整体往地平线色靠，避免"近黑远亮"的硬切
                float dCam = distance(p, GetCameraPositionWS());
                float far  = saturate(dCam / max(_HorizonFade, 1.0));

                float3 base = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(fres * 0.75 + far * 0.45));
                float3 col  = lerp(base, _SkyColor.rgb, saturate(fres * _SkyStrength));

                // 涌浪高低带来的一点明暗差：没有这个，整片水就是一块平涂的色块
                col *= 1.0 + h * 0.042;

                // 天光：水面拿不到 SH 时用常量环境提亮，配合"平光"环境模式
                col *= 0.92;

                // 太阳镜面：只在法线把视线反射到太阳附近的极窄角度上出亮斑
                Light ml = GetMainLight();
                float3 H = SafeNormalize(ml.direction + V);
                float  spec = pow(saturate(dot(n, H)), _GlintPow);
                col += _SunColor.rgb * spec * _GlintStrength;

                // 远处的碎浪压平，防止高频法线在雾里闪烁（VR 里最忌讳）
                col = lerp(col, _SkyColor.rgb, far * 0.18);

                // 雾必须逐像素算：整片海只有 4 个顶点，顶点雾坐标插值会把
                // 几公里外的大气深度抹到脚下，整片水会被糊成一片灰白。
                // R160. Project the actual limestone-water intersections in
                // world space. Keep distant open water and the bridge untouched.
                float extent=max(abs(p.x),abs(p.z));
                [branch] if(_R160Shore>.5 && extent<509 && dCam<490){
                    float2 st=p.xz*(1.0/1024.0)+.5;
                    float coast=SAMPLE_TEXTURE2D_LOD(_R160Bank,sampler_R160Bank,st,0).r;
                    float coverage=(1-smoothstep(402,509,extent))*(1-smoothstep(260,490,dCam));
                    float softBank=smoothstep(.14,.95,coast);
                    float shade=coast*coast*coverage;
                    float crest=1-smoothstep(.014,.068,abs(coast-.849-.046*h));
                    float ripple=saturate(.42+.63*h+1.9*g.x-.75*g.y);
                    float3 lagoon=col*float3(.46,.64,.68)+float3(.002,.009,.012);
                    col=lerp(col,lagoon,coverage*softBank);
                    col*=1-.41*shade;
                    col+=float3(.082,.106,.108)*ripple*crest*coverage;
                }
                float fogFactor = ComputeFogFactorZ0ToFar(dCam);
                col = MixFog(col, fogFactor);
                return half4(col, 1.0);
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
            #pragma vertex SV
            #pragma fragment SF
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };
            V SV(A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }
            half4 SF(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
