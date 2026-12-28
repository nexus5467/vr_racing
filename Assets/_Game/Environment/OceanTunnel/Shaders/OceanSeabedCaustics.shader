// 海底沙床动态水波焦散着色器 v2（URP 14 + OpenXR SPSI 立体渲染）
// 写实星月夜海：浅中层柔和星辉水波焦散随下潜平滑归零（岩洞入口 y <= -94m / x <= -7545 彻底消失），
// 并完整支持 URP Additional Lights，让深渊段玩家车头大灯扫过海床与岩壁时真实照亮！
Shader "VRRacing/OceanSeabedCaustics"
{
    Properties
    {
        [HideInInspector] _R186Frame ("Steel support", Float) = 0
        _BaseMap ("Sand Albedo", 2D) = "white" {}
        _BaseColor ("Sand Tint", Color) = (0.26, 0.36, 0.46, 1)
        _BumpMap ("Sand Normal", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2.5)) = 1.15
        _CausticMap ("Caustics Texture", 2D) = "black" {}
        _CausticColor ("Caustics Color", Color) = (0.40, 0.64, 0.92, 1)
        _CausticStrength ("Caustics Intensity", Range(0, 3.0)) = 0.80
        _CausticScale ("Caustics World Scale", Float) = 0.042
        _CausticSpeed ("Caustics Speed", Float) = 0.052
        _Smoothness ("Wet Sand Sheen", Range(0, 1)) = 0.28
        _CausticFadeTopY ("Caustic Full Depth Y", Float) = -12.0
        _CausticZeroY ("Caustic Zero Depth Y (Cave Entrance)", Float) = -94.0
        _CausticZeroX ("Caustic Zero X (Cave Entrance)", Float) = -7545.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #include "../../../../NEW_R10/Shaders/R160Light.hlsl"
            TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);    SAMPLER(sampler_BumpMap);
            TEXTURE2D(_CausticMap); SAMPLER(sampler_CausticMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _R186Frame;
                half4 _BaseColor;
                float _BumpScale;
                half4 _CausticColor;
                float _CausticStrength;
                float _CausticScale;
                float _CausticSpeed;
                float _Smoothness;
                float _CausticFadeTopY;
                float _CausticZeroY;
                float _CausticZeroX;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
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
                o.normalWS   = TransformObjectToWorldNormal(v.normalOS);
                o.uv         = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogFactor  = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            float3 SampleChromaticCaustics(float2 wp, float t)
            {
                float2 uv1 = wp * _CausticScale + float2(t * 0.9, t * 0.55);
                float2 uv2 = wp * (_CausticScale * 1.37) + float2(-t * 0.72, t * 0.84);
                float2 off = float2(0.008, 0.004);

                // R14.49. ECO keeps the same green wave pair, omitting
                // four lateral samples used only for colour separation.
                float g1 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv1).r;
                float g2 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv2).r;
                float r1=g1,b1=g1,r2=g2,b2=g2;
                UNITY_BRANCH if (_R160Quality>.5) {
                    r1 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv1 + off).r;
                    b1 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv1 - off).r;
                    r2 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv2 - off).r;
                    b2 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv2 + off).r;
                }

                // 相乘+叠加制造真实水波亮网尖峰
                float3 c = float3(r1, g1, b1) * float3(r2, g2, b2) * 2.4 + (float3(r1, g1, b1) + float3(r2, g2, b2)) * 0.25;
                return saturate(c);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // R14.37. In the exact zero-transmittance limit MixFog returns
                // the fog colour alone. Keep all depth writes and scene layers.
                #if defined(FOG_EXP2)
                    UNITY_BRANCH if (IsFogEnabled() && (float)i.fogFactor >= 13.0)
                        return half4(unity_FogColor.rgb, 1.0);
                #endif
                // NEW R14.47. Baked arc parameter and edge-roll coordinate.
                // All frames share one submesh. No runtime tessellation.
                // Lathed bands wrap around the arch; analytic antialiasing
                // attenuates machining marks before they fall below one pixel.
                UNITY_BRANCH if(_R186Frame>.5) {
                    float3 N=normalize(i.normalWS);
                    float3 V=_WorldSpaceCameraPos-i.positionWS;
                    float range=length(V);
                    V/=max(.01,range);
                    float rim=1.0-abs(dot(N,V));
                    float deep=smoothstep(6,90,-i.positionWS.y);
                    float seamCoord=i.uv.x*9.0;
                    float lineDist=abs(frac(seamCoord+.5)-.5);
                    float aa=max(.002,fwidth(seamCoord));
                    float strip=(1-smoothstep(.025,.025+aa,lineDist))*(1-smoothstep(.02,.15,aa));
                    float3 light=normalize(float3(-.23,.91,.37));
                    float sheen=pow(saturate(dot(N,normalize(V+light))),22);
                    float3 steel=lerp(float3(.026,.071,.103),float3(.225,.345,.374),.49+.49*N.y);
                    steel*=.76+.24*abs(N.x);
                    steel+=float3(.10,.28,.32)*rim*rim+float3(.33,.54,.62)*sheen;
                    steel*=1-.61*strip;
                    float band=smoothstep(.074,.132,lineDist)*(1-smoothstep(.15,.20,lineDist));
                    steel+=float3(.026,.10,.12)*band*(1-smoothstep(.02,.10,aa));
                    // Rolled lips catch a soft highlight on the inside edge.
                    // A recessed gasket at each coupling follows arc length.
                    float bevel=saturate(4*i.uv.y*(1-i.uv.y));
                    float local=1-smoothstep(28,104,range);
                    float recess=(1-smoothstep(.005,.011+aa,lineDist))*(1-smoothstep(.01,.05,aa));
                    steel*=1-.59*recess;
                    steel+=float3(.065,.134,.145)*bevel*local*(.28+.68*rim);
                    // R14.48. Two inset shoulders clamp each of the nine
                    // sections. Use a signed arc coordinate for the lit
                    // and recessed sides of the same shoulder.
                    UNITY_BRANCH if(_R160Quality>.5 && range<104){
                        float readable=local*(1-smoothstep(.018,.116,aa));
                        float shoulder=lineDist-.061;
                        float flange=1-smoothstep(.009,.021+aa,abs(shoulder));
                        float cut=smoothstep(.0001,.014+aa,shoulder);
                        float returnEdge=saturate(.26+.46*rim+.29*abs(N.y));
                        steel*=1-readable*flange*(.42*cut+.13);
                        steel+=float3(.17,.26,.275)*returnEdge*readable*flange*(1-cut);
                        // R14.49. The rib has a broad face, a narrow return
                        // and a physical chamfer. Let the adjacent glass
                        // and the dark roadway reflect on opposite sides.
                        float wall=saturate(i.uv.y);
                        float skyRoll=smoothstep(-.45,.73,reflect(-V,N).y);
                        steel*=1-local*(.27-.21*skyRoll)*(.67+.33*wall);
                        steel+=float3(.052,.104,.107)*skyRoll*local*(.17+.83*bevel);
                        // Pair of machined grooves on the coupling's sides.
                        float channel=1-smoothstep(.006,.014+aa,abs(lineDist-.123));
                        steel*=1-.34*channel*readable;
                        // Narrow blue reflection from the adjacent pane.
                        steel+=float3(.022,.079,.09)*local*bevel*(.5+.5*rim);
                    }
                    steel*=1-.26*deep-.13*rim;
                    UNITY_BRANCH if(range<92 && _R160Quality>.5)
                        steel=R160Receiver(steel,i.positionWS,N,float3(.12,.245,.286));
                    float3 fog=lerp(float3(.046,.20,.25),float3(.01,.042,.087),deep);
                    return half4(lerp(steel*(1-.41*deep),fog,smoothstep(26,265,range)*.87),1);
                }
                float2 sandUV = i.positionWS.xz * 0.065;
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, sandUV).rgb * _BaseColor.rgb;
                half3 tsNorm = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, sandUV), _BumpScale);

                float3 nWS = normalize(i.normalWS);
                // 简易世界系沙纹扰动（无需顶点切线也能完美渲染海床起伏法线）
                float3 pertN = normalize(float3(nWS.x + tsNorm.x * 0.45, max(nWS.y, 0.25), nWS.z + tsNorm.y * 0.45));

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float ndotl = saturate(dot(pertN, mainLight.direction));
                float atten = mainLight.shadowAttenuation;

                // 漫反射 + 环境天光 + 轻微湿沙高光
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.positionWS);
                float3 halfDir = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(pertN, halfDir)), 24.0) * _Smoothness * ndotl * atten;

                float3 amb = SampleSH(pertN) * 0.85;
                float3 lit = albedo * (amb + mainLight.color * (ndotl * atten)) + mainLight.color * spec * 0.35;

                // 接收 URP Additional Lights（玩家车头大灯/洞穴荧光灯扫过海床沙地与岩壁时真实照亮）
                #if defined(_ADDITIONAL_LIGHTS)
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < addCount; li++)
                {
                    Light addL = GetAdditionalLight(li, i.positionWS);
                    float addNdotL = saturate(dot(pertN, addL.direction));
                    float3 addHalf = normalize(addL.direction + viewDir);
                    float addSpec = pow(saturate(dot(pertN, addHalf)), 20.0) * _Smoothness * addNdotL;
                    float3 addRad = addL.color * (addL.distanceAttenuation * addL.shadowAttenuation);
                    lit += albedo * addRad * addNdotL + addRad * addSpec * 0.25;
                }
                #endif

                // 随水深指数衰减 + 岩洞入口彻底归零（y <= -94m 或 x <= -7545 时完全消失并跳过纹理采样）
                float depthT = smoothstep(_CausticZeroY, _CausticFadeTopY, i.positionWS.y);
                float caveMask = smoothstep(_CausticZeroX, _CausticZeroX + 320.0, i.positionWS.x);
                float caustMask = depthT * depthT * caveMask;
                if (caustMask > 0.001)
                {
                    float upMask = smoothstep(0.15, 0.75, pertN.y);
                    float3 caust = SampleChromaticCaustics(i.positionWS.xz, _Time.y * _CausticSpeed);
                    lit += albedo * caust * _CausticColor.rgb * _CausticStrength * upMask * caustMask * (0.35 + 0.65 * atten);
                }

                // Sediment deposits and distance extinction share the water palette.
                float3 pathToEye=i.positionWS-_WorldSpaceCameraPos;
                float waterDepth=smoothstep(0,102,-i.positionWS.y);
                float3 ambientWater=lerp(float3(.027,.174,.20),float3(.009,.036,.082),waterDepth);
                float optical=smoothstep(14,235,length(pathToEye));
                lit=MixFog(lit,i.fogFactor);
                lit=lerp(lit*float3(.60,.84,.87),ambientWater,.13+.76*optical);
                return half4(lit, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
