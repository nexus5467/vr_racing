from pathlib import Path
import sys
base=Path(__file__).resolve().parents[1]
pr=Path(sys.argv[1])/'Assets'
def begin(f,candidate=False):
 global name,s
 name=Path('NEW_R10')/f
 src=base/'Cabin/Source/R147Finish.candidate.txt' if candidate else pr/name
 s=src.read_text('utf-8-sig')
def change(a,b):
 global s
 assert s.count(a)==1,(a,s.count(a))
 s=s.replace(a,b)
def save():
 assert s.count('{')==s.count('}'),name
 path=base/'Stage/Assets'/name
 path.parent.mkdir(exist_ok=True,parents=True)
 path.write_bytes(s.encode())
 print(name)
begin('Resources/R156Paint.cginc')
change('float3 R156Shoulder(float3 spec){','''// NEW R14.38. Resolved aluminium chips in the tinted basecoat. A broad
// response survives minification, individual flashes disappear when the
// 512 texel grain no longer resolves. No random time or eye-dependent seed.
float3 R178Mica(float3 pigment,float2 flakes,float resolve,float alignment,
                 float edge,float metal,float3 radiance){
 float g=flakes.x+.53*flakes.y;
 float face=saturate(1-edge);
 float film=face*(2-face);
 float angular=saturate(.47+alignment*.53+flakes.y*1.27);
 float small=resolve*smoothstep(.027,.154,g);
 float colour=saturate(.22+.72*metal);
 float3 tint=lerp(sqrt(saturate(pigment)),float3(1,.953,.893),colour);
 return radiance*tint*(film*film)*(.0037*colour+.146*small*angular*angular);
}
float3 R156Shoulder(float3 spec){''')
change('float aa=rsqrt(1+min(2.25,22*footprint));','''// Spread only the clear interface where the normal field changes rapidly.
 float aa=rsqrt(1+min(4.2,185*footprint));''')
change('float3 varnish=env*((1-transmission)*(.82+.32*aa)+under);','''float3 varnish=env*((1-transmission)*(.51+.59*aa)+under*(.91+.09*aa));''')
# Under varnish, no broad red tint on the outer dielectric.
change('float3 dye=lerp(float3(1,1,1),sqrt(saturate(paint)),.154*pass2);','float3 dye=lerp(float3(1,1,1),sqrt(saturate(paint)),.064*pass2);')
change('float a2=.00295+blur*blur*.092+min(.11,variance);','float a2=.00375+blur*blur*.080+min(.11,variance);')
change('gloss=.0072*a2/(q2*q2)+.0046*body/(w*w);','gloss=.00665*a2/(q2*q2)+.00515*body/(w*w);')
save()
begin('Resources/R147Finish.shader',True)
change('float brush=0,fibre=0,flake=0;', 'float brush=0,fibre=0,flake=0;float2 mica178=0;')
change('flake=grain.r*.66+grain.a*.34;', 'flake=grain.r*.66+grain.a*.34;mica178=grain.ra;')
change('float3 panel=lerp(n,geometric,.42*clear);','float3 panel=lerp(n,geometric,(.42-.16*coach)*clear);')
change('float blur=.63+1.01*(1-coat)+min(2,variation*43);','float blur=.65+1.01*(1-coat)+min(2,variation*(43+9*coach));')
a=s.index('float micro=fine*');b=s.index('float broad=exp2(-7',a)
s=s[:a]+'''float width178=max(dot(dx,dx),dot(dy,dy));
     float micro=fine*(1-smoothstep(.00000018,.000004,width178));
     float3 lamps178=irradiance*.56+min(env,2)*.33;
     lit+=R178Mica(paint,mica178,micro,facing,edge,metal,lamps178)*clear;
     '''+s[b:]
save()
begin('Resources/R10Enamel.shader')
change('float flake=0;','float flake=0;float2 mica178=0;')
change('flake=dot(grain,float2(.66,.34));','flake=dot(grain,float2(.66,.34));mica178=grain;')
change('if(_Finish.w>.5)spec=R174Coat(spec,paint,flake,edge,fine,footprint);','''[branch] if(_Finish.w>.5){
       spec=R174Coat(spec,paint,flake,edge,fine,footprint);
       float width178=max(dot(dx,dx),dot(dy,dy));
       float micro=fine*(1-smoothstep(.00000018,.000004,width178));
       lit+=clear*R178Mica(paint,mica178,micro,facing,edge,metal,
          .56*(fill+direct*key)+min(env,2)*.33)*(1-lip);
    }''')
