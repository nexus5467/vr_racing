from pathlib import Path
import sys
r=Path(__file__).resolve().parents[1]/'Assets/NEW_R10/Resources'
base=Path(sys.argv[1])/'NEW_R10/Resources'
def read(n):
    global name,s
    name=n
    s=(base/n).read_text('utf-8-sig')
def sub(a,b):
    global s
    assert a in s,a
    s=s.replace(a,b)
def write():
    (r/name).write_bytes(s.encode('utf8'))
read('R178Cabin.cginc')
s=s[:s.index('// The lens keeps')]+"""#ifdef VRR_R10_LIGHT
// NEW R14.40. Average a strip over the local pixel. Use the unfurled
// coordinate for the footprint so adjacent digits do not broaden at seams.
float R180Stroke(float d,float halfWidth,float footprint){
    float w=max(.014,footprint*.53);
    return min(saturate((halfWidth+w-d)/ (2*w)),halfWidth/w);
}
float R180Glyph(float d,float2 footprint){
    float fw=clamp(max(footprint.x*.71,footprint.y),.046,.262);
    return R180Stroke(d,.081+.031*fw,fw);
}
// The period is measured in ticks per screen pixel. Minor marks approach
// their mean duty while long marks remain anchored to the actual angles.
float R180Scale(float phase,float pitch,float duty){
    float d=abs(frac(phase+.5)-.5);
    float resolved=R180Stroke(d,duty*.5,clamp(pitch,.04,.55));
    return lerp(resolved,duty,smoothstep(.42,.86,pitch));
}
float R180Ticks(float sweep,float divs,float majors,float radius,float footprint,float span){
    float coverage=footprint/max(.46,radius)/span;
    float fine=R180Scale(sweep*divs,coverage*divs,.204);
    float thick=R180Scale(sweep*majors,coverage*majors,.083);
    float fade=smoothstep(-coverage,coverage,sweep)*(1-smoothstep(1-coverage,1+coverage,sweep));
    float outer=1-smoothstep(.898-footprint*.53,.898+footprint*.53,radius);
    float minor=fine*smoothstep(.788-footprint*.53,.788+footprint*.53,radius);
    float major=thick*smoothstep(.667-footprint*.53,.667+footprint*.53,radius);
    return max(minor,major)*fade*outer;
}
// _R144Source.w already follows the cabin's time-filtered tunnel, ocean,
// twilight and roof lighting. Its value is identical for left and right eyes.
float R180Dark(float dark){
    return smoothstep(.09,.966,saturate(dark));
}
float3 R180Light(float3 rgb,float dark){
    // Preserve warning hues. Dim luminous white more than dark markings.
    float peak=max(rgb.r,max(rgb.g,rgb.b));
    float dim=.17+.23*smoothstep(.12,.79,peak);
    #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
        dim+=.038;
    #endif
    return rgb*(1-dim*dark);
}
// Single layer optical approximation. Bevel and gasket are tied to lens
// coordinates. The reflection depends on the current eye in world space.
float3 R178Lens(float3 ink,float2 uv,float3 ws,float3 normal,bool roundFace,float darkness,float power){
    float dark=R180Dark(darkness);
    float3 v=GetWorldSpaceNormalizeViewDir(ws);
    float3 n=SafeNormalize(normal);
    float2 q=uv*2-1;
    float2 a=abs(q);
    float2 b=a-.802;
    float radius=roundFace?length(q):length(max(0,b))+min(max(b.x,b.y),0)+.802;
    float fw=clamp(fwidth(radius),.012,.18);
    float edge=smoothstep(.763,.998,radius);
    float lip=R180Stroke(abs(radius-.943),.017,fw);
    float gasket=R180Stroke(abs(radius-.883),.022,fw);
    float grazing=Pow4(1-saturate(abs(dot(n,v))));
    float3 ray=reflect(-v,n);
    float3 env=min(R10Env(ray,2.34+fw*3),1.12);
    float3 sky=R10Night()*lerp(1,.19,dark);
    float bow=.074*q.x*q.x+.12*q.y-.042*q.x;
    float strip=abs(.31-ray.y-.18*ray.x-.24*q.y+bow);
    float veil=1-smoothstep(.012,.213,strip);
    float glint=R180Stroke(abs(strip-.15),.012,fw);
    float3 glass=env*(.012+.071*grazing+.016*edge);
    glass+=float3(.74,.92,1)*sky*(.021*veil+.009*glint+.065*lip+.004*edge);
    float value=max(ink.x,max(ink.y,ink.z));
    float protect=smoothstep(.028,.375,value);
    float shadow=(.29*edge+.42*gasket)*(1-.92*protect);
    // Edge-lit diffuser, powered only with the instruments. Never bloom
    // into other panels or onto the windscreen.
    float spill=(.004+.026*smoothstep(.21,.935,radius))*(1-smoothstep(.90,.98,radius));
    float3 lit=R180Light(ink,dark)*(1-shadow);
    lit+=float3(.36,.65,.87)*power*dark*spill*(1-protect);
    return lit+glass*(1-.92*protect);
}
#endif
#endif
"""
write()
read('R10Dial.shader')
sub('float _R148Unlit;','float _R148Unlit;\n   float4 _R144Source;')
sub('float digit(float2 p,int val)','float digit(float2 p,int val,float2 fw)')
sub('if(gear>0)return digit(p,gear);','float2 fw=fwidth(p);\n    if(gear>0)return digit(p,gear,fw);')
sub('return 1-smoothstep(.055,.107,d);','return R180Glyph(d,fw);')
sub('int letter=(int)floor(p.x);','float2 fw=fwidth(p);\n    int letter=(int)floor(p.x);')
sub('return 1-smoothstep(.075,.19,d);','return R180Stroke(d,.131,clamp(max(.67*fw.x,fw.y),.075,.32));')
sub('int place=(int)floor(p.x);','float2 fw=fwidth(p);\n    int place=(int)floor(p.x);')
sub('((uint)value/(uint)divisor)%10u);','((uint)value/(uint)divisor)%10u,fw);')
sub('float3 accent=lerp','''// Graduated repeater above the speed, showing calibrated needle travel.
    float u=(uv.x-.105)/.555;
    float du=max(.0005,fwidth(u));
    float stepMark=R180Scale(u*10,du*10,.22);
    float top=R180Stroke(abs(uv.y-.887),.015,fwidth(uv.y));
    float arc=top*stepMark*step(0,u)*step(u,1);
    float power=1-smoothstep(_Data.y-du,_Data.y+du,u);
    colour=lerp(colour,lerp(float3(.135,.152,.164),float3(.88,.438,.087),power),arc);
    float3 accent=lerp''')
