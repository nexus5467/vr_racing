"""Refine the NEW R14.47 marine structure shaders from R14.46 text."""
from pathlib import Path
import sys
base,dst=map(Path,sys.argv[1:3])
assert base.resolve()!=dst.resolve()
def load(k):
    global key,t
    key=k
    t=(base/key).read_text('utf-8-sig')
def change(a,b):
    global t
    assert t.count(a)==1,a
    t=t.replace(a,b)
def save():
    p=dst/key
    p.parent.mkdir(exist_ok=True,parents=True)
    p.write_bytes(('\n'.join(x.rstrip() for x in t.splitlines()).rstrip()+'\n').encode())
s='_Game/Environment/OceanTunnel/Shaders/'
load(s+'OceanSeabedCaustics.shader')
change('            TEXTURE2D(_BaseMap);', '''            #include "../../../../NEW_R10/Shaders/R160Light.hlsl"
            TEXTURE2D(_BaseMap);''')
change('                // NEW R14.46. Same pass and geometry for the pressure ribs.', '''                // NEW R14.47. Baked arc parameter and edge-roll coordinate.
                // All frames share one submesh. No runtime tessellation.''')
change('float seamCoord=i.positionWS.y*.30;', 'float seamCoord=i.uv.x*9.0;')
change('                    float3 fog=lerp(float3(.046,.20,.25)', '''                    // Rolled lips catch a soft highlight on the inside edge.
                    // A recessed gasket at each coupling follows arc length.
                    float bevel=saturate(4*i.uv.y*(1-i.uv.y));
                    float local=1-smoothstep(28,104,range);
                    float recess=(1-smoothstep(.005,.011+aa,lineDist))*(1-smoothstep(.01,.05,aa));
                    steel*=1-.59*recess;
                    steel+=float3(.065,.134,.145)*bevel*local*(.28+.68*rim);
                    steel*=1-.26*deep-.13*rim;
                    UNITY_BRANCH if(range<92 && _R160Quality>.5)
                        steel=R160Receiver(steel,i.positionWS,N,float3(.12,.245,.286));
                    float3 fog=lerp(float3(.046,.20,.25)''')
save()
load(s+'OceanTunnelGlass.shader')
change('                float3 spill=R160Receiver', '''                // NEW R14.47. A second refraction edge for the captive inner
                // laminate. Widen the lobe at grazing incidence and let it
                // disappear with distance instead of drawing a screen overlay.
                float shell=(1-smoothstep(22,83,dist))*smoothstep(.025,.31,grazing);
                float sidewall=1-smoothstep(.27,.79,facing);
                float edgeDistance=abs(facing-(.394+.031*ndotv));
                float bond=1-smoothstep(.005,.023,edgeDistance);
                float tintDepth=shell*(.10+.17*sidewall);
                col=lerp(col,float3(.014,.15,.178),tintDepth*(1-.60*below));
                col+=float3(.056,.16,.177)*bond*shell*(1-.58*below);
                alpha=saturate(alpha+shell*(.011+.041*bond)*sidewall);
                float3 spill=R160Receiver''')
save()
load('Davis3D/OceanEnvironmentPack/Shaders/Shader_Rock.shader')
change('                    float fog186=.075+', '''                    // NEW R14.47. Broken mineral seams follow the same source
                    // rock normal as the sediment. No extra map or screen grab.
                    UNITY_BRANCH if(dist186<88){
                        float close187=1-smoothstep(32,88,dist186);
                        float strata187=dot(WorldPosition,float3(.073,.821,-.165))+.17*vein186+.048*N186.z;
                        float v187=abs(frac(strata187+.5)-.5);
                        float silt187=1-smoothstep(.021,.095,v187);
                        float ledge187=up186*up186*(.62+.38*vein186);
                        float cavity187=saturate(-N186.y+.16);
                        mineral186*=1-close187*(.27*cavity187+.17*silt187);
                        mineral186+=close187*ledge187*float3(.009,.023,.019)*(1-.55*depth186);
                    }
                    float fog186=.075+''')
save()