save()
begin('Runtime/R144CabinLight.cs')
change('static readonly int Sky=', '''// NEW R14.38. All vehicle surfaces use one filtered route light in
        // world axes. Never reuse player-local normals for an opposing car.
        static readonly int RouteKey=Shader.PropertyToID("_R178Key");
        static readonly int Sky=''')
change('R159RoadLight.ApplyCabin(car,roof,ref fill,ref local);','''R159RoadLight.ApplyCabin(car,roof,ref fill,ref local);
            // Retain colour in the shade. The cool skylight and warmer road
            // return arrive through separate apertures and share one exposure.
            float openAir=(1-roof)*(1-dusk)*(1-night);
            float shadowFill=openAir*(1-sunlit);
            fill+=new Vector3(.012f,.028f,.037f)*shadowFill;
            local+=new Vector3(.041f,.032f,.022f)*(openAir*(.42f+.58f*sunlit)*(1-wet*.51f));
            if(!finale){
                local+=new Vector3(.032f,.017f,.008f)*(roof*(1-dusk));
                fill+=new Vector3(.009f,.012f,.024f)*(night*(1-roof));
            }
            // Smoother dark adaptation. Hard scene warps still reset immediately.
            if(!jump && source.w<dark)blend=1-Mathf.Exp(-Mathf.Min(.1f,Time.unscaledDeltaTime)*6.8f);''')
change('var beam=car.InverseTransformDirection(key.normalized);','''var unitKey=key.normalized;
            var beam=car.InverseTransformDirection(unitKey);
            Shader.SetGlobalVector(RouteKey,new Vector4(unitKey.x,unitKey.y,unitKey.z,1));''')
change('Shader.SetGlobalVector(Journey,Vector4.zero);','Shader.SetGlobalVector(RouteKey,Vector4.zero);Shader.SetGlobalVector(Journey,Vector4.zero);')
save()
begin('Resources/R162Rival.shader')
change('float3 lunar=normalize(float3(.54,.62,-.56));','''// Key and ambient are filtered by route, once for both eyes.
    float3 lunar=lerp(normalize(float3(.54,.62,-.56)),_R178Key.xyz,_R178Key.w);''')
change('half4 frag(B i):SV_Target{','''float4 _R178Key,_R144Source,_R144Sky,_R144Bounce;
   half4 frag(B i):SV_Target{''')
change('float3 lit=base*(float3(.24,.30,.44)+key*float3(.61,.69,.81)+.19*max(0,n.y));','''float share=_R178Key.w*(1-_R171Night.x);
    float3 route178=_R144Sky.rgb*(.405+.21*saturate(n.y))+
        _R144Source.rgb*(key*.79)+_R144Bounce.rgb*.64;
    float3 lit=base*lerp(float3(.24,.30,.44)+key*float3(.61,.69,.81)+.19*max(0,n.y),route178,share);
    float3 rim178=lerp(float3(.45,.62,.84),.83*_R144Sky.rgb+.35*_R144Bounce.rgb,share);
    sky*=1-.61*share*_R144Sky.w;''')
change('float3(.45,.62,.84)*metal*(streak*.29+.19*fres)','rim178*metal*(streak*.29+.19*fres)')
change('pow(saturate(dot(r,lunar)),40)*.23;', 'pow(saturate(dot(r,lunar)),40)*.23*lerp(1.0.xxx,_R144Source.rgb,share);')
change('lit=lerp(lit,cool,_R171Night.x);','lit=lerp(lit,cool+base*_R144Bounce.rgb*.56,_R171Night.x);')
save()
begin('Shaders/R13Light.hlsl')
change('cabin+=_R144Bounce.rgb*(2.78*spill);','''// Scatter off the sill and lower fascia, preserving instrument emission.
 cabin+=_R144Bounce.rgb*(2.42*spill+.23+.25*saturate(-n.y));
 cabin+=_R144Sky.rgb*reach*(.035+.057*saturate(n.y));''')
save()