sub('lerp(f>0&&x<=f?on:offColour,offColour,_R148Unlit)','lerp(f>0&&x<=f?R180Light(on,R180Dark(_R144Source.w)):offColour,offColour,_R148Unlit)')
sub('clip(max(width-d,.115-r));','''float px=clamp(length(fwidth(p))*.71,.005,.093);
     width=max(width,px*.48);
     clip(max(width-d,.115-r));''')
sub('lerp(r<.115?hub:hand,float3(.018,.008,.005),_R148Unlit)','lerp(R180Light(r<.115?hub:hand,R180Dark(_R144Source.w)),float3(.018,.008,.005),_R148Unlit)')
sub('i.ws,i.n,false)','i.ws,i.n,false,_R144Source.w,1-_R148Unlit)')
write()
read('R11Cabins.shader')
sub('float digit(float2 p,int val)','float digit(float2 p,int val,float2 fw)')
sub('return 1-smoothstep(.047,.116,d);','return R180Glyph(d,fw);')
sub('int index=(int)floor(column);','float2 fw=fwidth(float2(column,p.y));\n    int index=(int)floor(column);')
sub('((uint)value/(uint)divisor)%10u);','((uint)value/(uint)divisor)%10u,fw);')
sub('float ink=gear>0?digit(p,min(9,gear)):gear==0?1-smoothstep(.061,.115,neutral):','float2 fw=fwidth(p);\n     float ink=gear>0?digit(p,min(9,gear),fw):gear==0?R180Glyph(neutral,fw):')
sub('float range=selector==0?1-smoothstep(.071,.114,neutral):','float range=selector==0?R180Glyph(neutral,fwidth(p)):')
s=s[:s.index('    float tick=abs(frac(sweep')]+'''    float px=clamp(length(fwidth(p))*.707,.007,.16);
    float ticks=R180Ticks(sweep,pocket?32:40,8,r,px,4.7);
    float major=R180Scale(sweep*8,8*px/(4.7*max(.64,r)),.09);
    float ring=R180Stroke(abs(r-.942),.027,px);
'''+s[s.index('    float arc=step(0,sweep)'):]
sub('float inner=1-smoothstep(.006,.026,abs(r-.586));','float inner=R180Stroke(abs(r-.586),.016,px);')
sub('float fill=1-smoothstep(live-.007,live+.007,sweep);','float fill=1-smoothstep(live-px*.18,live+px*.18,sweep);')
sub('float feather=clamp(.33*length(fwidth(p)),.009,.055);\n    float needle=1-smoothstep(width-feather,width+feather,edge);','float needle=R180Stroke(edge,max(width,px*.33),px);')
sub('float hub=1-smoothstep(.076,.102,r);','float hub=R180Stroke(r,.089,px);')
sub('float lamps=(1-smoothstep(.29,.44,shape))*step(.087,uv.x)*step(uv.x,.913);','''float dx=clamp(fwidth(uv.x)*(race?16:13)/.826,.071,.82);
     float lamps=R180Stroke(shape,.365,dx)*step(.087,uv.x)*step(uv.x,.913);''')
