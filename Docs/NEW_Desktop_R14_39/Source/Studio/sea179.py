from pathlib import Path
import sys
base=Path(__file__).resolve().parents[1]
pr=Path(sys.argv[1])/'Assets/NEW_R10'
def edit(name,*pairs):
 src=pr/name
 original=base/'Backup/Assets/NEW_R10'/name
 v=(original if original.is_file() else src).read_text('utf-8-sig')
 for a,b in pairs:
  assert v.count(a)==1,(name,a,v.count(a))
  v=v.replace(a,b)
 assert v.count('{')==v.count('}'),name
 dst=base/'Stage/Assets/NEW_R10'/name
 dst.parent.mkdir(exist_ok=True,parents=True)
 dst.write_bytes(v.encode())
 print(name)
edit('Runtime/R145Calls.cs',
('public float left, logAt;', 'public float left, logAt, baseSpread, range, rate, nominal;'),
('s.spread=spread;','s.spread=spread; voice.baseSpread=spread;'),
('s.pitch=pitch;', 's.pitch=pitch;v.nominal=pitch;v.range=-1;v.rate=0;'),
('void Follow(Voice v,float gain,float dt)','void Follow(Voice v,float gain,float dt,Vector3 listener)'),
('v.left-=dt;', '''// NEW R14.39. Estimate the closing speed in the listener frame.
            // Keep the voice anchored to the creature. Let the built-in 3D
            // panner resolve both ears, without applying a second Doppler shift.
            float range=Vector3.Distance(listener,v.source.transform.position);
            float rate=v.range<0 ? 0 : (v.range-range)/dt;
            if(Mathf.Abs(rate)>160)rate=0;
            v.range=range;
            v.rate=Mathf.Lerp(v.rate,rate,1-Mathf.Exp(-dt*4.2f));
            float close=1-Ease(36,216,range);
            float width=v.baseSpread+close*(v==wake?35f:19f);
            if(Mathf.Abs(width-v.source.spread)>.42f)v.source.spread=width;
            float shift=1+Mathf.Clamp(v.rate/1490f,-.026f,.026f);
            if(Mathf.Abs(v.nominal*shift-v.source.pitch)>.0005f)v.source.pitch=v.nominal*shift;
            v.left-=dt*shift;'''),
('s.volume=Mathf.Lerp(s.volume,gain,1-Mathf.Exp(-dt*13f));','''float release=Ease(0,.16f,v.left);
            s.volume=Mathf.Lerp(s.volume,gain,1-Mathf.Exp(-dt*13f))*release;'''),
('Follow(escort,a,dt);','Follow(escort,a,dt,driver);'),('Follow(trench,b,dt);','Follow(trench,b,dt,driver);'),('Follow(wake,c,dt);','Follow(wake,c,dt,driver);'))
edit('Runtime/R11Companion.cs',
('float travel,previous,decision,clock,rest;', 'float travel,previous,decision,clock,rest,swim179,animDefault179;'),
('if(anim)anim.cullingMode=culling;', 'if(anim){anim.cullingMode=culling;anim.speed=animDefault179;}'),
('if(anim){culling=anim.cullingMode;', 'if(anim){animDefault179=anim.speed;culling=anim.cullingMode;'),
('at.y+=.68f*Mathf.Sin(clock*.58f);at.z+=1.60f*Mathf.Sin(clock*.34f);','''// A small lateral stroke leads the roll. Scale the existing rig rate
            // smoothly so both animals keep moving even if the player stops.
            float pace179=Mathf.Clamp01(Mathf.Abs(rest)/46f);
            swim179=snap?.63f:Mathf.Lerp(swim179,.42f+.46f*pace179,1-Mathf.Exp(-dt*2.4f));
            if(anim)anim.speed=animDefault179*swim179;
            float stroke179=clock*.51f+travel*.0042f;
            at.y+=.62f*Mathf.Sin(stroke179)+.21f*Mathf.Sin(stroke179*1.8f);
            at.z+=1.48f*Mathf.Sin(clock*.34f)+.45f*Mathf.Sin(stroke179);'''),
('axis.y=0;','axis.y=Mathf.Clamp(axis.y,-.226f,.226f);'),
('1.25f*Mathf.Sin(travel*.009f)','1.25f*Mathf.Sin(travel*.009f)+.54f*Mathf.Sin(stroke179-.65f)'),
('float pulse=.81f+.19f*Mathf.Sin(Time.time*1.24f);','''// Match the dominant animal's travelling light, including the slower lead.
            float pulse=Mathf.Lerp(.81f+.19f*Mathf.Sin(Time.time*1.24f+2.07f),
                .81f+.19f*Mathf.Sin(Time.time*.94f),Ease(-.14f,.14f,NearB-NearA));'''))
edit('Runtime/R145Lead.cs',
('Vector3 heading = new Vector3(-forward.x, 0, forward.y);','''// The head pitches into the ascent and settles at the crest.
            float pitch179=.052f*Mathf.Sin(Mathf.Clamp01((s-8030f)/205f)*Mathf.PI)
                -.046f*Mathf.Sin(Mathf.Clamp01((s-8360f)/145f)*Mathf.PI);
            Vector3 heading = new Vector3(-forward.x,forward.magnitude*pitch179,forward.y);'''))
