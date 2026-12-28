#ifndef VRRACING_R173_SUBMERGED
#define VRRACING_R173_SUBMERGED
// Shared by the standalone ocean and the in-place bridge descent.
float waterRipple(float2 uv, float t)
{
    float w1 = sin(uv.x * 5.2 + t * 0.9 + sin(uv.y * 4.3 - t * 0.6));
    float w2 = sin(uv.y * 6.4 - t * 0.8 + sin(uv.x * 4.7 + t * 0.7));
    return saturate(0.5 + 0.25 * (w1 + w2));
}

half4 Submerged173(float3 d,float depth)
{
    float y = d.y;
    float dep = saturate(depth);
    float t = _Time.y;

    float3 topC = lerp(_ShallowTop.rgb,    _DeepTop.rgb,    dep);
    float3 midC = lerp(_ShallowMid.rgb,    _DeepMid.rgb,    dep);
    float3 botC = lerp(_ShallowBottom.rgb, _DeepBottom.rgb, dep);

    // 丝滑无折痕垂直水色过渡（smoothstep 保证 y=0 处导数连续，彻底消除水平分界线！）
    float upT = smoothstep(-0.10, 0.78, y);
    float dnT = smoothstep(0.08, -0.72, y);
    float3 col = lerp(midC, topC, upT);
    col = lerp(col, botC, dnT);

    // 1) 头顶星月夜海斯涅尔折光窗（Snell's Window）：冷银星辉 + 极克制的星河粉紫边缘微晕
    //    随 _Depth 平滑消散，抵达岩洞/深渊前彻底归零（不再出现白天大太阳）
    float starWindowFade = pow(saturate(1.0 - dep * 1.15), 2.2);
    if (starWindowFade > 0.001 && y > -0.15)
    {
        float3 starZenithDir = normalize(float3(-0.20, 0.94, 0.25));
        float sd = saturate(dot(d, starZenithDir));
        float2 domeUV = d.xz / max(y + 0.28, 0.28);
        float rip = waterRipple(domeUV * 1.6, t * 0.45);
        float snellCore = pow(sd, 9.0) * (0.65 + 0.45 * rip);
        float snellHalo = pow(sd, 2.6) * (0.30 + 0.25 * rip);
        // 外围环形微弱粉紫余晖呼应桥面宇宙行星环，主体保持写实深海冷银蓝
        float rimRing = pow(sd, 2.2) * (1.0 - pow(sd, 6.0));
        float3 windowCol = _SunGlowColor.rgb * (snellCore * 0.72 + snellHalo * 0.36)
                         + _CosmicRimTint.rgb * rimRing * (0.28 + 0.22 * rip);
        col += windowCol * _SunGlowStrength * starWindowFade;
    }

    // 2) 缓慢微弱的星辉水下散射光幕（进岩洞前彻底归零）
    float curtainFade = pow(saturate(1.0 - dep * 1.25), 2.0);
    if (curtainFade > 0.001 && y > -0.05)
    {
        float az = atan2(d.z, d.x);
        float slant = az + y * 0.65;
        float ray1 = pow(saturate(sin(slant * 7.0 + t * 0.16) * 0.5 + 0.5), 4.0);
        float ray2 = pow(saturate(sin(slant * 13.0 - t * 0.13 + 1.4) * 0.5 + 0.5), 5.0);
        float rayMask = smoothstep(-0.05, 0.48, y) * (1.0 - smoothstep(0.68, 0.98, y));
        float rays = (ray1 * 0.65 + ray2 * 0.45) * rayMask * _RayStrength * curtainFade;
        col += lerp(_SunGlowColor.rgb, float3(0.14, 0.24, 0.48), dep) * rays * 0.28;
    }

    // 3) 水平线附近高斯柔和融向水雾色，零分界线
    float horizBlend = exp(-y * y * 24.0);
    col = lerp(col, midC, horizBlend * 0.60);

    // Scattered moonlight follows a broad direction in world space.
    // Low-contrast bands remain steady across the stereo pair.
    float shaft=pow(saturate(dot(d,normalize(float3(-.82,.54,.19)))),5.0);
    float sunken=1-smoothstep(.68,.99,dep);
    float lobe=sin(d.z*16-d.y*5+t*.063)*.5+.5;
    float3 medium=lerp(float3(.014,.128,.173),float3(.005,.022,.063),dep);
    col=lerp(col,medium,.29+.22*horizBlend);
    col+=float3(.033,.185,.197)*shaft*(.69+.31*lobe)*sunken;
    return half4(col, 1.0);
}
#endif
