from pathlib import Path
import sys,math,json,hashlib
root=Path(__file__).resolve().parent.parent
base=Path(sys.argv[1]); repo=Path(sys.argv[2])
assets=root/'Assets'
def read(name):
    path=base/name
    s=path.read_text('utf-8-sig')
    assert s==(repo/name).read_text('utf-8-sig'),name
    return s
def swap(s,find,keep):
    assert s.count(find)==1,find
    return s.replace(find,keep)
def write(name,s):
    assert s.count('{')==s.count('}') and s.count('(')==s.count(')'),name
    out=assets/name
    out.parent.mkdir(exist_ok=True,parents=True)
    out.write_bytes(('\n'.join(x.rstrip() for x in s.splitlines()).rstrip()+'\n').encode('utf8'))
    print(name,hashlib.sha256(out.read_bytes()).hexdigest()[:12])
rt='NEW_R10/Runtime/'
res='NEW_R10/Resources/'
def effects():
    f=rt+'R169Effects.cs'
    s=read(f)
    s=swap(s,'        public int Puffs {get;private set;}', '''        public int Puffs {get;private set;}
        // NEW R14.43. Local contact telemetry stays separate from the field.
        public int RivalPuffs {get;private set;}
        public float RackWeight {get;private set;}=1;
        float rollingPitch,film,releaseGrain;
        Vector3 soundPoint;
        bool contactSound;
        int smokingRival=-1;
        float wakeBudget;
        uint wakeSeed=183;
        public static float SteeringLoad(PG.CarController vehicle){
            var fx=Current;
            return fx&&vehicle&&fx.gameObject==vehicle.gameObject?fx.RackWeight:1;
        }''')
    s=swap(s,'public float opacity,length,cloudBudget,stamp,half;', 'public float opacity,length,cloudBudget,stamp,half,pressure;')
    s=swap(s,'static V Strip(Vector3 p,float x,float run,float weight,float now)=>new V(p,x,run,weight,now,Vector4.zero);','''static V Strip(Vector3 p,float x,float run,float weight,float now,float pressure)=>
            new V(p,x,run,weight,now,new Vector4(0,0,0,pressure));''')
    s=swap(s,'''            float opacity=(1-.86f*R170Weather.Wet)*Mathf.InverseLerp(.12f,.83f,slip)*Mathf.Lerp(.53f,.86f,hot);
            float half=Mathf.Clamp(p.Width*.46f,.072f,.176f);''','''            // Pressure changes how much rubber transfers. Preserve the previous
            // edge and pressure so adjacent strips meet exactly under load.
            float pressure=Mathf.Clamp01(p.Load*.72f);
            float intensity=Mathf.InverseLerp(.12f,.91f,slip);
            float opacity=(1-.86f*R170Weather.Wet)*intensity*Mathf.Lerp(.53f,.86f,hot)*(.62f+.46f*pressure);
            float half=Mathf.Clamp(p.Width*(.428f+.048f*pressure),.072f,.176f);''')
    s=swap(s,'w.stamp=time;w.axis=across;w.half=half;', 'w.stamp=time;w.axis=across;w.half=half;w.pressure=pressure;')
    assert s.count('w.length,w.opacity,time)')==2
    s=s.replace('w.length,w.opacity,time)','w.length,w.opacity,time,w.pressure)').replace('next,opacity,time)','next,opacity,time,pressure)')
    s=swap(s,'w.opacity=opacity;w.length=next;', 'w.opacity=opacity;w.length=next;w.pressure=pressure;')
    s=swap(s,'''            float smoke=(1-R170Weather.Wet)*Mathf.InverseLerp(.245f,.87f,slip);
            float density=smoke*(low?.67f:vr?1.02f:1.68f)*Mathf.Lerp(.76f,1.3f,hot);''','''            // Work at the patch separates a loaded slide from a skating wheel.
            // Water jets are owned by R170Rain. Do not overlay a dry plume.
            float dry=1-Mathf.Clamp01(R170Weather.Wet*1.52f);
            float work=Mathf.InverseLerp(1250,23000,p.TreadWatts);
            float smoke=dry*dry*Mathf.InverseLerp(.235f,.89f,slip)*(.68f+.32f*work);
            float density=smoke*(low?.67f:vr?.92f:1.62f)*Mathf.Lerp(.76f,1.3f,hot);''')
    s=swap(s,'''                Vector3 origin=Vector3.Lerp(w.at,q,t)+n*.165f+axis*Rand()*.055f;
                Vector3 v=p.Velocity*.13f+n*(.31f+.18f*hot)+axis*(Rand()*.37f+p.Side*.45f);
                var aux=new Vector4(v.x,v.y,v.z,Rand());
                float alpha=smoke*(vr?.126f:.202f)*(.87f+.13f*Rand());''','''                float eddy=Rand();
                Vector3 origin=Vector3.Lerp(w.at,q,t)+n*(.124f+.018f*eddy)+axis*Rand()*.055f;
                Vector3 v=p.Velocity*(.096f+.018f*eddy)+n*(.29f+.27f*hot+.16f*work)+axis*(eddy*.54f+p.Side*.58f);
                var aux=new Vector4(v.x,v.y,v.z,eddy);
                float alpha=smoke*(vr?.114f:.23f)*(.83f+.17f*Rand())*(.8f+.2f*pressure);''')
    s=swap(s,'        void ResetEffects(){','''        // One nearest, visibly sliding rival. Reuse the player's 128-quad
        // pool with reserved headroom. No extra scene objects or raycasts.
        void RivalWake(float dt,float time,bool reduced,bool vr){
            var race=R162Rivals.Current;
            float dry=1-Mathf.Clamp01(R170Weather.Wet*1.52f);
            if(clouds==null||!race||dry<.12f||R164Course.Relocated||clouds.count>=88){
                smokingRival=-1;wakeBudget=0;return;
            }
            float maxSq=reduced?400:1225;
            float best=maxSq;
            int id=-1;
            Vector3 player=transform.position;
            for(int j=0;j<race.Count;j++){
                if(race.DriftAmount(j)<.16f||!race.Visible(j)||race.Airborne(j))continue;
                var root=race.DriverRoot(j);
                if(!root)continue;
                float sq=(root.position-player).sqrMagnitude;
                if(sq>maxSq || sq<(vr?36:12))continue;
                float score=j==smokingRival?.82f*sq:sq;
                if(score<best){best=score;id=j;}
            }
            if(id!=smokingRival){smokingRival=id;wakeBudget=0;}
            if(id<0)return;
            var actor=race.DriverRoot(id);
            float speed=race.Speed(id);
            float fade=1-Mathf.InverseLerp(.48f*maxSq,maxSq,(actor.position-player).sqrMagnitude);
            float a=dry*dry*fade*Mathf.InverseLerp(.12f,.92f,race.DriftAmount(id))*Mathf.InverseLerp(5,17,speed);
            wakeBudget=Mathf.Min(1.9f,wakeBudget+dt*(reduced?6:12)*a);
            if(wakeBudget<1)return;
            wakeBudget-=1;
            for(int side=-1;side<=1;side+=2){
                Vector3 origin=race.RearPatch(id,side)+actor.up*.13f;
                float spin=Next(ref wakeSeed);
                Vector3 v=actor.forward*(speed*.084f)+actor.up*.52f+actor.right*(.33f*spin+side*.19f);
                var aux=new Vector4(v.x,v.y,v.z,spin);
                float alpha=a*(vr?.055f:.14f);
                clouds.Append(time,Puff(origin,-1,-1,alpha,time,aux),Puff(origin,1,-1,alpha,time,aux),
                    Puff(origin,1,1,alpha,time,aux),Puff(origin,-1,1,alpha,time,aux));
                RivalPuffs++;
            }
        }
        void ResetEffects(){''')
    s=swap(s,'marks?.Reset();clouds?.Reset();Scrub=Squeal=0;Voices=DrawCalls=0;', '''marks?.Reset();clouds?.Reset();Scrub=Squeal=0;Voices=DrawCalls=0;
            rollingPitch=film=releaseGrain=wakeBudget=0;
            smokingRival=-1;contactSound=false;RackWeight=1;''')
    s=swap(s,'float squeal=0,scrub=0,weight=0,velocity=0;', '''float squeal=0,scrub=0,weight=0,velocity=0,frontLoss=0;
            vr|=R164Race.Current&&R164Race.Current.ContactProtected;''')
    s=swap(s,'''                float lat=Mathf.Abs(p.Side);
                float texture=Mathf.InverseLerp(.026f,.80f,slip);
                squeal=Mathf.Max(squeal,texture*(.23f+.77f*lat));
                scrub=Mathf.Max(scrub,texture*(.54f+.46f*Mathf.Abs(p.Longitudinal)));''','''                float lat=Mathf.Abs(p.Side);
                float texture=Mathf.InverseLerp(.026f,.94f,slip);
                float load=Mathf.Clamp01(p.Load*.78f);
                if(i<2)frontLoss+=texture*lat*load;
                float work=Mathf.InverseLerp(1450,20000,p.TreadWatts);
                float glaze=.63f+.18f*load+.19f*work;
                squeal=Mathf.Max(squeal,texture*(.23f+.77f*lat)*glaze);
                scrub=Mathf.Max(scrub,texture*(.59f+.41f*Mathf.Abs(p.Longitudinal))*(.72f+.28f*load));''')
    begin=s.index('            Scrub=down>0?')
    end=s.index('            DrawCalls=marks==',begin)
    s=s[:begin]+'''            // Grit comes first. Squeal builds with sustained shear and dies
            // as the patch reconnects, leaving a brief lower tread sound.
            float old=Squeal;
            float wet=R170Weather.Wet;
            float grip=1-.14f*Mathf.Clamp01(frontLoss*.66f);
            RackWeight=down>0?Mathf.Lerp(RackWeight,grip,1-Mathf.Exp(-dt*14)):1;
            film=down>0?Mathf.Lerp(film,squeal,1-Mathf.Exp(-dt*(squeal>film?9:15))):0;
            float sustain=squeal*(.30f+.70f*film);
            Squeal=down>0?Mathf.Lerp(old,sustain,1-Mathf.Exp(-dt*(sustain>old?12:10))):0;
            releaseGrain=down>0?Mathf.Max(releaseGrain*Mathf.Exp(-dt*14),Mathf.Max(0,old-squeal)*.45f):0;
            float tread=Mathf.Max(scrub,releaseGrain);
            Scrub=down>0?Mathf.Lerp(Scrub,tread,1-Mathf.Exp(-dt*(tread>Scrub?31:15))):0;
            PeakSqueal=Mathf.Max(PeakSqueal,Squeal);
            if(weight>.001f){
                Vector3 local=transform.InverseTransformPoint(centre/weight);
                soundPoint=contactSound?Vector3.Lerp(soundPoint,local,1-Mathf.Exp(-dt*16)):local;
                float pitch=Mathf.InverseLerp(5,58,velocity/weight);
                rollingPitch=contactSound?Mathf.Lerp(rollingPitch,pitch,1-Mathf.Exp(-dt*14)):pitch;
                contactSound=true;
            }else if(Scrub<.001f&&Squeal<.001f)contactSound=false;
            centre=contactSound?transform.TransformPoint(soundPoint):transform.position;
            float level=(mix?mix.FXLevel:.55f)*(vr?.78f:1f);
            Voices=0;
            Sound(grit,level*(.286f-.13f*wet)*Scrub,.79f+.39f*rollingPitch-.064f*releaseGrain,centre);
            Sound(shear,level*(.224f-.174f*wet)*Squeal,.82f-.124f*wet+.205f*rollingPitch+.101f*film,centre);
            RivalWake(dt,time,low||vr,vr);
''' +s[end:]
    write(f,s)
