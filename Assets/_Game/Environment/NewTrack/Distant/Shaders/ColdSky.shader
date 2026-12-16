// 冷灰青天空：渐变 + 柔和云带 + 低对比山脊剪影 + 太阳盘
// 山脊放在skybox里，是为了不受 VR 主相机 far clip=1000m 的限制；
// 几何山脊（distant_scenery.fbx）在更近处提供视差。
Shader "VRRacing/ColdSky"
{
    Properties
    {
        _HorizonColor ("Horizon", Color) = (0.68, 0.74, 0.75, 1)
        _ZenithColor ("Zenith", Color) = (0.17, 0.25, 0.29, 1)
        _CloudColor ("Cloud", Color) = (0.78, 0.81, 0.80, 1)
        _SunColor ("Sun", Color) = (0.94, 0.86, 0.71, 1)
        _FarRidgeColor ("Far Ridge", Color) = (0.41, 0.50, 0.52, 1)
        _MidRidgeColor ("Mid Ridge", Color) = (0.28, 0.37, 0.40, 1)
        _SunDir ("Sun Direction", Vector) = (0.6424, 0.7660, -0.0224, 0)
        _CloudAmount ("Cloud Amount", Range(0, 1)) = 0.30
        _SunDiscCos ("Sun Disc Cosine", Range(0.999, 0.99999)) = 0.99980
        _Glow ("Sun Glow", Range(0, 2)) = 0.75
        _FarRidgeHeight ("Far Ridge Height", Range(0, 0.3)) = 0.078
        _MidRidgeHeight ("Mid Ridge Height", Range(0, 0.3)) = 0.033
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // 单通道实例化立体渲染（OpenXR m_renderMode = SinglePassInstanced）
            // 缺这三个宏时右眼拿不到 per-eye 的 VP 矩阵，右眼天空会变成 clear color。
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _HorizonColor;
                half4 _ZenithColor;
                half4 _CloudColor;
                half4 _SunColor;
                half4 _FarRidgeColor;
                half4 _MidRidgeColor;
                float4 _SunDir;
                float _CloudAmount;
                float _SunDiscCos;
                float _Glow;
                float _FarRidgeHeight;
                float _MidRidgeHeight;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = normalize(input.positionOS.xyz);
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float N2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            // 整数倍频 -> 方位角 0/2pi 接缝天然闭合
            float Ridge(float ang, float base, float amp, float seed)
            {
                float h = base;
                h += amp * 0.42 * sin(2.0 * ang + seed);
                h += amp * 0.27 * sin(5.0 * ang + seed * 1.7);
                h += amp * 0.17 * sin(11.0 * ang + seed * 2.3);
                float r = abs(sin(7.0 * ang + seed * 0.7));
                h += amp * 0.14 * (r * r * r - 0.35);
                return h;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 d = normalize(i.dir);
                float y = d.y;

                // 天空渐变：低空偏亮冷灰，高空压深
                float t = pow(saturate(y * 1.35), 0.72);
                float3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb, t);

                // 太阳：高空的盘 + 很宽的光晕；太阳方位与平行光严格一致
                float sd = dot(d, normalize(_SunDir.xyz));
                float halo = pow(saturate(sd), 22.0) * 0.28 + pow(saturate(sd), 150.0) * 0.42;
                col += _SunColor.rgb * halo * _Glow;
                float disc = smoothstep(_SunDiscCos - 0.00016, _SunDiscCos, sd);
                col = lerp(col, _SunColor.rgb * 1.25, disc * 0.85);

                // 云带：静态、低频，避免 VR 里闪烁；只在中高空出现
                float2 cuv = d.xz / max(y + 0.22, 0.13);
                float n = N2(cuv * 2.1) * 0.68 + N2(cuv * 5.3 + 7.4) * 0.32;
                float band = smoothstep(0.055, 0.15, y) * (1.0 - smoothstep(0.50, 0.78, y));
                float cloud = smoothstep(0.52, 0.72, n) * band * _CloudAmount;
                col = lerp(col, _CloudColor.rgb, cloud);

                // 山脊剪影：后层先画，前层覆盖，形成大气透视
                float ang = atan2(d.z, d.x);
                float farH = Ridge(ang, _FarRidgeHeight, 0.035, 0.7);
                float midH = Ridge(ang, _MidRidgeHeight, 0.022, 2.6);
                col = lerp(col, _FarRidgeColor.rgb, smoothstep(-0.0035, 0.0035, farH - y));
                col = lerp(col, _MidRidgeColor.rgb, smoothstep(-0.0035, 0.0035, midH - y));

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
