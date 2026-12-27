from pathlib import Path
import sys
root=Path(sys.argv[1])
dst=Path(sys.argv[2])
assert root.resolve()!=dst.resolve()
for directory in (dst/'Runtime',dst/'Resources',dst.parent.parent/'Source'):directory.mkdir(parents=True,exist_ok=True)
def read(fn):
    if fn=='Resources/R176Hide.cginc.meta' and not (root/fn).is_file():
        return 'fileFormatVersion: 2\nguid: e0c1484c4e87496595d1d456c6ef3a41\nShaderIncludeImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n'
    return (root/fn).read_text(encoding='utf-8-sig')
def write(fn,s):(dst/fn).write_text(s,encoding='utf-8',newline='\n')
def edit(s,a,b):
    assert s.count(a)==1,a
    return s.replace(a,b)
# Continuous location around actual grip with no extra mesh channels.
s=read("Runtime/R12Coach.cs")
s=edit(s,'        void Select(Transform body','''        // CAB3 grip consists of 256 closed rings with 32 cross-section
        // samples. Pack a continuous distance from the inner seam in the
        // unused fraction of the material code. R13 channel and AO stay intact.
        static readonly int[] RimStart={0,1678,-1,1312,1416,-1,1312,1416,-1,1678,1416,-1,1416,0,-1,0,-1,0};
        internal static float RimOffset(int id,int vertex){
            if((uint)id>=(uint)RimStart.Length||RimStart[id]<0)return 0;
            int row=vertex-RimStart[id];
            if((uint)row>=8192u)return 0;
            int gap=Math.Abs((row&31)-22);
            return (.40625f-.03125f*Math.Min(12,Math.Min(gap,32-gap)));
        }

        void Select(Transform body''')
s=edit(s,'slot+(k==1?32:0),channel+ao','slot+(k==1?32:0)+(k==1&&slot==1?RimOffset(id,j):0),channel+ao')
s=edit(s,'            BindWheel(steering,id);','''            Debug.Log($"R178 cabin id={id} controls={channels} wheel={(meshes[1]?meshes[1].vertexCount:0)}");
            BindWheel(steering,id);''')
write('Runtime/R12Coach.cs',s)
s=read('Runtime/R150Cabins.cs')
s=edit(s,'new Vector2(gallery,b.ReadByte()/256f)','new Vector2(gallery+(rim&&m==1?R12Coach.RimOffset(fit.id,j):0),b.ReadByte()/256f)')
write('Runtime/R150Cabins.cs',s)
write('Resources/R178Cabin.cginc.meta',read('Resources/R176Hide.cginc.meta').replace('e0c1484c4e87496595d1d456c6ef3a41','9087dd4c581b4764871d35d84bbca1c6'))
write('Resources/R178Cabin.cginc','''#ifndef VRR_R178_CABIN
#define VRR_R178_CABIN
// R14.38. Reuse metre-space vertex data and existing reflections. No
// screen-space textures, transparency, per-eye offsets or additional pass.
float3 R178Binding(float3 hide,float3 thread,float3 p,float code,int model){
    float gap=(.40625-code)*32;
    float3 fw=fwidth(p);
    float footprint=max(.045,max(fw.x,max(fw.y,fw.z))*281);
    [branch] if(gap<4.8 && footprint<2.4){
        bool classic=model==1||model==9||model==17;
        bool sport=model==4||model==7||model==10||model==13||model==15;
        // An integer number of stitches round the closed grip avoids a join
        // at the bottom. Fade the pitch to its duty cycle under minification.
        float turn=atan2(p.x,p.y)*.15915494;
        float stitch=abs(frac(turn*(classic?144:sport?160:168)+.16*gap)-.5);
        float visible=1-smoothstep(.22,.82,footprint);
        float w=max(.065,.44*footprint);
        float radius=classic?1.38:sport?1.02:1.26;
        float crown=1-smoothstep(.07,.25+w,abs(gap-radius));
        float breakUp=lerp(.69,1-smoothstep(.285,.434,stitch),visible);
        float trench=1-smoothstep(.03,.45+w,gap);
        float border=1-smoothstep(.07,.49+w,abs(gap-radius));
        float mask=1-smoothstep(.55,2.4,footprint);
        float3 yarn=lerp(thread,classic?float3(.57,.387,.197):float3(.245,.271,.294),classic?.6:.26);
        hide*=1-mask*(.43*trench+.29*border);
        hide+=mask*breakUp*crown*yarn*(sport?.42:.32)*saturate(.34/w);
    }
    return hide;
}
// The lens keeps its environment when the electrics are switched off.
// Reflected energy is limited over the indicia, including the shift lamps.
#ifdef VRR_R10_LIGHT
float3 R178Lens(float3 ink,float2 uv,float3 ws,float3 normal,bool roundFace){
    float3 v=GetWorldSpaceNormalizeViewDir(ws);
    float3 n=SafeNormalize(normal);
    float2 q=uv*2-1;
    float radius=roundFace?length(q):max(abs(q.x),abs(q.y));
    float edge=smoothstep(.714,.997,radius);
    float lip=1-smoothstep(.008,.046,abs(radius-.904));
    float grazing=Pow4(1-saturate(abs(dot(n,v))));
    float3 ray=reflect(-v,n);
    float strip=abs(.31-ray.y-.18*ray.x-.34*q.y+.057*q.x);
    float falloff=1-smoothstep(.012,.212,strip);
    float3 env=min(R10Env(ray,2.28),1.28);
    float3 daylight=R10Night()*lerp(1,.16,_R171Night.x);
    float3 glass=env*(.014+.036*grazing+.012*edge);
    glass+=float3(.76,.92,1)*daylight*(.014*falloff+.045*lip+.004*edge);
    return ink*(1-.18*edge)+glass*(1-.78*saturate(max(ink.x,max(ink.y,ink.z))));
}
#endif
#endif
''')
def inc(s):
    return edit(s,'#include "../Shaders/Light.hlsl"','#include "../Shaders/Light.hlsl"\n   #include "R178Cabin.cginc"')