def wheel():
    f=rt+'R13Cockpit.cs'
    s=read(f)
    s=swap(s,'public float WheelOffsetDegrees {get;private set;}', '''public float WheelOffsetDegrees {get;private set;}
        public float CounterDegrees {get;private set;}
        float rackSpeed;
        G923DriverInput device;
        DriverInputRouter router;''')
    s=swap(s, 'adapter=car.GetComponent<UvcpDriverAdapter>();', '''adapter=car.GetComponent<UvcpDriverAdapter>();
            device=car.GetComponent<G923DriverInput>();
            router=car.GetComponent<DriverInputRouter>();
            CounterDegrees=rackSpeed=0;''')
    begin=s.index('            // The adapter restores the shaft')
    end=s.index('            SpeedKph=chassis?',begin)
    s=s[:begin]+'''            // NEW R14.43. A keyboard steering rack can unload through the
            // hands. Blend a small trail response on the visual shaft only.
            // Keep the wheel peripheral one-to-one and leave driving inputs alone.
            WheelOffsetDegrees=0;
            if(wheelVisual&&adapter&&adapter.isActiveAndEnabled&&
               (director.DesktopCockpit||director.XrActive)&&!R148Drive.Starting){
                bool physical=router&&router.Mode==DriverInputRouter.SourceMode.Wheel ||
                    device&&device.IsAvailable&&device.IsActive;
                bool vr=director.XrActive || (R164Race.Current&&R164Race.Current.ContactProtected);
                var cue=R168Drift.Current;
                bool loaded=live&&cue&&cue.gameObject==car.gameObject&&
                    (cue.Active||cue.Settling)&&!R164Course.Relocated;
                if(physical||R164Course.Relocated){
                    CounterDegrees=rackSpeed=0;
                }else if(loaded||Mathf.Abs(CounterDegrees)>.003f||Mathf.Abs(rackSpeed)>.05f){
                    float slip=loaded?cue.SlipDeg:0;
                    float assist=Ease(2,19,Mathf.Abs(slip));
                    // Give the grip back immediately as the driver takes up lock.
                    float inputFade=1-Ease(.07f,.91f,Mathf.Abs(expected)/Mathf.Max(1,limit));
                    float span=vr?1.4f:Mathf.Min(12,limit*.065f);
                    float goal=span*assist*inputFade*Mathf.Sign(slip);
                    CounterDegrees=Follow(CounterDegrees,goal,ref rackSpeed,vr?16:26,dt);
                    CounterDegrees=Mathf.Clamp(CounterDegrees,-span,span);
                }else CounterDegrees=rackSpeed=0;
                float road=physical?0:(vr?.072f:.35f)*Mathf.Clamp(RoadPulse,-1,1);
                float offset=Mathf.Clamp(CounterDegrees+road,-limit-expected,limit-expected);
                WheelOffsetDegrees=road;
                if(Mathf.Abs(offset)>.0001f){
                    wheelVisual.localRotation*=Quaternion.AngleAxis(offset,Vector3.back);
                    SteeringDegrees+=offset;
                }
            }else CounterDegrees=rackSpeed=0;
'''+s[end:]
    write(f,s)
    f='_Game/Scripts/FFB/TrueForceHaptics.cs'
    s=read(f)
    s=swap(s,'            if (invertTorque)\n                kf = -kf;', '''            // NEW R14.43. Soften aligning torque as the front contact patch
            // saturates. Never reverse the combined torque or increase magnitude.
            float rack = Desktop.R169Effects.SteeringLoad(car);
            if (rack < 1f && kf * aligning * gain > 0f)
                kf = Mathf.MoveTowards(kf, 0f, (1f - rack) * Mathf.Min(Mathf.Abs(kf), Mathf.Abs(aligning * gain)));
            if (invertTorque)
                kf = -kf;''')
    write(f,s)
    f='_Game/Scripts/Vehicle/LogitechForceFeedback.cs'
    s=read(f)
    s=swap(s,'            constant = Mathf.Clamp(constant, -1f, 1f);', '''            // NEW R14.43. Match the front contact loss in the legacy path.
            // Preserve spring, damper, torque polarity and configured limits.
            constant = Mathf.Clamp(constant, -1f, 1f) * Desktop.R169Effects.SteeringLoad(car);''')
    write(f,s)
