// 海底全景透明玻璃隧道着色器 v3（URP 14 + OpenXR SPSI 立体渲染）
// 写实星月夜海玻璃质感：浅中层带有柔和冷银星辉水波焦散，随下潜按指数曲线平滑消散，
// 抵达海底岩洞入口（y <= -94m 或 x <= -7545）后波纹与顶部高光彻底归零，保留微弱亚克力边缘菲涅尔反光凸显深海空间感。
Shader "VRRacing/OceanTunnelGlass"
{
    Properties
    {
        _BaseTint ("Glass Base Tint", Color) = (0.04, 0.14, 0.28, 1)
        _BaseAlpha ("Base Opacity (center)", Range(0.0, 0.4)) = 0.045
        _FresnelColor ("Fresnel Edge Color", Color) = (0.22, 0.48, 0.76, 1)
        _FresnelPower ("Fresnel Power", Range(1.0, 8.0)) = 3.0
        _FresnelAlpha ("Fresnel Opacity", Range(0.0, 0.85)) = 0.30
        _CausticColor ("Caustic Shimmer Color", Color) = (0.44, 0.66, 0.94, 1)
        _CausticStrength ("Caustic Strength", Range(0.0, 2.0)) = 0.34
        _CausticScale ("Caustic Scale", Float) = 0.13
        _CausticSpeed ("Caustic Speed", Float) = 0.48
        _SpecStrength ("Starlight Specular Strength", Range(0.0, 2.0)) = 0.26
        _CausticFadeTopY ("Caustic Full Depth Y", Float) = -12.0
        _CausticZeroY ("Caustic Zero Depth Y (Cave Entrance)", Float) = -94.0
        _CausticZeroX ("Caustic Zero X (Cave Entrance)", Float) = -7545.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "OceanGlassForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseTint;
                half4 _FresnelColor;
                half4 _CausticColor;
                float _BaseAlpha;
                float _FresnelPower;
                float _FresnelAlpha;
                float _CausticStrength;
                float _CausticScale;
                float _CausticSpeed;
                float _SpecStrength;
                float _CausticFadeTopY;
                float _CausticZeroY;
                float _CausticZeroX;
            CBUFFER_END

            #include "../../../../NEW_R10/Shaders/R160Light.hlsl"
            // Bound once per car, synchronised with the existing cockpit spill.
            float4 _R190Plume;
            float4 _R145Scatter;
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float arc         : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.arc = v.uv.x; // Continuous across the twelve canopy facets.
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            float causticPattern(float2 p, float t)
            {
                float a = sin(p.x * 1.7 + t * 1.1 + sin(p.y * 1.3 - t * 0.7));
                float b = sin(p.y * 2.1 - t * 0.9 + sin(p.x * 1.5 + t * 0.8));
                float c = sin((p.x + p.y) * 1.4 + t * 0.6);
                float v = abs(a + b + c * 0.6) * 0.36;
                return pow(saturate(1.0 - v), 3.6);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 n = normalize(i.normalWS);
                float3 eyeRay = GetCameraPositionWS() - i.positionWS;
                float dist = max(length(eyeRay),.001);
                float3 v = eyeRay / dist;
                // 翻转法线使其朝向视线一侧，保证内壁高光和菲涅尔物理正确
                if (dot(n, v) < 0.0) n = -n;

                float ndotv = saturate(dot(n, v));
                float fres = pow(saturate(1.0 - ndotv), _FresnelPower);

                // 按水深 + 岩洞入口位置衰减：入水浅层柔和可见，抵达岩洞入口 (y <= -94m 或 x <= -7545) 彻底归零
                float depthT = smoothstep(_CausticZeroY, _CausticFadeTopY, i.positionWS.y);
                float caveMask = smoothstep(_CausticZeroX, _CausticZeroX + 320.0, i.positionWS.x);
                float caustMask = depthT * depthT * caveMask;

                float3 caustRGB = float3(0.0, 0.0, 0.0);
                float spec = 0.0;
                UNITY_BRANCH if (caustMask > 0.001)
                {
                    float topMask = smoothstep(0.08, 0.78, abs(n.y));
                    float t = _Time.y * _CausticSpeed;
                    float2 cp = i.positionWS.xz * _CausticScale;

                    // R14.37. Identical secondary wave for all channels.
                    // At the vertical sides the mask is exactly zero. Keep the
                    // star reflection outside this branch, including at grazing.
                    UNITY_BRANCH if(topMask>0.0){
                        // One shared wavefront, independent of eye and refresh rate.
                        float front = causticPattern(cp,t);
                        float secondary=0;
                        UNITY_BRANCH if(_R160Quality>.5)
                            secondary=causticPattern(cp*1.46+4.2,-t*.64)*.46;
                        caustRGB=float3(.68,.99,1.04)*(front+secondary)*topMask*caustMask;
                    }

                    // 浅层顶部星月透射微弱高光（同样在岩洞前归零）
                    float3 starDir = normalize(float3(-0.20, 0.94, 0.25));
                    float3 hDir = normalize(starDir + v);
                    spec = pow(saturate(dot(n, hDir)), 36.0) * _SpecStrength * caustMask;
                }

                float3 col = lerp(_BaseTint.rgb, _FresnelColor.rgb, fres * 0.85);
                col += caustRGB * _CausticColor.rgb * _CausticStrength;
                col += _CausticColor.rgb * spec;

                float distFade = 1.0 - smoothstep(170.0, 420.0, dist);

                float caustLuma = dot(caustRGB, float3(0.3, 0.5, 0.2));
                float alpha = saturate(_BaseAlpha + fres * _FresnelAlpha + caustLuma * _CausticStrength * 0.28 + spec * 0.35)
                            * (0.35 + 0.65 * distFade);
                // The scattering path through the water is longer across the tunnel than overhead.
                float below = smoothstep(0.0, 101.0, -i.positionWS.y);
                float path = (1.0 - abs(v.y)) * (.56 + .44 * below);
                float3 haze = lerp(float3(.045,.255,.32),float3(.012,.063,.128), below);
                float scatter = (.046 + .089 * path) * smoothstep(0, 21, -i.positionWS.y);
                col = (col * alpha + haze * scatter * (1 - alpha)) / max(.001, alpha + scatter * (1 - alpha));
                alpha += scatter * (1 - alpha);
                // The imported canopy has flat facet normals. Locate the two
                // laminate borders on the actual 2/12 and 10/12 arc seams.
                // R14.49. The long viewing path already scatters through
                // water. Lighten the extra pane veil at normal incidence.
                float facing=abs(n.y);
                float edgeDistance=abs(abs(i.arc-.5)-.33333333);
                float arcAA=max(.00008,fwidth(i.arc));
                float inner=1.0-smoothstep(.009,.036,edgeDistance);
                float edgeCos=1-ndotv;
                float grazing=edgeCos*edgeCos*edgeCos;
                float down=saturate((.98-below)*.85+.14)*caveMask;
                float glint=(.12+.44*grazing)*inner*down*distFade;
                float3 tint=lerp(float3(.022,.205,.245),float3(.011,.051,.116),below);
                col=lerp(col,tint,.32)+float3(.035,.19,.21)*glint;
                float pane=lerp(.69,.88,smoothstep(.18,.78,grazing));
                alpha=saturate(alpha*pane+glint*.18);
                // NEW R14.47. A second refraction edge for the captive inner
                // laminate. Widen the lobe at grazing incidence and let it
                // disappear with distance instead of drawing a screen overlay.
                float shell=(1-smoothstep(22,83,dist))*smoothstep(.025,.31,grazing);
                float sidewall=1-smoothstep(.27,.79,facing);
                float bond=1-smoothstep(.0008,.0036+arcAA,edgeDistance);
                float tintDepth=shell*(.10+.17*sidewall);
                col=lerp(col,float3(.014,.15,.178),tintDepth*(1-.60*below));
                col+=float3(.056,.16,.177)*bond*shell*(1-.58*below);
                alpha=saturate(alpha+shell*(.011+.041*bond)*sidewall);
                // R14.48. Rubber seat between two polished pressure lips.
                // Fade both borders before they become narrower than a pixel.
                UNITY_BRANCH if(_R160Quality>.5 && edgeDistance<.019 && dist<78){
                    float clear=(1-smoothstep(.0009,.0042,arcAA))*(1-smoothstep(32,78,dist));
                    float seat=1-smoothstep(.00085,.00185+arcAA,edgeDistance);
                    float lip=1-smoothstep(.0004,.00135+arcAA,abs(edgeDistance-.0033));
                    col=lerp(col,float3(.009,.032,.042),clear*seat*.77);
                    col+=float3(.10,.255,.282)*lip*clear*(.51+.49*grazing)*(1-.57*below);
                    // Reflect a broad waterline across the convex lip.
                    // It follows the pane and the current eye's position.
                    float roll=saturate(.42+.58*reflect(-v,n).y);
                    float reflected=lip*roll*roll*clear*(1-.55*below);
                    col+=float3(.11,.29,.32)*reflected;
                    alpha=saturate(alpha+clear*(.34*seat+.12*lip)+.053*reflected);
                }
                // A passing light organ colours the near canopy on its side
                // of the road. Use the actor's world direction, not head yaw.
                UNITY_BRANCH if(_R160Quality>.5 && _R190Plume.w>.001 && dist<71){
                    float3 ray=_R190Plume.xyz;
                    float link=saturate(.60-.40*dot(n,ray));
                    float facingAnimal=saturate(.38-.62*dot(v,ray));
                    float through=facingAnimal*facingAnimal*link;
                    float access=(1-smoothstep(18,71,dist))*(1-.34*below);
                    float lamp=access*through*(.31+.26*grazing+.28*inner);
                    col+=_R145Scatter.rgb*lamp/max(.12,alpha);
                    alpha=saturate(alpha+.013*lamp*_R190Plume.w);
                }
                float3 spill=R160Receiver(0,i.positionWS,n,float3(.21,.305,.39));
                col+=spill*(.58/max(.20,alpha));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