s=inc(read('Resources/R12Finish.shader'))
s=edit(s,'      base*=1+.105*thumb+.17*pore;','''      base*=1+.105*thumb+.17*pore;
      base=R178Binding(base,_Accent.rgb,i.local,i.uv.x-33,id);
      // Palm sectors are conditioned, with a softer finish on the return.
      float split=abs(abs(p.y)-(sport?.083:classic?.102:.094));
      float blur=length(fwidth(p));
      float wrap=(1-smoothstep(.00055,.00205+blur,split))*(1-smoothstep(.001,.0055,blur));
      base*=1-.46*wrap*smoothstep(.078,.131,abs(p.x));''')
s=edit(s,'     base*=1+.36*stamped.b-.17*stamped.a;', '''     float valley=saturate(-stamped.b*2.31+stamped.a*.75);
     base*=max(.47,1+.49*stamped.b-.29*stamped.a-.19*valley);
     rough+=.087*valley;''')
s=edit(s,'    if(k==19)color+=','''    if(k==20||k==7){
     // Existing relief threads catch skylight at grazing angles.
     color+=night*float3(.043,.037,.028)*(.18+.82*edge)*(1-.64*ao);
    }
    if(k==19)color+=''')
s=edit(s,'    float brushed=exp2(-abs(ray.y-.29+micro.g*.08)*18);','''    float brushed=exp2(-abs(ray.y-.29+micro.g*.08)*18);
    if(metal>.5){
     float rimBand=exp2(-abs(ray.y+.23*ray.x+.37)*22);
     float3 alloy=lerp(float3(.72,.82,1),base,.42);
     color+=alloy*night*(.088+.14*grazing)*rimBand*(1-.76*ao);
    }''')
write('Resources/R12Finish.shader',s)
s=read('Resources/R147Finish.shader')
s=edit(s,'#include "R176Hide.cginc"','#include "R176Hide.cginc"\n   #include "R178Cabin.cginc"')
s=edit(s,'     paint*=lerp(.47,1.13,i.uv.y);','''     // R178. CAB3 stores occlusion, not visibility. Same polarity as road.
     if(m==1&&i.uv.x>1.01)paint=R178Binding(paint,_Tint.rgb,i.original.xyz,i.uv.x-1,R159Bays[index]);
     paint*=1-.59*saturate(i.uv.y);''')
s=edit(s,'      fibre+=.54*hideMap.b-.31*hideMap.a;','''      fibre+=.54*hideMap.b-.31*hideMap.a;
      if(surface==7&&!pile)paint*=max(.66,1+.21*hideMap.b-.12*hideMap.a-.146*saturate(-2.31*hideMap.b+.75*hideMap.a));''')
(dst.parent.parent/'Source/R147Finish.candidate.txt').write_text(s,encoding='utf8')
s=inc(read('Resources/R10Dial.shader'))
s=edit(s,'return half4(lerp(display,float3(.006,.009,.012),_R148Unlit),1);','return half4(R178Lens(lerp(display,float3(.006,.009,.012),_R148Unlit),uv-float2(2,0),i.ws,i.n,false),1);')
write('Resources/R10Dial.shader',s)
s=inc(read('Resources/R11Heritage.shader'))
s=edit(s,'return half4(lerp(reading, float3(.006,.009,.012), _R148Unlit), 1);','''bool lens = kind == 10 || kind == 13 || kind == 14 || kind == 17;
                return half4(R178Lens(lerp(reading, float3(.006,.009,.012), _R148Unlit),input.uv,input.world,input.normal,lens), 1);''')