def shaders():
    f=res+'R169Smoke.shader'
    s=read(f)
    s=swap(s,'''    p+=i.move.xyz*((1-exp(-5.4*age))*.185);
    p.y+=age*(.26+.35*t);''','''    // NEW R14.43. The first part of the plume travels with the contact.
    // The rising wake rolls sideways in a single shared world-space frame.
    float3 gust=float3(i.move.z,0,-i.move.x);
    gust*=rsqrt(dot(gust,gust)+.12);
    float tumble=i.move.w*t*(1.36-.64*t);
    p+=i.move.xyz*((1-exp(-5.4*age))*.185)+gust*tumble*.48;
    p.y+=age*(.25+.43*t+.12*tumble);''')
    s=swap(s,'float2 trail=q*(.218+.041*i.move.w+.68*t);','float2 trail=q*(.172+.029*i.move.w+t*(.86-.16*t));')
    s=swap(s,'flow*dot(q,axis)*(.92-.46*t)','flow*dot(q,axis)*(.75-.29*t)')
    s=swap(s,'''    float2 p=q*2.1+i.uv.w*8+i.uv.z;
    float billow=.66*grain(p)+.34*grain(p*2.73-.58*i.uv.z);
    float rim=saturate(1-dot(q,q));
    float a=i.shade.x*smoothstep(-.106,.088,i.shade.y)*rim*saturate((rim+billow-.49)*2.1)*(.36+billow*.96);''','''    // Two continuous octaves. Filter the smallest curl before it becomes
    // sub-pixel, without another texture or per-eye simulation.
    float2 p=q*1.74+i.uv.w*8+i.uv.z*float2(.29,.91);
    float fine=saturate(1-5.1*max(fwidth(q.x),fwidth(q.y)));
    float macro=grain(p);
    float billow=lerp(macro,grain(p*2.82-.64*i.uv.z),.32*fine);
    float rim=saturate(1-dot(q,q));
    float a=i.shade.x*smoothstep(-.103,.064,i.shade.y)*rim*
        smoothstep(.38,.94,rim+billow)*(.46+billow*.95);''')
    write(f,s)
    f=res+'R169Rubber.shader'
    s=read(f)
    s=swap(s,'''    float shoulder=smoothstep(.76,1,w);
    float fade=1-saturate(fwidth(q.x)*3.8);
    float tread=1-.46*fade*(1-smoothstep(.018,.066,min(abs(w-.36),abs(w-.72))));
    float graininess=grain(q*float2(8.2,4.6));
    float a=i.shade*(1-shoulder)*tread*lerp(.80,.65+.28*graininess,fade);''','''    // NEW R14.43. Rubber transfer follows axle pressure and continuous
    // travel distance. Filter both dimensions to stop distant stripes flickering.
    float pressure=saturate(i.uv.w);
    float2 footprint=fwidth(q);
    float fade=1-saturate(max(footprint.x*4,footprint.y*5));
    float shoulder=smoothstep(.64+.17*pressure,1,w);
    float graininess=grain(q*float2(12.8,4.6));
    float groove=min(abs(w-.36),abs(w-.72));
    float tread=1-(.57-.19*pressure)*fade*(1-smoothstep(.016,.074,groove));
    float skips=smoothstep(.11,.39,graininess+.21*pressure);
    float fibre=lerp(.34,.63+.35*graininess,skips);
    float a=i.shade*(1-shoulder)*tread*lerp(.80,fibre,fade);''')
    write(f,s)
effects()
wheel()
shaders()
