#ifndef VRRACING_BRIDGESKY_COMMON_INCLUDED
#define VRRACING_BRIDGESKY_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_BakedSkyTex);
SAMPLER(sampler_BakedSkyTex);

CBUFFER_START(UnityPerMaterial)
    half4 _FogColor;
    half4 _ZenithColor;
    half4 _HorizonColor;
    half4 _HorizonWarm;
    half4 _SunColor;
    half4 _CloudLight;
    half4 _CloudShadow;
    float4 _SunDir;
    float _Blend;
    float _HorizonWarmAmount;
    float _SunRadiusDeg;
    float _SunEdge;
    float _SunGlow;
    float _SunGlowPower;
    float _SunGlowRange;
    float _SunDiscBoost;
    float _CloudCover;
    float _CloudAmount;
    float _CloudScale;

    half4 _NightZenith;
    half4 _NightMid;
    half4 _NightHorizon;
    half4 _GalaxyCore;
    half4 _GalaxyBlue;
    half4 _GalaxyPink;
    half4 _GalaxyDust;
    float _NightAmount;
    float _GalaxyWidth;
    float _GalaxyTiltX;
    float _GalaxyTiltY;
    float _StarBrightness;

    float _RingAmount;
    float _RingAzimuth;
    float _RingPolarFromDown;
    float _RingInnerDeg;
    float _RingOuterDeg;
    float _RingRimIntensity;
    half4 _RingOuterPink;
    half4 _RingInnerBlue;
    float _RingCloudIntensity;
    float _RingPinkIntensity;
    float _RingSparkle;

    float _MeteorAmount;
    float _MeteorSpeed;
    float _MeteorLength;
    half4 _MeteorColorA;
    half4 _MeteorColorB;
    half4 _MeteorColorC;
    float _MeteorTimeOffset;
    float _UseBakedSky;
    float _Dive173;
    half4 _ShallowTop;
    half4 _ShallowMid;
    half4 _ShallowBottom;
    half4 _DeepTop;
    half4 _DeepMid;
    half4 _DeepBottom;
    half4 _SunGlowColor;
    half4 _CosmicRimTint;
    float _SunGlowStrength;
    float _RayStrength;
CBUFFER_END

// ---------- 基础哈希与噪声 ----------
float hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p.yx + 34.23);
    return frac(p.x * p.y);
}

float hash31(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.x + p.y) * p.z);
}

float vnoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + float2(1.0, 0.0));
    float c = hash21(i + float2(0.0, 1.0));
    float d = hash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float vnoise3(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * (3.0 - 2.0 * f);

    float n000 = hash31(i + float3(0, 0, 0));
    float n100 = hash31(i + float3(1, 0, 0));
    float n010 = hash31(i + float3(0, 1, 0));
    float n110 = hash31(i + float3(1, 1, 0));
    float n001 = hash31(i + float3(0, 0, 1));
    float n101 = hash31(i + float3(1, 0, 1));
    float n011 = hash31(i + float3(0, 1, 1));
    float n111 = hash31(i + float3(1, 1, 1));

    float nx00 = lerp(n000, n100, u.x);
    float nx10 = lerp(n010, n110, u.x);
    float nx01 = lerp(n001, n101, u.x);
    float nx11 = lerp(n011, n111, u.x);

    float nxy0 = lerp(nx00, nx10, u.y);
    float nxy1 = lerp(nx01, nx11, u.y);
    return lerp(nxy0, nxy1, u.z);
}

float fbm4(float2 p)
{
    float s = 0.0, a = 0.5;
    [unroll] for (int i = 0; i < 4; i++)
    {
        s += a * vnoise(p);
        p = p * 2.07 + float2(13.7, 7.3);
        a *= 0.5;
    }
    return s;
}

float fbm3D(float3 p)
{
    float s = 0.0, a = 0.5;
    [unroll] for (int i = 0; i < 5; i++)
    {
        s += a * vnoise3(p);
        p = p * 2.04 + float3(17.1, 31.7, 11.3);
        a *= 0.5;
    }
    return s;
}