write('Resources/R11Heritage.shader',s)

s=read('Runtime/R11Cabins.cs')
s=edit(s,'Power, Knob, Engine, Fascia, Vent }','Power, Knob, Engine, Fascia, Vent, Knurl, Bezel }')
s=edit(s,'                int count = round ? 24 : 16;', '''                bool knob = face == Face.Knob;
                bool glazed = face != Face.Fascia && face != Face.Vent && !knob;
                int count = knob ? 48 : round ? 36 : 16;''')
s=edit(s,'int Point(Vector2 xy, float z, Face kind, Color32 colour)','int Point(Vector2 xy, float z, Face kind, Color32 colour, float shoulder=0)')
s=edit(s,'width / height, round ? 1 : 0, 0','width / height, round ? 1 : 0, shoulder')
start=s.index('                int ring = vertices.Count;')
end=s.index('                    int start = ring + stage * count;',start)
s=s[:start]+'''                // R178. A rolled retaining lip projects in front of the glass.
                // The radio knobs have a 24-flute machined skirt and a separate
                // front chamfer. Keep every piece in the original single batch.
                int ring = vertices.Count;
                int rings = knob ? 6 : glazed ? 5 : 3;
                float frontScale = knob ? .795f : .94f;
                for (int stage = 0; stage < rings; stage++)
                {
                    float scale = stage == 1 ? 1 : stage == 0 ? .94f : .87f;
                    float z = stage == 0 ? 0 : stage == 1 ? .006f : depth;
                    Face edge = Face.Case;
                    if(knob){
                        scale = stage == 0 ? frontScale : stage == 1 ? .936f : stage < 4 ? 1 : stage == 4 ? .89f : .79f;
                        z = stage == 0 ? 0 : stage == 1 ? .00062f : stage == 2 ? .0016f :
                            stage == 3 ? .0091f : stage == 4 ? .0106f : depth;
                        edge = Face.Knurl;
                    }else if(glazed){
                        scale = stage == 0 ? frontScale : stage == 1 ? .951f : stage == 2 ? .982f :
                                stage == 3 ? 1 : .87f;
                        z = stage == 0 ? 0 : stage == 1 ? -.0011f : stage == 2 ? -.00078f :
                            stage == 3 ? .0045f : depth;
                        edge = Face.Bezel;
                    }
                    for (int i = 0; i < count; i++){
                        bool groove = knob && (i & 1) != 0 && (stage == 2 || stage == 3);
                        float shoulder = groove ? .17f : stage == 0 ? .43f : stage == 1 ? 1 :
                                         stage == 2 ? .87f : stage == 3 ? .52f : .13f;
                        Point(Outline(i) * (scale - (groove ? .052f : 0)), z, edge, caseColour, shoulder);
                    }
                }
                for (int stage = 0; stage < rings-1; stage++)
                {
'''+s[end:]
s=edit(s,'Point(Outline(i) * .94f, 0, face, ink);','Point(Outline(i) * frontScale, 0, face, ink);')
s=edit(s,'Triangle(rear, ring + 2 * count + i, ring + 2 * count + (i + 1) % count);','Triangle(rear, ring + (rings-1) * count + i, ring + (rings-1) * count + (i + 1) % count);')
write('Runtime/R11Cabins.cs',s)
s=inc(read('Resources/R11Cabins.shader'))
s=edit(s,'float3 face : TEXCOORD4;', 'float4 face : TEXCOORD4;')
s=edit(s,'o.face=i.face.xyz;', 'o.face=i.face;')
s=edit(s,'grain+=.068*relief.a*aspect+.31*stamped.b-.18*stamped.a;', '''float pores=saturate(-stamped.b*2.31+.75*stamped.a);
    grain+=.068*relief.a*aspect+.49*stamped.b-.29*stamped.a-.19*pores;
    grain=max(.47,grain);''')
s=edit(s,'    float ticks=(1-smoothstep(.063,.14,tick))', '''    // Filter the tick pitch before the narrow divisions alias in stereo.
    float pitchPixel=min(.49,length(fwidth(p))*8.5/max(.7,r));
    float graduated=lerp(.196,1-smoothstep(.052,.151+pitchPixel*.19,tick),1-smoothstep(.30,.49,pitchPixel));
    float ticks=graduated''')
s=edit(s,'    return lerp(dial,float3(.97,.30,.11),max(needle,hub));','''    float shadow=1-smoothstep(.010,.052,segment(p+float2(.013,.028),-.15*hand,.69*hand));
    dial*=1-.51*shadow;
    dial=lerp(dial,float3(.97,.30,.11),max(needle,hub));
    return lerp(dial,lerp(float3(.046,.062,.066),tint*.57,saturate(.42+12*p.y)),1-smoothstep(.024,.059,r));''')