edit('Resources/R145Abyss.shader',
('time*lerp(1.24,.94,other)+other*2.07','time*lerp(.94,1.24,other)+other*2.07'),
('float gloss=.35,metal=.14;', 'float gloss=.35,metal=.14; float ridge179=0;'),
('gloss=lerp(gloss,finish.a*_Smoothness,_Forward145.w);','''// The two cover layers come from the rig UVs and original
            // tangent normal. No extra texture sample or untracked world noise.
            float micro179=saturate(1.9*dot(fine.xy,fine.xy)+abs(fine.x)*.61);
            ridge179=micro179*_Forward145.w;
            pigment*=1+(.17*ridge179-.042*_Forward145.w);
            gloss=lerp(gloss,finish.a*_Smoothness,_Forward145.w)*(1-.23*ridge179);'''),
('float3 glow=gill*markings*(.49+.58*pulse)*(.86+.16*encounter);','''float channel179=saturate((i.bands.x-.38)*1.62);
        float3 glow=gill*markings*(.42+.52*pulse+.22*channel179)*(.86+.16*encounter);
        // Local scattering through the thinner, naturally marked fin edges.
        float tissue179=ridge179*rim*(.32+.68*saturate(-dot(normal,sun)));
        plate+=flank*(.16*tissue179)+gill*(.049*ridge179*caustic);
        glow+=gill*(.23*ridge179+.17*tissue179)*markings*channel179;'''))
edit('Resources/R161Harbor.shader',
('float along=p.x;', '''// Fall strata have a common time origin under the bridge.
     float along=p.x+.19*p.z;'''),
('col*=.72+.29*seed+.14*rim;','''float breaking179=1-smoothstep(79,116,p.y);
     float bubbles179=smoothstep(.21,.84,froth+water.b*.21);
     col+=float3(.107,.199,.227)*breaking179*bubbles179;
     col*=.72+.29*seed+.14*rim;'''),
('interior-=nearRoom*(.36*mullion+.19*shade+.28*shelf);','''interior-=nearRoom*(.36*mullion+.19*shade+.28*shelf);
       // Recessed brass window frames, curtains, reading lamps and slatted
       // shutters. Vary by bay and storey, preserving a dark window group.
       float row179=q.y*.325;
       float unit179=hash2(float2(floor(x)+seed*39,floor(row179)));
       float2 cell179=frac(float2(back,row179));
       float line179=1-smoothstep(.015,.04+aa,abs(cell179.x-.49));
       float valance179=smoothstep(.73,.87,cell179.y)*step(.46,unit179);
       float lamp179=saturate(1-length((cell179-float2(.26+.44*unit179,.56))*float2(4.3,7.8)));
       float shutter179=smoothstep(.22,.27,unit179);
       tint=lerp(tint,float3(1.04,.64,.31),nearRoom*.24*unit179);
       interior*=1-nearRoom*(.51*line179+.35*valance179+.52*(1-shutter179));
       lamp+=nearRoom*float3(1,.58,.21)*lamp179*lamp179*shutter179*frame;
       a+=nearRoom*float3(.049,.037,.026)*line179;'''),
('lamp=tint*bright*frame*blinds','lamp+=tint*bright*frame*blinds'),
('float tileVariation=hash2(floor(uv));','''float tileVariation=hash2(floor(uv));
       float seam179=max(joint.x,joint.y);
       float wear179=(1-smoothstep(38,132,d))*(1-smoothstep(.08,.42,max(fw.x,fw.y)));
       a*=1+wear179*(.18*(tileVariation-.5)-.093*seam179);
       lamp+=float3(.033,.056,.081)*rim*wear179*(1-seam179);'''))
edit('Resources/R163HarborMist.shader',
('if(spray) light=lerp(light,float3(.356,.541,.68),.42);','''if(spray) light=lerp(light,float3(.356,.541,.68),.42);
    // An opposing, moonward density sample gives the cloud bank a silver
    // edge. Bounded extra tap only in the desktop high-quality path.
    float toward179=saturate(dot(-view,MoonDir));
    float lobes179=toward179*toward179;
    float shape179=saturate(.5+.83*(a.a-b.a));
    [branch] if(_R08Lean<.5 && _R160Quality>1.5 && d<258){
      float2 slice179=uv+drift+float2(.047,-.022)+.015*view.xz;
      float upper179=WEATHER(slice179).a;
      shape179=lerp(shape179,saturate(.53+1.76*(a.a-upper179)),1-smoothstep(162,258,d));
    }
    float glow179=lobes179*shape179*(1-saturate(density-.42));
    float floor179=1-smoothstep(77,111,p.y);
    light*=.85+.29*shape179;
    light+=float3(.24,.29,.33)*glow179+float3(.054,.067,.084)*floor179*(spray?1:.42);'''))