float ridgedFbm3D(float3 p)
{
    float s = 0.0, a = 0.52;
    [unroll] for (int i = 0; i < 4; i++)
    {
        float n = 1.0 - abs(vnoise3(p) * 2.0 - 1.0);
        s += a * n * n;
        p = p * 2.09 + float3(11.7, 23.3, 7.9);
        a *= 0.50;
    }
    return s;
}

// 立方体投影 UV（atan 校正使全天星点密度与圆形完全各向同性）
float3 cubeSphereUV(float3 dir)
{
    float3 a = abs(dir);
    float2 uv;
    float face;
    if (a.x >= a.y && a.x >= a.z)
    {
        uv = dir.zy / max(a.x, 1e-4);
        face = dir.x > 0.0 ? 0.0 : 1.0;
    }
    else if (a.y >= a.z)
    {
        uv = dir.xz / max(a.y, 1e-4);
        face = dir.y > 0.0 ? 2.0 : 3.0;
    }
    else
    {
        uv = dir.xy / max(a.z, 1e-4);
        face = dir.z > 0.0 ? 4.0 : 5.0;
    }
    uv = atan(uv) * (4.0 / 3.14159265);
    return float3(uv, face);
}

float2 rot2D(float2 v, float ang)
{
    float c = cos(ang), s = sin(ang);
    return float2(c * v.x - s * v.y, s * v.x + c * v.y);
}

// 针尖级抗锯齿星点层
float3 pinpointStars(float3 dir, float density, float threshold, float baseSigma, float rotAng, float seedOffset)
{
    float3 cs = cubeSphereUV(dir);
    float2 uv = rot2D(cs.xy, rotAng) * density;
    float2 id = floor(uv);
    float2 f = frac(uv) - 0.5;
    float2 seed = id + cs.z * 73.17 + seedOffset;

    float h = hash21(seed);
    if (h < threshold) return float3(0.0, 0.0, 0.0);

    float2 jitter = float2(hash21(seed + 19.31), hash21(seed + 47.73)) - 0.5;
    float2 delta = f - jitter * 0.68;
    float dist2 = dot(delta, delta);

    float px = max(length(fwidth(uv)), 0.0005);
    float sigma = max(baseSigma, px * 0.50);
    float energyComp = lerp(saturate(baseSigma / sigma), 1.0, 0.35);

    float star = exp(-dist2 / max(2.0 * sigma * sigma, 1e-6));

    float normH = saturate((h - threshold) / max(1.0 - threshold, 1e-4));
    float lum = (0.14 + 1.50 * pow(normH, 3.8)) * energyComp;

    float tintH = hash21(seed + 91.7);
    float3 col = float3(0.95, 0.97, 1.0);
    if (tintH < 0.38)      col = float3(0.72, 0.87, 1.0);
    else if (tintH > 0.82) col = float3(1.0, 0.80, 0.92);
    else if (tintH > 0.68) col = float3(1.0, 0.93, 0.82);

    return col * star * lum;
}

// 精致四芒星
float3 heroSparkleStars(float3 dir, float density, float threshold)
{
    float3 cs = cubeSphereUV(dir);
    float2 uv = rot2D(cs.xy, 0.38) * density;
    float2 id = floor(uv);
    float2 f = frac(uv) - 0.5;
    float2 seed = id + cs.z * 113.5 + 31.2;

    float h = hash21(seed);
    if (h < threshold) return float3(0.0, 0.0, 0.0);

    float2 jitter = float2(hash21(seed + 11.7), hash21(seed + 53.9)) - 0.5;
    float2 p = f - jitter * 0.42;
    float dist = length(p);

    float px = max(length(fwidth(uv)), 0.0005);
    float rCore = max(0.014, px * 0.58);
    float core = exp(-dist * dist / (2.0 * rCore * rCore));

    float edgeMask = smoothstep(0.24, 0.03, dist);
    float spikeW = max(0.0042, px * 0.40);
    float spikeX = exp(-abs(p.y) / spikeW) * exp(-abs(p.x) / 0.085);
    float spikeY = exp(-abs(p.x) / spikeW) * exp(-abs(p.y) / 0.085);
    float crossSpike = (spikeX + spikeY) * edgeMask * 0.65;

    float normH = saturate((h - threshold) / max(1.0 - threshold, 1e-4));
    float lum = 0.55 + 1.25 * pow(normH, 2.2);
    float3 col = lerp(float3(0.88, 0.95, 1.0), float3(1.0, 0.84, 0.96), hash21(seed + 77.1));
    return col * (core * 1.15 + crossSpike) * lum;
}