pos=s.index('   half4 CabinFace(CabinData i)')
s=s[:pos]+'''   // Brushed cap, lacquer index inlay and a lathe-cut groove. Normal and
   // reflected direction belong to the current eye, marks to the instrument.
   float3 R178Hardware(CabinData i,float3 n,int face,int model){
    float2 xy=(i.uv-.5)*2.516;
    float3 v=GetWorldSpaceNormalizeViewDir(i.world);
    float3 ray=reflect(-v,n);
    float grazing=Pow4(1-saturate(abs(dot(v,n))));
    float3 alloy=(model==0||model==8||model==10)?float3(.384,.294,.187):
                 (model==1||model==3||model==6||model==9||model==11)?float3(.108,.127,.144):float3(.321,.359,.395);
    float3 env=min(1.4,R10Env(ray,3.13));
    float band=exp2(-abs(ray.y-.29+.11*ray.z)*13);
    float3 colour=alloy*(.34+.22*n.y+.31*band)+env*(.097+.21*grazing);
    float contact=0;
    if(face==10){
        float radius=length(xy);
        float px=min(.53,length(fwidth(xy)));
        float lathe=sin(radius*89)*(1-smoothstep(.022,.088,px));
        float2 q=xy/max(.011,radius);
        float2 axis=SafeNormalize(float3(ray.x+.71,ray.y+.49,.055)).xy;
        float lobe=Pow4(saturate(abs(dot(q,axis))));
        float groove=1-smoothstep(.019,.053+px*.27,abs(radius-.81));
        float indexInlay=(1-smoothstep(.042,.074+px*.23,abs(xy.x+.30*xy.y)))*
                         smoothstep(.21,.37,xy.y)*(1-smoothstep(.66,.74,xy.y));
        colour*=.77+.57*lobe+.085*lathe;
        colour*=1-.79*groove;
        colour=lerp(colour,lerp(.73.xxx,i.colour.rgb,.47),indexInlay);
        contact=.23*smoothstep(.87,.99,radius);
    }else{
        // The dark skirt seats into the panel. Dampen individual flutes
        // as the eye moves away without hiding the turned top bevel.
        float g=i.face.w;
        float fade=smoothstep(.10,.31,length(fwidth(xy)));
        if(face==14)g=lerp(g,.54,fade*.74);
        colour*=lerp(.21,1.14,g);
        colour+=.066*band*g;
        contact=.78*(1-g);
    }
    return colour*R13Cabin(i.world,n,v,contact);
   }

'''+s[pos:]
s=edit(s,'    if(face==0)','    if(face==10||face==14||face==15)return half4(R178Hardware(i,n,face,model),1);\n    if(face==0)')
start=s.index('    float3 viewer=normalize(GetCameraPositionWS()-i.world);')
end=s.index('    float2 inset=abs(uv-.5)',start)
s=s[:start]+s[end:]
start=s.index('    if(face==10)\n    {')
end=s.index('    if(face==4)',start)
s=s[:start]+s[end:]
s=edit(s,'     surface.rgb=lerp(surface.rgb,float3(.006,.009,.012),_R148Unlit);','''     surface.rgb=R178Lens(lerp(surface.rgb,float3(.006,.009,.012),_R148Unlit),i.uv,i.world,i.normal,i.face.z>.5);''')
write('Resources/R11Cabins.shader',s)
s=read('Resources/R177DialFinish.shader')
s=edit(s,'     if(_Stand<.5)lit*=', '''     // R178. The cold lens and the rolled nickel ring use the same bay
     // direction as the rest of the case. Keep the LED bank independent.
     if(type==6){
        float sweep=exp2(-13*abs(r.y+.19*r.x-.27));
        lit=base*(sky*.36+key*.19)+sky*(.014+.044*rim+.026*sweep)+key*highlight*.047;
     }else if(type==1||type==3){
        float edgeRoll=exp2(-18*abs(r.y+.21*r.x+.32));
        lit+=lerp(base,sky,.39)*(.079+.12*rim)*edgeRoll;
     }else if(type==0||type==2){
        lit*=.78+.22*saturate(n.y+.53);
     }
     if(_Stand<.5)lit*=''')
write('Resources/R177DialFinish.shader',s)

s=(dst/'Runtime/R11Cabins.cs').read_text(encoding='utf8')
s=edit(s,'int rear = Point(Vector2.zero, depth, Face.Case, caseColour);','int rear = Point(Vector2.zero, depth, knob ? Face.Knurl : glazed ? Face.Bezel : Face.Case, caseColour, .13f);')
write('Runtime/R11Cabins.cs',s)