sub('float tick=(1-smoothstep(.026,.078,abs(frac(x*3+.5)-.5)))*step(abs(x),1);','float tick=R180Scale(x*3,3*fwidth(x),.112)*step(abs(x),1);')
sub('float lane=1-smoothstep(.084,.148,abs(uv.y-.49));','''float y=abs(uv.y-.49);
            float lane=R180Stroke(y,.116,fwidth(uv.y));
            float marks=R180Scale(t*5,fwidth(t)*5,.115)*step(abs(t),1);
            panel+=tint*.47*marks*R180Stroke(abs(uv.y-.698),.041,fwidth(uv.y));''')
sub('float rail=smoothstep(.066,.221,frac(t*9))*(1-smoothstep(.817,.971,frac(t*9)));','float rail=R180Scale(t*9-.5,fwidth(t)*9,.752);')
sub('float number=temp>0?', '''float ticks=R180Scale(t*4,fwidth(t)*4,.089)*step(0,t)*step(t,1);
        panel+=.53*tint*ticks*R180Stroke(abs(p.y-.049),.051,fwidth(uv.y)/.247);
        float number=temp>0?''')
sub('float flag=(1-smoothstep(.013,.032,abs(x-.372)))*step(abs(uv.y-.531),.25);','''float flag=R180Stroke(abs(x-.372),.023,fwidth(uv.x))*step(abs(uv.y-.531),.25);
        float marks=R180Scale(8.0*(uv.y-.531),8*fwidth(uv.y),.15);
        panel+=.26*tint*marks*R180Stroke(abs(x-.334),.014,fwidth(uv.x))*step(abs(uv.y-.531),.261);''')
sub('i.normal,i.face.z>.5);','i.normal,i.face.z>.5,_R144Source.w,1-_R148Unlit);')
write()
read('R11Heritage.shader')
sub('float Digit(float2 p, int number)','float Digit(float2 p, int number, float2 fw)')
sub('return 1 - smoothstep(.055, .112, d);','return R180Glyph(d,fw);')
sub('if (_Data.z > 0) return Digit(p, (uint)_Data.z % 10u);','float2 fw=fwidth(p);\n                if (_Data.z > 0) return Digit(p, (uint)_Data.z % 10u,fw);')
sub('return 1 - smoothstep(.052, .105, d);','return R180Glyph(d,fw);')
sub('int cell = (int)floor(column);','float2 fw=fwidth(float2(column,p.y));\n                int cell = (int)floor(column);')
sub('((uint)value / (uint)divisor) % 10u);','((uint)value / (uint)divisor) % 10u,fw);')
s=s[:s.index('                float px=clamp')]+'''                float px=clamp(length(fwidth(p))*.707,.007,.18);
                float ticks=R180Ticks(sweep,24,6,r,px,4.74);
                float bead=R180Stroke(abs(r-.935),.0125,px);
'''+s[s.index('                float amount = kind'):]
sub('float needle = 1 - smoothstep(.029, .048, Segment(p, -.17*pointer, .70*pointer));','float needle = R180Stroke(Segment(p, -.17*pointer, .70*pointer),max(.036,px*.33),px);')
sub('ink * .75, ticks);','ink * .86, ticks)+ink*bead*.32;')
sub('float marks=(1-smoothstep(.039,.108,abs(frac(axis*4+.5)-.5)))*','float marks=R180Scale(axis*4,4*fwidth(axis),.146)*')
sub('float horizon=1-smoothstep(.014,.039,abs(axis));','float horizon=R180Stroke(abs(axis),.028,fwidth(axis));')
sub('float major=1-smoothstep(.032,.096,abs(frac(arc*1.90986+.5)-.5));','float px=clamp(length(fwidth(p))*.707,.007,.18);\n                float major=R180Scale(arc*1.90986,px*2.18,.127);')
sub('float tick=1-smoothstep(.071,.209,abs(frac(arc*5.72958+.5)-.5));','float tick=R180Scale(arc*5.72958,px*6.55,.273);')
sub('screen+=track*hue*', '''float marks=R180Scale((x-.029)*9.50,9.50*fwidth(uv.x),.091);
                    screen+=ink*.40*marks*step(.021,x)*step(x,.457)*R180Stroke(abs(uv.y-.746),.022,fwidth(uv.y));
                    screen+=track*hue*''')
sub('float bar = BoxMask(row, 0, 1) * step(.15, frac(row.x * 14));','float bar = BoxMask(row, 0, 1) * R180Scale(row.x*14-.575,fwidth(row.x)*14,.85);')
sub('input.normal,lens), 1);','input.normal,lens,_R144Source.w,1-_R148Unlit), 1);')
write()
read('R177DialFinish.shader')
sub('#include "../Shaders/Light.hlsl"','#include "../Shaders/Light.hlsl"\n   #include "R178Cabin.cginc"')
sub('lit+=tint*_R177Instrument.x*(_R177Instrument.z*(.028+signal*.83));','''float3 diode=tint*_R177Instrument.x*(_R177Instrument.z*(.028+signal*.83));
        lit+=R180Light(diode,R180Dark(_R144Source.w));''')
write()