float3 softFilmicShoulder(float3 x)
{
    return x / (1.0 + x * 0.32) * 1.22;
}

// ---------- 循环流星群（遥远深空细长划空流星，8 条独立非公约周期轨道）----------
float3 evalLoopingMeteors(float3 d, float upY)
{
    if (_MeteorAmount <= 0.001 || upY <= 0.01) return float3(0.0, 0.0, 0.0);

    float tNow = _Time.y * _MeteorSpeed + _MeteorTimeOffset;
    float pxAng = max(length(fwidth(d)), 0.00045);
    float horizonMask = smoothstep(0.02, 0.11, upY);

    static const float periods[8] = { 5.3, 6.9, 8.2, 5.9, 9.5, 7.3, 10.6, 8.7 };
    static const float offsets[8] = { 0.4, 2.3, 4.9, 3.1, 6.4, 1.2, 7.8, 3.9 };
    static const float activeF[8] = { 0.66, 0.62, 0.64, 0.68, 0.60, 0.65, 0.58, 0.62 };

    float3 sum = float3(0.0, 0.0, 0.0);

    [unroll] for (int k = 0; k < 8; k++)
    {
        float per = periods[k];
        float localT = tNow + offsets[k];
        float cycle = floor(localT / per);
        float phase = frac(localT / per);
        float af = activeF[k];

        if (phase > af) continue;

        float u = phase / af;

        float2 seed = float2(float(k) * 19.37 + 3.1, cycle * 31.73 + 7.9);
        float hAz   = hash21(seed + 1.1);
        float hEl   = hash21(seed + 2.7);
        float hSl   = hash21(seed + 4.3);
        float hArc  = hash21(seed + 6.1);
        float hLen  = hash21(seed + 8.9);
        float hCol  = hash21(seed + 11.3);
        float hLum  = hash21(seed + 14.7);

        float azDeg = (k < 6)
            ? (265.0 + lerp(-62.0, 26.0, hAz))
            : (265.0 + lerp(-155.0, 145.0, hAz));
        float elDeg = (k < 6)
            ? lerp(18.0, 46.0, hEl)
            : lerp(24.0, 66.0, hEl);

        float azR = radians(azDeg);
        float elR = radians(elDeg);
        float3 S = normalize(float3(sin(azR) * cos(elR), sin(elR), cos(azR) * cos(elR)));

        float3 tanR = normalize(cross(float3(0.0, 1.0, 0.0), S) + 1e-5);
        float3 tanU = normalize(cross(S, tanR));
        float slant = radians(lerp(20.0, 38.0, hSl));
        float3 travelDir = normalize(tanR * cos(slant) - tanU * sin(slant));

        float uEase = smoothstep(0.0, 1.0, u) * 0.22 + u * 0.78;
        float travelArc = lerp(0.46, 0.80, hArc);
        float ang = uEase * travelArc;

        float3 mHead = normalize(S * cos(ang) + travelDir * sin(ang));
        float3 mDir  = normalize(-S * sin(ang) + travelDir * cos(ang));
        float3 mSide = normalize(cross(mHead, mDir));

        float perp = dot(d, mSide);
        if (abs(perp) > 0.055) continue;

        float alongAng = atan2(dot(d, mDir), dot(d, mHead));

        float maxTail = lerp(0.38, 0.74, hLen) * _MeteorLength;
        float tailLen = min(maxTail, ang * 0.96 + 0.035);
        tailLen = max(tailLen, 0.02);

        if (alongAng > 0.015 || alongAng < -tailLen * 1.05) continue;

        float s = saturate(-alongAng / tailLen);
        float inTail = smoothstep(0.0025, -0.0005, alongAng) * smoothstep(1.0, 0.82, -alongAng / tailLen);

        float wCore = max(lerp(0.00072, 0.00016, s), pxAng * 0.56);
        float coreEnergy = saturate(0.00072 / wCore);
        float tailCore = exp(-perp * perp / (2.0 * wCore * wCore))
                       * pow(1.0 - s, 1.05) * inTail * lerp(coreEnergy, 1.0, 0.55);

        float wGlow = max(lerp(0.0026, 0.00065, s), pxAng * 1.15);
        float tailGlow = exp(-perp * perp / (2.0 * wGlow * wGlow))
                       * pow(1.0 - s, 1.20) * inTail;

        float ember = 0.86 + 0.24 * vnoise(float2(s * 34.0 - u * 9.0, float(k) * 9.1 + cycle * 2.7));

        float headDist2 = alongAng * alongAng + perp * perp;
        float rHead = max(0.00105, pxAng * 0.65);
        float headCore = exp(-headDist2 / (2.0 * rHead * rHead));
        float headHalo = exp(-headDist2 / (2.0 * 0.0044 * 0.0044)) * 0.28;

        float spW = max(0.00045, pxAng * 0.42);
        float headSpark = (exp(-abs(perp) / spW) * exp(-abs(alongAng) / 0.0068)
                         + exp(-abs(alongAng) / spW) * exp(-abs(perp) / 0.0068)) * 0.26;

        float3 cTint = _MeteorColorA.rgb;
        if (hCol > 0.80)      cTint = _MeteorColorC.rgb;
        else if (hCol > 0.45) cTint = _MeteorColorB.rgb;

        float3 tailCol = lerp(float3(1.0, 0.99, 1.0), cTint, smoothstep(0.0, 0.14, s));
        tailCol = lerp(tailCol, cTint * float3(0.72, 0.56, 0.98), smoothstep(0.42, 1.0, s));

        float headEnv = smoothstep(0.0, 0.12, u) * smoothstep(0.92, 0.42, u);
        float tailEnv = smoothstep(0.0, 0.10, u) * smoothstep(1.0, 0.48, u);
        float lum = 0.70 + 0.55 * hLum;

        float3 mCol = (float3(1.0, 0.99, 1.0) * (headCore * 1.75 + headSpark) + cTint * headHalo) * headEnv
                    + tailCol * (tailCore * 1.38 * ember + tailGlow * 0.48) * tailEnv;

        sum += mCol * lum;
    }

    return sum * _MeteorAmount * horizonMask;
}

