// NEW R14.27. Indexed per car. Static shared meshes and colliders stay intact.
#ifndef VR_R167_PANEL
#define VR_R167_PANEL
float _R167Enabled;
float4 _R167Centre[16], _R167Face[16], _R167Tangent[16], _R167Lamp[16];

// p' = p - d(p)*face. Use the cofactor of its Jacobian for highlights,
// with a smooth zero derivative at the edge of the impact footprint.
void R167Bend(inout float3 p,inout float3 n,int car)
{
    [branch] if(_R167Enabled<.5)return;
    int first=2*car;
    [unroll] for(int i=0;i<2;i++){
        int j=first+i;
        float4 h=_R167Centre[j];
        [branch] if(h.w>0){
            float4 f=_R167Face[j],t=_R167Tangent[j];
            float3 u=cross(f.xyz,t.xyz);
            float3 delta=p-h.xyz;
            float3 q=float3(dot(t.xyz,delta),dot(u,delta),dot(f.xyz,delta));
            float3 inv=float3(f.w,t.w,1.83);
            q*=inv;
            float w=saturate(1-dot(q,q));
            float3 a=q*inv;
            float3 grad=(-4*h.w*w)*(a.x*t.xyz+a.y*u+a.z*f.xyz);
            n=n*(1-dot(grad,f.xyz))+grad*dot(n,f.xyz);
            p-=f.xyz*(h.w*w*w);
        }
    }
}

// Chips stay on the selected lens. Keep both the beam and stop-light legible.
// The smaller fractures fade with the pixel footprint instead of sparkling.
float3 R167Fracture(float3 original,float3 p,int car,out float opacity)
{
    opacity=0;
    float3 light=original;
    [branch] if(_R167Enabled>.5){
        int first=2*car;
        [unroll] for(int i=0;i<2;i++){
            int j=first+i;
            float4 glass=_R167Lamp[j];
            [branch] if(glass.w>0){
                float3 d=p-glass.xyz;
                float3 f=_R167Face[j].xyz,t=_R167Tangent[j].xyz;
                float2 q=float2(dot(d,t)+.36*dot(d,f),dot(d,cross(f,t)));
                float3 b=float3(q.x*2.6,q.y*4.6,dot(d,f)*1.93);
                float amount=glass.w*(1-smoothstep(.10,1,dot(b,b)));
                light*=1-.61*amount;
                opacity=max(opacity,.18*amount);
                // Three jagged radial cracks, short branching chip and a dark core.
                float footprint=length(GetCameraPositionWS()-p)*.00135;
                [branch] if(amount>.01 && footprint<.026){
                    float r=length(q);
                    float kink=.017*abs(frac(r*22+.06)-.5)-.006;
                    float branchTip=saturate((q.x-.024)*28)*.014;
                    float3 cuts=float3(q.y+.19*q.x,q.x-.32*q.y,.67*q.x+.74*q.y);
                    cuts=abs(cuts+float3(kink-branchTip,kink*.54,-kink-.009));
                    cuts.z+=.51*max(0,.018-q.x);
                    cuts.y+=.32*max(0,-.017-q.y);
                    cuts.x=min(cuts.x,abs(q.y-.008-.18*q.x-.8*kink)+max(0,.019+q.x));
                    float slit=min(min(cuts.x,cuts.y),cuts.z);
                    float aa=max(.0008,footprint);
                    float white=saturate((.0017+aa-slit)/(2*aa));
                    float edge=saturate((.0035+aa-slit)/(2*aa));
                    float core=1-smoothstep(.004,.013+aa,r);
                    float fall=amount*(1-smoothstep(.032,.185,r))*(1-smoothstep(.004,.026,aa));
                    opacity=max(opacity,fall*max(.85*edge,core));
                    light=light*(1-fall*(.67*edge+.23*core))+
                          float3(.38,.43,.51)*fall*(white+.36*core);
                }
            }
        }
    }
    return light;
}
float3 R167Cracked(float3 source,float3 p,int car)
{
    float mask;
    return R167Fracture(source,p,car,mask);
}
float4 R167CoverDamage(float4 source,float3 p)
{
    float mask;
    source.rgb=R167Fracture(source.rgb,p,7,mask);
    source.a=max(source.a,mask);
    return source;
}
#endif
