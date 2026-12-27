Shader "VRRacing/R11/Cabins"
{
 Properties
 {
  _R179Signals("Bank, gas, brake, handbrake",Vector)=(0,0,0,0)
  _R179Mechanical("Pointer km/h, front and rear disc C, ABS",Vector)=(0,0,0,0)
  _Telemetry("Speed, revs, gear, trip",Vector)=(0,0,0,0)
  _InputData("Accelerator, brake, sideslip, RPM",Vector)=(0,0,0,0)
  _TrimMode("Dashboard upholstery",Float)=0
  _TrimColour("Upholstery colour",Color)=(.05,.05,.05,1)
  _Weave("Technical fabric",Float)=0
  _CabinStyle("Cabin style",Float)=0
  _WheelAccent("Wheel centre stripeWidth",Color)=(.8,.5,.2,1)
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-16" }
  Pass
  {
   Cull Back ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   #include "R178Cabin.cginc"
   #include "../Shaders/R13Light.hlsl"
   #include "../Shaders/R14Surface.hlsl"
   #include "R176Hide.cginc"
   TEXTURE2D(_R12Grain);SAMPLER(sampler_R12Grain);

   CBUFFER_START(UnityPerMaterial)
   float4 _R179Mechanical,_R179Signals;
   float4 _Telemetry, _InputData, _TrimColour, _WheelAccent;
   float _TrimMode, _Weave, _CabinStyle;
   CBUFFER_END
   float _R148Unlit, _R148Testing;

   struct CabinVertex
   {
    float4 pos : POSITION;
    float3 normal : NORMAL;
    float2 uv : TEXCOORD0;
    float4 face : TEXCOORD1;
    half4 colour : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct CabinData
   {
    float4 pos : SV_POSITION;
    float3 world : TEXCOORD0;
    float3 local : TEXCOORD1;
    float3 normal : TEXCOORD2;
    float2 uv : TEXCOORD3;
    float4 face : TEXCOORD4;
    half4 colour : COLOR;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   CabinData Vert(CabinVertex i)
   {
    CabinData o;
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.local=i.pos.xyz;
    o.world=TransformObjectToWorld(i.pos.xyz);
    o.pos=TransformWorldToHClip(o.world);
    o.normal=TransformObjectToWorldNormal(i.normal);
    o.uv=i.uv;
    o.face=i.face;
    o.colour=i.colour;
    return o;
   }

   float segment(float2 p,float2 a,float2 b)
   {
    float2 d=b-a;
    return length(p-a-saturate(dot(p-a,d)/dot(d,d))*d);
   }

   float digit(float2 p,int val,float2 fw)
   {
    int mask=val==0?63:val==1?6:val==2?91:val==3?79:val==4?102:val==5?109:val==6?125:val==7?7:val==8?127:111;
    float d=1;
    if(mask&1)d=min(d,segment(p,float2(.23,.9),float2(.77,.9)));
    if(mask&2)d=min(d,segment(p,float2(.82,.57),float2(.82,.84)));
    if(mask&4)d=min(d,segment(p,float2(.82,.16),float2(.82,.43)));
    if(mask&8)d=min(d,segment(p,float2(.23,.1),float2(.77,.1)));
    if(mask&16)d=min(d,segment(p,float2(.18,.16),float2(.18,.43)));
    if(mask&32)d=min(d,segment(p,float2(.18,.57),float2(.18,.84)));
    if(mask&64)d=min(d,segment(p,float2(.23,.5),float2(.77,.5)));
    return R180Glyph(d,fw);
   }

   float numeral(float2 p,float value,float aspect)
   {
    int count=value>=1000?4:value>=100?3:value>=10?2:1;
    float pitch=min(.222,.60/max(1,aspect));
    float column=(p.x-.5)/pitch+count*.5;
    float2 fw=fwidth(float2(column,p.y));
    int index=(int)floor(column);
    if(index<0||index>=count)return 0;
    int place=count-index-1;
    int divisor=place==3?1000:place==2?100:place==1?10:1;
    return digit(float2(frac(column),p.y),((uint)value/(uint)divisor)%10u,fw);
   }

   float glyph(float2 p,int pattern)
   {
    if(min(p.x,p.y)<0||max(p.x,p.y)>=1)return 0;
    int2 cell=(int2)floor(float2(p.x,1-p.y)*float2(3,5));
    return (pattern>>(cell.x+3*min(cell.y,4)))&1;
   }

   float label(float2 p,int4 pattern,int count)
   {
    p.x*=count;
    int column=(int)floor(p.x);
    if(column<0||column>=count)return 0;
    p.x=(frac(p.x)-.10)/.80;
    return glyph(p,pattern[column]);
   }

   float labelAt(float2 uv,float2 center,float2 size,int4 pattern,int count)
   {
    return label((uv-center)/size+.5,pattern,count);
   }

   float bar(float2 uv,float lengthFraction,float y,float thickness)
   {
    float horizontal=smoothstep(.077,.087,uv.x)*(1-smoothstep(.083+.824*lengthFraction,.094+.824*lengthFraction,uv.x));
    return horizontal*step(.001,lengthFraction)*(1-smoothstep(thickness*.72,thickness,abs(uv.y-y)));
   }

   float3 roundDial(float2 uv,float value,float mark,float3 tint,bool rev)
   {
    float2 p=(uv-.5)*2.16;
    float r=length(p);
    float turn=atan2(p.x,p.y);
    float sweep=(turn+2.35)/4.70;
    bool fastback=_CabinStyle==0;
    bool pocket=_CabinStyle==5;
    bool targa=_CabinStyle==8;
    float px=clamp(length(fwidth(p))*.707,.007,.16);
    float ticks=R180Ticks(sweep,pocket?32:40,8,r,px,4.7);
    float major=R180Scale(sweep*8,8*px/(4.7*max(.64,r)),.09);
    float ring=R180Stroke(abs(r-.942),.027,px);
    float arc=step(0,sweep)*step(sweep,1);
    float inner=R180Stroke(abs(r-.586),.016,px);
    float live=rev||pocket?_R179Signals.x:saturate(value);
    float band=smoothstep(.61,.64,r)*(1-smoothstep(.694,.724,r))*arc;
    float fill=1-smoothstep(live-px*.18,live+px*.18,sweep);
    float3 dial=lerp(float3(.009,.012,.014),tint*.38,ring);
    if(fastback){
        // Two brass chapter rings with long enamel batons over a dark well.
        dial+=tint*(.151*inner+.066*band+.31*major*band);
        dial*=.55+.45*smoothstep(.22,.81,r);
    }else if(targa){
        // Mint edge scale, ivory centre, two red registration marks.
        dial+=tint*(.034+.33*band*fill+.087*inner);
        dial+=float3(.68,.11,.04)*band*step(.95,sweep);
    }else{
        // On the Pocket speedometer the inner arc belongs to the engine.
        float3 accent=lerp(tint,float3(.98,.12,.025),smoothstep(.79,.93,sweep));
        dial+=accent*band*(.082+.72*fill);
    }
    float high=rev?step(.87,sweep):0;
    dial=lerp(dial,lerp(tint,float3(1,.15,.045),high),ticks);
    float angle=lerp(-2.35,2.35,saturate(value));
    float2 hand=float2(sin(angle),cos(angle));
    float along=dot(p,hand);
    float edge=segment(p,-.19*hand,.756*hand);
    float width=lerp(.043,.016,saturate((along+.11)*1.14));
    float needle=R180Stroke(edge,max(width,px*.33),px);
    float hub=R180Stroke(r,.089,px);
    // One legible digital repeater inside each analog dial.
    float reading=numeral(float2(uv.x,(uv.y-.195)/.155),mark,4.3);
    float window=max(abs(uv.x-.5)-.218,abs(uv.y-.2725)-.083);
    dial=lerp(dial,float3(.002,.004,.005),1-smoothstep(0,.016,window));
    dial=lerp(dial,tint*.91,reading);
    float shadow=1-smoothstep(.010,.052,segment(p+float2(.013,.028),-.15*hand,.69*hand));
    dial*=1-.51*shadow;
    float3 blade=fastback?float3(1,.52,.14):targa?float3(.98,.215,.074):float3(.91,.26,.031);
    blade=lerp(blade,tint,.49*(1-smoothstep(.002,.014,edge)));
    dial=lerp(dial,blade,needle);
    dial=lerp(dial,tint*(.23+.44*saturate(.53+8*p.y)),hub);
    return lerp(dial,lerp(float3(.046,.062,.066),tint*.57,saturate(.42+12*p.y)),1-smoothstep(.024,.059,r));
   }

   float3 upholstery(CabinData i,float3 n)
   {
    float2 uv=(i.local.xy+i.local.z*float2(.53,-.71));
    float4 relief=SAMPLE_TEXTURE2D(_R12Grain,sampler_R12Grain,uv*4.5)-.5;
    float3 v=normalize(GetCameraPositionWS()-i.world);
    float inset=step(1.2,_TrimMode);
    float nap=saturate(_Weave);
    R14Detail d=R14Read(i.local,n,0,1-.22*nap);
    float4 stamped=R176Emboss(i.local,ddx(uv),ddy(uv),1-.88*nap);
    n=R176PoreNormal(d.normal,stamped.rg);
    float2 grid=uv*float2(165,194);
    float visible=1-smoothstep(.34,.89,length(fwidth(grid)));
    grid.x+=.5*step(.5,frac(grid.y*.5));
    float holes=(1-smoothstep(.088,.192,length(frac(grid)-.5)))*visible*inset;
    float grain=(1+.68*d.grain+.16*relief.r);
    float aspect=saturate(.32+.55*abs(n.y)+.13*n.z);
    float pores=saturate(-stamped.b*2.31+.75*stamped.a);
    grain+=.068*relief.a*aspect+.49*stamped.b-.29*stamped.a-.19*pores;
    grain=max(.47,grain);
    float3 albedo=_TrimColour.rgb*lerp(grain,1+.38*relief.a+.096*R14Weave(uv),nap);
    albedo*=1-holes*.62*(1-nap);
    // Slightly lighter raised seat centres keep a visible colour break at dusk.
    albedo*=1+.20*inset;
    float lit=.43+.48*saturate(.35+.57*n.y+.19*dot(n,GetMainLight().direction));
    float3 day=R144Trim();
    float edge=pow(1-saturate(abs(dot(n,v))),3);
    float3 bounce=R10Env(reflect(-v,n),4.41+.45*nap+.79*d.rough);
    float3 reflected=(.012+.025*edge)*bounce*(1-.56*nap-.51*d.rough);
    float3 colour=albedo*lit*(.29+.71*day)+reflected;
    float roll=saturate(dot(reflect(-v,n),normalize(float3(-.54,.68,-.35))));
    float shoulder=roll*roll;shoulder*=shoulder;
    float coatWeight=(1-.62*nap)*saturate(.65-.52*d.rough-.13*relief.r);
    colour+=day*float3(.016,.017,.018)*shoulder*coatWeight*(1-holes*.67);
    return R14Soft(colour,n,v,nap,day)*R13Cabin(i.world,n,v,0);

   }

   float3 steeringFinish(CabinData i,float3 n,int model)
   {
    float3 base=upholstery(i,n);
    float2 p=i.local.xy;
    if(_TrimMode>2.5)
    {
     float brushed=sin(p.y*1730)*.043;
     float3 edge=float3(.060,.066,.070)*(1-abs(n.z));
     return base*(.87+brushed)+edge;
    }
    float angle=atan2(p.x,p.y);
    float grip=1-smoothstep(.17,.41,abs(abs(angle)-1.46));
    float hand=smoothstep(.085,.149,length(p))*(1-smoothstep(.185,.24,length(p)));
    float3 v=SafeNormalize(GetCameraPositionWS()-i.world);
    float thumb=grip*hand;
    float satin=saturate(dot(reflect(-v,n),normalize(float3(-.32,.81,-.48))));
    base*=1-.22*grip;
    base+=float3(.013,.014,.016)*thumb*Pow4(satin)*R144Trim();
    float width=model==9||model==11?.061:model==2||model==7?.030:.045;
    float stripeWidth=(1-smoothstep(width,width+.014,abs(angle)))*smoothstep(.096,.118,p.y);
    if(model==3||model==10)stripeWidth*=smoothstep(.006,.017,abs(angle));
    float strength=model==2||model==7?.23:model==9||model==11?.60:.43;
    return lerp(base,_WheelAccent.rgb*(.43+.57*R10Night()),strength*stripeWidth);
   }

   float3 fascia(CabinData i,int model)
   {
    float2 uv=i.uv;
    float3 tint=i.colour.rgb;
    float3 lightTint=.44+.56*R10Night();
    float lip=smoothstep(.344,.44,abs(uv.y-.5));
    float edge=smoothstep(.420,.468,abs(uv.x-.5));
    float inset=1-max(lip,edge);
    float3 plate=tint*(.126+.090*uv.y);
    if(model==0||model==8||model==10)
    {
     float2 veneer=uv*float2(2.7,.67)+float2(.04,.023*sin(uv.x*12.3));
     float figure=2*SAMPLE_TEXTURE2D(_R12Grain,sampler_R12Grain,veneer).b-1;
     float3 wood=lerp(float3(.073,.034,.014),float3(.172,.089,.035),uv.y);
     if(model==8)wood=lerp(wood,float3(.055,.084,.068),.57);
     plate=wood*(.88+.29*figure);
    }
    else if(model==4||model==7)
    {
     float brush=sin(uv.y*390)*.062;
     plate=lerp(float3(.075,.078,.082),float3(.166,.151,.133),uv.y)*(1+brush);
     if(model==7)plate=lerp(plate,tint*.26,.42);
    }
    else
    {
     float2 grid=uv*float2(max(8,i.face.y*24),60);
     float weave=sin(grid.x*2.15+grid.y*2.9)*sin(grid.x*2.35-grid.y*2.9);
     plate=lerp(plate,dot(plate,float3(.22,.67,.11)).xxx,.42)*.52*(1+weave*.105*(1-smoothstep(.28,1.4,length(fwidth(grid)))));
     if(model==5)plate+=float3(.045,.029,.006);
    }
    float stripe=(1-smoothstep(.010,.030,abs(uv.y-(model==2?.71:.82))))*inset;
    float3 accent=model==2||model==3?tint*.24:tint*.14;
    float2 fastener=float2(abs(uv.x-.5)-.422,uv.y-.49)*float2(max(i.face.y,1),1);
    float screw=(1-smoothstep(.034,.068,length(fastener)))*(model==1||model==6||model==9||model==11?1:0);
    float3 colour=lerp(plate,tint*.06,max(lip,edge)*.68);
    colour=lerp(colour,accent,stripe);
    return lerp(colour,float3(.178,.190,.196),screw*.66)*lightTint;
   }

   float3 vent(CabinData i,int model)
   {
    float2 p=i.uv-.5;
    float radial=length(p)*2;
    float cavity=i.face.z>.5?
     1-smoothstep(.72,.81,radial):
     (1-smoothstep(.421,.456,abs(p.x)))*(1-smoothstep(.321,.404,abs(p.y)));
    float slat;
    if(i.face.z>.5)
    {
     float turn=atan2(p.y,p.x)+radial*.57;
     slat=smoothstep(.48,.70,abs(cos(turn*5.5)))*smoothstep(.16,.29,radial);
    }
    else
    {
     float phase=frac((p.y+.5)*(model==2?4:6)+p.x*.20);
     slat=smoothstep(.34,.49,phase)*(1-smoothstep(.72,.90,phase));
    }
    float3 metal=i.colour.rgb*lerp(.18,.36,i.uv.y);
    if(model==4||model==10)metal=lerp(metal,float3(.16,.17,.18),.63);
    float3 interior=lerp(float3(.006,.008,.010),metal*.77,slat);
    float2 tab=p*float2(max(1,i.face.y),1);
    float lever=(1-smoothstep(.087,.116,abs(tab.x)))*(1-smoothstep(.045,.071,abs(tab.y)));
    interior=lerp(interior,metal,lever);
    return lerp(metal,interior,cavity)*(.37+.63*R10Night());
   }

   // Brushed cap, lacquer index inlay and a lathe-cut groove. Normal and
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

   half4 CabinFace(CabinData i)
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 n=normalize(i.normal);
    int model=(int)_CabinStyle;
    if(_TrimMode>1.5)return half4(steeringFinish(i,n,model),1);
    if(_TrimMode>.5)return half4(upholstery(i,n),1);
    int face=(int)(i.face.x+.5);
    float2 uv=i.uv;
    float3 tint=i.colour.rgb;
    if(face==10||face==14||face==15)return half4(R178Hardware(i,n,face,model),1);
    if(face==0)
    {
     float roughness=(.26+.29*saturate(n.y))*(.56+.44*saturate(n.y*.5+.5));
     return half4(tint*roughness*R13Cabin(i.world,n,normalize(GetCameraPositionWS()-i.world),0),1);
    }
    if(face==12)return half4(fascia(i,model)*R13Cabin(i.world,n,normalize(GetCameraPositionWS()-i.world),0),1);
    if(face==13)return half4(vent(i,model),1);
    float3 panel=float3(.006,.009,.013)+.008*pow(saturate(uv.y),3);
    float2 inset=abs(uv-.5)-float2(.408,.365);
    float frame=smoothstep(.001,.039,max(inset.x,inset.y));
    panel=lerp(panel,tint*.112,frame);
    float speed=clamp(round(_Telemetry.x),0,999);
    if(face==1)return half4(roundDial(uv,lerp(_R179Mechanical.x/320,_Telemetry.y,_R148Testing),speed,tint,false),1);
    if(face==2)return half4(roundDial(uv,_Telemetry.y,clamp(round(_InputData.w),0,9999),tint,true),1);
    if(face==4)
    {
     float2 p=(uv-float2(.5,.53))/float2(.50,.62)+.5;
     int gear=(int)_Telemetry.z;
     float neutral=min(segment(p,float2(.18,.13),float2(.18,.87)),segment(p,float2(.82,.13),float2(.82,.87)));
     neutral=min(neutral,segment(p,float2(.18,.87),float2(.82,.13)));
     float2 fw=fwidth(p);
     float ink=gear>0?digit(p,min(9,gear),fw):gear==0?R180Glyph(neutral,fw):glyph((p-.5)/.72+.5,23275);
     float3 gearColour=gear<0?float3(1,.24,.074):gear==0?float3(.22,.81,.48):tint;
     if(model==8){
        float r=length(uv-.5);
        panel=lerp(float3(.009,.021,.021),tint*.59,1-smoothstep(.009,.027,abs(r-.389)));
     }else{
        // Guard lamps flank the digit, clear of the neutral/reverse glyphs.
        float x=abs(uv.x-.5);
        float guard=(1-smoothstep(.017,.041,abs(x-.341)))*smoothstep(.162,.244,uv.y)*(1-smoothstep(.76,.84,uv.y));
        float level=model==6?_R179Signals.w:_R179Signals.x;
        float3 led=lerp(tint,float3(1,.13,.03),model==6?1:smoothstep(.74,.94,level));
        panel=lerp(panel,led*(.093+.79*smoothstep(uv.y-.065,uv.y+.065,.16+.68*level)),guard);
     }
     return half4(lerp(panel,gearColour,ink),1);
    }
    if(face==5)
    {
     float t=saturate((uv.x-.087)/.826);
     // Hypercar closes in towards a centre shift cue. Track Day uses a
     // straight bank with an independent pit-style pedal display below.
     bool race=model==9;
     float cell=t*(race?16:13);
     float level=race?(floor(cell)+.5)/16:1-abs(floor(cell)-6)/6.5;
     float2 diode=float2(frac(cell)-.5,(uv.y-.5)*1.51);
     float shape=race?max(abs(diode.x),abs(diode.y)):length(diode);
     float dx=clamp(fwidth(uv.x)*(race?16:13)/.826,.071,.82);
     float lamps=R180Stroke(shape,.365,dx)*step(.087,uv.x)*step(uv.x,.913);
     float lit=smoothstep(level-.055,level+.009,_R179Signals.x);
     float3 ledColour=lerp(race?float3(.12,.81,.54):tint,float3(1,.57,.06),step(.54,level));
     ledColour=lerp(ledColour,float3(1,.11,.033),step(.82,level));
     return half4(lerp(panel,lerp(ledColour*.106,ledColour,lit),lamps),1);
    }
    if(face==6||face==9)
    {
     if(face==9){
        // Electric GT has no engine tach or fictitious state-of-charge.
        // The shallow repeater splits at zero. The square main screen
        // shows independently pressed pedals and a real R/N/D selector.
        if(i.face.y>2){
            float t=(uv.x-.5)/.397;
            float y=abs(uv.y-.49);
            float lane=R180Stroke(y,.116,fwidth(uv.y));
            float marks=R180Scale(t*5,fwidth(t)*5,.115)*step(abs(t),1);
            panel+=tint*.47*marks*R180Stroke(abs(uv.y-.698),.041,fwidth(uv.y));
            float level=t<0?_R179Signals.z:_R179Signals.y;
            float3 ink=t<0?float3(1,.31,.11):tint;
            panel=lerp(panel,ink*(.103+.787*(1-smoothstep(level-.017,level+.017,abs(t)))),lane*step(abs(t),1));
            return half4(lerp(panel,.78.xxx,(1-smoothstep(.009,.027,abs(t)))*step(abs(uv.y-.49),.28)),1);
        }
        bool gas=uv.y>.46;
        float3 ink=gas?tint:float3(1,.30,.11);
        float t=(uv.x-.378)/.479;
        float rail=R180Scale(t*9-.5,fwidth(t)*9,.752);
        rail*=step(0,t)*step(t,1)*(1-smoothstep(.053,.077,abs(uv.y-(gas?.682:.374))));
        float level=gas?_R179Signals.y:_R179Signals.z;
        panel=lerp(panel,ink*(.108+.87*smoothstep(t-.041,t+.041,level)),rail);
        float legend=labelAt(uv,float2(.491,gas?.522:.221),float2(.222,.104),
            gas?int4(23530,29263,29263,0):int4(15083,23275,23277,0),3);
        int selector=_Telemetry.z<0?23275:_Telemetry.z>0?15211:0;
        float2 p=(uv-float2(.224,.505))/float2(.148,.359)+.5;
        float neutral=min(segment(p,float2(.07,.06),float2(.07,.94)),segment(p,float2(.93,.06),float2(.93,.94)));
        neutral=min(neutral,segment(p,float2(.07,.94),float2(.93,.06)));
        float range=selector==0?R180Glyph(neutral,fwidth(p)):glyph(p,selector);
        return half4(lerp(panel,tint,max(.57*legend,range)),1);
     }
     if(model==9){
        // The pit display dedicates its outer fields to the hottest front
        // and rear brake discs, retaining a pair of physical travel bars.
        bool upper=uv.y>.5;
        float2 p=float2(uv.x,(uv.y-(upper?.563:.186))/.247);
        float temp=upper?_R179Mechanical.y:_R179Mechanical.z;
        float value=upper?_R179Signals.y:_R179Signals.z;
        float3 colour=upper?float3(.13,.86,.58):float3(.99,.21,.062);
        float t=(uv.x-.094)/.392;
        float rail=(1-smoothstep(.24,.38,abs(p.y-.5)))*step(0,t)*step(t,1);
        panel=lerp(panel,colour*(.13+.83*smoothstep(t-.018,t+.018,value)),rail);
        float ticks=R180Scale(t*4,fwidth(t)*4,.089)*step(0,t)*step(t,1);
        panel+=.53*tint*ticks*R180Stroke(abs(p.y-.049),.051,fwidth(uv.y)/.247);
        float number=temp>0?numeral(float2((p.x-.688)*.975+.5,p.y),round(temp),8.1):0;
        float axle=labelAt(uv,float2(.541,upper?.689:.309),float2(.043,.21),int4(upper?4815:23275,0,0,0),1);
        float unit=labelAt(uv,float2(.873,upper?.689:.309),float2(.041,.21),int4(29263,0,0,0),1);
        float3 heat=lerp(tint,float3(1,.28,.059),smoothstep(430,580,temp));
        return half4(lerp(panel,heat,max(number,max(unit,axle)*.74)),1);
     }
     float twin=step(1.2,i.face.y);
     float pedal=bar(uv,1,.55+.14*twin,.09+.061*(1-twin));
     float applied=bar(uv,_InputData.x,.55+.14*twin,.09+.061*(1-twin));
     float braking=bar(uv,_InputData.y,.30,.089)*twin;
     float legends=labelAt(uv,float2(.19,.483),float2(.174,.108),int4(23530,29263,29263,0),3)*twin;
     legends=max(legends,labelAt(uv,float2(.19,.134),float2(.174,.105),int4(15083,23275,23277,0),3)*twin);
     panel=lerp(panel,tint*.24,max(pedal,bar(uv,1,.30,.089)*twin));
     panel=lerp(panel,tint,applied);
     return half4(lerp(panel,float3(.95,.29,.12),max(braking,legends*.35)),1);
    }
    if(face==8)
    {
     float slip=clamp(_InputData.z/45,-1,1);
     float x=(uv.x-.5)/.39;
     float chevron=step(min(slip,0),x)*step(x,max(slip,0)+.013)*(1-smoothstep(.046,.070,abs(uv.y-.70)));
     float zero=(1-smoothstep(.006,.015,abs(uv.x-.5)))*(1-smoothstep(.08,.118,abs(uv.y-.70)));
     float ink=numeral(float2(uv.x,(uv.y-.19)/.39),round(abs(_InputData.z)),3.8);
     // Mirrored angle scale with a handbrake witness on the left.
     float tick=R180Scale(x*3,3*fwidth(x),.112)*step(abs(x),1);
     panel+=tint*.41*tick*(1-smoothstep(.016,.029,abs(uv.y-.818)));
     float lamp=labelAt(uv,float2(.191,.372),float2(.096,.174),int4(23533,0,0,0),1);
     panel=lerp(panel,float3(.99,.17,.055),lamp*(.13+.85*_R179Signals.w));
     float symbol=labelAt(uv,float2(.77,.37),float2(.184,.15),int4(15211,29391,31567,0),3);
     return half4(lerp(panel,tint,max(max(chevron,zero),max(ink,symbol*.6))),1);
    }

    bool trip=face==7;
    bool revs=face==11;
    bool kilometres=_Telemetry.w>=9999.5;
    float distance=kilometres?round(_Telemetry.w*.001):round(_Telemetry.w);
    float reading=trip?min(distance,9999):revs?clamp(round(_InputData.w),0,9999):speed;
    float2 display=uv;
    if(trip){
        // Rally co-driver trip. Keep 10 m resolution after 9999 m until
        // 100 km, then revert to rounded whole kilometres.
        if(kilometres&&_Telemetry.w<99995){
            reading=floor(_Telemetry.w*.1+.5);
            float decimalDot=1-smoothstep(.012,.022,length((uv-float2(.5,.339))*float2(1,.316)));
            panel=lerp(panel,tint,decimalDot);
        }
    }else if((model==0||model==8)&&face==3){
        // Centre console drive indicator: Fastback twin knobs leave only
        // the middle 65% clear. Targa repeats the dial on a longer scale.
        float t=(uv.x-.5)/(model==0?.283:.362);
        float y=model==0?.20:.19;
        float stroke=smoothstep(.106,.247,abs(t))*(1-smoothstep(.96,1,abs(t)))*
            (1-smoothstep(.022,.046,abs(uv.y-y)));
        stroke*=smoothstep(.32,.39,abs(t));
        float foot=t<0?_R179Signals.z:_R179Signals.y;
        float3 colour=t<0?float3(.94,.21,.08):tint;
        panel=lerp(panel,colour*(.137+.72*(1-smoothstep(.38+.55*foot,.41+.55*foot,abs(t)))),stroke);
    }else if(model==3&&revs){
        float b=bar(uv,_R179Signals.x,.166,.041)*smoothstep(.182,.211,abs(uv.x-.5));
        panel=lerp(panel,lerp(tint,float3(.96,.12,.039),smoothstep(.73,.88,uv.x)),b);
    }else if(model==5||model==6){
        float x=abs(uv.x-.5);
        float signal=model==5?_R179Signals.x:_R179Mechanical.w;
        float flag=R180Stroke(abs(x-.372),.023,fwidth(uv.x))*step(abs(uv.y-.531),.25);
        float marks=R180Scale(8.0*(uv.y-.531),8*fwidth(uv.y),.15);
        panel+=.26*tint*marks*R180Stroke(abs(x-.334),.014,fwidth(uv.x))*step(abs(uv.y-.531),.261);
        panel=lerp(panel,float3(1,.32,.061),flag*(.088+.83*signal));
    }
    float digits=numeral(float2(display.x,(display.y-.294)/.565),reading,i.face.y);
    float unit=trip?labelAt(uv,float2(.5,.204),float2(kilometres?.155:.09,.128),
      kilometres?int4(23277,23549,0,0):int4(23549,0,0,0),kilometres?2:1)
     :revs?labelAt(uv,float2(.5,.204),float2(.247,.128),int4(23275,4843,23549,0),3)
     :labelAt(uv,float2(.5,.204),float2((model==0||model==8)?.173:.315,.128),int4(23277,23549,4772,23533),4);
    return half4(lerp(lerp(panel,tint*.69,unit),lerp(float3(.82,.89,.91),tint,.38),digits),1);
   }
   half4 Frag(CabinData i) : SV_Target
   {
    half4 surface=CabinFace(i);
    int section=(int)round(i.face.x);
    if(_TrimMode<.5 && section>=1 && section<=11 && section!=10)
     surface.rgb=R178Lens(lerp(surface.rgb,float3(.006,.009,.012),_R148Unlit),i.uv,i.world,i.normal,i.face.z>.5,_R144Source.w,1-_R148Unlit);
    return surface;
   }
   ENDHLSL
  }
 }
}