// ---------- 宇宙行星环 + 璀璨星河主渲染（v3）----------
float3 evalCosmicRingSky(float3 d)
{
    float vy = d.y;
    float upY = saturate(vy);

    // 1. 构造球面行星环极轴 P 与正交切基 (e1, e2)
    float az = radians(_RingAzimuth);
    float pol = radians(_RingPolarFromDown);
    float3 P = normalize(float3(sin(az) * sin(pol), -cos(pol), cos(az) * sin(pol)));
    float3 e1 = normalize(cross(float3(0.0, 1.0, 0.0), P) + 1e-5);
    float3 e2 = normalize(cross(P, e1));

    float theta = acos(clamp(dot(d, P), -1.0, 1.0));
    float rIn = radians(_RingInnerDeg);
    float rOut = radians(_RingOuterDeg);
    float bandSpan = max(rOut - rIn, 0.05);
    float bandT = (theta - rIn) / bandSpan;

    float along = dot(d, e1);
    float along2 = dot(d, e2);

    // 2. 深邃宇宙夜空底色
    float3 col = lerp(_NightMid.rgb * 0.30, _NightZenith.rgb, smoothstep(0.0, 0.52, upY));

    // 3. 内环区（bandT < 0.02）：清澈深钴蓝天隙 + 利落多层细冰环
    float innerMask = smoothstep(0.032, -0.022, bandT);
    if (innerMask > 0.001)
    {
        float u = max(-bandT, 0.0);

        float3 cobaltSky = lerp(_RingInnerBlue.rgb * 1.35, _RingInnerBlue.rgb * 0.55, smoothstep(0.0, 0.42, upY));
        col = lerp(col, cobaltSky, innerMask * 0.96);

        float azShimmer = 0.88 + 0.12 * vnoise3(d * 6.0 + 1.7);

        float subRing1 = exp(-pow((u - 0.068) / 0.011, 2.0)) * 0.58;
        float subRing2 = exp(-pow((u - 0.125) / 0.009, 2.0)) * 0.34;
        float subRing3 = exp(-pow((u - 0.215) / 0.012, 2.0)) * 0.24;

        float blueGap = 1.0 - 0.88 * exp(-pow((u - 0.38) / 0.12, 2.0));

        float f1 = pow(0.5 + 0.5 * cos(u * 48.0 + 0.4), 6.0);
        float f2 = pow(0.5 + 0.5 * cos(u * 104.0 - 1.2), 7.0);
        float f3 = pow(0.5 + 0.5 * cos(u * 185.0 + 2.1), 6.0);

        float lowShelf = smoothstep(0.14, 0.005, upY);
        float lowerIceBands = lowShelf * (0.28 + 0.55 * f1 + 0.38 * f2 + 0.22 * f3);

        float fineThreads = (f1 * 0.22 + f2 * 0.16 + f3 * 0.10) * blueGap;
        float ringStr = (subRing1 + subRing2 + subRing3 + fineThreads) * azShimmer + lowerIceBands * 0.55;

        float3 ringCol = lerp(float3(0.58, 0.84, 1.0), float3(0.95, 0.97, 1.0), saturate(ringStr * 1.15));
        ringCol = lerp(ringCol, float3(1.0, 0.84, 0.86), smoothstep(0.065, 0.0, upY) * 0.48);

        col += ringCol * ringStr * innerMask * _RingRimIntensity * 0.64;
    }

    // 4. 宽星河主带（0 <= bandT <= 1）：柔密银白碎钻星云 + 丝绒玫红星云 + 暗尘埃
    float inBand = smoothstep(-0.025, 0.04, bandT) * smoothstep(1.025, 0.955, bandT);
    if (inBand > 0.001)
    {
        float3 deepBand = lerp(float3(0.009, 0.017, 0.048), float3(0.003, 0.005, 0.016), smoothstep(0.10, 0.80, bandT));
        col = lerp(col, deepBand, inBand * 0.96);

        float3 warpV = float3(
            fbm3D(d * 3.4 + float3(1.7, 3.2, 5.1)),
            fbm3D(d * 3.4 + float3(8.4, 1.9, 2.7)),
            fbm3D(d * 3.4 + float3(3.6, 7.1, 9.2))
        ) - 0.5;

        float3 pFlow = float3(along * 2.5, along2 * 2.5, bandT * 4.8) + warpV * 0.85;
        float cloudSoft  = fbm3D(pFlow * 1.25);
        float cloudMid   = fbm3D(d * 8.2 + warpV * 0.95 + float3(5.3, 2.1, 8.7));
        float cloudRidge = ridgedFbm3D(d * 6.5 + warpV * 0.90);
        float cloudGrain = fbm3D(d * 36.0 + float3(4.1, 9.3, 2.2));
        float dustNoise  = fbm3D(d * 8.8 - warpV * 1.05 + float3(11.3, 4.7, 6.8));

        float darkRift = smoothstep(0.47, 0.72, dustNoise);
        float dustMod = 1.0 - darkRift * 0.74;

        float rightLowerFocus = saturate(smoothstep(0.55, 0.05, upY) * 0.75 + smoothstep(-0.25, 0.55, along) * 0.42);
        float upperLeftDarken = smoothstep(0.16, 0.52, upY) * smoothstep(0.12, -0.45, along);

        float lowerBandMask = smoothstep(0.82, 0.06, bandT);
        float silverMix = cloudSoft * 0.45 + cloudMid * 0.35 + cloudRidge * 0.20;
        float silverStruct = smoothstep(0.32, 0.76, silverMix);
        float starPowder = smoothstep(0.30, 0.80, cloudGrain);
        float silverCloud = silverStruct * (0.50 + 0.85 * starPowder) * lowerBandMask
                          * (0.22 + 0.98 * rightLowerFocus) * (1.0 - 0.58 * upperLeftDarken) * dustMod;

        float3 silverTint = lerp(_GalaxyBlue.rgb, _GalaxyCore.rgb, saturate(0.40 + 0.60 * starPowder));
        col += silverTint * silverCloud * inBand * _RingCloudIntensity * 0.85;

        float pinkMacro = fbm3D(d * 3.8 + warpV * 0.75 + float3(14.3, 6.2, 2.8));
        float pinkMid   = fbm3D(d * 9.6 + warpV * 0.70 + float3(3.1, 19.4, 7.7));
        float pinkZone  = smoothstep(0.24, 0.56, bandT) * smoothstep(1.01, 0.72, bandT);
        float pinkBias  = smoothstep(-0.35, 0.35, along * 0.95 + (0.34 - upY) * 0.55);
        float pinkCloud = smoothstep(0.40, 0.74, pinkMacro * 0.65 + pinkMid * 0.35);
        float pinkMask  = pinkCloud * pinkZone * (0.14 + 0.96 * pinkBias) * (0.45 + 0.55 * dustMod);

        float3 velvetPink = lerp(float3(0.55, 0.03, 0.28), _GalaxyPink.rgb, smoothstep(0.35, 0.75, pinkMid));
        velvetPink = lerp(velvetPink, float3(1.0, 0.54, 0.80), smoothstep(0.68, 0.92, pinkMid * cloudGrain) * 0.55);
        col += velvetPink * pinkMask * inBand * _RingPinkIntensity * 1.02;

        float deepBlueWisp = smoothstep(0.42, 0.76, cloudSoft) * dustMod * 0.14;
        col += float3(0.07, 0.17, 0.44) * deepBlueWisp * inBand;

        if (_StarBrightness > 0.001)
        {
            float3 micro1 = pinpointStars(d, 220.0, 0.70, 0.032, 0.37, 11.0);
            float3 micro2 = pinpointStars(d, 350.0, 0.72, 0.028, 1.52, 29.0);
            float3 micro3 = pinpointStars(d, 135.0, 0.80, 0.030, 2.41, 61.0);
            float densityBoost = 0.26 + 1.45 * saturate(silverCloud * 1.55 + pinkMask * 0.85 + lowerBandMask * 0.30);
            col += (micro1 * 0.65 + micro2 * 0.55 + micro3 * 0.76) * densityBoost * inBand * _StarBrightness;
        }
    }

    // 5. 两条修长锐利的标志性高光主弧（内主弧 bandT=0 & 外主弧 bandT=1）
    float horizonArcMask = smoothstep(-0.015, 0.025, vy);

    float inCore = exp(-pow(bandT / 0.014, 2.0));
    float inGlow = exp(-pow(bandT / 0.044, 2.0));
    float inPinkRim = exp(-pow((bandT - 0.026) / 0.042, 2.0));
    float leftPinkBoost = 0.45 + 0.75 * smoothstep(0.25, -0.40, along);

    float3 inArcCol = float3(0.95, 0.97, 1.0) * inCore * 1.15
                    + float3(0.68, 0.84, 1.0) * inGlow * 0.35
                    + _RingOuterPink.rgb * inPinkRim * 0.46 * leftPinkBoost;
    col += inArcCol * _RingRimIntensity * horizonArcMask;

    float dOut = bandT - 1.0;
    float outCore = dOut < 0.0
        ? exp(-pow(dOut / 0.012, 2.0))
        : exp(-pow(dOut / 0.028, 2.0));
    float outIceGlow = dOut < 0.0
        ? exp(-pow(dOut / 0.034, 2.0))
        : exp(-pow(dOut / 0.072, 2.0));

    float outerSide = saturate(dOut);
    float pinkSheen = smoothstep(-0.01, 0.032, dOut) * exp(-pow(outerSide / 0.19, 1.48));
    float subtleOuterRing = 0.90 + 0.15 * exp(-pow((outerSide - 0.080) / 0.016, 2.0));

    float3 outerPinkGrad = lerp(float3(1.0, 0.66, 0.82), _RingOuterPink.rgb, smoothstep(0.0, 0.13, outerSide));
    outerPinkGrad = lerp(outerPinkGrad, float3(0.28, 0.04, 0.17), smoothstep(0.13, 0.32, outerSide));

    float3 outArcCol = float3(0.96, 0.98, 1.0) * outCore * 1.25
                     + float3(0.56, 0.78, 1.0) * outIceGlow * 0.40
                     + outerPinkGrad * pinkSheen * subtleOuterRing * 0.76;
    col += outArcCol * _RingRimIntensity * horizonArcMask;

    // 6. 外围深空极柔和暗玫紫微雾（bandT > 1.08）
    float outerSpace = smoothstep(1.06, 1.40, bandT);
    if (outerSpace > 0.001)
    {
        float deepNeb = fbm3D(d * 2.1 + float3(5.2, 11.8, 3.7));
        float deepVeil = smoothstep(0.38, 0.85, deepNeb);
        col += float3(0.16, 0.025, 0.11) * deepVeil * outerSpace * 0.48;
    }

    // 7. 全天稀疏清澈星点 + 少量精致四芒星
    if (_StarBrightness > 0.001)
    {
        float rimSuppress = 1.0 - saturate(inCore * 0.92 + outCore * 0.95);
        float skyVis = smoothstep(0.01, 0.12, upY) * rimSuppress;

        float3 bgStars1 = pinpointStars(d, 74.0,  0.942, 0.022, 0.83, 5.0);
        float3 bgStars2 = pinpointStars(d, 128.0, 0.950, 0.020, 2.17, 43.0);
        float starScale = lerp(0.52, 1.18, inBand) * (1.0 - 0.72 * innerMask);
        col += (bgStars1 * 1.05 + bgStars2 * 0.70) * starScale * skyVis * _StarBrightness;

        if (_RingSparkle > 0.001)
        {
            float3 heroes = heroSparkleStars(d, 14.0, 0.975);
            col += heroes * lerp(0.50, 1.05, inBand) * (1.0 - 0.80 * innerMask) * skyVis * _RingSparkle;
        }
    }

    // 7.5 循环流星群（烘焙时 _MeteorAmount=0 自动跳过）
    col += evalLoopingMeteors(d, upY);

    // 8. 干净利落的地平线雾气过渡 + 地平线下统一深海夜色收口
    float horizonGlow = pow(1.0 - saturate(upY / 0.065), 3.0) * smoothstep(-0.01, 0.005, vy);
    float3 horizTint = lerp(_NightHorizon.rgb * 0.48, float3(0.88, 0.74, 0.80), saturate(innerMask * 0.55 + inBand * 0.45));
    col = lerp(col, max(col, horizTint), horizonGlow * 0.45);

    float belowFade = smoothstep(0.008, -0.022, vy);
    float3 belowSea = lerp(float3(0.030, 0.036, 0.082), float3(0.010, 0.016, 0.046), saturate(-vy * 5.0));
    col = lerp(col, belowSea, belowFade);

    return softFilmicShoulder(max(col, 0.0));
}

#endif // VRRACING_BRIDGESKY_COMMON_INCLUDED
