// 赛道面层着色器：UV0 = 真实米数（铺贴纹理），UV1 = (归一化横向 0..1, 沿路米数)
// 用 UV1 直接在路面画出路缘石带与中心线，不需要额外的标记几何。
Shader "VRRacing/TrackSurface"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo (RGB)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Range(0, 2)) = 0.6
        _Smoothness("Smoothness", Range(0, 1)) = 0.15
        _Metallic("Metallic", Range(0, 1)) = 0
        [HideInInspector] _R159OceanDeck("Underwater deck", Float) = 0
        _TileScale("Tile Scale (1 / meters)", Float) = 0.125

        [Toggle(_MARKINGS)] _Markings("Draw Curbs & Center Line", Float) = 0
        [Toggle] _KerbMode("Kerb Stripes (red / white)", Float) = 0
        _CurbWidth("Curb Width (fraction of half width)", Range(0, 0.2)) = 0.018
        _CurbStripeLength("Curb Stripe Length (m)", Float) = 3.0
        _CurbColorA("Curb Color A", Color) = (0.72, 0.09, 0.09, 1)
        _CurbColorB("Curb Color B", Color) = (0.88, 0.88, 0.86, 1)
        _LineColor("Center Line Color", Color) = (0.90, 0.90, 0.88, 1)
        _LineHalfWidth("Center Line Half Width", Range(0.001, 0.05)) = 0.008
        _LineDash("Center Line Dash (m)", Float) = 14.0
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

        TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);    SAMPLER(sampler_BumpMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BumpMap_ST;
            half4  _BaseColor;
            half   _BumpScale;
            half   _Smoothness;
            half   _Metallic;
            float  _R159OceanDeck;
            float  _TileScale;
            float  _Markings;
            float  _KerbMode;
            float  _CurbWidth;
            float  _CurbStripeLength;
            half4  _CurbColorA;
            half4  _CurbColorB;
            half4  _LineColor;
            float  _LineHalfWidth;
            float  _LineDash;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _MARKINGS

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "../../../../NEW_R10/Shaders/Light.hlsl"
            #include "../../../../NEW_R10/Shaders/R146Air.hlsl"
            #include "../../../../NEW_R10/Shaders/R160Light.hlsl"
            #define R160_PAVED
            #include "../../../../NEW_R10/Shaders/R160Asphalt.hlsl"
            float4 _R11Wet,_R170Water;
            float4 _R171P[30],_R171C[30];

            // R14.32. Colour and coverage share the downsampled depth-tested
            // silhouette atlas. Only fragments of wet, marked asphalt sample it.
            TEXTURE2D(_R172Bodies); SAMPLER(sampler_R172Bodies);
            float4x4 _R172RoadVP;
            float4 _R172Road,_R172RoadEye,_R172RoadAxis;
            // NEW R14.33. Film removed by the contact patch and rolled into
            // two travelling ridges, sampled in metres, never from screen UV.
            TEXTURE2D(_R173WakeAtlas); SAMPLER(sampler_R173WakeAtlas);
            float4 _R173Wake;
            float4 R173Contact(float2 p){
                float2 v=(p-_R173Wake.xy)*_R173Wake.z;
                float edge=max(abs(v.x),abs(v.y));
                float4 value=0;
                [branch] if(_R173Wake.z>0&&edge<.5){
                    float4 q=SAMPLE_TEXTURE2D_LOD(_R173WakeAtlas,sampler_R173WakeAtlas,v+.5,0);
                    value=float4(q.rg,2*q.ba-q.g)*(1-smoothstep(.418,.496,edge));
                }
                return value;
            }
            // One staggered expanding ring per cell with a compact support.
            // No per-eye random numbers or previous-frame colour feedback.
            float2 R173Crown(float2 p){
                float2 cell=p*2.36;
                float seed=R146Hash(floor(cell));
                float2 offset=frac(cell)-.5-(frac(seed*float2(13.71,29.81))-.5)*.226;
                float age=frac(seed+_Time.y*1.84);
                float r=length(offset);
                float x=(r-(.023+.277*age))*14.2;
                float band=saturate(1-x*x);
                float weight=band*band*x*smoothstep(.0,.11,age)*(1-smoothstep(.24,.98,age));
                return offset*(weight/max(.013,r));
            }
            float4 R172WetFleet(float3 ws,float2 slope,float film,float pool,float range,float coverage){
                if(_R172Road.w<.5||range>_R172Road.z||coverage<=0)return 0;
                // A nested mirror or paint camera cannot reuse the driver's projection.
                if(dot(_R172RoadAxis.xyz,-UNITY_MATRIX_V[2].xyz)<.985)return 0;
                float3 eye=GetCameraPositionWS()-_R172RoadEye.xyz;
                if(dot(eye,eye)>.08)return 0;
                float4 clipR=mul(_R172RoadVP,float4(ws-.39*eye,1));
                if(clipR.w<=.001)return 0;
                float2 uv=clipR.xy/clipR.w*.5+.5;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y=1-uv.y;
                #endif
                if(any(uv<=0)||any(uv>=1))return 0;
                float rough=1-pool;
                float resolve=1-smoothstep(7.0,28.0,range);
                float wave=R146Noise(ws.xz*float2(4.44,11.43))-.5;
                // Keep distant silhouettes steady. Match angular distortion across
                // quality tiers rather than magnifying jitter on a smaller atlas.
                wave*=.18+.82*resolve;
                float2 displacement=clamp(slope,-.34,.34)*float2(5,7)+wave*float2(1.27,.68);
                float2 p=uv+_R172Road.xy*displacement*(.56+rough)*(_R172Road.w<1.5?.46:_R172Road.w<2.5?.76:1);
                float4 sampleR=SAMPLE_TEXTURE2D_LOD(_R172Bodies,sampler_R172Bodies,p,0);
                [branch]if(_R172Road.w>1.5){
                    float2 delta=_R172Road.xy*float2(.37,1.08+.76*rough);
                    sampleR=.5*sampleR+.25*(SAMPLE_TEXTURE2D_LOD(_R172Bodies,sampler_R172Bodies,p+delta,0)+SAMPLE_TEXTURE2D_LOD(_R172Bodies,sampler_R172Bodies,p-delta,0));
                    [branch]if(_R172Road.w>2.5){
                        delta=_R172Road.xy*float2(.92+.31*rough,-.55);
                        sampleR=.72*sampleR+.14*(SAMPLE_TEXTURE2D_LOD(_R172Bodies,sampler_R172Bodies,p+delta,0)+SAMPLE_TEXTURE2D_LOD(_R172Bodies,sampler_R172Bodies,p-delta,0));
                    }
                }
                float tail=1-smoothstep(.54*_R172Road.z,_R172Road.z,range);
                float2 border=min(uv,1-uv)/_R172Road.xy;
                float alpha=coverage*tail*(.17*film+.55*pool)*(.96+.09*wave)
                           *smoothstep(.65,3.8,min(border.x,border.y));
                // Premultiplied filtering keeps the tyre and roof edges clean.
                return sampleR*alpha;
            }

            // Mirror about the actual surface at this fragment. A long rough lobe
            // spreads along the view vector. Width and breakup are in metres.
            float3 R171Reflections(float3 ws,float3 eye,float2 normal,float range,float film,float pool){
                if(range>70||eye.y<.035)return 0;
                float2 axis=-eye.xz*rsqrt(max(.0001,dot(eye.xz,eye.xz)));
                float2 across=float2(axis.y,-axis.x);
                float resolve=1-smoothstep(8,31,range);
                float noise=(R146Noise(ws.xz*9.4)-.5)*resolve;
                float warp=(R146Noise(ws.xz*float2(4.9,5.37))-.5)*(.35+.65*resolve);
                float wobble=((noise*.11+warp*.17)*(1-.49*pool)+clamp(dot(normal,across),-.24,.24))*(1+.048*range);
                float3 result=0;
                float3 origin=eye+ws;
                float distanceXZ=dot(-eye.xz,axis);
                float invPoolScale=rcp(max(.78,1-.22*pool));
                float baseWidth=.269+.011*distanceXZ;
                // Four widths are shared across all light sources. Keep
                // divisions outside the dynamic loop and reject zero lobes.
                float4 invWidths=invPoolScale/(baseWidth+float4(0,.109,.32,-.103));
                int count=(int)_R171Night.z;
                [loop] for(int j=0;j<count;j++){
                    float4 q=_R171P[j];
                    float4 col=_R171C[j];
                    if(col.w<=0)continue;
                    if(q.w>7.5){
                        float facing=dot(_R159Frame[2].xyz,origin-q.xyz);
                        float front=q.w<8.5?facing:-facing;
                        // Identical across the eye: a projector facing away cannot
                        // fill either the ground pool or the reflection lobe.
                        [branch] if(front<=0)continue;
                        col.w*=smoothstep(0,1.4,front);
                    }
                    float2 offset=q.xz-origin.xz;
                    float along=dot(offset,axis);
                    float transverse=dot(offset,across);
                    // NEW R14.38. Reject only lights whose entire wet lobe AND
                    // ground pool have zero support. Works in each eye and mirrors.
                    float lamp=step(q.w,1.5);
                    float2 dq=ws.xz-q.xz;
                    float groundD2=dot(dq,dq);
                    float groundR2=15+84*lamp;
                    float depthDelta=along-distanceXZ;
                    [branch] if(groundD2>=groundR2 && (along>=68 || depthDelta<=-.32))continue;
                    float car=step(5.5,q.w);
                    float shop=step(2.5,q.w)*(1-car);
                    float y=max(.08,q.y-ws.y);
                    float scale=eye.y/(eye.y+y);
                    float x=transverse*scale+wobble;
                    float invWidth=car>.5?invWidths.w:shop>.5?invWidths.z:lamp>.5?invWidths.y:invWidths.x;
                    float lengthM=.98+along*lerp(.203,.229,car);
                    float2 delta=float2(x*invWidth,(distanceXZ-along*scale)/max(.2,lengthM));
                    float ellipse=dot(delta,delta);
                    [branch] if(ellipse>=2.778 && groundD2>=groundR2)continue;
                    float v=saturate(1-ellipse*.36);
                    float highlight=(v*v*.36+.82*exp2(-ellipse*3.25))*v;
                    float limit=smoothstep(.1,2,along-distanceXZ+.42);
                    float visibility=(1-smoothstep(17,68,along))*limit;
                    float energy=lerp(.76+.11*lamp+.25*shop,.37,car);
                    // Soft direct light below a sodium fixture or wall sign.
                    float under=saturate(1-groundD2/groundR2);
                    float scatter=under*under*(.102*lamp+.076*shop+.034*car);
                    result+=col.rgb*col.w*(energy*highlight*visibility+scatter);
                }
                return (result/(1+.48*result))*film*(.71+.43*pool)*(.93+.58*noise+.44*warp)*(1-smoothstep(42,70,range));
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS   : TEXCOORD3;
                float4 tangentWS  : TEXCOORD4;
                float  fogCoord   : TEXCOORD5;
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
                VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = float4(n.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                o.uv = input.uv;
                o.uv1 = input.uv1;
                o.fogCoord = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 uvA = i.uv * _TileScale;
                float2 uvN = i.uv * _TileScale;

                half4 albedo = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, uvA, _Markings > .5 ? .85 : 0) * _BaseColor;
                // M_OceanRoad has no specular or environment reflections.
                // Avoid importing the bridge probe into the submerged tunnel.
                UNITY_BRANCH if (_R159OceanDeck > .5)
                {
                    float deep=smoothstep(1,92,-i.positionWS.y);
                    float3 base=R160Joint(albedo.rgb,-i.positionWS.x-4065.3,64,fwidth(i.positionWS.x));
                    float3 water=lerp(float3(.061,.122,.18),float3(.023,.055,.096),deep);
                    float3 dim=float3(.0014,.003,.0058)+base*water;
                    float3 road=R159Pavement(dim,i.positionWS,normalize(i.normalWS),
                        min(base*.64,float3(.046,.064,.085)),0);
                    return half4(MixFog(road,i.fogCoord),1);
                }
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvN), _BumpScale);

                // ---- 实体路缘石：沿路方向红白交替 ----
                half polish=0;
                float facingUp = i.normalWS.y;
                if (_KerbMode > 0.5 && facingUp > 0.55)
                {
                    float alongK = i.uv1.y;                     // 米
                    float stripeK = frac(alongK / max(_CurbStripeLength, 0.01));
                    albedo.rgb = stripeK < 0.5 ? _CurbColorA.rgb : _CurbColorB.rgb;
                    nTS = half3(0, 0, 1);
                }
                // ---- 路面标线 / 中心线（仅水平朝上的面） ----
                else if (_Markings > 0.5 && facingUp > 0.55)
                {
                    float across = i.uv1.x;          // 0..1 横向
                    float along = i.uv1.y;           // 米
                    float edge = min(across, 1.0 - across);

                    // NEW R09. Filter the aggregate at distance and keep painted lines sharp.
                    float fade = smoothstep(5.0, 46.0, distance(_WorldSpaceCameraPos.xyz, i.positionWS));
                    float drift = .031*sin(along*.071) + .017*sin(along*.127+1.45);
                    float lane = abs(frac((across+drift) * 2.0) - .5);
                    float rubber = 1 - smoothstep(.011, .081, abs(lane - .109));
                    float ripple = sin(along*.082 + 1.7*sin(along*.026) + across*11);
                    albedo.rgb = (min(albedo.rgb,half3(.165,.17,.18)) * .74 + .012) * half3(.46,.546,.678) * (1 - rubber * (.12 + .041*ripple));
                    // NEW R14.6. Separate binder from aggregate. Shoulder debris gathers
                    // by the kerb, tar repairs meander across occasional paving bays.
                    float2 road=float2(across*21,along);
                    float wear=R146Noise(road*float2(.37,.081));
                    float chips=R146Noise(road*float2(1.12,.86));
                    float shoulder=(1-smoothstep(.009,.089+.042*wear,edge));
                    float bed=.71+.27*wear+.13*chips-.16*rubber;
                    float jointBay=along*.041+across*.084+.032*wear+.008*chips;
                    float gap=abs(frac(jointBay)-.5);
                    float seal=(1-smoothstep(.0003,.0018+fwidth(jointBay),gap))*
                              (1-smoothstep(.003,.02,fwidth(jointBay)))*smoothstep(.32,.68,chips);
                    float grit=(R146Hash(floor(road*79))-.5)*(1-smoothstep(.35,1.5,fwidth(road.y)*79));
                    albedo.rgb*=half3(.89,.882,.856)*(bed+.19*grit-.36*seal);
                    albedo.rgb=lerp(albedo.rgb,half3(.089,.077,.059)*(.57+.55*chips),shoulder*.52);
                    nTS.xy *= lerp(.192, .042, fade);
                    nTS.z = sqrt(saturate(1-dot(nTS.xy, nTS.xy)));
                    R160Binder(albedo.rgb,nTS,polish,road,across,shoulder,rubber,wear,chips,_CurbWidth);
                    // 路缘石：靠两侧边缘
                    if (edge < _CurbWidth)
                    {
                        float stripe = frac(along / max(_CurbStripeLength, 0.01));
                        half3 curb = stripe < 0.5 ? _CurbColorA.rgb : _CurbColorB.rgb;
                        // 边缘轻微变暗，做出立体感
                        curb *= lerp(0.78, 1.0, saturate(edge / _CurbWidth));
                        albedo.rgb = curb;
                        nTS = half3(0, 0, 1);
                    }
                    // 中心线（虚线）
                    else if (abs(across - 0.5) < _LineHalfWidth)
                    {
                        float dash = frac(along / max(_LineDash, 0.01));
                        if (dash < 0.32)
                        {
                            float abrasion=R146Noise(road*float2(27,12));
                            float paint=.93-.35*smoothstep(.52,.91,abrasion)*(1-fade)-.08*wear;
                            albedo.rgb = lerp(albedo.rgb,_LineColor.rgb,paint);
                            polish=.066;
                            nTS = half3(0, 0, 1);
                        }
                    }
                }

                if (_KerbMode>.5 || (_Markings>.5 && min(i.uv1.x,1-i.uv1.x)<_CurbWidth))
                {
                    float join=i.uv1.y/max(_CurbStripeLength*.5,.1);
                    float crease=1-smoothstep(.003,.021+fwidth(join),abs(frac(join+.5)-.5));
                    float scuff=R146Noise(i.uv*float2(1.3,3.7));
                    float exposed=R146Noise(i.positionWS.xz*6.24);
                    albedo.rgb*=.69+.22*scuff-.22*crease*(1-smoothstep(.04,.27,fwidth(join)));
                    albedo.rgb=lerp(albedo.rgb,half3(.13,.122,.11),.37*smoothstep(.60,.92,exposed)*scuff);
                    polish=.025;
                }
                if(i.positionWS.x < -1476.4 && i.positionWS.x > -4065.3 && facingUp>.67 && _Markings>.5)
                    albedo.rgb=R160Joint(albedo.rgb,(-i.positionWS.x-1476.4)*1.0038,43.2,fwidth(i.positionWS.x));
                SurfaceData surf = (SurfaceData)0;
                surf.albedo = albedo.rgb;
                surf.alpha = 1.0;
                surf.metallic = _Metallic;
                surf.smoothness = _Markings > .5 ? min(.16, _Smoothness)+polish : _Smoothness;
                surf.normalTS = nTS;
                surf.occlusion = 1.0;
                surf.specular = 0.0;

                half3 normalWS = NormalizeNormalPerPixel(i.normalWS);
                half3 tangentWS = SafeNormalize(i.tangentWS.xyz);
                half3 bitangentWS = cross(normalWS, tangentWS) * i.tangentWS.w;
                normalWS = TransformTangentToWorld(nTS, half3x3(tangentWS, bitangentWS, normalWS));
                normalWS = NormalizeNormalPerPixel(normalWS);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = SafeNormalize(GetCameraPositionWS() - i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fogCoord;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);

                half4 color = UniversalFragmentPBR(inputData, surf);
                float3 glow171=0;
                float4 body172=0;
                if (_R11Wet.y > .002 && _Markings > .5 && facingUp > .55)
                {
                    // NEW R14.30. Sample the same metre-space puddles as
                    // R170Weather.Pool. Stay inside the asphalt, retain paint.
                    float2 p=i.positionWS.xz;
                    float depth=.50+.21*sin(p.x*.75+p.y*.24)
                        +.21*sin(p.y*.93-p.x*.16)+.08*sin(2.21*p.x+1.26*p.y);
                    float puddle=smoothstep(.52,.90,depth)*_R170Water.x;
                    float rain=_R11Wet.x,film=_R11Wet.y;
                    float edge=min(i.uv1.x,1-i.uv1.x);
                    float asphalt=smoothstep(_CurbWidth,_CurbWidth+.005,edge);
                    float unpainted=1-smoothstep(.16,.56,max(albedo.r,max(albedo.g,albedo.b)));
                    float coverage=asphalt*lerp(.23,1,unpainted);
                    float range=distance(GetCameraPositionWS(),i.positionWS);
                    float nearWeight=1-smoothstep(23,74,range);
                    puddle*=nearWeight;
                    // Match the physics basin exactly. Only the thin meniscus and
                    // its breakup are cosmetic. Deep water damps fine asphalt noise.
                    float bed=R146Noise(p*float2(1.62,1.27));
                    float rim=4*puddle*(1-puddle);
                    puddle=saturate(puddle+rim*(bed-.5)*.205);
                    float4 wake=R173Contact(p);
                    float carrying=film*(.29+.71*puddle);
                    float displaced=wake.x*(.43+.35*puddle);
                    float ridge=wake.y*carrying;
                    film*=1-.52*displaced;
                    puddle=saturate(puddle*(1-.84*displaced)+.22*ridge);
                    float3 underlying=normalize(i.normalWS);
                    float3 smoothN=lerp(normalWS,underlying,saturate(.20*film+.78*puddle));
                    smoothN.xz+=wake.zw*(.114*carrying);
                    // Small crown ripples settle as soon as the rain stops.
                    // Two broad waves on the common world grid, no per-eye noise.
                    UNITY_BRANCH if(_R170Water.y<.5 && rain>0 && range<24){
                        float2 wave=sin(float2(p.x*9.3+p.y*6.4,p.y*11.4-p.x*8.7)
                            +_Time.y*float2(-4.1,5.7));
                        smoothN.xz+=.009*rain*puddle*wave*(1-smoothstep(8,24,range));
                        [branch] if(range<12&&puddle>.015)
                            smoothN.xz+=.084*rain*puddle*R173Crown(p)*(1-smoothstep(5,12,range));
                    }
                    smoothN=normalize(smoothN);
                    float fres=1-saturate(dot(smoothN,inputData.viewDirectionWS));
                    fres*=fres;fres*=fres;
                    float3 ray=reflect(-inputData.viewDirectionWS,smoothN);
                    float3 sky=R10Env(ray,lerp(4.42,1.57,puddle)+_R170Water.y*.52);
                    float dusk=saturate(_R146Journey.x);
                    float3 overcast=lerp(float3(.292,.364,.43),float3(.111,.13,.214),dusk);
                    sky=lerp(sky,overcast,rain*(.19+.65*smoothstep(.026,.48,ray.y)));
                    sky=min(sky,float3(.61,.64,.70));
                    // Concentrate highlights in pools. Do not wash out markings.
                    float returnLight=(film*.35+puddle*.65)*(.052+.39*fres)
                        *lerp(.37,1,nearWeight);
                    float shade=.38*film+.18*puddle+.078*rim*film;
                    float3 crest=ridge*(.011+.038*fres)*float3(.62,.79,1);
                    returnLight*=1+.39*ridge;
                    color.rgb=lerp(color.rgb,color.rgb*(1-shade)+sky*returnLight+crest,coverage);
                    UNITY_BRANCH if(_R172Road.w>.5)
                        body172=R172WetFleet(i.positionWS,smoothN.xz,film,puddle,range,coverage);
                    UNITY_BRANCH if(_R171Night.x>.001){
                        glow171=R171Reflections(i.positionWS,GetCameraPositionWS()-i.positionWS,smoothN.xz,range,film,puddle)
                            *(_R171Night.x*coverage)*(1+.32*ridge);
                    }
                }
                float rangeWS=distance(GetCameraPositionWS(),i.positionWS);
                if(i.positionWS.x> -1540)
                    color.rgb=R146Day(color.rgb,i.positionWS,normalWS,rangeWS,.98);
                // Car colours are already graded in the mirrored mesh pass.
                color.rgb=color.rgb*(1-body172.a)+body172.rgb;
                color.rgb=R159Pavement(color.rgb+glow171,i.positionWS,normalWS,albedo.rgb,_R11Wet.y);
                if(normalWS.y<.65)color.rgb=R160Receiver(color.rgb,i.positionWS,normalWS,albedo.rgb);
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
