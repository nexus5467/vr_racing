#if !UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRRacing.Desktop;
using VRRacing;
using VRRacing.Finale;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Reflection;

[DefaultExecutionOrder(2500)]
public sealed class R162Probe : MonoBehaviour, PG.ICarControl {
    public float Acceleration{get;private set;}
    public float BrakeReverse{get;private set;}
    public float Horizontal{get;private set;}
    public bool HandBrake{get;private set;}
    Vector3 followAxis;
    void CarFilm(int age){
        int clock=output.Contains("Downpour")?j-7135:j;
        if(clock<103||clock>=480)return;
        if(!audioActive){
            movie=Path.Combine(folder,output+"_take");Directory.CreateDirectory(movie);
            audioActive=AudioRenderer.Start();
            if(!audioActive){Debug.LogError("FAIL recorder");Application.Quit(12);return;}
            wav=new BinaryWriter(File.Create(Path.Combine(movie,"mix.f32")));
            edits=new StreamWriter(Path.Combine(movie,"edit.csv"));
            Debug.Log($"R166 ROLL {AudioSettings.outputSampleRate} {AudioSettings.speakerMode}");
            followAxis=car.transform.forward;
        }
        var tr=car.transform;
        Vector3 forward=Vector3.ProjectOnPlane(rb.velocity,Vector3.up).normalized;
        if(forward.sqrMagnitude<.5f)forward=tr.forward;
        followAxis=Vector3.Slerp(followAxis,Vector3.Slerp(forward,tr.forward,.17f),.33f);
        int samples=AudioRenderer.GetSampleCountForCaptureFrame();
        if(samples>0)using(var sound=new Unity.Collections.NativeArray<float>(samples*2,Unity.Collections.Allocator.Temp)){
            AudioRenderer.Render(sound);
            if(clock>=120){
                var data=sound.ToArray();byte[] tmp=new byte[data.Length*4];
                System.Buffer.BlockCopy(data,0,tmp,0,tmp.Length);wav.Write(tmp);
            }
        }
        if(clock<120)return;
        var p=tr.position;
        var anchor=p-followAxis*7.75f+Vector3.up*3.76f;
        var at=p+followAxis*1.65f+Vector3.up*.47f;
        var name="take/F"+movieN.ToString("D4");
        if(output.Contains("Low")){anchor=p-followAxis*6.4f+tr.right*1.64f+Vector3.up*1.36f;at=p+followAxis*2.2f+Vector3.up*.58f;}
 if(output.Contains("POV")){
            if(target)RecordRT(target,name,true);else{var c=viewer.ActiveCamera;Photo(c.transform.position,c.transform.position+c.transform.forward*8,name,c.fieldOfView);}
        }else Photo(anchor,at,name,53);
        edits.WriteLine(System.FormattableString.Invariant($"{movieN},{wav.BaseStream.Position/8},{j},{(HandBrake?1:0)},{Horizontal:F4},{Acceleration:F4}"));
        if(++movieN==360){
            AudioRenderer.Stop(); audioActive=false;wav.Dispose();edits.Dispose();
            Debug.Log("R166 ENDTAKE "+movieN);
        }
    }
    bool reel;
    bool slideTest,showAngles,poseTest,pairTest;
    int eventNo,when=-1000,shotsTaken; float maxOff,maxTurn;
    readonly int[] marks={50,116,233};
    StreamWriter pilotTrace;
    struct PoseRow{public int t,i;public float m,s;public Vector3 p,f;}
    PoseRow[] path; int np;
    bool heatTrial,testingDisc;
    int brakeRuns,lastTestTick,rollEnd;
    struct Footprint{
        public int tick,k,ground,m,marks,puffs;
        public float kmh,squeal,scrub;
        public R169Thermal.Patch patch;
    }
    Footprint[] temps;
    int sampleCount;
    bool heatClosed;
    float strongest,firstDisc,firstTyre,peakTemp,maxSpan;
    int voices,draw,lifted,markInAir,stamp,brief,lightMask178;
    int driftSnap183,driftTick183=-50;
    void DriftPhoto183(int stage){
        if(!rivals||stage!=0||driftSnap183>=8||j-driftTick183<35)return;
        for(int i=0;i<rivals.Count;i++){
            var car183=rivals.DriverRoot(i);
            if(!car183||!car183.gameObject.activeInHierarchy||Mathf.Abs(rivals.DriftDegrees(i))<3.0f)continue;
            var p=car183.position;
            var side=car183.right*(rivals.DriftDegrees(i)<0?1:-1);
            var ahead=car183.forward;
            var id=driftSnap183++;
            driftTick183=j;
            Photo(p+Vector3.up*2.65f-ahead*7f+side*3.1f,p+ahead*1.3f+Vector3.up*.49f,"AI"+id,50);
            var cam=viewer.ActiveCamera.transform;
            Photo(cam.position,cam.position+cam.forward*8,"Cabin"+id,63);
            Debug.Log($"R183 SHOT id={id} tick={j} rival={i} slot={rivals.ModelSlot(i)} deg={rivals.DriftDegrees(i):F2} speed={rivals.Speed(i):F2}");
            return;
        }
    }
    void Report183(){
        var h=R169Effects.Current;
        if(rivals)Debug.Log($"R183 AI entries={rivals.DriftEntries} exits={rivals.DriftExits} drivers={rivals.DriftDrivers} stages={rivals.DriftStageMask} peak={rivals.DriftPeak:F3} puffs={h?.RivalPuffs??0}");
    }
    int gallerySea179;int scenicIndex;int[] scenicStops={55,230,380,625,913,1250,1810,2420,3250,3870,4540,4860};
    readonly int[] diveShots179={5480,6460,7240,7840,8060,8220,8440};
    void Angle179(){
        if(gallerySea179>=diveShots179.Length||-car.transform.position.x<diveShots179[gallerySea179])return;
        int take=gallerySea179++;
        var pair=FindObjectOfType<R11Companion>();
        if(!pair||!pair.InWater||!pair.Primary||!pair.Companion){Debug.LogWarning("R179 water inactive "+take);return;}
        var subject=take<3?pair.Companion.transform:pair.Primary.transform;
        var cam=viewer.ActiveCamera;
        var from=cam.transform.position;
        var aim=subject.position;
        var dir=(aim-from).normalized;
        float dist=Vector3.Distance(from,aim);
        Debug.Log($"R179 encounter index={take} calls={pair.Calls} distance={dist:F2} azimuth={Vector3.SignedAngle(Vector3.ProjectOnPlane(car.transform.forward,Vector3.up),Vector3.ProjectOnPlane(dir,Vector3.up),Vector3.up):F2} near={pair.NearA:F3}/{pair.NearB:F3} active={subject.gameObject.activeInHierarchy}");
        foreach(var voice in subject.GetComponents<AudioSource>()){
            if(voice.clip)Debug.Log($"R179 audio index={take} clip={voice.clip.name} spread={voice.spread:F1} pitch={voice.pitch:F4} volume={voice.volume:F4} spatial={voice.spatialBlend:F2}");
        }
        if(Mathf.Abs(dir.y)<.999f)Photo(from,aim,"Follow"+take,75);
        Vector3 side=Vector3.Cross(subject.forward,Vector3.up);
        if(Vector3.Dot(side,from-aim)<0)side=-side;
        Photo(aim+side.normalized*103+Vector3.up*8,aim,"Survey"+take,58);
    }
    bool hadGround=true;
    void BrakeTrial(int stage,int m,float speed){
        if(!heatTrial||stage<4)return;
        if(stage>4||m>2270||brakeRuns>=7&&!testingDisc)return;
        if(!testingDisc&&speed>=42f&&j-lastTestTick>28){
            testingDisc=true;brakeRuns++;lastTestTick=j;
        }
        if(testingDisc&&(speed<22f||j-lastTestTick>=60)){
            testingDisc=false;lastTestTick=j;
        }
        Acceleration=testingDisc?0:1;
        BrakeReverse=testingDisc?.88f:0;
    }
    void Heat(int stage,int m,float speed){
        var g=R169Thermal.Current;var v=R169Effects.Current;
        if(heatClosed||!g||!v)return;
        draw=Mathf.Max(draw,v.DrawCalls);voices=Mathf.Max(voices,v.Voices);
        strongest=Mathf.Max(strongest,v.Squeal);
        peakTemp=Mathf.Max(peakTemp,g.PeakTyreC);
        maxSpan=Mathf.Max(maxSpan,v.LongestSegment);
        if(j==25){firstDisc=g.Wheels[0].DiscC;firstTyre=g.Wheels[0].TyreC;}
        bool grounded=false;for(int k=0;k<4;k++)grounded|=g.Wheels[k].Grounded;
        if(!grounded){lifted++;if(!hadGround&&v.Segments>stamp)markInAir++;}
        stamp=v.Segments;hadGround=grounded;
        if(temps!=null && (!heatTrial||stage>=4)){
            if(rollEnd==0)rollEnd=j+2350;
            if(j<rollEnd&&sampleCount+4<=temps.Length)
             for(int k=0;k<4;k++)
                temps[sampleCount++]=new Footprint{tick=j,k=k,m=m,ground=g.Wheels[k].Grounded?1:0,kmh=speed*3.6f,patch=g.Wheels[k],marks=v.Segments,puffs=v.Puffs,squeal=v.Squeal,scrub=v.Scrub};
        }
    }
    void EndHeat(){
        var g=R169Thermal.Current;var v=R169Effects.Current;
        if(heatClosed)return;heatClosed=true;
        if(!g||!v){Debug.LogError("FAIL thermal missing");return;}
        Debug.Log(System.FormattableString.Invariant($"R169 TYRE slot={g.Slot} startT={firstTyre:F2} startD={firstDisc:F2} maxT={g.PeakTyreC:F2} maxD={g.PeakDiscC:F2} slip={g.PeakSlip:F3} grip={g.MinGrip:F4} fade={g.MinBrake:F4} glow={g.PeakGlow:F4} stops={brakeRuns}"));
        Debug.Log(System.FormattableString.Invariant($"R169 FX marks={v.Segments} smoke={v.Puffs} cuts={v.Breaks} sound={v.PeakSqueal:F4} longest={maxSpan:F4} voices={voices} draw={draw} air={lifted} broken={markInAir}"));
        if(temps==null)return;
        using(var writer=new StreamWriter(Path.Combine(folder,output+"_heat.csv"))){
            writer.WriteLine("tick,m,kmh,id,ground,slip,side,long,load,tyre,disc,grip,brake,fade,glow,brakeW,treadW,marks,puffs,squeal,scrub");
            for(int i=0;i<sampleCount;i++){
                var f=temps[i];var r=f.patch;
                writer.WriteLine(System.FormattableString.Invariant($"{f.tick},{f.m},{f.kmh:F3},{f.k},{f.ground},{r.Slip:F5},{r.Side:F4},{r.Longitudinal:F4},{r.Load:F3},{r.TyreC:F3},{r.DiscC:F3},{r.Grip:F5},{r.Brake:F4},{r.Fade:F5},{r.Glow:F4},{r.BrakeWatts:F1},{r.TreadWatts:F1},{f.marks},{f.puffs},{f.squeal:F5},{f.scrub:F5}"));
            }
        }
    }

     StreamWriter met;
 int stopAt=-1;Vector3 brakeOrigin,brakePrevious;
 float dist,minGrip=1,waterMax,drainMax;int testMode;
 void Climate(int stage,int m,Vector3 p,float v,float side){
   if(j==1){
     testMode=output.Contains("Night")?4:output.Contains("Heavy")?2:output.Contains("Light")?1:output.Contains("Cycle")?3:0;
     if(testMode==4&&R164Race.FieldSize==8){
        if(!R171Event.ChooseEight(false))Debug.LogError("FAIL eight shortcut");
     }else R170Weather.SetMode(testMode,false);
     if(!output.StartsWith("Perf")&&!realtime187){
       met=new StreamWriter(Path.Combine(folder,output+"_weather.csv"));
       met.WriteLine("tick,stage,m,kph,side,time,mode,rain,wet,pool,lat,long,drain,water,wiper,phase,sweeps,checks,yields,rainCount,tail,aiTail,live,draws,hiss,night,lamps,cars,halos,brake,blades,tris,rev,drive,lip,refract,hydro,pulse,abs,skims,clicks,dc0,dc1,dc2,dc3,slip0,slip1,slip2,slip3");
     }
   }
   if(j<3||met==null)return;
   var r=R170Rain.Current;
   if(!r){if(j>10)Debug.LogError("FAIL Rain unavailable");return;}
   var f=R170Weather.GripAt(0);var g=R170Weather.LongitudinalAt(0);var h=R170Weather.DrainAt(0);
   minGrip=Mathf.Min(minGrip,g);waterMax=Mathf.Max(waterMax,R170Weather.WaterAt(p));drainMax=Mathf.Max(drainMax,h);
   var nt=R171Night.Current;var wp=R171Wipers.Current;
   if(stage==0&&testMode==4&&m<1000&&j>35&&(!nt||nt.Strength<.95f))Debug.LogError("FAIL city night");
   if(stage>0&&nt&&nt.Strength>.01f&&m>80)Debug.LogError("FAIL night release");
   if(reel||j<500||j%8==0||stage==4||stopAt>=0)
     met.WriteLine(System.FormattableString.Invariant($"{j},{stage},{m},{v*3.6f:F3},{side:F2},{hud.Elapsed:F2},{R170Weather.Mode},{R170Weather.Rain:F4},{R170Weather.Wet:F4},{R170Weather.WaterAt(p):F4},{f:F4},{g:F4},{h:F4},{R170Glass.Water:F3},{R170Glass.Mode},{R170Glass.Phase:F3},{R170Glass.Sweeps},{R170Weather.AiChecks},{R170Weather.AiYields},{r.Drops},{r.Sprays},{r.AiSprays},{r.LiveSpray},{r.DrawCalls},{r.Sound:F4},{nt?.Strength??0:F4},{nt?.Lamps??0},{nt?.Cars??0},{nt?.Draws??0},{nt?.BrakePeak??0:F4},{wp?.Blades??0},{wp?.Triangles??0},{wp?.Reversals??0},{wp?.DriveVolume??0:F5},{wp?.LipVolume??0:F5},{(wp?.Refracting==true?1:0)},{R171ABS.Hydro:F4},{R171ABS.Pulse:F4},{R171ABS.Releases},{R171ABS.Skims},{R171ABS.Clicks},{R171ABS.PressureAt(0):F4},{R171ABS.PressureAt(1):F4},{R171ABS.PressureAt(2):F4},{R171ABS.PressureAt(3):F4},{R171ABS.LockAt(0):F4},{R171ABS.LockAt(1):F4},{R171ABS.LockAt(2):F4},{R171ABS.LockAt(3):F4}"));
   if(output.Contains("Downpour")&&j>=7238&&j<7615)CarFilm(0);
   if(output.Contains("Flood")&&stage==4){
     if(stopAt<0&&m>=200){Acceleration=v<40.55f?1:0;BrakeReverse=v>41f?.35f:0;}
     if(m>=450&&stopAt<0&&v>=145/3.6f){
        stopAt=j;brakePrevious=p;
        Debug.Log($"R171 BRAKE t={j} m={m} kph={v*3.6f:F3} releases={R171ABS.Releases} skims={R171ABS.Skims}");
     }
     if(stopAt>=0){
        Acceleration=0;BrakeReverse=1;HandBrake=false;
        dist+=Vector3.Distance(brakePrevious,p);brakePrevious=p;
        if(v<.55f||Vector3.Dot(rb.velocity,car.transform.forward)<0||j-stopAt>170){
           bool ok=j-stopAt<170&&dist>4;
           Debug.Log($"R171 FLOOD t={j} end={v*3.6f:F2} distance={dist:F3} duration={(j-stopAt)*.05f:F3} peak={R171ABS.PeakHydro:F4} pulse={R171ABS.PeakPulse:F4} releases={R171ABS.Releases} skims={R171ABS.Skims} clicks={R171ABS.Clicks}");
           EndWeather();Debug.Log("ROUND BENCH done="+ok);enabled=false;Application.Quit(ok?0:5);return;
        }
     }
   }
   if(output.StartsWith("BenchStop")){
     if(m>=16&&stopAt<0){
       brakeOrigin=brakePrevious=p;stopAt=j;
       rb.velocity=rb.velocity.normalized*(80f/3.6f);
       Debug.Log($"R170 SET m={m} x={p.x:F3} z={p.z:F3} speed={rb.velocity.magnitude*3.6f:F4}");
     }
     if(stopAt>=0){
       Acceleration=Horizontal=0;BrakeReverse=1;HandBrake=false;
       dist+=Vector3.Distance(brakePrevious,p);brakePrevious=p;
       if((v<.55f||Vector3.Dot(rb.velocity,car.transform.forward)<0)&&j>stopAt||j-stopAt>150){
         bool good=j-stopAt<=150&&dist>1;
         Debug.Log($"R170 STOP slot={ChosenSlot()} mode={testMode} start=80 end={v*3.6f:F2} metres={dist:F3} seconds={(j-stopAt)*.05f:F2} long={minGrip:F3} water={waterMax:F3} drain={drainMax:F3} lateral={side:F3}");
         EndWeather();Debug.Log("ROUND BENCH done="+good);enabled=false;Application.Quit(good?0:5);
       }
     }
   }
   if(output.Contains("Arc")&&(j==78||j==114||j==150||j==213||j==302||j==358)){
       var c=car.transform;
       if(j==150||j==213){
          Rig(c,new Vector3(-2.63f,.68f,2.21f),new Vector3(-.74f,.65f,1.38f),"Arch"+j,44);
          Rig(c,new Vector3(-1.39f,1.64f,3.67f),new Vector3(-.21f,.78f,1.6f),"Hood"+j,48);
       }
       Rig(c,new Vector3(-2.73f,1.29f,4.40f),new Vector3(-.12f,.65f,.73f),"Coat"+j,46);
       Rig(c,new Vector3(-1.27f,.92f,2.93f),new Vector3(-.66f,.68f,1.93f),"Lamp"+j,39);
       Rig(c,new Vector3(-2.4f,.71f,-3.73f),new Vector3(-.26f,.60f,-1.2f),"Tail"+j,52);
   }
     if(output.Contains("StreetCam")&&j==222){
         Photo(new Vector3(1538.34f,3.95f,288.29f),new Vector3(1542.61f,4.74f,290.96f),"Florist",48);
         Photo(new Vector3(1568.63f,3.95f,393.24f),new Vector3(1569.99f,4.74f,398.09f),"Fizz",48);
         Photo(new Vector3(1558.87f,3.95f,401.0f),new Vector3(1560.18f,4.74f,405.86f),"Garage",48);
         Photo(new Vector3(1555.5f,3.95f,396.5f),new Vector3(1556,4.7f,408.4f),"Row",53);
         Photo(new Vector3(1361.57f,3.95f,352.22f),new Vector3(1366.42f,4.74f,353.57f),"Vinyl",48);
         Photo(new Vector3(1379.58f,3.95f,472.76f),new Vector3(1374.73f,4.74f,471.41f),"Cafe",48);
         var body181=car.transform;
         Rig(body181,new Vector3(-2.72f,.82f,.85f),new Vector3(-.85f,.58f,.05f),"Door182",46);
         Rig(body181,new Vector3(-2.2f,.35f,-.55f),new Vector3(-.86f,.23f,-.04f),"Skirt182",42);
         Rig(body181,new Vector3(-1.3f,.58f,-3.15f),new Vector3(-.5f,.48f,-2.08f),"Tail182",51);
         Rig(body181,new Vector3(-1.8f,.46f,1.51f),new Vector3(-.90f,.37f,1.46f),"Rim182",45);
         Rig(body181,new Vector3(-1.6f,1.4f,1.20f),new Vector3(-.47f,.98f,.51f),"Seal182",45);
         Rig(body181,new Vector3(-2.02f,.64f,-1.95f),new Vector3(-.8f,.55f,-1.39f),"RearHaunch",44);
         Rig(body181,new Vector3(-1.63f,.61f,1.97f),new Vector3(-.78f,.53f,1.45f),"Fender",48);
         Rig(body181,new Vector3(-1.28f,.50f,3.55f),new Vector3(-.23f,.43f,2.14f),"Bumper",43);
     }
   if(output.Contains("StreetCam")&&(j==76||j==225||j==314)){
       var cam=viewer.ActiveCamera;
       float y=j==76?-39:j==225?39:0;
       var dir=Quaternion.AngleAxis(y,Vector3.up)*cam.transform.forward;
       Photo(cam.transform.position,cam.transform.position+dir*8f,"Boulevard"+j,63);
     }
     if(output.Contains("StreetCam")&&(j==96||j==123||j==151||j==179||j==222||j==292||j==375)){
     var tr=car.transform;
     Photo(tr.position-tr.forward*6.6f+tr.up*1.31f+tr.right*1.28f,tr.position+tr.forward*3+tr.up*.65f,"Low"+j,54);
     Photo(tr.position+tr.forward*5.8f+tr.up*.55f-tr.right*1.78f,tr.position+tr.up*.71f,"Nose"+j,55);
     if(j==375&&!output.Contains("NightShop")){EndWeather();Debug.Log("ROUND BENCH done=True");enabled=false;Application.Quit(0);}
   }
   if(output.Contains("Pane")&&!benchView){
     if(j==200)R170Glass.Mode=1;
     if(j==255)R170Glass.Mode=2;
     if(j==315)R170Glass.Mode=3;
     if(j==370)R170Glass.Mode=4;
     if(j==92||j==121||j==132||j==139||j==172||j==246||j==269||j==347||j==404){
       var c=viewer.ActiveCamera;var eye=c.transform;
       Photo(eye.position,eye.position+eye.forward*15,"View"+j,c.fieldOfView);
       if(j==172)Photo(eye.position,eye.position+Quaternion.AngleAxis(72,Vector3.up)*eye.forward*8,"Window",c.fieldOfView);
     }
     if(j==415){
       bool good=testMode==0||r.Sprays>0&&R170Glass.Sweeps>0&&R170Weather.AiChecks>0;
       EndWeather();Debug.Log("ROUND BENCH done="+good);enabled=false;Application.Quit(good?0:6);
     }
   }
   if(output.Contains("Switch")){
      if(j==136)R170Weather.SetMode(2,true);
      if(j==296)R170Weather.SetMode(0,true);
      if(j==500){bool good=hud.Practising&&R170Weather.Rain==0&&R170Weather.Wet>0;EndWeather();Debug.Log("ROUND BENCH done="+good);enabled=false;Application.Quit(good?0:5);}
   }
 }
 void EndWeather(){
   if(met==null)return;
   met.Dispose();met=null;
   Debug.Log($"R171 SUMMARY peak={R171ABS.PeakHydro:F4} pulse={R171ABS.PeakPulse:F4} releases={R171ABS.Releases} skims={R171ABS.Skims} clicks={R171ABS.Clicks} rev={R171Wipers.Current?.Reversals??0}");
   var r=R170Rain.Current;
   if(r)Debug.Log($"R170 DATA slot={ChosenSlot()} mode={R170Weather.Mode} checks={R170Weather.AiChecks} yields={R170Weather.AiYields} sprays={r.Sprays} ai={r.AiSprays} wipes={R170Glass.Sweeps} long={minGrip:F4} water={waterMax:F3} drainage={drainMax:F4} practice={hud.Practising}");
 }
 void Options(){
        slideTest=output.Contains("Skid");reel=output.Contains("Reel");
        showAngles=output.Contains("Facets");
        pairTest=output.Contains("Chain");
        poseTest=output.StartsWith("Pose170");
        if(poseTest)path=new PoseRow[8*18000];
        heatTrial=output.Contains("Heat169Brake");
        if(heatTrial||slideTest)temps=new Footprint[heatTrial?9600:3800];
        if(slideTest){
            pilotTrace=new StreamWriter(Path.Combine(folder,output+"_slide.csv"));
            pilotTrace.WriteLine("tick,m,speed,side,slip,yaw,steer,pedal,hb,turn,age,entry,catch,grip,target,transfer");
        }
    }
    void Rig(Transform c,Vector3 eye,Vector3 aim,string n,float fov=46f){
        Photo(c.TransformPoint(eye),c.TransformPoint(aim),n,fov);shotsTaken++;
    }
    void CompareBody(int m){
        var c=car.transform;
        if(j==66 || (m>=125&&shotsTaken==7)){
            string n=j==66?"Stand":"Run";
            Rig(c,new Vector3(-1.43f,.61f,3.45f),new Vector3(-.43f,.45f,1.99f),n+"Nose",45);
            Rig(c,new Vector3(-2.48f,.37f,-.57f),new Vector3(-.92f,.29f,.04f),n+"Sill",43);
            Rig(c,new Vector3(-2.01f,1.18f,2.72f),new Vector3(-.83f,.83f,1.31f),n+"Shoulder",40);
            Rig(c,new Vector3(-2.24f,1.16f,3.72f),new Vector3(0,.70f,.92f),n+"Front");
            Rig(c,new Vector3(-2.93f,.74f,1.84f),new Vector3(-.84f,.63f,1.23f),n+"Arch",41);
            Rig(c,new Vector3(3.65f,1.39f,-2.87f),new Vector3(.16f,.75f,-.12f),n+"Flank",50);
            Rig(c,new Vector3(-1.91f,1.56f,2.15f),new Vector3(-.20f,1.02f,.48f),n+"Screen",40);
        }
        if(j==76||j==240){
            var cc=viewer.ActiveCamera;
            Photo(cc.transform.position,cc.transform.position+cc.transform.forward*6,"Cabin"+j,cc.fieldOfView);
        }
        if(shotsTaken>=14&&j>=248){Debug.Log("ROUND BENCH done=True surface="+shotsTaken); enabled=false;Application.Quit(0);}
    }
    void Slide(int m,float v,float side){
        if(eventNo<3&&m>=marks[eventNo]&&j-when>=24){when=j;eventNo++;}
        int age=j-when;
        float dir=eventNo==2?-1:1;
        if(reel)CarFilm(age);
        var scoring=R164Race.Current;
        if(scoring){
            if(scoring.DriftPending>0||age==20)
                Debug.Log($"R186 PTS frame={j} age={age} live={scoring.DriftPending} style={scoring.DriftScore} combo={scoring.DriftChain}");
            if(target&&(age==9||age==20))RecordRT(target,"Skill"+eventNo+"_"+age,true);
        }
 if(output.Contains("Street"))age=1000;
        bool binary=output.Contains("Keys");
        HandBrake=age<9;
        if(HandBrake){
           Horizontal=dir*(binary?1f:.64f);
           Acceleration=age<3?.25f:output.Contains("Coast")?0:output.Contains("Power")||binary?1:.57f;
           BrakeReverse=0;
        }else if(age<13){
           Horizontal=-dir*(binary?.68f:.36f);Acceleration=.12f;BrakeReverse=0;
        }
        if(output.Contains("Flick")&&age>=7&&age<=16){
            HandBrake=true;Horizontal=-dir*.74f;Acceleration=.55f;BrakeReverse=0;
        }
        var t=car.transform;var local=t.InverseTransformDirection(rb.velocity);
        float slip=Mathf.Atan2(local.x,Mathf.Max(1f,local.z))*Mathf.Rad2Deg;
        float yaw=Vector3.Dot(rb.angularVelocity,t.up)*Mathf.Rad2Deg;
        maxOff=Mathf.Max(maxOff,Mathf.Abs(side));maxTurn=Mathf.Max(maxTurn,Mathf.Abs(slip));
        string metrics="0,0,1,0,0";
        var d=R168Drift.Current;if(d)metrics=System.FormattableString.Invariant($"{d.Entries},{d.Catches},{d.GripRear:F4},{d.TargetDeg:F3},{d.Transfers}");
        pilotTrace.WriteLine(System.FormattableString.Invariant($"{j},{m},{v*3.6f:F3},{side:F3},{slip:F3},{yaw:F3},{Horizontal:F3},{Acceleration:F3},{(HandBrake?1:0)},{eventNo},{age},{metrics}"));
        if((m>=325&&(!reel||movieN>=360))||j>850||Time.time-bestT>7||Mathf.Abs(side)>20){
           if(scoring) Debug.Log($"R186 STYLE total={scoring.DriftScore} slides={scoring.CleanDrifts} chain={scoring.DriftChain} grade={scoring.DrivingGrade}");
           Report183();pilotTrace.Dispose();EndHeat();EndWeather();
           bool ok=m>=325&&eventNo==3;
           Debug.Log($"R168 SKID slot={ChosenSlot()} m={m} turns={eventNo} peak={maxTurn:F3} edge={maxOff:F3} measures={metrics}");
           Debug.Log($"ROUND BENCH done={ok} turns={eventNo} m={m}");enabled=false;Application.Quit(ok?0:6);
        }
    }
    void Poses(){
        if(!rivals||takeover||np+8>path.Length)return;float m=R164Course.PlayerMetres;
        for(int i=0;i<=rivals.Count;i++){
            bool human=i==rivals.Count;
            var a=human?car.transform:rivals.DriverRoot(i);
            if(a)path[np++]=new PoseRow{t=j,m=m,i=human?7:i,s=human?m:rivals.CourseMetres(i),p=a.position,f=a.forward};
        }
    }
    void FinishTrace(){
        Debug.Log($"R168 CLOSE parallel={rivals.ParallelRuns} seconds={rivals.ParallelSeconds:F3} repeats={rivals.RepeatContacts} blocked={rivals.SuppressedRepeats} yields={rivals.PredictiveYields} swept={rivals.SweepCorrections}");
        if(path==null)return;
        using(var w=new StreamWriter(Path.Combine(folder,output+"_pose.csv"))){
            w.WriteLine("tick,m,id,s,x,y,z,fx,fy,fz");
            for(int k=0;k<np;k++){var q=path[k];w.WriteLine(System.FormattableString.Invariant($"{q.t},{q.m:F3},{q.i},{q.s:F3},{q.p.x:F4},{q.p.y:F4},{q.p.z:F4},{q.f.x:F5},{q.f.y:F5},{q.f.z:F5}"));}
        }
    }
    public float Pitch=>0;
    public bool Boost=>false;
    PG.CarController car;Rigidbody rb;R08Passage pass;R153Lamps lamps;
    List<Vector3> line=new List<Vector3>();List<float> limit=new List<float>();List<int> stages=new List<int>();
    int[] begins=new int[7]; int prevStage=-1,best,index=4,j;float bestT;
    string[] section={"City","Spiral","Stone","Exit","Bridge","Ocean","Finale"};

    int tier,lane;
    R164Race hud; R164Finish finish;int tierAI;bool park,alt;
    int[][] seen=new int[7][];int crossings;int snapsDone;
    struct Record {public int frame,stage,place,mask; public float p,x,y,z,elapsed;public Vector3 a,b,c,d,e,f,g,dist,vel;public float d4,d5,v4,v5,d6,d7,v6,v7;public int voice;}
    readonly Record[] track=new Record[5000];int records;float lastP;int jumps;bool switched;
    R146Motor aud186;
    float peak186,shift186,rise186,wind186,escort186,lead186,call186;
    bool leg186;
    R11Companion sea185;
    Vector4 firstResponse194,secondResponse194;
    float firstMark194=-1,secondMark194=-1;
    int leadEvents194,compEvents194;
    void Follow194(float m){
        if(!sea185)return;
        var a=sea185.EscortResponse;var b=sea185.PrimaryResponse;
        a.w=Mathf.Abs(a.w);b.w=Mathf.Abs(b.w);
        if(a.x>.3f&&firstMark194<0)firstMark194=m;
        if(b.x>.3f&&secondMark194<0)secondMark194=m;
        firstResponse194=Vector4.Max(firstResponse194,a);secondResponse194=Vector4.Max(secondResponse194,b);
        compEvents194=Mathf.Max(compEvents194,sea185.EscortLooks);leadEvents194=Mathf.Max(leadEvents194,sea185.PrimaryLooks);
    }
    void Report194(){
        Debug.Log($"R194 CREATURE escortCount={compEvents194} leadCount={leadEvents194} escortM={firstMark194:F2} leadM={secondMark194:F2} escortLook={firstResponse194.x:F4} escortEye={firstResponse194.y:F4} escortLung={firstResponse194.z:F4} escortTail={firstResponse194.w:F3} leadLook={secondResponse194.x:F4} leadEye={secondResponse194.y:F4} leadLung={secondResponse194.z:F4} leadTail={secondResponse194.w:F3}");
        Debug.Log($"R194 LOAD mirrorMoved={R10Fleet.Instance.DelayedMirrors} wakeReuse={R172Reflections.WakeReuses} cruise={R10Fleet.Instance.Cruise192} stagger={(R172Optics.Current?R172Optics.Current.Staggered192:0)} gaps={R10Fleet.Instance.Gaps193} spare={(R172Optics.Current?R172Optics.Current.Spare193:0)}");
        if(rivals)Debug.Log($"R194 TACTIC traps={rivals.PincerStarts} paired={rivals.PincerOverlaps} breaks={rivals.PincerBreaks} returns={rivals.RepassStarts} wins={rivals.RepassWins} missed={rivals.MissRepassStarts} missedWins={rivals.MissRepassWins} syncWait={rivals.PincerWaits} exitReads={rivals.ExitReads} unwind={rivals.ExitReleases193} relay={rivals.RelayHolds193}");
    }
    R155Wheels rim185;
    R13Cockpit panel185;
    DesktopCockpitCamera cam185;
    int gate185=-1,deep185;
    StreamWriter obs185;
    int[] deepStops185={13600,14000,14400,14800,15100,15400,15800,16150,16500,16900,17350,17700};
    float escortJaw187,primaryJaw187;
    // External art check only. No extra cameras, mesh copies or readbacks during the real-time runs.
    bool blinkA194,blinkB194;
    void InspectAnimal188(Transform unit,string label){
        if(!unit||!unit.gameObject.activeInHierarchy)return;
        var tmp=new Mesh();
        try{
            var head=new Bounds();bool have=false;
            var eyes=new List<Vector3>();
            foreach(var part in unit.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                if(!part.sharedMesh)continue;
                var k=part.sharedMesh.name;
                bool big=k.StartsWith("Eyes_big");
                if(!big&&!k.StartsWith("Head_"))continue;
                tmp.Clear();part.BakeMesh(tmp,false);
                foreach(var pt in tmp.vertices){
                    var at=part.transform.position+part.transform.rotation*pt;
                    if(big)eyes.Add(at);
                    else if(!have){head=new Bounds(at,Vector3.zero);have=true;}
                    else head.Encapsulate(at);
                }
            }
            Debug.Log($"R194 HEAD who={label} have={have} eyes={eyes.Count} at={head.center} size={head.size}");
            if(!have||eyes.Count<2)return;
            var mid=Vector3.zero;foreach(var a in eyes)mid+=a;mid/=eyes.Count;
            var h=head.center;
            Debug.Log($"R194 DETAIL unit={unit.position} eyes={mid} forward={unit.forward} size={unit.lossyScale}");
            float radius=Mathf.Clamp(head.extents.magnitude,3,55);
            for(int n=0;n<2;n++){
                var axis=unit.right*(n==0?1:-1);
                int points=0;var eye=Vector3.zero;
                foreach(var v in eyes)if(Vector3.Dot(v-mid,axis)>0){points++;eye+=v;}
                if(points==0)continue;eye/=points;
                axis=(eye-mid).normalized;
                var forward=unit.forward;
                var up=unit.up;
                Photo(h+radius*(axis*1.2f+forward*.84f-up*.16f),h,label+"Portrait"+n,52f);
                Photo(eye+radius*(axis*.32f+forward*.095f+up*.016f),eye,label+"Eye"+n,44f);
                Photo(eye+radius*(axis*.15f+forward*.04f+up*.018f),eye,label+"Lens"+n,45f);
                Photo(eye+radius*(axis*.54f+forward*.35f+up*.11f),eye,label+"Iris"+n,50f);
                Photo(h+radius*(axis*1.11f+forward*.04f-up*.02f),h,label+"Teeth"+n,35f);
                Photo(h+radius*(axis*.25f-forward*1.32f-up*.18f),h,label+"Back"+n,46f);
                Photo(h+radius*(axis*.53f+forward*1.25f-up*.31f),h,label+"Jaw"+n,51f);
                Photo(h+radius*(axis*1.62f-forward*.23f+up*.25f),h-forward*.4f*radius,label+"Side"+n,54f);
            }
        }finally{Destroy(tmp);}
    }
    void Check185(int stage,float s){
        if(!rivals||!viewer||!hud||(!output.StartsWith("Tour194")&&!output.StartsWith("Perf194")))return;
        if(obs185==null){
            obs185=new StreamWriter(Path.Combine(folder,output+"_observe.csv"));
            obs185.WriteLine("tick,stage,m,speedKmh,cabinX,cabinZ,rack,shearL,shearR,mix,bearing,level,dist,calls,nearA,nearB,protected,escortLook,escortGaze,escortBreath,escortTail,escortJaw,primaryLook,primaryGaze,primaryBreath,primaryTail,primaryJaw,escortEvents,primaryEvents,escortEyeA,escortEyeB,escortLid,escortFlex,primaryEyeA,primaryEyeB,primaryLid,primaryFlex,escortMouth,escortGill,escortJet,escortTrail,primaryMouth,primaryGill,primaryJet,primaryTrail");
        }
        if(j==100){
            aud186=FindObjectOfType<R146Motor>();
            rim185=FindObjectOfType<R155Wheels>();
            panel185=FindObjectOfType<R13Cockpit>();
            cam185=viewer.DesktopCockpitCamera.GetComponent<DesktopCockpitCamera>();
        }
        if(stage==5&&!sea185&&j%25==0)sea185=FindObjectOfType<R11Companion>();
        if(aud186){
            peak186=Mathf.Max(peak186,aud186.Peak);shift186=Mathf.Max(shift186,aud186.ShiftRms);
            wind186=Mathf.Max(wind186,aud186.WindRms);rise186=Mathf.Max(rise186,aud186.LoadRise);
        }
        if(sea185){
            if(stage==5)Follow194(s);
            escortJaw187=Mathf.Max(escortJaw187,Mathf.Abs(sea185.EscortJawDegrees));primaryJaw187=Mathf.Max(primaryJaw187,Mathf.Abs(sea185.PrimaryJawDegrees));
            escort186=Mathf.Max(escort186,Mathf.Abs(sea185.EscortFinDegrees));lead186=Mathf.Max(lead186,Mathf.Abs(sea185.PrimaryFinDegrees));
            call186=Mathf.Max(call186,sea185.CallEnvelope);
        }
        if(target&&!leg186&&hud.Finished&&hud.Finishers==R164Race.FieldSize){
            RecordRT(target,"Result",true);leg186=true;
        }
        bool capture=output.StartsWith("Perf194");
        if(stage==1&&gate185<0){
            gate185=j;
            Debug.Log($"R185 GATE tick={j} speed={rb.velocity.magnitude:F3} direction={Vector3.Dot(rb.velocity,rb.transform.forward):F3} protection={hud.ContactProtected}");
        }
        if(false&&capture&&((j>=1673&&j<=1719&&j%4==1)||j==1725)){
            var eye=viewer.ActiveCamera;var saved=eye.targetTexture;
            var r=RenderTexture.GetTemporary(1152,648,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,2);
            try{eye.targetTexture=r;eye.Render();RecordRT(r,"Gate"+j,true);}
            finally{eye.targetTexture=saved;RenderTexture.ReleaseTemporary(r);}
        }
        if(capture&&stage==5&&sea185&&output.Contains("Alt")){
            if(!blinkA194&&sea185.Companion&&sea185.EscortDetail.z>.72f){
                blinkA194=true;Debug.Log($"R194 BLINK escort={sea185.EscortDetail.z:F3} m={s:F2}");
                InspectAnimal188(sea185.Companion.transform,"EscortBlink");
            }
            if(!blinkB194&&sea185.Primary&&sea185.PrimaryDetail.z>.72f){
                blinkB194=true;Debug.Log($"R194 BLINK lead={sea185.PrimaryDetail.z:F3} m={s:F2}");
                InspectAnimal188(sea185.Primary.transform,"LeadBlink");
            }
        }
        if(capture&&stage==5&&deep185<deepStops185.Length&&s>=deepStops185[deep185]){
            var eye=viewer.ActiveCamera;var e=eye.transform;int mark=deepStops185[deep185++];
            if(target) RecordRT(target,"Sea"+mark,true);
            if(sea185&&output.Contains("Alt")){
                if(mark==16500&&sea185.Companion)InspectAnimal188(sea185.Companion.transform,"EscortLive");
                if(mark==17700&&sea185.Primary)InspectAnimal188(sea185.Primary.transform,"LeadLive");
                if(mark==15100&&sea185.Companion)InspectAnimal188(sea185.Companion.transform,"Escort");
                if(mark==16500&&sea185.Primary)InspectAnimal188(sea185.Primary.transform,"Lead");
            }
            if(mark==15100) {
                var counts=new Dictionary<string,int>();
                foreach(var r in FindObjectsOfType<Renderer>()){
                    var m=r.sharedMaterial;
                    if(!r.enabled||!m||!m.shader)continue;
                    string key=m.shader.name;
                    counts[key]=counts.TryGetValue(key,out var v)?v+1:1;
                }
                foreach(var a in counts.OrderByDescending(x=>x.Value))Debug.Log("R186 SHADER "+a.Key+" "+a.Value);
            }
        }
        if(stage<=5&&(j%4==0||s>=1200&&s<1260)){
            var inertia=cam185?cam185.InertiaOffset:Vector3.zero;
            var flowA194=sea185?sea185.EscortFlow:Vector4.zero;
            var flowB194=sea185?sea185.PrimaryFlow:Vector4.zero;
            var eyeA=sea185?sea185.EscortDetail:Vector4.zero;var eyeB=sea185?sea185.PrimaryDetail:Vector4.zero;
            var ca194=sea185?sea185.EscortResponse:Vector4.zero;var cb194=sea185?sea185.PrimaryResponse:Vector4.zero;
            obs185.WriteLine(System.FormattableString.Invariant($"{j},{stage},{s:F2},{rb.velocity.magnitude*3.6f:F3},{inertia.x:F6},{inertia.z:F6},{(panel185?panel185.RackDegrees:0):F4},{(rim185?rim185.SideDeflection(0):0):F6},{(rim185?rim185.SideDeflection(1):0):F6},{(sea185?sea185.CabinMix:0):F3},{(sea185?sea185.CallBearing:0):F3},{(sea185?sea185.CallLevel:0):F4},{(sea185?sea185.CallDistance:0):F2},{(sea185?sea185.Calls:0)},{(sea185?sea185.NearA:0):F4},{(sea185?sea185.NearB:0):F4},{hud.ContactProtected},{ca194.x:F5},{ca194.y:F5},{ca194.z:F5},{ca194.w:F5},{(sea185?sea185.EscortJawDegrees:0):F5},{cb194.x:F5},{cb194.y:F5},{cb194.z:F5},{cb194.w:F5},{(sea185?sea185.PrimaryJawDegrees:0):F5},{(sea185?sea185.EscortLooks:0)},{(sea185?sea185.PrimaryLooks:0)},{eyeA.x:F5},{eyeA.y:F5},{eyeA.z:F5},{eyeA.w:F5},{eyeB.x:F5},{eyeB.y:F5},{eyeB.z:F5},{eyeB.w:F5},{flowA194.x:F5},{flowA194.y:F5},{flowA194.z:F5},{flowA194.w:F5},{flowB194.x:F5},{flowB194.y:F5},{flowB194.z:F5},{flowB194.w:F5}"));
        }
    }
    StreamWriter view184;
    int road184,seen184,vistaMask;
    int[] checks184={1270,1400,1680,2050,2550,3150,4100,5200,6600};
    Renderer[][] cars184=new Renderer[7][];
    void Vista184(int phase,float s) {
        if(!rivals||!viewer||!hud||phase>5||j%4!=0||s<1000)return;
        var cam=viewer.ActiveCamera;if(!cam)return;
        if(view184==null){
            view184=new StreamWriter(Path.Combine(folder,output+"_view.csv"));
            view184.WriteLine("tick,stage,time,m,rank,speed,active,front,near,closest,first,delta");
        }
        int active=0,front=0,near=0;
        float gap=99999,first=99999,delta=99999;
        for(int k=0;k<rivals.Count;k++){
            var r=rivals.DriverRoot(k);
            float g=rivals.GapMetres(k);
            if(Mathf.Abs(g)<gap){gap=Mathf.Abs(g);delta=g;}
            if(!r||!rivals.Visible(k))continue;
            if(cars184[k]==null)cars184[k]=r.GetComponentsInChildren<Renderer>(true);
            bool some=false;
            foreach(var b in cars184[k])if(b&&b.enabled&&b.gameObject.activeInHierarchy&&!b.forceRenderingOff&&(cam.cullingMask&(1<<b.gameObject.layer))!=0&&b.bounds.size.sqrMagnitude>.25f){some=true;break;}
            if(!some)continue;
            active++;
            if(Mathf.Abs(g)<=80)near++;
            var v=cam.WorldToViewportPoint(r.position+Vector3.up*.70f);
            if(v.z<.5f||v.z>cam.farClipPlane||v.x<0||v.x>1||v.y<0||v.y>1||g<0||g>110)continue;
            first=Mathf.Min(first,g);front++;
        }
        view184.WriteLine(System.FormattableString.Invariant($"{j},{phase},{hud.Elapsed:F2},{s:F2},{hud.Position},{rb.velocity.magnitude:F2},{active},{front},{near},{gap:F2},{first:F2},{delta:F2}"));
        if(output.StartsWith("Tour194")&&phase>=1&&phase<=5&&front>0&&first>=8&&first<=55&&s>=R164Course.Start(phase)+110) {
            var e=cam.transform;
            if((vistaMask&(1<<phase))==0) {
                Photo(e.position,e.position+e.forward*12,"Leg"+phase+"_"+Mathf.RoundToInt(s),cam.fieldOfView);
                vistaMask|=1<<phase;
            }
        }
        if(phase!=1||!output.Contains("Hill"))return;
        var eye=cam.transform;
        if(road184<checks184.Length&&s>=checks184[road184]){
           Photo(eye.position,eye.position+eye.forward*12,"Pass"+checks184[road184++],cam.fieldOfView);
        }
        if(front>0&&first>6&&first<42&&s>1350+1200*seen184&&seen184<5)
           Photo(eye.position,eye.position+eye.forward*12,"Seen"+(seen184++)+"_"+Mathf.RoundToInt(s),cam.fieldOfView);
    }
    void RecordPack(int phase,Vector3 p){
        if(!rivals||!hud||!R164Course.Ready)return;
        if(seen[phase]==null)seen[phase]=new int[7];
        float s=R164Course.PlayerMetres;
        if(!R164Course.ValidRun&&!switched){switched=true;Debug.Log("R164 PRACTICE tick="+j+" prev="+lastP+" now="+s+" p="+p);}
        if(R164Course.Relocated){jumps++;Debug.Log("R164 PORTAL tick="+j+" prev="+lastP+" now="+s+" valid="+R164Course.ValidRun);}
        lastP=s;Check185(phase,s);Vista184(phase,s);
        int mask=0;
        for(int k=0;k<rivals.Count;k++)if(rivals.Visible(k)){seen[phase][k]++;mask|=1<<k;}
        if(records>=track.Length||j%4!=0)return;
        track[records++]=new Record{frame=j,stage=phase,p=s,x=p.x,y=p.y,z=p.z,elapsed=hud.Elapsed,place=hud.Position,mask=mask,
            a=rivals.WorldPosition(0),b=rivals.WorldPosition(1),c=rivals.WorldPosition(2),
            d=rivals.Count>3?rivals.WorldPosition(3):Vector3.zero,e=rivals.Count>4?rivals.WorldPosition(4):Vector3.zero,
            d4=rivals.Count>3?rivals.CourseMetres(3):0,d5=rivals.Count>4?rivals.CourseMetres(4):0,
            v4=rivals.Count>3?rivals.Speed(3):0,v5=rivals.Count>4?rivals.Speed(4):0,
            f=rivals.Count>5?rivals.WorldPosition(5):Vector3.zero,g=rivals.Count>6?rivals.WorldPosition(6):Vector3.zero,
            d6=rivals.Count>5?rivals.CourseMetres(5):0,d7=rivals.Count>6?rivals.CourseMetres(6):0,
            v6=rivals.Count>5?rivals.Speed(5):0,v7=rivals.Count>6?rivals.Speed(6):0,
            dist=new Vector3(rivals.CourseMetres(0),rivals.CourseMetres(1),rivals.CourseMetres(2)),
            vel=new Vector3(rivals.Speed(0),rivals.Speed(1),rivals.Speed(2)),voice=race.Audible};
    }
    float delayStamp=-1,deltaStart,creep;Vector3 origin;
    int flags=-1;bool held;
    bool AllParked(){for(int i=0;i<R164Race.FieldSize-1;i++)if(!rivals.Parked(i))return false;return true;}
    void InspectGrid(){
        if(!hud)return;
        if(flags!=hud.StartSignal){
            flags=hud.StartSignal;
            Debug.Log($"R165 START ticks={j} signal={flags} held={hud.GridHeld} t={Time.time:F2} elapsed={hud.Elapsed:F3} cars={rivals.Count}");
            if(flags==3){delayStamp=Time.time;origin=rb.position;held=true;}
            if(flags==4){deltaStart=Time.time-delayStamp;held=false;}
        }
        if(held){
            creep=Mathf.Max(creep,Vector3.ProjectOnPlane(rb.position-origin,Vector3.up).magnitude);
            if(hud.Elapsed>0||rivals.GridLaunches>0)Debug.LogError("FAIL false start");
        }
    }
    int lastFx,tailId=-1;
    float range,closest=1e5f,impactM=-1,exitShift;

    bool filmContact,rearTest,sideTest;
    Camera sideCam;
    void MuteWet(ScriptableRenderContext context,Camera c){
        if(c!=sideCam)return;
        var b=new CommandBuffer();
        b.SetGlobalVector("_R172Road",Vector4.zero);context.ExecuteCommandBuffer(b);b.Release();
    }
    // The R11 display rig is only visible for XrViewDirector.ActiveCamera.
    // Side cameras intentionally see the stock dash. Check during rendering.
    bool liveSeen179,deckSeen179;
    void CheckCockpit179(ScriptableRenderContext ctx,Camera c){
        if(c!=viewer.ActiveCamera)return;
        liveSeen179=true;
        var cabin=FindObjectOfType<R11Cabins>();
        var mr=cabin?cabin.GetComponent<MeshRenderer>():null;
        deckSeen179=mr&&mr.enabled&&!mr.forceRenderingOff;
    }
    void Driver179(string name,bool detail){
        var cam=viewer.ActiveCamera;
        var oldRT=cam.targetTexture;
        var oldActive=RenderTexture.active;
        var rot=cam.transform.rotation;
        var angle=cam.fieldOfView;
        var rt=RenderTexture.GetTemporary(1440,810,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        liveSeen179=deckSeen179=false;
        RenderPipelineManager.beginCameraRendering+=CheckCockpit179;
        try{
            if(detail){
                cam.transform.rotation=rot*Quaternion.Euler(12,0,0);
                cam.fieldOfView=42;
            }
            cam.targetTexture=rt;cam.Render();
            int slot=ChosenSlot();
            Debug.Log($"R179 eye slot={slot} tick={j} image={name} camera={liveSeen179} generated={deckSeen179} fov={cam.fieldOfView:F2}");
            if(!liveSeen179||(slot>=1&&slot<=8&&!deckSeen179))Debug.LogError("FAIL driver camera identity");
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(folder,output+"_"+name+".jpg"),tex.EncodeToJPG(95));
        }finally{
            RenderPipelineManager.beginCameraRendering-=CheckCockpit179;
            cam.targetTexture=oldRT;cam.fieldOfView=angle;cam.transform.rotation=rot;
            RenderTexture.active=oldActive;RenderTexture.ReleaseTemporary(rt);Destroy(tex);
        }
    }
    void Photo(Vector3 p,Vector3 focus,string name,float fov){
        if(!sideCam){
            sideCam=new GameObject("Trackside test camera").AddComponent<Camera>();
            sideCam.CopyFrom(viewer.ActiveCamera);
            sideCam.GetUniversalAdditionalCameraData().requiresColorTexture=true;
            sideCam.enabled=false;sideCam.nearClipPlane=.035f;sideCam.cullingMask&=~(1<<5);
        }
        var cam=sideCam;cam.fieldOfView=fov;cam.transform.SetPositionAndRotation(p,Quaternion.LookRotation(focus-p));
        var rt=RenderTexture.GetTemporary(1440,810,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var old=RenderTexture.active;
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        try{
            cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
            if(output.Contains("Blind")&&name.StartsWith("Low")){
                RecordRT(rt,"On"+j);
                RecordRT(R172Reflections.Road,"Fleet"+j);
                RenderPipelineManager.beginCameraRendering+=MuteWet;
                try{cam.Render();RecordRT(rt,"Off"+j);}
                finally{RenderPipelineManager.beginCameraRendering-=MuteWet;}
            }
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
            File.WriteAllBytes(Path.Combine(folder,output+"_"+name+".jpg"),tex.EncodeToJPG(95));
        }finally{cam.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);Destroy(tex);}
    }
    int shotFrame=-1;
    BinaryWriter wav;
    bool audioActive;
    int movieN;
    string movie;
    StreamWriter edits;
    void ChaseFrame(Vector3 p,float atM){
        if(!filmContact||j<35)return;
        // A separate trackside lens, entirely outside the race code.
        bool follow=output.EndsWith("WakePark");
        if(follow)atM=rivals.CourseMetres(3);
        if(!audioActive&&(follow?atM>=4830&&atM<5300:atM>=10800&&atM<12000)){
            movie=Path.Combine(folder,output+"_take");
            Directory.CreateDirectory(movie);
            audioActive=AudioRenderer.Start();
            if(!audioActive){filmContact=false;Debug.LogWarning("R166 no offline audio");return;}
            wav=new BinaryWriter(File.Create(Path.Combine(movie,"mix.f32")));
            edits=new StreamWriter(Path.Combine(movie,"edit.csv"));
            Debug.Log($"R166 ROLL {AudioSettings.outputSampleRate} {AudioSettings.speakerMode}");
        }
        if(!audioActive)return;
        int samples=AudioRenderer.GetSampleCountForCaptureFrame();
        if(samples>0)using(var sound=new Unity.Collections.NativeArray<float>(samples*2,Unity.Collections.Allocator.Temp)){
            AudioRenderer.Render(sound);
            if(atM>=(follow?4980:10960)){
                var data=sound.ToArray();byte[] tmp=new byte[data.Length*4];
                System.Buffer.BlockCopy(data,0,tmp,0,tmp.Length);wav.Write(tmp);
            }
        }
        if(atM<(follow?4980:10960))return;
        var t=car.transform;
        float axis=output.Contains("Outer")&&!output.Contains("Cross")?1:-1;
        Vector3 focus=p+t.forward*3.4f+t.up*.68f;
        float y=sideTest?3.82f:4.76f;
        float x=sideTest?2.36f:4.80f;
        if(output.Contains("Cross")){x=3.2f;y=4.2f;}
        Vector3 eye=p+t.right*axis*x-t.forward*6.94f+t.up*y;
        if(follow){
            var a=rivals.DriverRoot(3);var b=rivals.DriverRoot(0);
            float f=Mathf.SmoothStep(0,1,Mathf.InverseLerp(5120,5530,atM));
            var along=Vector3.Slerp(a.forward,b.forward,.36f);
            var high=Vector3.Slerp(a.up,b.up,.36f);
            var right=Vector3.Cross(high,along);
            var center=Vector3.Lerp(a.position,b.position,Mathf.Lerp(.08f,.6f,f));
            eye=center-along*Mathf.Lerp(8.55f,11.8f,f)+high*Mathf.Lerp(3.8f,6.65f,f)+right*(1.65f-f*2.75f);
            focus=center+along*Mathf.Lerp(4.4f,2.4f,f)+high*.58f;
        }
        Photo(eye,focus,"take/F"+movieN.ToString("D4"),52);
        edits.WriteLine(System.FormattableString.Invariant($"{movieN},{wav.BaseStream.Position/8},{atM:F2},{rivals.RearCount},{rivals.SideHitCount},{rivals.RubCount},{rivals.SlideCount},{rivals.StabilizedCount}"));
        movieN++;
        if(follow?movieN>=460:atM>=12700||movieN>=735){
            filmContact=false;audioActive=false;
            AudioRenderer.Stop();wav.Dispose();edits.Dispose();
            Debug.Log("R166 ENDTAKE "+movieN);
        }
    }
    void FieldPortrait(int stage,int m){
        if(!output.Contains("Photo")||!rivals||rivals.Count<7)return;
        if(j==44||j==76||j==119||(j==121)){
            for(int k=5;k<7;k++){
                var a=rivals.DriverRoot(k);
                var aim=a.position+Vector3.up*.68f;
                for(int v=0;v<2;v++)Photo(aim+a.up*1.48f+a.forward*(v==0?5.6f:-5.8f)+a.right*(k==5?2.68f:-2.6f),aim,"auto"+k+"_"+j+"_"+v,49);
            }
        }
        if(j==48||j==100){
            var root=car.transform;
            var p=root.position;
            Photo(p+root.up*14.0f-root.forward*19.3f+root.right*.78f,p+root.forward*1.5f,"entry"+j,64);
        }
        if(takeover&&extras==108){
            ContactPhoto(R166Impact.Current,car.transform,"finalPlayer");
            var rig=R161Flight.Current.Frame;
            for(int k=5;k<7;k++){
                var at=rivals.DriverRoot(k);
                var f=at.position+Vector3.up*.67f;
                Photo(f+at.up*1.15f-at.forward*6.4f+at.right*(k==5?-2.66f:2.66f),f,"garage"+k,47);
            }
        }
    }
    void Proof(){
        var v=R166Impact.Current;if(!v)return;

        if(v.Events!=lastFx){
            lastFx=v.Events;
            if(Time.time-v.LastStrike<.05f){
                ProbeTrace($"R166 CUT n={j} metres={R164Course.PlayerMetres:F2} driver={v.LastDriver} kind={v.LastKind} speed={rb.velocity.magnitude*3.6f:F2} pushes={rivals.PushCount} sparks={v.Sparks} smoke={v.Smoke} scuffs={v.Scuffs} audio={v.Heard}");
                if(output.Contains("Photo"))shotFrame=j;
            }
        }
        if(shotFrame<0||!v.LastCar)return;
        int stamp=j-shotFrame;
        var actor=v.LastCar;
        var tr=car.transform;
        float sign=Mathf.Sign(Vector3.Dot(tr.position-actor.position,actor.right));
        if(stamp==17||stamp==33||stamp==67){
            ContactPhoto(v,actor,shotFrame+"_"+stamp+"AI");
            ContactPhoto(v,tr,shotFrame+"_"+stamp+"Driver");
        }
        if(stamp==0||stamp==1||stamp==2||stamp==5||stamp==8||stamp==13){
            string stem=shotFrame+"_"+stamp;
            var to=actor.position+.80f*actor.up;
            var aim=Vector3.Lerp(to,tr.position+tr.up*.60f,.44f);
            var eye=aim-actor.forward*6.8f+actor.right*(sign*2.65f)+actor.up*2.82f;
            Photo(eye,aim,stem+"tail",57);
            Photo(aim+actor.up*9+actor.right*3-actor.forward*2,aim,stem+"top",60);
            Photo(aim+actor.forward*7.7f+actor.right*sign*2.4f+actor.up*1.82f,aim,stem+"face",54);
            if(stamp==1||stamp==2||stamp==5)Photo(aim+actor.right*sign*6.1f+actor.up*1.1f-actor.forward*3.8f,aim,stem+"broad",57);
            if(stamp==8||stamp==13)Photo(to+actor.right*sign*3.6f+actor.up*1.85f-actor.forward*1.96f,to,stem+"mark",53);
        }
    }
    float DriveAt(float atM,float speed,Vector3 p,Vector3 forward,float across,ref Vector3 look,float desired){
        if(!rearTest&&!sideTest||!rivals||!rivals.Running||atM<10920||atM>12960)return desired;
        if(tailId<0){
            for(int i=0;i<rivals.Count;i++){
                float gap=rivals.GapMetres(i);
                if(i!=(output.Contains("Outer")?1:0)||gap<6||gap>70)continue;
                if(gap<closest){tailId=i;closest=gap;}
            }
            if(tailId<0)return desired;
            Debug.Log($"R166 target car={tailId} gap={closest:F2}");
        }
        var delta=rivals.WorldPosition(tailId)-p;
        var right=Vector3.Cross(Vector3.up,forward).normalized;
        float side=Vector3.Dot(delta,right)+across;
        range=rivals.GapMetres(tailId);
        if(range>80||range< -20)return desired;
        var shift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(10920,11140,atM))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(12700,12960,atM)));
        float offset=sideTest?side-Mathf.Sign(side)*Mathf.Lerp(3.32f,1.61f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.90f,.62f,range))):side;
        if(output.Contains("Outer")){
            if(!sideTest)offset=-7.15f;
            if(sideTest)offset=Mathf.Lerp(-4.55f,-6.18f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.05f,.8f,range)));
        }
        if(output.Contains("Cross"))offset=-Mathf.Clamp(side,-7.5f,7.5f);
        if(output.Contains("Chase"))offset=rearTest?4.48f:Mathf.Lerp(1.1f,3.05f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.8f,.8f,range)));
        float restore=0;
        if((rivals.RearCount>0||rivals.SideHitCount>0||rivals.RubCount>0)&&atM>10920&&rivals.LastTouchStation>10900){
            if(impactM<0)impactM=atM;
            restore=Mathf.SmoothStep(0,1,Mathf.InverseLerp(impactM+15,impactM+150,atM));
            if(exitShift==0)exitShift=offset;
            offset=exitShift*(1-restore);
        }
        look.x+=Mathf.Clamp(offset,-7.5f,7.5f)*shift;
        float v=rivals.Speed(tailId)+Mathf.Clamp(range*.31f,sideTest?1.62f:4.8f,6.4f);
        return Mathf.Lerp(desired,Mathf.Clamp(v,31,55.5f),shift*(1-restore));
    }
    struct PilotSample {
        public int tick,contact,saves,draft,pull,pass; public float kmh,steer,slip,yaw,front,rear,offset,gain,heading,peakD;
    }
    readonly PilotSample[] pilot=new PilotSample[22000];
    int recorded,contactTick=-1,lastCount,offsetCount;
    float counterTime,runWide,steerGain,firstRecovery=-1;
    bool counter,neutral,extended;
    int[] oldWake=new int[7];
    void Hook(int stage,float kmh,float side,Vector3 axis){
        var g=R167Grip.Current;var v=R166Impact.Current;
        if(!g||!v||!rivals||!hud||!hud.Started||takeover)return;
        var t=car.transform;
        var local=t.InverseTransformDirection(rb.velocity);
        float slip=Mathf.Atan2(local.x,Mathf.Max(3,local.z))*Mathf.Rad2Deg;
        float yaw=Vector3.Dot(rb.angularVelocity,t.up)*Mathf.Rad2Deg;
        float heading=Vector3.SignedAngle(Vector3.ProjectOnPlane(axis,t.up),t.forward,t.up);
        if(g.Contacts!=lastCount){
            lastCount=g.Contacts;
            if(contactTick<0&&(!(counter||neutral)||R164Course.PlayerMetres>10920)){
                contactTick=j;
                Debug.Log($"R167 STRIKE tick={j} at={R164Course.PlayerMetres:F2} speed={kmh:F3} kick={g.LastKick:F5} dir={g.RecoverySteer:F3} kind={v.LastKind}");
            }
        }
        if(contactTick>=0){
            float delay=(j-contactTick)*Time.deltaTime;
            if(!g.InRecovery&&firstRecovery<0&&g.RecoverySeconds>0)firstRecovery=g.RecoverySeconds;
            if((counter||neutral)&&delay<.60f){
                Horizontal=(counter&&delay>=(output.Contains("Early")?.045f:.07f)&&delay<.30f)?g.CounterInput:0;
                if(Mathf.Abs(Horizontal)>.001f)counterTime+=Time.deltaTime;
                steerGain=Mathf.Max(steerGain,Mathf.Abs(Horizontal));
            }
        }
        if(j%2==0){
            for(int i=0;i<rivals.Count;i++){
                int mode=rivals.DraftState(i);
                if(extended&&mode!=oldWake[i])
                    Debug.Log($"R167 WAKE t={j} s={rivals.CourseMetres(i):F2} i={i} target={rivals.DraftTarget(i)} state={mode} tow={rivals.Tow(i):F3} gain={rivals.DraftBoost(i):F3}");
                oldWake[i]=mode;
            }
        }
        if(stage>=1&&stage<=4&&kmh>30){
            runWide=Mathf.Max(runWide,Mathf.Abs(side));
            if(Mathf.Abs(side)>5.8f)offsetCount++;
        }
        if(recorded>=pilot.Length)return;
        pilot[recorded++]=new PilotSample{tick=j,contact=g.Contacts,saves=g.Saves,draft=rivals.DraftCount,pull=rivals.PullOutCount,pass=rivals.DraftPassCount,
            kmh=kmh,steer=Horizontal,slip=slip,yaw=yaw,heading=heading,front=g.GripFront,rear=g.GripRear,offset=side,gain=g.CounterInput,peakD=v.PeakDentMm};
    }
    void DriverLog(){
        var g=R167Grip.Current;
        var v=R166Impact.Current;
        if(!g||!v||!rivals){Debug.LogError("FAIL grip missing");return;}
        Debug.Log($"R167 ROAD slot={hud.Slot} mass={rb.mass} contacts={g.Contacts} rear={g.PeakRearLoss:F4} slip={g.PeakSlipDeg:F4} yaw={g.PeakYawDeg:F4} counter={g.CounterSeconds:F3} recovery={g.RecoverySeconds:F4} saves={g.Saves} first={contactTick} trial={counterTime:F3} steer={steerGain:F4} width={runWide:F3} wide={offsetCount} settled={firstRecovery:F4}");
        Debug.Log($"R167 TOW drafts={rivals.DraftCount} pulls={rivals.PullOutCount} passes={rivals.DraftPassCount} brake={rivals.LateBrakeCount} abort={rivals.DraftAbortCount} block={rivals.TacticalBlocks} clear={rivals.ClearanceCount} peak={rivals.PeakTow:F3}");
        Debug.Log($"R167 DAMAGE dents={v.DentCount} bumpers={v.BumperCount} lenses={v.LensCount} player={v.PlayerDents} peak={v.PeakDentMm:F2} live={v.ActiveDents} lights={v.PlayerLampMask}");
        using(var w=new StreamWriter(Path.Combine(folder,output+"_pilot.csv"))){
            w.WriteLine("tick,kmh,steer,slip,yaw,heading,front,rear,offset,contact,command,saves,draft,pull,pass,peakDentMm");
            for(int k=0;k<recorded;k++){
                var r=pilot[k];
                w.WriteLine(System.FormattableString.Invariant($"{r.tick},{r.kmh:F3},{r.steer:F5},{r.slip:F4},{r.yaw:F4},{r.heading:F4},{r.front:F4},{r.rear:F4},{r.offset:F3},{r.contact},{r.gain:F5},{r.saves},{r.draft},{r.pull},{r.pass},{r.peakD:F2}"));
            }
        }
    }
    void ContactPhoto(R166Impact owner,Transform part,string name){
        if(!part || !owner.TryDent(part,out Vector3 at,out Vector3 n,out float mm))return;
        if(n.sqrMagnitude<.01f)return;
        var normal=Vector3.ProjectOnPlane(n,part.up).normalized;
        var left=Vector3.Cross(normal,part.up);
        Photo(at+normal*2.9f+left*1.12f+part.up*.54f,at+part.up*.022f,name+"flat",43);
        Photo(at+normal*1.5f-left*2.26f+part.up*.77f,at+part.up*.044f,name+"graze",44);
        Photo(at+normal*4.0f-left*2.93f+part.up*1.03f,at+part.up*.08f,name+"wide",48);
        Debug.Log($"R167 PANEL {name} mm={mm:F2} at={at} n={normal}");
    }
    void Dump(){
        DriverLog();FinishTrace();EndHeat();EndWeather();
        using(var w=new StreamWriter(Path.Combine(folder,output+"_track.csv"))){
          w.WriteLine("tick,segment,seconds,p,x,y,z,rank,visible,voices,s0,s1,s2,v0,v1,v2,x0,y0,z0,x1,y1,z1,x2,y2,z2,s3,s4,v3,v4,x3,y3,z3,x4,y4,z4,s5,s6,v5,v6,x5,y5,z5,x6,y6,z6");
          for(int k=0;k<records;k++){var r=track[k];w.WriteLine(System.FormattableString.Invariant($"{r.frame},{r.stage},{r.elapsed:F3},{r.p:F2},{r.x:F2},{r.y:F2},{r.z:F2},{r.place},{r.mask},{r.voice},{r.dist.x:F2},{r.dist.y:F2},{r.dist.z:F2},{r.vel.x:F2},{r.vel.y:F2},{r.vel.z:F2},{r.a.x:F2},{r.a.y:F2},{r.a.z:F2},{r.b.x:F2},{r.b.y:F2},{r.b.z:F2},{r.c.x:F2},{r.c.y:F2},{r.c.z:F2},{r.d4:F2},{r.d5:F2},{r.v4:F2},{r.v5:F2},{r.d.x:F2},{r.d.y:F2},{r.d.z:F2},{r.e.x:F2},{r.e.y:F2},{r.e.z:F2},{r.d6:F2},{r.d7:F2},{r.v6:F2},{r.v7:F2},{r.f.x:F2},{r.f.y:F2},{r.f.z:F2},{r.g.x:F2},{r.g.y:F2},{r.g.z:F2}"));}
        }
        Debug.Log($"R164 RESULT {output} stageMask={rivals.StageMask} gates={rivals.PortalCount} launches={rivals.GridLaunches} finished={hud.Finished} elapsed={hud.Elapsed:F3} slot={hud.Slot} level={R164Race.Difficulty} P={hud.Position} gap={hud.FinalGap:F3} pass={hud.Passes} loss={hud.Passed} chimes={hud.AudioCues} best={hud.NewBest} splits={hud.CompletedStages} practice={hud.Practising} valid={R164Course.ValidRun} cross={finish.Crossings} park={finish.Parked} hud={hud.HUDVisible} isolated={R164Race.Isolated} locked={hud.DifficultyLocked} crossings={jumps}");
        for(int k=0;k<7;k++)if(seen[k]!=null)Debug.Log($"R164 SPLIT {k} time={hud.Split(k):F4} drawn={seen[k][0]}/{seen[k][1]}/{seen[k][2]}");
    }
    R162Rivals rivals;R162Sprint race;R161Harbor port;float both,cabinMin=1000,cabinMax=-1000;bool snaps;int frames;int stageMarker;
    bool routed;
    bool takeover;float since; bool shotEnd;int deskP;float freeze;
    int extras;bool xLock;
    string output;
    readonly List<string> messages177=new List<string>(194);
    void ProbeTrace(string msg){
       if(output!=null&&output.StartsWith("Perf"))messages177.Add(msg);else Debug.Log(msg);
    }
    void Flush177(){
       foreach(var msg in messages177)Debug.Log(msg);
       messages177.Clear();
    }
    XrViewDirector viewer;
    WheelCollider[] wheels;
    ulong resident176;
    struct Sample { public ulong texBytes;public double rearMs,tailMs;
        public int stage,metres,num,mirrors,gc,fc;
        public float kmh;
        public double wall,cpu,gpu,main,render,wait,drawMs;public int pending,streamLoads;
        public ulong stamp;
        public long used;
    }
    readonly FrameTiming[] data=new FrameTiming[1];
    readonly Sample[] samples=new Sample[20000];
    int count;double last,first;
    long mem;
    string folder;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Load(){
        var args=System.Environment.GetCommandLineArgs();
        if(!args.Contains("-r160probe")||args.Contains("-journey195"))return;
        if(SceneManager.GetActiveScene().name=="RaceTest_NewTrack_2500"){if(System.Environment.GetCommandLineArgs().Contains("-keys183"))new GameObject().AddComponent<R183Keys>();else new GameObject().AddComponent<R162Probe>();return;}
        if(args.Contains("-gallery173")){new GameObject("Gallery Check").AddComponent<R174StudioCheck>();return;}
        if(args.Contains("-r170hall")){
            var go=new GameObject("boardQA");DontDestroyOnLoad(go);go.AddComponent<R170BoardQA>();return;
        }
        SceneManager.sceneLoaded+=Track;
        if(args.Contains("-return194")){var go=new GameObject("Continuity QA");DontDestroyOnLoad(go);go.AddComponent<R194Return>();return;}
        SceneManager.LoadSceneAsync("RaceTest_NewTrack_2500");
    }
    static void Track(Scene s,LoadSceneMode mode){
        if(s.name!="RaceTest_NewTrack_2500")return;
        SceneManager.sceneLoaded-=Track;
        if(System.Environment.GetCommandLineArgs().Contains("-keys183"))new GameObject().AddComponent<R183Keys>();else new GameObject().AddComponent<R162Probe>();
    }
    static int ChosenSlot(){
        var args=System.Environment.GetCommandLineArgs();
        int a=System.Array.IndexOf(args,"-r167car");
        return a<0?0:int.Parse(args[a+1]);
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SelectCar(){
        if(!System.Environment.GetCommandLineArgs().Contains("-r160probe"))return;
        var choice=typeof(R147Catalogue).GetProperty("Requested",BindingFlags.Public|BindingFlags.Static);
        choice.GetSetMethod(true).Invoke(null,new object[]{ChosenSlot()});
    }
    void Loaded(Scene scene, LoadSceneMode m){
        if(scene.name=="Ocean_Tunnel_Track" && System.Environment.GetCommandLineArgs().Contains("-r162detail")){
            int visible=0,cpu=0,broken=0;long verts=0;
            foreach(var obj in scene.GetRootGameObjects())foreach(var item in obj.GetComponentsInChildren<MeshFilter>(true)){
                if(!item.name.StartsWith("Corals_Merged_")&&!item.name.StartsWith("Rocks_Merged_"))continue;
                var mesh=item.sharedMesh;
                if(!mesh||mesh.vertexCount<3){broken++;continue;}
                if(mesh.isReadable)cpu++;
                if(item.TryGetComponent<MeshRenderer>(out var render)&&render.enabled)visible++;
                verts+=mesh.vertexCount;
            }
            Debug.Log($"R162 REEF visible={visible} CPU={cpu} empty={broken} verts={verts}");
        }
        if(scene.name=="Bridge_Standalone"||scene.name=="Ocean_Tunnel_Track")
            Debug.Log($"R161 stream {scene.name} frame={Time.frameCount} seconds={Time.realtimeSinceStartupAsDouble:F5} tick={j}");
    }
    void OnDestroy(){Flush177();SceneManager.sceneLoaded-=Loaded;}
    void Start(){
        SceneManager.sceneLoaded+=Loaded;
        var args=System.Environment.GetCommandLineArgs();
        var a=System.Array.IndexOf(args,"-r160probe");
        folder=Path.GetFullPath(args[a+1]);output=args[a+2];tier=int.Parse(args[a+3]);
        lane=output.EndsWith("Right")?1:output.EndsWith("Left")?-1:0;
        snaps=output.StartsWith("Trip165");tierAI=output.Contains("Easy")?0:output.Contains("Pro")?2:1;alt=output.Contains("Alt");park=output.Contains("Park");
        filmContact=output.Contains("Film");rearTest=output.Contains("Rear");sideTest=output.Contains("Side");
        Application.runInBackground=true;Application.targetFrameRate=-1;QualitySettings.vSyncCount=0;
        live173=output.StartsWith("Screen");realtime187=output.StartsWith("Real194");Time.captureDeltaTime=realtime187?0:live173?1/60f:.05f;Options();
        if(realtime187){
            Time.timeScale=1;rate194=output.Contains("Hz144")?144:output.Contains("Hz120")?120:90;
            Application.targetFrameRate=rate194;
            limiter194=new double[110000];
            DesktopPace194.Set(rate194);
            R194Steps.Install();
            width188=output.Contains("UHD")?3840:output.Contains("QHD")?2560:1920;
            height188=width188*9/16;sample188=output.Contains("Check");
            lap187=new Lap187[110000];cpu189=new double[lap187.Length];begin189=new double[lap187.Length];end189=new double[lap187.Length];
            pending189=new ulong[lap187.Length];loading189=new ulong[lap187.Length];memory189=new ulong[lap187.Length];
            call190=new double[lap187.Length];context190=new double[lap187.Length];done190=new double[lap187.Length];
            mirror194=new double[lap187.Length];paint194=new double[lap187.Length];tick194=new double[lap187.Length];
            update194=new double[lap187.Length];between194=new double[lap187.Length];game194=new double[lap187.Length];dispatch194=new double[lap187.Length];cycles194=new ulong[lap187.Length];
            enters190=new int[lap187.Length];exits190=new int[lap187.Length];
            RenderPipelineManager.beginContextRendering+=Context190;RenderPipelineManager.endContextRendering+=ContextEnd190;
            RenderPipelineManager.beginCameraRendering+=Begin189;RenderPipelineManager.endCameraRendering+=Render187;
        }
        benchView=output.StartsWith("Panel");
        requested=output.Contains("DQuality")?1:output.Contains("DBalance")?2:output.Contains("DSpeed")?3:0;
        if(benchView||showAngles||output.StartsWith("StreetCam")||reel||output.StartsWith("Perf")){
            target=new RenderTexture(benchView||output.Contains("FullHD")?1920:reel?1440:1600,benchView||output.Contains("FullHD")?1080:reel?810:900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            target.antiAliasing=requested>0?1:benchView||output.Contains("FullHD")?4:2;target.Create();
        }
        counter=output.Contains("Counter");neutral=output.Contains("Neutral");
        extended=output.Contains("Wake")||output.Contains("Film")||output.Contains("Capture");
        var sw=FindObjectOfType<PlayerVehicleSwitcher>();
        Debug.Log($"R167 CAR {sw.CurrentIndex} expected={ChosenSlot()} name={sw.CurrentCar.name}");
        if(sw.CurrentIndex!=ChosenSlot()){Debug.LogError("FAIL wrong slot");Application.Quit(7);return;}
        car=sw.CurrentCar;rb=car.GetComponent<Rigidbody>();lamps=car.GetComponent<R153Lamps>();
        wheels=car.GetComponentsInChildren<WheelCollider>();pass=FindObjectOfType<R08Passage>();
        viewer=FindObjectOfType<XrViewDirector>();
        if(viewer.XrActive){Debug.LogError("FAIL expected desktop");Application.Quit(3);return;}
        typeof(XrViewDirector).GetField("desktopCockpit",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(viewer,!output.Contains("Photo")&&!output.Contains("StreetCam")&&!showAngles&&(!reel||output.Contains("POV")));viewer.SendMessage("Apply");
        foreach(var row in File.ReadLines(Path.Combine(folder,alt?"right.csv":"routeL.csv"))){
            var f=row.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        car.CarControl=this;bestT=Time.time;last=first=Time.realtimeSinceStartupAsDouble;
    }
    void Snap(string label){
        var path=Path.Combine(folder,output+"_"+label+".png");
        ScreenCapture.CaptureScreenshot(path);
    }
    RenderTexture target;
    int draws;
   bool benchView;
   int requested;
   int peakBodies,peakRear,peakHead,peakTail,peakLocal,peakLamps,peakRoad;
   StreamWriter images;
   void RecordRT(Texture src,string name,bool jpg=false){
       if(!src)return;
       var dst=RenderTexture.GetTemporary(src.width,src.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
       var old=RenderTexture.active;
       var cpu=new Texture2D(src.width,src.height,TextureFormat.RGB24,false);
       try {
           Graphics.Blit(src,dst);
           RenderTexture.active=dst;
           cpu.ReadPixels(new Rect(0,0,src.width,src.height),0,0);cpu.Apply();
           File.WriteAllBytes(Path.Combine(folder,output+"_"+name+(jpg?".jpg":".png")),jpg?cpu.EncodeToJPG(95):cpu.EncodeToPNG());
       }finally{RenderTexture.active=old;Destroy(cpu);RenderTexture.ReleaseTemporary(dst);}
   }
   bool Survey(){
       if(!benchView||j<4)return false;
       var quality=R172Quality.Current;
       if(!quality){Debug.LogError("FAIL no quality");Application.Quit(6);return true;}
       if(j==12){var ac=viewer.ActiveCamera.GetUniversalAdditionalCameraData();Debug.Log($"R172 ORIGINAL post={ac.renderPostProcessing} volume={ac.volumeLayerMask.value}");quality.Configure(requested,false);}
       if(output.Contains("CycleModes")){
           if(j==105)quality.Configure(2,false);
           if(j==186)quality.Configure(3,false);
           if(j==267)quality.Configure(0,false);
           if(j==360)quality.Configure(1,false);
       }
       var paint=R172Optics.Current;
       int nearby=R172Reflections.Bodies,behind=R172Reflections.RearCars;
       peakBodies=Mathf.Max(peakBodies,nearby);peakRear=Mathf.Max(peakRear,behind);
       peakHead=Mathf.Max(peakHead,R172Reflections.HeadPairs);peakTail=Mathf.Max(peakTail,R172Reflections.TailPairs);
       peakLocal=Mathf.Max(peakLocal,paint?paint.Captures:0);
       peakRoad=Mathf.Max(peakRoad,R172Reflections.Frames);
       peakLamps=Mathf.Max(peakLamps,paint?paint.Sources:0);
       if(images==null){
           images=new StreamWriter(Path.Combine(folder,output+"_view.csv"));
           images.WriteLine("tick,quality,preset,valid,inW,inH,outW,outH,bodies,rear,frontPairs,tailPairs,roadWidth,roadFrames,rearFrames,coat,captures,sources,high,shops,trim,ridge,visible,kph");
       }
       images.WriteLine(System.FormattableString.Invariant($"{j},{R160Quality.Tier},{quality.Selection},{(quality.Confirmed?1:0)},{quality.SourceW},{quality.SourceH},{quality.OutputW},{quality.OutputH},{nearby},{behind},{R172Reflections.HeadPairs},{R172Reflections.TailPairs},{R172Reflections.Width},{R172Reflections.Frames},{R172Reflections.RearFrames},{(paint&&paint.LocalReady?1:0)},{(paint?paint.Captures:0)},{(paint?paint.Sources:0)},{R172City.Upper},{R172City.Shops},{R172City.DetailTriangles},{R172City.RidgeTriangles},{(R172City.RidgeVisible?1:0)},{rb.velocity.magnitude*3.6f:F2}"));
       if(j==64||j==118||j==132||j==175||j==240||j==320||j==416||j==498){
           RecordRT(target,"Frame"+j);
           RecordRT(R172Reflections.Road,"Road"+j);
           RecordRT(R172Reflections.Rear,"Mirror"+j);
           var tr=viewer.ActiveCamera.transform;
           Debug.Log($"R172 PROOF tick={j} camera={tr.position.ToString("F4")} forward={tr.forward.ToString("F4")} mode={quality.State} bodies={nearby} rear={behind} local={peakLocal}");
       }
       if(j==500){
           Debug.Log($"R172 SUMMARY tier={R160Quality.Tier} selection={quality.Selection} requested={requested} valid={quality.Confirmed} samples={quality.Samples} sources={peakLamps} captures={peakLocal} mirrors={R172Reflections.RearFrames} bodies={peakBodies} roadFrames={peakRoad} rear={peakRear} heads={peakHead} tails={peakTail} shops={R172City.Shops} upper={R172City.Upper} trim={R172City.DetailTriangles} ridge={R172City.RidgeTriangles}");
           images.Dispose();images=null;EndWeather();
           bool good=requested==0||quality.Confirmed;
           Debug.Log($"ROUND BENCH done={good} view={draws}");enabled=false;Application.Quit(good?0:8);return true;
       }
       return false;
   }
    double[] mirror194,paint194,tick194;
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern System.IntPtr GetCurrentThread();
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(System.IntPtr thread, out ulong cycles);
    static ulong CPU194(){ulong cycles;return QueryThreadCycleTime(GetCurrentThread(),out cycles)?cycles:0;}
    double[] update194,between194,game194,dispatch194;
    ulong[] cycles194;
    double[] cpu189, begin189, end189;
    double[] call190, context190, done190;
    int[] enters190, exits190;
    VRRacing.OceanTunnel.OceanProximityCuller reef190;
    static readonly int glow190=Shader.PropertyToID("_R190Plume");
    float light190;
    [System.Runtime.InteropServices.DllImport("Clock194")] static extern double RenderThreadMs(int n);
    void Context190(ScriptableRenderContext ctx,List<Camera> cams){
        if(j<call190.Length&&context190[j]==0) context190[j]=Time.realtimeSinceStartupAsDouble;
    }
    void ContextEnd190(ScriptableRenderContext ctx,List<Camera> cams){
        if(j<call190.Length) done190[j]=Time.realtimeSinceStartupAsDouble;
    }
    ulong[] pending189, loading189, memory189;
    void Begin189(ScriptableRenderContext ctx,Camera cam){
        if(viewer && viewer.ActiveCamera==cam)begin189[j]=Time.realtimeSinceStartupAsDouble;
    }
    int rate194; double[] limiter194;
    void DrawFrame(){
        if(!target||j<3||!viewer.ActiveCamera)return;
        var eye=viewer.ActiveCamera;
        var saved=eye.targetTexture;
        eye.targetTexture=target;
        if(realtime187&&j==10)R172Quality.Current.Configure(requested,false);
        if(realtime187 && beginClock==System.IntPtr.Zero){
            if(AttachClock(Texture2D.whiteTexture.GetNativeTexturePtr())!=1)throw new System.Exception("timer failure");
            beginClock=ClockEvent();
        }
        if(realtime187&&R164Course.PlayerStage==5){
            pending189[j]=(ulong)Texture.streamingTexturePendingLoadCount;
            loading189[j]=(ulong)Texture.streamingTextureLoadingCount;
            memory189[j]=(ulong)Texture.currentTextureMemory;
            if(reef190&&reef190.LastChangeFrame==Time.frameCount){
                enters190[j]=reef190.RecentStarts;exits190[j]=reef190.RecentStops;
            }
            if(!sea185)sea185=FindObjectOfType<R11Companion>(true);
            Follow194(R164Course.PlayerMetres);
            light190=Mathf.Max(light190,Shader.GetGlobalVector(glow190).w);
        }
        if(realtime187){
            call190[j]=Time.realtimeSinceStartupAsDouble;
            between194[j]=update194[j]>last?1000*(update194[j]-last):0;
            game194[j]=update194[j]>last?1000*(call190[j]-update194[j]):0;
            cycles194[j]=CPU194();
        }
        long before=System.Diagnostics.Stopwatch.GetTimestamp();
        if(realtime187)GL.IssuePluginEvent(beginClock,2*(j+1));
        if(realtime187)dispatch194[j]=1000.0*(System.Diagnostics.Stopwatch.GetTimestamp()-before)/System.Diagnostics.Stopwatch.Frequency;
        try {eye.Render();}
        finally {
            if(realtime187){
                GL.IssuePluginEvent(beginClock,2*(j+1)+1);
                cpu189[j]=1000.0*(System.Diagnostics.Stopwatch.GetTimestamp()-before)/System.Diagnostics.Stopwatch.Frequency;
                var cs194=CPU194();cycles194[j]=cs194>cycles194[j]?cs194-cycles194[j]:0;
                mirror194[j]=R10Fleet.ProbeRearFrame==Time.frameCount?R10Fleet.ProbeRearMs:0;
                paint194[j]=R172Optics.ProbePaintFrame==Time.frameCount?R172Optics.ProbePaintMs:0;
                tick194[j]=reef190&&VRRacing.OceanTunnel.OceanProximityCuller.ProbeTickFrame==Time.frameCount?VRRacing.OceanTunnel.OceanProximityCuller.ProbeTickMs:0;
                if(j==3)Debug.Log($"R194 FIRST absolute={Time.realtimeSinceStartupAsDouble:F4} render={cpu189[j]:F3} preContext={1000*(context190[j]-call190[j]):F3}");
            }
            eye.targetTexture=saved;
        }
        draws++;
        if(j==175||j==385||j==7450||j==12000){
            var f=R172Quality.Current;
            var o=R172Optics.Current;
            Debug.Log($"R172 ACTIVE tick={j} tier={R160Quality.Tier} mode={f?.Selection??0} valid={f?.Confirmed??false} input={f?.SourceW??0}x{f?.SourceH??0} output={f?.OutputW??0}x{f?.OutputH??0} size={target.width}x{target.height} msaa={target.antiAliasing} local={o?.Captures??0} mirrors={R172Reflections.RearFrames} wet={R172Reflections.Frames} cars={R172Reflections.Bodies}");
        }
    }
    [System.Runtime.InteropServices.DllImport("Clock194")] static extern int AttachClock(System.IntPtr pointer);
    [System.Runtime.InteropServices.DllImport("Clock194")] static extern double ReadClock(int i);
    [System.Runtime.InteropServices.DllImport("Clock194")] static extern System.IntPtr ClockEvent();
    [System.Runtime.InteropServices.DllImport("Clock194")] static extern System.IntPtr CloseEvent();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(System.IntPtr hwnd,System.IntPtr after,int x,int y,int cx,int cy,uint flags);
    System.IntPtr beginClock; int ticks;
    double[] elapsed173=new double[2500];
    public void Update(){
      if(realtime187 && j<update194.Length)update194[j]=Time.realtimeSinceStartupAsDouble;
      if(!live173||j<2||ticks>=1360)return;
      if(ticks==0){
        if(AttachClock(Texture2D.whiteTexture.GetNativeTexturePtr())!=1)throw new System.Exception("timer failure");
        beginClock=ClockEvent();R181Tape.Bind(viewer.ActiveCamera,output,beginClock);StartCoroutine(TimeEnd());
      }
      ++ticks;R181Tape.Frame(ticks);
      elapsed173[ticks]=Time.realtimeSinceStartupAsDouble;
      GL.IssuePluginEvent(beginClock,2*ticks);
    }
    System.Collections.IEnumerator TimeEnd(){
      var wait=new WaitForEndOfFrame();
      for(;;){
        yield return wait;
        GL.IssuePluginEvent(beginClock,2*ticks+1);
        int width=output.Contains("UHD")?3840:2560;
        if((ticks==3||ticks==39)&&(Screen.width!=width||Screen.height!=width*9/16)){
            var hwnd=System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
            if(hwnd!=System.IntPtr.Zero)SetWindowPos(hwnd,System.IntPtr.Zero,0,0,width,width*9/16,0x14);
        }
        if(ticks==140||ticks==660||ticks==1290){
          var q=R172Quality.Current;
          Debug.Log($"R179 surveys tick={ticks} mirror={R10Fleet.Instance.MirrorFrames} local={R172Optics.Current?.Captures} cars={R172Reflections.Bodies} width={R172Reflections.Width}");
          Debug.Log($"R173 CLOCK {ticks} actual={Screen.width}x{Screen.height} display={Display.main.systemWidth}x{Display.main.systemHeight} camera={viewer.ActiveCamera.pixelWidth}x{viewer.ActiveCamera.pixelHeight} mode={q.Selection} ngx={q.Confirmed} samples={q.Samples} in={q.SourceW}x{q.SourceH} out={q.OutputW}x{q.OutputH} speed={rb.velocity.magnitude*3.6f:F2} active={Application.isFocused} cam={viewer.ActiveCamera.enabled} tier={R160Quality.Tier} vsync={QualitySettings.vSyncCount}");
        }
        if(ticks==425||ticks==840)ScreenCapture.CaptureScreenshot(Path.Combine(folder,output+"_View"+ticks+".png"));
        if(ticks>=1350){
          R181Tape.Save(folder,output);
          GL.IssuePluginEvent(CloseEvent(),1);
          using(var f=new StreamWriter(Path.Combine(folder,output+"_clock.csv"))){
            f.WriteLine("frame,t0,ms,gpu_ms");
            for(int i=2;i<=1310;i++)f.WriteLine(System.FormattableString.Invariant($"{i},{elapsed173[i]:F8},{(elapsed173[i]-elapsed173[i-1])*1000:F6},{ReadClock(i):F6}"));
          }
          bool ok=Screen.width==width&&Screen.height==width*9/16&&R172Quality.Current.Selection==requested&&(requested==0||R172Quality.Current.Confirmed)&&viewer.ActiveCamera.enabled;
          Debug.Log("ROUND BENCH done="+ok+" D3D11");enabled=false;EndWeather();Application.Quit(ok?0:4);yield break;
        }
      }
    }
    bool live173;
    // NEW R14.47. Wall-clock gameplay. Hidden players that skip screen rendering draw once into an offscreen target.
    bool realtime187;
    int width188,height188,confirmed188,mismatch188,validStart188;
    bool sample188;
    int actual187,frame187=-1,repeat187,wrongSize187;
    double nextReport187; float startSim187;
    struct Lap187 {
        public int frame,section,visible,mirror,heap,rendered;
        public double seconds,wall;
        public float simulation,progress,kmh;
        public bool done;
    }
    Lap187[] lap187;
    void Render187(ScriptableRenderContext ctx,Camera c){
        if(!viewer||viewer.ActiveCamera!=c)return;
        if(frame187==Time.frameCount){repeat187++;return;}
        end189[j]=Time.realtimeSinceStartupAsDouble;frame187=Time.frameCount;actual187++;
        if(c.pixelWidth!=width188||c.pixelHeight!=height188)wrongSize187++;
    }
    void RealLap187(int stage,int m,float v,float dy,float across,double now){
        var q188=R172Quality.Current;
        bool mode188=q188&&q188.Selection==requested&&q188.OutputW==width188&&q188.OutputH==height188&&
            (requested==0?q188.SourceW==width188&&q188.SourceH==height188:q188.Confirmed&&q188.SourceW<width188&&q188.SourceH<height188);
        if(mode188){confirmed188++;if(validStart188==0)validStart188=j;}
        else if(j>125)mismatch188++;
        if(prevStage!=stage || j==180 || j==1100 || (stage==5 && j%8192==0))
            Debug.Log($"R194 REEF j={j} stage={stage} groups={R09Detail.ReefRegistered} parked={R09Detail.ReefParked} restored={R09Detail.ReefWoken} immediate={R09Detail.ReefUrgent} peak={R09Detail.ReefWakePeak} off={R09Detail.ReefLivePeak}");
        if(j==180||j==1100||prevStage!=stage)
            Debug.Log($"R194 CONFIG frame={j} sector={stage} requested={requested} selected={q188?.Selection} valid={mode188} ngx={q188?.Confirmed} src={q188?.SourceW}x{q188?.SourceH} dst={q188?.OutputW}x{q188?.OutputH} updates={q188?.Samples}");
        if(j==135)reef190=FindObjectOfType<VRRacing.OceanTunnel.OceanProximityCuller>(true);
        if(j==185&&(sample188||!mode188||actual187<178)){
            Debug.Log($"R194 SAMPLE {rate194} native={Application.targetFrameRate} workers={Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount} wait={limiter194[130]:F4} {R194Steps.Header} | {R194Steps.Row(130)}");
            int validGpu=0;
            for(int i=4;i<=180;i++)if(ReadClock(i)>0)validGpu++;
            Debug.Log($"R194 CLOCK count={validGpu} firstRender={cpu189[3]:F4} before={1000*(begin189[3]-call190[3]):F2} context={1000*(context190[3]-call190[3]):F2} main={1000*(end189[3]-begin189[3]):F2} tail={1000*(done190[3]-end189[3]):F2} renderThread={RenderThreadMs(4):F2} example={ReadClock(100):F5} tier={R160Quality.Tier}");
            bool valid=mode188&&actual187>=178&&validGpu>165;
            Debug.Log($"ROUND BENCH done={valid} check={sample188} frames={actual187} input={q188?.SourceW}x{q188?.SourceH} dst={width188}x{height188} updates={q188?.Samples}");
            enabled=false;Application.Quit(valid?0:9);return;
        }
        if(j==0){startSim187=Time.time;nextReport187=first+5;}
        if(ride187()){Acceleration=.83f;Horizontal=BrakeReverse=0;}
        if(finish&&finish.Crossed&&!takeover){
            takeover=true;freeze=hud.Elapsed;deskP=hud.Position;finish.Assist(true);
        }
        if(takeover){since+=Time.deltaTime;bestT=Time.time;}
        int visible=0;
        if(rivals)for(int k=0;k<rivals.Count;k++)if(rivals.Visible(k))visible++;
        lap187[j]=new Lap187{frame=Time.frameCount,section=stage,progress=R164Course.PlayerMetres,kmh=v*3.6f,
            wall=(now-last)*1000,simulation=Time.time-startSim187,seconds=now-first,visible=visible,mirror=R10Fleet.Instance.MirrorFrames,
            heap=System.GC.CollectionCount(0),rendered=actual187,done=takeover};
        last=now;
        if(now>=nextReport187||prevStage!=stage){
            var eye=viewer.ActiveCamera;
            Debug.Log($"R194 LIVE frame={j} section={stage} t={now-first:F3} sim={Time.time-startSim187:F3} m={m} kmh={v*3.6f:F1} draws={actual187} mirrors={R10Fleet.Instance.MirrorFrames} capture={Time.captureDeltaTime} speed={Time.timeScale} cap={rate194} nativeCap={Application.targetFrameRate} workers={Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount} res={eye.pixelWidth}x{eye.pixelHeight} focused={Application.isFocused} mode={R172Quality.Current?.Selection} samples={R172Quality.Current?.Samples} tier={R160Quality.Tier}");
            prevStage=stage;nextReport187=now+(j==0?5:30);
        }
        bool complete=takeover&&finish.Parked&&AllParked()&&hud.Finishers==8;
        if(complete||since>120||Time.time-bestT>16||Mathf.Abs(dy)>16||(!takeover&&Mathf.Abs(across)>45)||now-first>900||j>=lap187.Length-1){
            RenderPipelineManager.beginContextRendering-=Context190;RenderPipelineManager.endContextRendering-=ContextEnd190;
            RenderPipelineManager.beginCameraRendering-=Begin189;
            RenderPipelineManager.endCameraRendering-=Render187;
            var culler=FindObjectOfType<VRRacing.OceanTunnel.OceanProximityCuller>(true);
            if(culler) Debug.Log($"R194 STREAM scenery={culler.RetiredScenery} paced={culler.FirstVisits} batchPeak={culler.BurstPeak} reached={culler.Reached} missed={culler.RemainingNear} retire={culler.Retired} kept={culler.Rescinded} dropPeak={culler.DropPeak} light={light190:F5} quiet={culler.QuietFrames192}");
            bool ok=complete&&R164Course.ValidRun&&hud.CompletedStages==7&&hud.Finished&&!hud.Practising&&hud.Position==deskP&&Mathf.Abs(hud.Elapsed-freeze)<.01f&&actual187>j*.99&&repeat187<5&&wrongSize187<8&&viewer.DesktopCockpit&&Time.captureDeltaTime==0f&&Time.timeScale==1f;
            using(var file=new StreamWriter(Path.Combine(folder,output+".csv"))){
                file.WriteLine("frame,stage,metres,kmh,seconds,sim_s,wall_ms,visible,mirror_frames,gc0,rendered,afterFinish,gpu_ms,render_cpu_ms,urp_cpu_ms,pending,loading,texture_bytes,render_thread_ms,pre_urp_ms,context_begin_ms,post_urp_ms,starts,stops,mirror_cpu_ms,paint_cpu_ms,culler_cpu_ms,pre_update_ms,update_to_camera_ms,dispatch_ms,camera_mcycles,limiter_ms"+R194Steps.Header);
                for(int k=0;k<=j;k++){
                    var a=lap187[k];
                    file.WriteLine(System.FormattableString.Invariant($"{a.frame},{a.section},{a.progress:F2},{a.kmh:F2},{a.seconds:F6},{a.simulation:F6},{a.wall:F6},{a.visible},{a.mirror},{a.heap},{a.rendered},{(a.done?1:0)},{ReadClock(k+1):F6},{cpu189[k]:F6},{1000*(end189[k]-begin189[k]):F6},{pending189[k]},{loading189[k]},{memory189[k]},{RenderThreadMs(k+1):F6},{1000*(begin189[k]-call190[k]):F6},{1000*(context190[k]-call190[k]):F6},{1000*(done190[k]-end189[k]):F6},{enters190[k]},{exits190[k]},{mirror194[k]:F6},{paint194[k]:F6},{tick194[k]:F6},{between194[k]:F6},{game194[k]:F6},{dispatch194[k]:F6},{cycles194[k]*.000001:F6},{limiter194[k]:F6}")+R194Steps.Row(k));
                }
            }
            Report194();
            Debug.Log($"R194 COMPLETE renders={actual187} duplicates={repeat187} sizeMismatch={wrongSize187} km={R164Course.PlayerMetres*.001f:F2} splits={hud.CompletedStages} finished={hud.Finishers} park={complete} elapsed={hud.Elapsed:F3} totalSim={Time.time-startSim187:F3} totalReal={now-first:F3} count={j+1} manualDraws={draws} firstValid={validStart188} confirmed={confirmed188} mismatch={mismatch188} updates={q188?.Samples} src={q188?.SourceW}x{q188?.SourceH} dst={q188?.OutputW}x{q188?.OutputH}");
            Debug.Log($"ROUND BENCH done={ok} driver=real-time");enabled=false;Application.Quit(ok?0:4);return;
        }
        j++;
    }
    bool ride187(){var ride=R161Flight.Current;return ride&&ride.InAir;}
    void LateUpdate(){

        // Only for runs where Windows suppresses normal rendering in the hidden window.
        if(realtime187&&j==3&&actual187==0){
            target=new RenderTexture(width188,height188,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            target.antiAliasing=requested>0?1:2;target.Create();
            Debug.Log($"R194 OFFSCREEN {width188}x{height188} samples={target.antiAliasing}");
        }
        var drawStart=System.Diagnostics.Stopwatch.GetTimestamp();
        if(realtime187)R194Steps.CameraBegin();
        DrawFrame();
        if(realtime187)R194Steps.CameraEnd();
        if(target&&output.StartsWith("Perf194Portal")&&R164Course.PlayerStage==5&&R164Course.PlayerMetres>=18047&&R164Course.PlayerMetres<=18068)
            RecordRT(target,"Rift"+j,true);
        if(target&&output.StartsWith("Perf194")&&(j==1700||j==1820||j==1990||j==2450||j==3610||j==114||j==550||j==1093||j==7088||j==11999)) RecordRT(target,"Drive"+j,true);
        double drawTime=1000.0*(System.Diagnostics.Stopwatch.GetTimestamp()-drawStart)/System.Diagnostics.Stopwatch.Frequency;
        if(Survey())return;
        if(!takeover)car.CarControl=this;
        double now=Time.realtimeSinceStartupAsDouble;
        if(realtime187){R194Steps.Mark(j);limiter194[j]=DesktopPace194.LastMs;}
        if(j==1){
            hud=R164Race.Current;finish=R164Finish.Current;R164Race.TrySetDifficulty(tierAI,false);R164Race.TrySetFieldSize(output.Contains("Four")?4:output.Contains("Six")?6:8,false);
            R164Race.TrySetContactLevel(output.Contains("Calm")?0:output.Contains("Wild")?2:1,false);
            rivals=R162Rivals.Current;race=FindObjectOfType<R162Sprint>();port=FindObjectOfType<R161Harbor>();
            var fleet=R10Fleet.Instance;
            fleet.GetComponent<R160Quality>().Set(tier,false);
            if(output.Contains("Shield185"))typeof(R164Race).GetField("simulate",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(hud,true);
            var fork=R161Flight.Current;
            if(fork)fork.Choose(output.Contains("Soft")?1:0,false);
            if(lane!=0 && fork && fork.Frame){
                fork.Choose(output.Contains("Soft")?1:0,false);
                var rig=fork.Frame;
                for(int i=begins[6];i<line.Count;i++){
                    float z=rig.InverseTransformPoint(line[i]).z;
                    if(z>R161Isles.StartZ && z<R161Isles.EndZ)
                        line[i]=rig.TransformPoint(R161Isles.Path(lane,z));
                }
            }
            Debug.Log($"R160 BENCH name={output} tier={fleet.Mode} target={tier} dimensions={Screen.width}x{Screen.height} backend={SystemInfo.graphicsDeviceType} gpu={SystemInfo.graphicsDeviceName} cpu={SystemInfo.processorType} vram={SystemInfo.graphicsMemorySize}MiB xr={viewer.XrActive} camera={viewer.DesktopCockpit} vsync={QualitySettings.vSyncCount} timings={FrameTimingManager.IsFeatureEnabled()}");
        }
        var p=rb.position;
        var ride=R161Flight.Current;
        if(ride&&ride.Frame&&!routed){
            var q=ride.Frame.InverseTransformPoint(p);
            if(q.z>3060 && q.z<3110 && ride.Lane==lane && Mathf.Abs(q.x-529.534f-lane*23)<6){
                routed=true;Debug.Log($"R161 CROSS lane={ride.Lane} local={q} support={R161Isles.SupportEnabled} flat={R161Isles.BypassEnabled} kmh={rb.velocity.magnitude*3.6f:F2}");
            }
        }
        if(index<begins[1]&&p.y>420)index=begins[1]+6;
        if(index>begins[5]&&index<begins[6]&&p.x < -8730)index=begins[6]+44;
        int at=index;float cost=999999;
        for(int i=Mathf.Max(0,index-7);i<Mathf.Min(line.Count,index+30);i++){
            float q=(line[i]-p).sqrMagnitude;
            if(q<cost){cost=q;at=i;}
        }
        index=at;
        float v=rb.velocity.magnitude;
        var forward=(line[Mathf.Min(index+2,line.Count-1)]-line[Mathf.Max(index-1,0)]).normalized;
        float across=Vector3.Dot(p-line[index],Vector3.Cross(Vector3.up,forward).normalized);
        float dy=p.y-line[index].y;
        int stage=stages[index];int m=(index-begins[stage])*2;
        if(output.Contains("Portrait183"))DriftPhoto183(stage);
        if(output.StartsWith("Alpine")&&stage==1&&scenicIndex<scenicStops.Length&&m>=scenicStops[scenicIndex]){
            var cam=viewer.ActiveCamera;var e=cam.transform;int at182=scenicStops[scenicIndex++];
            Photo(e.position,e.position+e.forward*12,"Road"+at182,cam.fieldOfView);
            Photo(e.position,e.position+Quaternion.AngleAxis(35f,Vector3.up)*e.forward*12,"Look"+at182,60);
            Photo(car.transform.TransformPoint(.42f,1.35f,2.55f),car.transform.TransformPoint(-3,1.05f,18),"View"+at182,54);
            if(scenicIndex==scenicStops.Length){Debug.Log("ROUND BENCH done=True mountain");Application.Quit(0);return;}
        }
        if(index>best){best=index;bestT=Time.time;}
        var tr=car.transform;
        var look=tr.InverseTransformPoint(line[Mathf.Min(index+Mathf.RoundToInt(Mathf.Clamp(v*.31f+3.2f,4,22)/2),line.Count-1)]);
        float atM=R164Course.PlayerMetres;
        bool squeeze=output.Contains("Battle") && atM>10920 && atM<12970 && rivals&&rivals.Count>1;
        float shift=squeeze?Mathf.SmoothStep(0,1,Mathf.InverseLerp(10920,11120,atM))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(12700,12970,atM))):0;
        if(squeeze){
            float focus=Mathf.SmoothStep(0,1,Mathf.InverseLerp(11500,11720,atM));
            look.x-=shift*(4.8f+focus*.98f);
        }
        float desired=DriveAt(atM,v,p,forward,across,ref look,limit[index]);
        if(stage<2&&output.Contains("Slow184"))desired*=.84f;
        if(stage<2&&output.Contains("Quick184"))desired*=1.045f;
        float angle=Mathf.Atan2(look.x,look.z);
        if(squeeze)desired=Mathf.Lerp(desired,Mathf.Clamp(rivals.Speed(1)+Mathf.Clamp(rivals.GapMetres(1)*.28f,-3.8f,2f),34f,52f),shift);
        if(stage==6&&m>4200)desired=Mathf.Min(desired,Mathf.Sqrt(Mathf.Max(0,4455-m)*8));
        Horizontal=Mathf.Clamp(angle*(stage==0?1.88f:1.4f),-1,1);
        Acceleration=Mathf.Clamp01((desired-v)*.35f+.19f);BrakeReverse=Mathf.Clamp01((v-desired-.2f)*.23f);
        if(j<18)Acceleration=BrakeReverse=Horizontal=0;InspectGrid();
        if(realtime187){
           if(j==1)Climate(stage,m,p,v,across);
           RealLap187(stage,m,v,dy,across,now);return;
        }
        if(j>2)Hook(stage,v*3.6f,across,forward);
        if(showAngles&&j>3)CompareBody(m);
        if((output=="Tour194NightPark"||output=="Tour194LightPark"||output=="Tour194OldLightPark"||output=="Tour194OldNightPark")&&stage>=0&&stage<=6&&j>12){
            if(stage==5 && output=="Tour194NightPark")Angle179();
            int id178=stage;
            if(stage==5&&m>=2340)id178=7;
            if(stage==6&&m>=3550)id178=8;
            if(stage==6&&m>=4200)id178=9;
            float mark178=stage==0?194:stage==1?414:stage==2?531:stage==3?464:stage==4?734:stage==5?712:1180;
            if(m>=mark178&&(lightMask178&(1<<id178))==0){
                lightMask178|=1<<id178;
                var cam=viewer.ActiveCamera;
                var eye178=cam.transform;
                var sky178=Shader.GetGlobalVector("_R144Sky");
                var light178=Shader.GetGlobalVector("_R144Source");
                var route178=Shader.GetGlobalVector("_R178Key");
                var fill178=Shader.GetGlobalVector("_R144Bounce");
                Debug.Log($"R179 route shot={id178} stage={stage} m={m} sky={sky178:F3} key={light178:F3} bounce={fill178:F3} axis={route178:F3}");
                Photo(eye178.position,eye178.position+eye178.forward*15,"Seat"+id178,cam.fieldOfView);
            }
        }
        if(output.Contains("SightLine")&&stage>=3&&stage<6&&j>3){
            int wave=stage==3?1190:stage==4?490:775;
            if(m>=wave && brief!=stage){
                brief=stage;var cam=viewer.ActiveCamera;
                Photo(cam.transform.position,cam.transform.position+cam.transform.forward*9,"Road"+stage,cam.fieldOfView);
            }
        }
        if(output.Contains("Glazing")&&(j==76||j==236||j==294)){
          var cc=viewer.ActiveCamera; Photo(cc.transform.position,cc.transform.position+cc.transform.forward*7,"View"+j,cc.fieldOfView);
          if(j==294){Debug.Log("ROUND BENCH done=True cabin");enabled=false;Application.Quit(0);}
        }
        Climate(stage,m,p,v,across);
        if(j==115||j==330||j==1008||j==6444||j==8710||j==12345){
           ProbeTrace($"R174 TIER drive tick={j} slot={R174Detail.PlayerSlot} k={R174Detail.PlayerLevel} body={R174Detail.PlayerBodyFaces} wheels={R174Detail.PlayerWheelFaces} draw={R174Detail.PlayerDrawWheelFaces} cabin={R174Detail.PlayerCabin} near={R174Detail.RivalHigh} mid={R174Detail.RivalMedium} far={R174Detail.RivalLow} limit={R174Detail.RivalBudget} swaps={R174Detail.RivalSwitches} ai={R174Detail.RivalTotal}");
           if(R174Detail.RivalHigh>R174Detail.RivalBudget)Debug.LogError("FAIL AI detail cap");
           if(j==330||j==8710){
             var tyre=FindObjectOfType<R155Wheels>();
             if(tyre)ProbeTrace($"R175 DISC tick={j} slot={R174Detail.PlayerSlot} texture={tyre.SidewallReady} wear={tyre.Wear(0):F6},{tyre.Wear(1):F6},{tyre.Wear(2):F6},{tyre.Wear(3):F6}");
           }
           if(j==330&&ChosenSlot()==0&&tier>0&&R174Detail.PlayerBodyFaces<130000)Debug.LogError("FAIL body detail");
        }
        if(j==115&&(output.StartsWith("SeatWheel")||output.StartsWith("Facets"))&&ChosenSlot()>=9){
            var trim=car.GetComponent<R176Coach>();
            if(!trim)Debug.LogError("FAIL R177 kit");
            else Debug.Log($"R177 PILOT slot={trim.Slot} shown={trim.CabinShowing} cabin={trim.CabinFaces} body={trim.PanelCount} moved={trim.Moved} normals={trim.NormalCount}");
        }
        if(output.StartsWith("SeatWheel")&&(j==58||j==115||j==206)){
            if(j==115)Driver179("Pilot",false);
            Driver179("Panel"+j,true);
            Debug.Log($"R179 dial sample id={ChosenSlot()} tick={j} kmh={rb.velocity.magnitude*3.6f:F2} brake={BrakeReverse:F3} throttle={Acceleration:F3}");
        }
        if(output.StartsWith("SeatWheel")&&j==214){EndWeather();Debug.Log("ROUND BENCH done=True detail");enabled=false;Application.Quit(0);return;}
        if(j==151||j==222||j==300||j==7440||j==8910){
          ProbeTrace($"R173 WAKE tick={j} width={R172Reflections.WakeWidth} segments={R172Reflections.WakeSegments} mask={R172Reflections.WakeWriterMask:X} frames={R172Reflections.WakeFrames} bodies={R172Reflections.Bodies}");
          if(j==151&&output.StartsWith("StreetCam")&&R172Reflections.Wake)RecordRT(R172Reflections.Wake,"Wake"+j);
        }
 if(!realtime187&&j==12&&!benchView&&requested>0)R172Quality.Current.Configure(requested,false);
        if(j==378&&output.Contains("NightShop")){
            var cam=viewer.ActiveCamera;
            for(int i=-1;i<=1;i+=2){
                Vector3 fwd=Quaternion.AngleAxis(47*i,Vector3.up)*cam.transform.forward;
                Photo(cam.transform.position,cam.transform.position+fwd*12,"Aisle"+(i+1),55);
            }
        }
        if(j>3){BrakeTrial(stage,m,v);Heat(stage,m,v);}
        if(slideTest&&j>3)Slide(m,v,across);
        if(poseTest&&j>3)Poses();
        if(output.Contains("Rejoin")&&contactTick>=0&&j>=contactTick+28&&j<contactTick+46){ Horizontal=.17f;Acceleration=.68f;BrakeReverse=0; }
        else if(pairTest&&contactTick>=0&&j>contactTick+15&&j<contactTick+38){
            Horizontal=(j-contactTick<27?1:-1)*(output.Contains("Outer")?-.19f:.19f);Acceleration=.72f;BrakeReverse=0;
        }
        RecordPack(stage,p);if(j>1){Proof();FieldPortrait(stage,m);ChaseFrame(p,atM);}
        if(rivals && rivals.Running){
            frames++;cabinMin=Mathf.Min(cabinMin,port.CabinA.x);cabinMax=Mathf.Max(cabinMax,port.CabinA.x);
            if(ride.InAir){
                Acceleration=.83f;Horizontal=BrakeReverse=0;
                if(rivals.Airborne(0)||rivals.Airborne(1)||rivals.Airborne(2))both+=Time.deltaTime;
            }
        }
        if(snaps&&stageMarker==stage&&m>=(stage==0?66:stage==1?416:stage==2?280:stage==3?704:stage==4?512:stage==5?1310:1950)){Snap(section[stage]);stageMarker++;}
        if(snaps&&stage==6&&stageMarker>=7){
            if(stageMarker==7&&m>=3540){Snap("Fork");stageMarker++;}
            if(stageMarker==8&&m>=3746){Snap("Port");stageMarker++;}
            if(stageMarker==9&&m>=4008){Snap("Line");stageMarker++;}
            if(stageMarker==10&&m>=4112){Snap("Result");stageMarker++;}
        }
        if(prevStage!=stage){ProbeTrace($"STAGE {section[stage]} t={j} kmh={v*3.6f:F1} real={now-first:F2}");prevStage=stage;}
        if(j%30==0){mem=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();resident176=Texture.currentTextureMemory;}
        FrameTimingManager.CaptureFrameTimings();
        var have=FrameTimingManager.GetLatestTimings(1,data)>0;
        var t=have?data[0]:default;
        if(count<samples.Length)samples[count++]=new Sample{num=j,fc=Time.frameCount,stage=stage,metres=m,kmh=v*3.6f,wall=(now-last)*1000,
            texBytes=resident176,rearMs=R10Fleet.ProbeRearFrame==Time.frameCount?R10Fleet.ProbeRearMs:0,tailMs=(Time.realtimeSinceStartupAsDouble-now)*1000,drawMs=drawTime,pending=(int)Texture.streamingTexturePendingLoadCount,streamLoads=(int)Texture.streamingTextureLoadingCount,cpu=t.cpuFrameTime,gpu=t.gpuFrameTime,main=t.cpuMainThreadFrameTime,render=t.cpuRenderThreadFrameTime,wait=t.cpuMainThreadPresentWaitTime,stamp=t.frameStartTimestamp,used=mem,mirrors=R10Fleet.Instance.MirrorFrames,gc=System.GC.CollectionCount(0)};
        last=now;
        if(hud&&hud.Started&&!xLock){xLock=true;if(R164Race.TrySetContactLevel((R164Race.ContactLevel+1)%3,false))Debug.LogError("FAIL changed contact");if(R164Race.TrySetDifficulty((tierAI+1)%3,false))Debug.LogError("FAIL difficulty changed");}
        if(park&&finish&&finish.Crossed&&!takeover){
            takeover=true;freeze=hud.Elapsed;deskP=hud.Position;finish.Assist(true);
            Debug.Log($"R164 DOCK initial speed={finish.SpeedKph:F2} active={finish.AutoBrake} position={deskP}");
        }
        if(takeover){
            since+=Time.deltaTime;
            if(finish.Parked)extras++;
            if(extras==15){finish.Showcase(true);if(snaps)Snap("Park");}
            if(extras==45&&snaps)Snap("Show");
            if(extras==92)finish.Showcase(false);
            bestT=Time.time;
        }
        bool cityTest=output.StartsWith("PerfCity");
        bool mountain184=output.StartsWith("Hill");bool done=mountain184?(stage>=2||atM>=7000):cityTest?j>=649:park?extras>=110&&AllParked():(stage==6&&m>4430);
        if(done||since>100||Time.time-bestT>10||Mathf.Abs(dy)>12||(!takeover&&Mathf.Abs(across)>40)||now-first>510||count>=samples.Length){
            using(var file=new StreamWriter(Path.Combine(folder,output+".csv"))){
                file.WriteLine("tick,stage,metres,kmh,wall_ms,cpu_ms,gpu_ms,main_ms,render_ms,present_ms,stamp,allocated_bytes,mirror_frames,gc0,frame,draw_ms,stream_pending,stream_loading,rear_ms,tail_ms,texture_bytes");
                for(int k=0;k<count;k++){
                    var q=samples[k];
                    file.WriteLine(System.FormattableString.Invariant($"{q.num},{q.stage},{q.metres},{q.kmh:F2},{q.wall:F5},{q.cpu:F5},{q.gpu:F5},{q.main:F5},{q.render:F5},{q.wait:F5},{q.stamp},{q.used},{q.mirrors},{q.gc},{q.fc},{q.drawMs:F6},{q.pending},{q.streamLoads},{q.rearMs:F6},{q.tailMs:F6},{q.texBytes}"));
                }
            }
            obs185?.Dispose();view184?.Dispose();Report183();
            if(rivals&&hud)Debug.Log($"R186 SUMMARY style={hud.DriftScore} slides={hud.CleanDrifts} combo={hud.DriftChain} powered={rivals.DriftExitsDriven} aborted={rivals.DriftAborts} gains={rivals.ChaseGains} chaseGain={rivals.PeakChaseGain:F2} peak={peak186:F4} shift={shift186:F5} wind={wind186:F5} rise={rise186:F3} escort={escort186:F3} lead={lead186:F3} call={call186:F3}");
            Debug.Log($"R187 BIO escortJaw={escortJaw187:F4} primaryJaw={primaryJaw187:F4}");
            var ocean190=FindObjectOfType<VRRacing.OceanTunnel.OceanProximityCuller>(true);
            if(ocean190)Debug.Log($"R194 VISIT retire={ocean190.Retired} kept={ocean190.Rescinded} peak={ocean190.DropPeak} missed={ocean190.RemainingNear}");
            Report194();
            if(rivals)Debug.Log($"R190 PURSUIT starts={rivals.ChaseStarts} drives={rivals.ChaseDrives} linked={rivals.LinkedChallenges} impacts={rivals.ImpactStops} stops={rivals.ChaseStops} lost={rivals.LostLeadStarts} gained={rivals.LostLeadGains} missedChase={rivals.MissedChaseDrives} holds={rivals.PairHolds} lift={rivals.RecoveryLifts}");
            if(rivals)Debug.Log($"R188 CRAFT alongside={rivals.DriftAlongside} timeouts={rivals.DriftTimeouts} missed={rivals.BendAborts} returns={rivals.ImpactReturns} exit={rivals.CityExitLead:F3} push={rivals.CityPushSeconds:F3}");
            if(rivals)Debug.Log($"R187 DUEL entries={rivals.BendChallenges} pairs={rivals.BendAlongside} passes={rivals.BendPasses} covers={rivals.BendCovers}");
            if(rivals)Debug.Log($"R185 RACE gates={rivals.GateCarries} last={rivals.LastGateSpeed:F2} challenges={rivals.DriftChallenges} passes={rivals.DriftPasses} defense={rivals.DriftDefenses} chase={rivals.ChaseReturns}");
            if(mountain184){Dump();Debug.Log($"ROUND BENCH done={done} hill={atM}"); enabled=false;Application.Quit(done?0:15);return;}
            if(cityTest){
                bool passed183=done&&stage==0&&m>=260&&rivals.Count==7&&hud.Started;
                Flush177();Debug.Log($"ROUND BENCH done={passed183} stage={stage} metres={m} ticks={count} entrants={rivals.Count+1}");
                enabled=false;Application.Quit(passed183?0:15);return;
            }
            Dump();
            bool ok=done&&pass.Chimes==1&&(viewer.DesktopCockpit||output.Contains("Photo"))&&R161Isles.Ready&&R161Flight.Current&&R161Flight.Current.Recoveries==0;
            if(park){
                Debug.Log($"R164 DOCK time={since:F2} stable={Mathf.Abs(freeze-hud.Elapsed):F6} P={deskP}/{hud.Position} parked={finish.Parked} gap={finish.Remaining:F2} side={finish.Lateral:F2} AI={rivals.Parked(0)}/{rivals.Parked(1)}/{rivals.Parked(2)}");
                ok&=finish.Parked&&hud.Position==deskP&&Mathf.Abs(freeze-hud.Elapsed)<.01f;
            }
            int goal=lane==1?1:0;
            ok&=frames>100&&rivals.DecisionMask==7&&rivals.Lifts==rivals.Landings&&race.Position>=1&&race.Position<=R164Race.FieldSize&&cabinMax>cabinMin+20;
            Debug.Log($"R163 PILOTS {output} models={rivals.ModelSlot(0)}/{rivals.ModelSlot(1)}/{rivals.ModelSlot(2)} banks={race.Banks} pass={rivals.OvertakeCount} attack={rivals.AttackCount} defence={rivals.DefenseCount} error={rivals.MistakeCount} corrected={rivals.RecoveryCount} yield={rivals.YieldCount} contacts={rivals.ContactCount} pushes={rivals.PushCount} guard={rivals.ComfortProtected} upload={QualitySettings.asyncUploadBufferSize}MB stream={QualitySettings.streamingMipmapsActive} pool={QualitySettings.streamingMipmapsMemoryBudget} full={Texture.totalTextureMemory} actual={Texture.currentTextureMemory} nonstreamed={Texture.nonStreamingTextureMemory} pending={Texture.streamingTexturePendingLoadCount}");
            ok&=rivals.ModelSlot(0)==0&&rivals.ModelSlot(1)==1&&rivals.ModelSlot(2)==5&&race.Banks==5&&(!rivals.ComfortProtected||rivals.PushCount==0);
            Debug.Log($"R162 TRIP {output} frames={frames} lanes={rivals.DecisionMask} merge={rivals.MergeCount} finish={rivals.FinishCount} minRival={rivals.ClosestPair:F2} minPlayer={rivals.ClosestPlayer:F2} both={both:F3} takeoffs={rivals.Lifts} touchdown={rivals.Landings} position={race.Position} split={race.Gap:F3} travel={cabinMax-cabinMin:F1} district={port.Triangles}");
            ok=ok&&routed&&ride.Flights==goal&&ride.Landings==goal&&ride.Sound.Launches==goal&&ride.Sound.Landings==goal;
            Debug.Log($"R161 TRIP lane={lane} selected={routed} armedKph={ride.LastSpeed:F2} launch={ride.Flights} land={ride.Landings} inAir={ride.LastHang:F3} impact={ride.LastImpact:F3} sound={ride.Sound.Launches}/{ride.Sound.Landings} rescue={ride.Recoveries} chimes={pass.Chimes}");
            ok&=R164Course.ValidRun&&hud.CompletedStages==7&&hud.Finished&&!hud.Practising&&hud.Position==race.Position&&hud.NewBest&&R164Race.Isolated&&R164Race.Difficulty==tierAI&&rivals.GridLaunches==1;
            var fx=R166Impact.Current;
            Debug.Log($"R166 HIT mode={R164Race.ContactLevel} attack={rivals.AttackCount} blocks={rivals.BlockCount} sides={rivals.SideHitCount} rears={rivals.RearCount} rubs={rivals.RubCount} carhits={rivals.RivalHitCount} slides={rivals.SlideCount} recoveries={rivals.StabilizedCount} slip={rivals.PeakSlip:F3} pushes={rivals.PushCount} peak={rivals.PeakPush:F4} sparks={fx.Sparks} smoke={fx.Smoke} sounds={fx.Heard} scuffs={fx.Scuffs} live={fx.PeakLive} player={fx.PlayerScuffs} events={fx.Events} draws={fx.Draws} banks={race.Banks} yaw={rivals.PeakYawRate:F3} yields={rivals.SafetyYields}");
            Debug.Log($"R165 DATA draws={draws} mirrors={R10Fleet.Instance.MirrorFrames} field={R164Race.FieldSize} active={rivals.Count} parked={AllParked()} end={hud.Finishers} red={hud.CountdownCues} green={hud.GreenCues} finish={hud.FinishCues} duration={deltaStart:F3} creep={creep:F4} close={rivals.FollowingCount} blocks={rivals.BlockCount} rubs={rivals.RivalRubCount} lift={rivals.LiftOffCount} sides={rivals.CourseTouchCount} contact={rivals.ContactCount} pushes={rivals.PushCount} peak={rivals.PeakPush:F3} activeCar={rivals.LastTouchDriver} loc={rivals.LastTouchStation:F1} bays={finish.ArrivalBays} light={finish.PierLight:F2} safe={rivals.ComfortProtected}");
        ok&=rivals.Count==R164Race.FieldSize-1&&hud.CountdownCues==3&&hud.GreenCues==1&&hud.FinishCues==1&&Mathf.Abs(deltaStart-3)<.1f&&creep<.1f;
        bool[] visited=new bool[R164Race.FieldSize];float prev=0;
        for(int n=1;n<=R164Race.FieldSize;n++){
            int id=hud.StandingDriver(n);
            float run=hud.StandingTime(n);
            Debug.Log($"R165 TABLE place={n} id={id} slot={(id<0?hud.Slot:rivals.ModelSlot(id))} time={run:F4} delta={hud.StandingGap(n):F4}");
            if(id< -1||id+1>=visited.Length||visited[id+1]||id==-1&&n!=hud.Position||run>=0&&run<prev-.001f)ok=false;
            else visited[id+1]=true;
            if(run>=0)prev=run;
        }
        if(rivals.Count==7)ok&=rivals.ModelSlot(5)==9&&rivals.ModelSlot(6)==10;
        if(target)ok&=draws>11000&&(output.Contains("Photo")||R10Fleet.Instance.MirrorFrames>0);
        if(park)ok&=AllParked()&&hud.Finishers==R164Race.FieldSize;
        Flush177();Debug.Log($"ROUND BENCH done={ok} stage={stage} m={m} cross={across:F2} dy={dy:F2} chimes={pass.Chimes} ticks={count} wall={now-first:F2}");
            enabled=false;if(ok&&System.Environment.GetCommandLineArgs().Contains("-return194")){R194Return.won=true;return;}Application.Quit(ok?0:4);return;
        }
        j++;
    }
}
public sealed class R194Return : MonoBehaviour {
    public static bool won;
    Keyboard keys;float deadline;
    void Update(){
        if(deadline>0&&Time.realtimeSinceStartup>deadline){
            Debug.LogError("FAIL loop timeout scene="+SceneManager.GetActiveScene().name);
            Application.Quit(21);enabled=false;
        }
    }
    System.Collections.IEnumerator Press(Key k){
        InputSystem.QueueStateEvent(keys,new KeyboardState(k));yield return null;
        InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
    }
    System.Collections.IEnumerator Start(){
        deadline=Time.realtimeSinceStartup+185;
        Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
        keys=InputSystem.AddDevice<Keyboard>();
        if(!keys.enabled)InputSystem.EnableDevice(keys);
        yield return new WaitForSecondsRealtime(.8f);
        var hall=FindObjectOfType<R147Showroom>();
        Debug.Log($"R194 RETURN start exhibits={hall.Book.cars.Length}");
        yield return Press(Key.Enter);
        while(!won)yield return null;
        Time.captureDeltaTime=0;Application.targetFrameRate=90;
        yield return new WaitForSecondsRealtime(1.2f);
        var end=R164Finish.Current;
        Debug.Log($"R194 RETURN arrived parked={end.Parked} field={R164Race.Current.Finishers} stage={R164Race.Current.CompletedStages}");
        if(System.Environment.GetCommandLineArgs().Any(a=>a.StartsWith("Tour194LoopRescue"))){
            var selected=FindObjectOfType<PlayerVehicleSwitcher>().CurrentCar;
            var body=selected.GetComponent<Rigidbody>();
            var saved=body.constraints;
            float result=R164Race.Current.Elapsed;
            end.Assist(false);
            body.velocity=body.angularVelocity=Vector3.zero;
            body.constraints=RigidbodyConstraints.FreezeAll;
            foreach(float z in new[]{R164Finish.Line+50,4030f}){
                body.position=end.Frame.TransformPoint(new Vector3(R164Finish.Centre,126.6f,z));
                body.rotation=end.Frame.rotation*Quaternion.Euler(0,160,0);
                yield return null;yield return null;
                bool early=z>4000 || !end.Replay();
                yield return new WaitForSecondsRealtime(1.35f);
                bool good=early&&!end.Parked&&!end.AutoBrake&&!end.Loading&&R164Race.Current.Finished&&
                    Mathf.Abs(R164Race.Current.Elapsed-result)<.01f&&end.Hint.Contains("Enter")&&!end.Hint.Contains("辅助");
                Debug.Log($"R194 RETURN recovery={good} z={z:F1} outside={z>4000} earlyBlocked={early} hint={end.Hint} frozen={result:F2}");
                if(!good){deadline=0;Application.Quit(23);yield break;}
            }
            body.constraints=saved;
        }
        yield return Press(Key.Enter);
        while(SceneManager.GetActiveScene().name!="NEW_R147_Showroom")yield return null;
        yield return new WaitForSecondsRealtime(.9f);
        hall=FindObjectOfType<R147Showroom>();
        bool valid=hall&&hall.Eye&&hall.Book.cars.Length==12&&!hall.Loading&&SceneManager.sceneCount==1;
        Debug.Log($"R194 RETURN showroom valid={valid} exhibits={hall.Book.cars.Length} scenes={SceneManager.sceneCount}");
        typeof(R147Showroom).GetMethod("Board",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(hall,new object[]{9,false});
        while(!SceneManager.GetSceneByName(R147Showroom.Race).isLoaded)yield return null;
        bool ignition=R148Drive.Starting;
        while(R148Drive.Starting||!R164Course.Ready||!SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded)yield return null;
        yield return new WaitForSecondsRealtime(.6f);
        var r=R164Race.Current;
        var sw=FindObjectOfType<PlayerVehicleSwitcher>();
        Debug.Log($"R194 RETURN second ignition={ignition} slot={sw.CurrentIndex} fresh={!r.Finished} completed={r.CompletedStages} stage={R164Course.PlayerStage}");
        float until=Time.realtimeSinceStartup+10;
        while((!r.Started||r.Elapsed<1.3f)&&Time.realtimeSinceStartup<until){
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));yield return null;
        }
        InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
        float v=sw.CurrentCar.GetComponent<Rigidbody>().velocity.magnitude;
        valid&=ignition&&sw.CurrentIndex==9&&r.Started&&!r.Finished&&r.CompletedStages==0&&r.CountdownCues==3&&r.GreenCues==1&&r.FinishCues==0&&r.Elapsed<10&&v>.5f&&R164Course.PlayerStage==0&&!r.Practising&&R164Course.ValidRun&&SceneManager.sceneCount==3&&!AudioListener.pause;
        Debug.Log($"R194 RETURN done={valid} slot={sw.CurrentIndex} started={r.Started} elapsed={r.Elapsed:F3} speed={v:F2} signals={r.CountdownCues}/{r.GreenCues}/{r.FinishCues} scenes={SceneManager.sceneCount} valid={R164Course.ValidRun} practice={r.Practising}");
        deadline=0;Application.Quit(valid?0:22);
    }
}
public sealed class R170BoardQA:MonoBehaviour {
  float began;
  void Update(){if(Time.realtimeSinceStartup-began>90){Debug.LogError("FAIL boarding timeout");Application.Quit(4);}}
  System.Collections.IEnumerator Start(){
    began=Time.realtimeSinceStartup;
    Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
    var args=System.Environment.GetCommandLineArgs();bool quick=args.Contains("-r170quick");
    yield return new WaitForSecondsRealtime(.45f);
    var hall=FindObjectOfType<R147Showroom>();
    typeof(R147Showroom).GetMethod("Board",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(hall,new object[]{0,quick});
    while(!SceneManager.GetSceneByName(R147Showroom.Race).isLoaded)yield return null;
    bool armed=R148Drive.Starting;
    while(R148Drive.Starting||!SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded)yield return null;
    yield return new WaitForSecondsRealtime(.5f);
    bool ok=armed!=quick&&SceneManager.GetSceneByName("Bridge_Standalone").isLoaded&&SceneManager.sceneCount==3&&R164Course.Ready&&!AudioListener.pause;
    Debug.Log($"ROUND BENCH done={ok} quick={quick} drive={armed} scenes={SceneManager.sceneCount} seconds={Time.realtimeSinceStartup-began:F3}");
    Application.Quit(ok?0:7);
  }
}
[DefaultExecutionOrder(2000)]
public sealed class R174StudioCheck:MonoBehaviour{
 bool tour;Transform coachView;Vector3 testPos;bool cab177;
 void Update(){if(hall&&hall.Eye){
   var a=hall.Book.cars[0].root;
   hall.Eye.transform.position=tour?testPos:a.TransformPoint(origin[pose]);
 }}
 R147Showroom hall;R173Gallery rt;
 string folder,label;int f,tick;bool started;int pose;
 Vector3[] origin={new Vector3(2.95f,1.23f,4.21f),new Vector3(3.56f,1.17f,1.44f),new Vector3(-1.38f,1.06f,3.07f),new Vector3(-1.18f,.52f,3.44f),new Vector3(-2.08f,.84f,1.88f),new Vector3(-1.01f,1.88f,3.61f),new Vector3(-2.08f,1.02f,-1.14f),new Vector3(-2.0f,1.29f,-1.71f),new Vector3(-2.44f,1.44f,-1.83f),new Vector3(-1.85f,.46f,1.41f),new Vector3(-1.91f,1.55f,1.28f),new Vector3(3.75f,1.56f,3.76f),new Vector3(0f,1.81f,-3.96f),new Vector3(-1.67f,1.14f,-.38f),new Vector3(-2.83f,1.28f,-3.91f),new Vector3(-1.62f,1.45f,-.63f),new Vector3(-1.62f,1.45f,-.63f),new Vector3(-.37f,1.19f,-.49f),new Vector3(2.21f,.86f,-1.86f),new Vector3(-1.12f,1.09f,-.52f),new Vector3(-1.13f,.96f,-3.20f),new Vector3(-1.25f,.33f,-3.17f),new Vector3(1.22f,.63f,-3.52f),new Vector3(-1.36f,.78f,2.89f),new Vector3(-.42f,1.055f,-.27f),new Vector3(-1.77f,.94f,1.75f)};
 Vector3[] look={new Vector3(0,.28f,0),new Vector3(0,.28f,0),new Vector3(-.71f,.69f,1.86f),new Vector3(-.05f,.43f,2.03f),new Vector3(-.81f,.62f,1.29f),new Vector3(-.15f,.75f,1.56f),new Vector3(-.89f,.72f,-.4f),new Vector3(-.83f,.59f,-.45f),new Vector3(-.85f,.66f,-.18f),new Vector3(-.89f,.35f,1.4f),new Vector3(-.52f,.92f,.31f),new Vector3(0,1.69f,0),new Vector3(-.34f,1.85f,.2f),new Vector3(-.92f,.76f,-.54f),new Vector3(0,.63f,-.82f),new Vector3(-.284f,.737f,.148f),new Vector3(-.284f,.737f,.148f),new Vector3(-.365f,.822f,.52f),new Vector3(.794f,.72f,-1.21f),new Vector3(-.36f,.775f,.166f),new Vector3(-.668f,.788f,-2.008f),new Vector3(-.7f,.246f,-2.16f),new Vector3(0,.38f,-2.00f),new Vector3(-.74f,.439f,1.94f),new Vector3(-.37f,.795f,.40f),new Vector3(-.8f,.68f,.2f)};
 float[] angle={46,50,35,39,46,43,49,56,54,46,41,61,60,37,39,43,43,61,43,47,30,33,38,37,53,42};
 string[] names={"Front","Side","Lens","Grille","Arch","Hood","Seam","Door","Entry","Wheel","Glass","Hall","Roof","Handle","Tail","Shut","Open","Pilot","Haunch","Trim","TailLens","Pipes","Apron","Corner","Cluster","Gleam"};
 void Start(){
  var args=System.Environment.GetCommandLineArgs();int k=System.Array.IndexOf(args,"-r160probe");
  folder=args[k+1];label=args[k+2];hall=FindObjectOfType<R147Showroom>();Application.targetFrameRate=60;QualitySettings.vSyncCount=0;
 }
 void LateUpdate(){
   if(!hall||!hall.Eye)return;
   if(!rt)rt=hall.GetComponent<R173Gallery>();
   var t=hall.Book.cars[0].root;
   var view=hall.Eye.transform;
   view.position=tour?testPos:t.TransformPoint(origin[pose]);view.LookAt(coachView?coachView.TransformPoint(cab177?new Vector3(-.31f,.82f,.62f):new Vector3(0,.64f,.76f)):t.TransformPoint(look[pose]));hall.Eye.fieldOfView=coachView?(cab177?67:38):angle[pose];
   if(f++>2500||!rt){Debug.LogError("FAIL Gallery timeout");Application.Quit(8);return;}
   if(rt.Frames>=8&&rt.Accumulated>4&&f>90&&!started){started=true;StartCoroutine(Shots());}
 }
 void Pic(string name){
   var image=ScreenCapture.CaptureScreenshotAsTexture();
   File.WriteAllBytes(Path.Combine(folder,label+name+".png"),image.EncodeToPNG());Destroy(image);
 }
 int Triangles(Transform t){
    int count=0;
    foreach(var m in t.GetComponentsInChildren<MeshFilter>()){
      if(!m.sharedMesh||!m.TryGetComponent<Renderer>(out var r)||!r.enabled||r.forceRenderingOff)continue;
      for(int b=0;b<m.sharedMesh.subMeshCount;b++)count+=(int)m.sharedMesh.GetIndexCount(b)/3;
    }
    return count;
 }
 System.Collections.IEnumerator Shots(){
   var eof=new WaitForEndOfFrame();
   var id=Shader.PropertyToID("_R173Area");
   yield return eof;
   var tag=Shader.GetGlobalVector(id);
   var entry=hall.Book.cars[0];var t=entry.root;
   Debug.Log($"R174 TEST front={tag} frames={rt.Frames} history={rt.Accumulated} ms={rt.TraceMs} activeTris={Triangles(t)} hall={Triangles(hall.transform)}");
   var studio=hall.GetComponent<R176Studio>();
   if(!studio||!studio.Environment||studio.Updates<1||studio.Station!=0)Debug.LogError("FAIL R176 survey missing");
   else{
     var env=studio.Environment;var screen=RenderTexture.active;
     var atlas=new Texture2D(env.width*3,env.height*2,TextureFormat.RGBA32,false,true);
     for(int face=0;face<6;face++){
       Graphics.SetRenderTarget(env,0,CubemapFace.Unknown,face);
       atlas.ReadPixels(new Rect(0,0,env.width,env.height),face%3*env.width,face/3*env.height,false);
     }
     atlas.Apply(false,false);RenderTexture.active=screen;
     var pixels=atlas.GetPixels32();
     int proxyPixels=pixels.Count(x=>x.a>8&&x.a<240);
     for(int j=0;j<pixels.Length;j++)pixels[j].a=255;
     atlas.SetPixels32(pixels);atlas.Apply(false,false);
     Debug.Log($"R177 REFLECTION mask={studio.NeighbourMask:X} submissions={studio.NeighbourDraws} pixels={proxyPixels}");
     if(studio.NeighbourMask!=4094||proxyPixels<128)Debug.LogError("FAIL R177 other exhibits");
     File.WriteAllBytes(Path.Combine(folder,label+"Survey.png"),atlas.EncodeToPNG());Destroy(atlas);
     Debug.Log($"R176 SURVEY warm={studio.Updates} submitted={studio.Submitted} bay={studio.Station}");
   }
   Pic(names[0]);
   File.WriteAllBytes(Path.Combine(folder,label+"Filtered.rgba"),rt.Mask.GetRawTextureData());
   var mask=rt.Mask.GetRawTextureData();
   int idleBegin=rt.Frames;
   yield return new WaitForSecondsRealtime(.35f);
   Debug.Log($"R174 TEST idle from={idleBegin} end={rt.Frames} history={rt.Accumulated}");
   rt.enabled=false;yield return eof;Pic("Off");
   bool gone=Shader.GetGlobalVector(id).z==0;
   rt.enabled=true;
   foreach(int k in new[]{1,2,3,4,5,6,9,10,11,12,13,14,18,20,21,22,23,25,15,7,16,19,17,24,8}){
     pose=k;
     if(k==7){var door=entry.root.gameObject.AddComponent<R148Door>();door.Rig(entry,0);door.Open(1);}
     if(k==7){
       var panel=t.GetChild(0).Find("Exhibit 0");
       var hinge=entry.root.GetComponent<R148Door>().Hinge;
       var partner=hinge.Find("Hinged Exhibit 0");
       if(!panel||!partner||panel.GetComponent<MeshFilter>().sharedMesh!=partner.GetComponent<MeshFilter>().sharedMesh||!hinge.Find(R174Seam.Label))Debug.LogError("FAIL hinge backing or near shell");
       else Debug.Log("R174 TEST shared hinge shell and key backing OK");
     }
     int prev=rt.Frames;
     for(int g=0;g<120&&(g<20||rt.Frames<prev+6);g++)yield return null;
     yield return eof;
     Debug.Log($"R174 TEST pose={names[k]} t={rt.Frames} history={rt.Accumulated} ms={rt.TraceMs:F4} visible={Triangles(t)}");
     Pic(names[k]);
     if(k==10){
         Debug.Log($"R176 REFRACT active={studio.Refracting} bay={studio.Station}");
         if(!studio.Refracting)Debug.LogError("FAIL R176 near glass");
         Shader.SetGlobalFloat("_R176GlassCopy",0);
         yield return null;yield return eof;Pic("NoRefraction");
         Shader.SetGlobalFloat("_R176GlassCopy",1);
         var hide=Shader.GetGlobalTexture("_R176Hide");
         if(!hide||hide.width!=512||hide.height!=512)Debug.LogError("FAIL R176 grain");
         Debug.Log($"R176 MATERIAL hide={hide.width}x{hide.height}");
         yield return null;yield return eof;Pic("GlassOn");
     }
   }
   var gate=entry.root.GetComponent<R148Door>();
   var pull=gate.Hinge.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x=>x.name=="812 pull lever");
   if(pull==null)Debug.LogError("FAIL lever detached during entry");
   else Debug.Log("R175 Lever follows hinge");
   gate.Open(0);gate.RestoreExhibit();yield return null;
   if(!t.GetChild(0).Find("812 pull lever")||!t.GetChild(0).Find("812 flush pocket"))Debug.LogError("FAIL handle restore");
   else Debug.Log("R175 Lever restored with pocket");
   pose=0;yield return new WaitForSecondsRealtime(.5f);bool pinned=R174Detail.ExhibitLevel(0)==0&&R174Detail.ExhibitBodyFaces>140000;
   tour=true;
   int[] data=new int[3];
   using(var log=new StreamWriter(Path.Combine(folder,label+"_tiers.csv"))){
      log.WriteLine("id,name,near,mid,far,driver");
      for(int i=0;i<12;i++){
         var root=hall.Book.cars[i].root;
         if(i>=9){
            coachView=root;
            testPos=root.TransformPoint(new Vector3(-2.95f,1.57f,3.65f));
            yield return new WaitForSecondsRealtime(.45f);yield return eof; Pic(i==9?"Coach":i==10?"Sky":"Gms");
            cab177=true;
            testPos=root.TransformPoint(hall.Book.cars[i].seat+new Vector3(0,.025f,-.045f));
            yield return new WaitForSecondsRealtime(.35f);yield return eof; Pic("Cab"+i);cab177=false;
            coachView=null;
         }
         var wh=root.GetComponentInChildren<R155Wheels>(true);
         Debug.Log($"R175 MOULD slot={i} found={wh!=null} texture={wh&&wh.SidewallReady}");
         for(int k=0;k<3;k++){
           float dz=(root.position.z>15?-1:1)*(k==0?2.3f:k==1?8f:17f);
           testPos=root.position+new Vector3(0,1.25f,dz);
           yield return new WaitForSecondsRealtime(.16f);
           yield return eof;
           if(R174Detail.ExhibitLevel(i)!=k)Debug.LogError($"FAIL detail id={i} k={k} actual={R174Detail.ExhibitLevel(i)}");
           data[k]=R174Detail.ExhibitWheelFaces(i);
           if(i>=9){
               var part=root.GetComponent<R176Coach>();
               Debug.Log($"R176 TRIM i={i} k={k} found={part!=null} active={part&&part.Showing}");
               if(part&&k==0)Debug.Log($"R177 NEAR slot={i} cabin={part.CabinFaces} visible={part.CabinShowing} panels={part.PanelCount}");
               if(!part||part.Showing!=(k==0))Debug.LogError("FAIL R176 trims "+i+"/"+k);
           }
         }
         log.WriteLine($"{i},{R147Showroom.Names[i]},{data[0]},{data[1]},{data[2]},-1");
         if(!(data[0]>data[1]&&data[1]>data[2]&&data[2]>0))Debug.LogError($"FAIL wheel budget {i} {data[0]} {data[1]} {data[2]}");
      }
   }
   testPos=t.TransformPoint(origin[0]);yield return new WaitForSecondsRealtime(.41f);
   Debug.Log($"R174 TIER showroom marks={R174Detail.ExhibitSwitches} mounted={R174Detail.ExhibitBodyFaces} pinned={pinned} idle={rt.Accumulated}");
   if(!pinned||R174Detail.ExhibitBodyFaces<=140000)Debug.LogError("FAIL close shell");
   pose=0;
   var capture=Shader.PropertyToID("_R175Capture");
   float worst=0,weight=1;int fresh=rt.Frames;
   for(int j=0;j<92;j++){
      testPos=t.TransformPoint(origin[0]+Vector3.right*(1.1f*Mathf.Sin(j*2*Mathf.PI/92)));
      yield return null; yield return eof;
      var src=Shader.GetGlobalVector(capture);
      var curr=hall.transform.InverseTransformPoint(hall.Eye.transform.position);
      worst=Mathf.Max(worst,Vector3.Distance(curr,(Vector3)src)); weight=Mathf.Min(weight,Shader.GetGlobalVector(id).z);
      if(j==22||j==72)Pic("Move"+j);
   }
   Debug.Log($"R175 WALK fresh={rt.Frames-fresh} maxeye={worst:F4} minopacity={weight:F4}");
   Debug.Log($"R176 SURVEY done={studio.Updates} submitted={studio.Submitted} bay={studio.Station} glass={studio.Refracting}");
   Debug.Log($"R177 SURVEY all={studio.AllNeighbours:X} reflected={studio.NeighbourDraws} captures={studio.Updates}");
   if(studio.AllNeighbours!=4095)Debug.LogError("FAIL R177 missing car");
   bool pass=tag.z>.8f&&gone&&mask.Count(x=>x>15)>1200&&rt.Frames>24;
   Debug.Log($"ROUND BENCH done={pass} gallery {tag} {rt.Frames} ms={rt.TraceMs} gone={gone}");
   enabled=false;Application.Quit(pass?0:6);
 }
}
// Standalone-only, opt-in render markers. Never part of the retail assembly.
public static class R181Tape {
    [System.Runtime.InteropServices.DllImport("Clock194")] static extern double SectionTime(int f,int point);
    static int tick,shift;
    public static int cut;
    static bool enabled,cycle;
    static System.IntPtr timer;
    static Camera eye;
    static int[] mode=new int[1400];
    static Pass[] passes;
    static readonly List<Renderer>[] targets=new List<Renderer>[10];
    static readonly int Wet=Shader.PropertyToID("_R11Wet"),Night=Shader.PropertyToID("_R171Night"),WetFleet=Shader.PropertyToID("_R172Road");
    static Vector4 wet,night,road;
    static int last;
    public static void Bind(Camera c,string label,System.IntPtr time){
        if(!label.Contains("Meter")&&!label.Contains("Bands"))return;
        enabled=true;timer=time;eye=c;cycle=label.Contains("Bands");
        shift=label.Contains("Spin")?5:0;
        passes=new[]{new Pass(8,249),new Pass(9,301),new Pass(10,449),new Pass(11,501)};
        for(int i=0;i<targets.Length;i++)targets[i]=new List<Renderer>();
        RenderPipelineManager.beginCameraRendering+=Install;
    }
    public static void Frame(int f){
        if(!enabled)return;
        tick=f;
        if(!cycle)return;
        if(f==226){
            foreach(var a in UnityEngine.Object.FindObjectsOfType<MeshRenderer>()){
                if(!a||a.forceRenderingOff||!a.sharedMaterial||!a.sharedMaterial.shader)continue;
                string n=a.sharedMaterial.shader.name;
                int k=n=="VRRacing/R170/Water spray"?5:n=="VRRacing/NewR08/LaminatedWindshield"?1:n=="VRRacing/R171/Scattering"?6:n=="VRRacing/R11/Rain"?7:n=="VRRacing/NewR10/Cluster"?8:0;
                if(k>0)targets[k].Add(a);
            }
            Debug.Log($"R181 targets spray={targets[5].Count} screen={targets[1].Count} glow={targets[6].Count} rain={targets[7].Count} panel={targets[8].Count}");
        }
        // Ten consecutive frames form a stratum. The order rotates each block.
        cut=f<320||f>=1310||f==425||f==840?0:((f%10)*3+(f/10)*7+shift)%10;
        mode[f]=cut;
        if(cut==last)return;
        foreach(var r in targets[last])if(r)r.forceRenderingOff=false;
        foreach(var r in targets[cut])if(r)r.forceRenderingOff=true;
        last=cut;
    }
    static void Install(ScriptableRenderContext ctx,Camera cam){
        if(cam!=eye||tick<1)return;
        var rdr=cam.GetUniversalAdditionalCameraData().scriptableRenderer;
        foreach(var pass in passes)rdr.EnqueuePass(pass);
    }
    public static void Mark(ScriptableRenderContext ctx,int id){
        if(!enabled||tick<1)return;
        var cmd=CommandBufferPool.Get();
        cmd.IssuePluginEvent(timer,65536+tick*32+id);
        ctx.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
    }
    class Pass:ScriptableRenderPass{
        int id;
        public Pass(int n,int point){id=n;renderPassEvent=(RenderPassEvent)point;}
        public override void Execute(ScriptableRenderContext ctx,ref RenderingData data){
            var cmd=CommandBufferPool.Get();
            if((id==8||id==9)&&cut>=2&&cut<=4){
                if(id==8){wet=Shader.GetGlobalVector(Wet);night=Shader.GetGlobalVector(Night);road=Shader.GetGlobalVector(WetFleet);}
                if(cut==2){var a=wet;if(id==8)a.y=0;cmd.SetGlobalVector(Wet,a);}
                if(cut==3){var a=night;if(id==8)a.z=0;cmd.SetGlobalVector(Night,a);}
                if(cut==4)cmd.SetGlobalVector(WetFleet,id==8?Vector4.zero:road);
            }
            cmd.IssuePluginEvent(timer,65536+tick*32+id);
            ctx.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }
    }
    public static void Save(string folder,string label){
        if(!enabled)return;
        RenderPipelineManager.beginCameraRendering-=Install;
        using(var f=new StreamWriter(Path.Combine(folder,label+"_gpu.csv"))){
            f.WriteLine("frame,cut,mirror0,mirror1,paint0,paint1,wake0,wake1,fleet0,fleet1,opaque0,opaque1,transparent0,transparent1");
            for(int i=2;i<=1310;i++){
                f.Write(i+","+mode[i]);
                for(int j=0;j<12;j++)f.Write(","+SectionTime(i,j).ToString("F7",CultureInfo.InvariantCulture));
                f.WriteLine();
            }
        }
    }
}

[DefaultExecutionOrder(-31000)]
public class R183Keys : MonoBehaviour{
 int slot; string label,path;
 Keyboard keyboard;StreamWriter csv;string test;int tick,age=-1,maxrate;float peak;bool done;
 PG.CarController driver;R13Cockpit panel183;Rigidbody body;KeyboardDriverInput input;UvcpDriverAdapter adapter;DriverInputRouter route;R168Drift model;
 void Start(){
  var args=System.Environment.GetCommandLineArgs();int a=System.Array.IndexOf(args,"-r160probe");
  path=args[a+1];label=args[a+2];test=label.Split('_')[1];
  slot=int.Parse(args[System.Array.IndexOf(args,"-r167car")+1]);
  maxrate=test.EndsWith("60")?60:test.EndsWith("144")?144:test.EndsWith("90")?90:120;
  Time.captureDeltaTime=1f/maxrate;
  QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
  InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
  keyboard=InputSystem.AddDevice<Keyboard>();
  if(!keyboard.enabled)InputSystem.EnableDevice(keyboard);
  csv=new StreamWriter(Path.Combine(path,label+".csv"));
  csv.WriteLine("tick,age,speed,req,held,adapter,gas,hb,steer,angle,yaw,grip,entry,catch,trans,active,settling,target,impact,weight,axle,comfort,rack,wheel,voices,smoke,marks,actualYaw,heading,travel,roll,pitch,time,fixed");
  csv.AutoFlush=false;Application.runInBackground=true;
 }
 void Update(){
  if(done)return;
  if(++tick>maxrate*17){Debug.LogError("KEYS TIMEOUT "+tick+" "+age+" "+(body?body.velocity.magnitude:0));Stop(44);return;}
  if(!driver){
   var sw=FindObjectOfType<PlayerVehicleSwitcher>();if(!sw||!sw.CurrentCar)return;
   driver=sw.CurrentCar;body=driver.GetComponent<Rigidbody>();
   input=driver.GetComponent<KeyboardDriverInput>();adapter=driver.GetComponent<UvcpDriverAdapter>();route=driver.GetComponent<DriverInputRouter>();
   route.Mode=DriverInputRouter.SourceMode.Keyboard;
  }
  if(!model)model=driver.GetComponent<R168Drift>();
  if(tick==50&&R161Flight.Current){
    int before=R161Flight.Current.Mode;
    R161Flight.Current.Choose(test.Contains("Raw")?0:test.Contains("Deck")?2:1,false);
    if(test.Contains("Safe"))typeof(R164Race).GetField("simulate",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(R164Race.Current,true);
    Debug.Log($"KEYS RIDE modeBefore={before} mode={R161Flight.Current.Mode} protect={R164Race.Current.ContactProtected} xr={UnityEngine.XR.XRSettings.isDeviceActive}");
  }
  if(test.Contains("Fast187")&&age<0&&body.velocity.magnitude*3.6f>=48f&&R164Race.Current&&R164Race.Current.Started){
      body.velocity=driver.transform.forward*38f;Debug.Log("R187 simulated 136.8 km/h start");
  }
  if(age<0&&body.velocity.magnitude*3.6f>=48f&&R164Race.Current&&R164Race.Current.Started)age=0;
  else if(age>=0)age++;
  float a=age/(float)maxrate;
  var keys=new KeyboardState();if(tick>20)keys.Set(Key.W,true);
  if(age>=0){
    bool late=test.StartsWith("Late");bool buffered=test.StartsWith("Early")||late;bool power=test.StartsWith("Power");bool longTurn=test.StartsWith("Sweep");
    bool flick=test.StartsWith("Flick")||longTurn;
    bool coast=test.StartsWith("Lift");
    bool shortTap=test.StartsWith("Tap")||buffered;
    if(!test.StartsWith("Base")&&a<(shortTap?.05f:power?.2f:longTurn?1.03f:flick?.85f:.45f))keys.Set(Key.Space,true);
    if(test.StartsWith("Brake")&&a<.26f)keys.Set(Key.S,true);
    if(coast&&a>=.15f)keys.Set(Key.W,false);
    if((!buffered||a>=(late?.24f:.10f))&&a<(buffered||power?.55f:.45f))keys.Set(Key.D,true);
    else if(a>=(buffered||power?.55f:.45f)&&a<(longTurn?1.03f:flick?.85f:buffered||power?.75f:.65f))keys.Set(Key.A,true);
  }
  if(age>=0&&(test.StartsWith("Release")||test.StartsWith("Opposite"))){
    keys=new KeyboardState(Key.W);
    if(a<.18f)keys.Set(Key.D,true);
    if(a>=.18f&&a<.25f){
      keys.Set(Key.Space,true);
      if(test.StartsWith("Opposite")){keys.Set(Key.A,true);keys.Set(Key.D,true);}
    }
  }
  keyboard.MakeCurrent(); InputSystem.QueueStateEvent(keyboard,keys); InputSystem.Update();
  if(tick==120)Debug.Log($"KEYS CHECK same={Keyboard.current==keyboard} dev={keyboard.enabled} down={keyboard.wKey.isPressed} state={keyboard.wKey.ReadValue()}");
 }
 void LateUpdate(){
  if(done||!driver||!model)return;
  var v=driver.transform.InverseTransformDirection(body.velocity);
  float angle=Mathf.Atan2(v.x,Mathf.Max(1,v.z))*Mathf.Rad2Deg;
  float speed=body.velocity.magnitude*3.6f;
  bool active=ReferenceEquals(driver.CarControl,adapter);
  var direction=adapter.LastInput;
  if(tick==120)Debug.Log($"KEYS ROUTE same={Keyboard.current==keyboard} down={Keyboard.current?.wKey.isPressed} adapter={adapter.enabled} throttle={direction.Throttle} drive={R148Drive.Starting}");
  if(age>=0&&age<=maxrate)peak=Mathf.Max(peak,Mathf.Abs(angle));
  var impact=R166Impact.Current;var fx=R169Effects.Current;
  if(!panel183&&tick>25&&R10Fleet.Instance)panel183=R10Fleet.Instance.GetComponent<R13Cockpit>();
  csv.WriteLine(System.FormattableString.Invariant($"{tick},{age},{speed:F3},{input.TurnRequest:F2},{input.DriftHeld},{active},{direction.Throttle:F1},{direction.Handbrake},{direction.Steer:F5},{angle:F3},{model.YawDeg:F3},{model.GripRear:F4},{model.Entries},{model.Catches},{model.Transfers},{model.Active},{model.Settling},{model.TargetDeg:F3},{(impact?impact.PlayerDents:0)},{model.WeightShift:F4},{model.AxleTransfer:F4},{model.ComfortLimited},{(fx?fx.RackWeight:1):F4},{(panel183?panel183.CounterDegrees:0):F3},{(fx?fx.Voices:0)},{(fx?fx.Puffs:0)},{(fx?fx.Segments:0)},{Vector3.Dot(body.angularVelocity,driver.transform.up)*Mathf.Rad2Deg:F3},{driver.transform.eulerAngles.y:F4},{Mathf.Atan2(body.velocity.x,body.velocity.z)*Mathf.Rad2Deg:F4},{Mathf.DeltaAngle(0,driver.transform.eulerAngles.z):F4},{Mathf.DeltaAngle(0,driver.transform.eulerAngles.x):F4},{Time.time:F5},{Time.fixedTime:F5}"));
  if(age>=maxrate*1.05f){
    Debug.Log($"KEYS DONE {test} slot={model.Slot} driver={active} source={route.ActiveSourceName} entries={model.Entries} catches={model.Catches} transfers={model.Transfers} peak={peak:F3} speed={speed:F2} previous={model.RestoreSeconds:F3}");
    Stop(active&&route.ActiveSourceName=="Keyboard"&&model.Slot==slot?0:43);
  }
 }
 void Stop(int code){
  done=true;csv.Dispose();InputSystem.RemoveDevice(keyboard);Debug.Log($"ROUND BENCH done={code==0} keys");Application.Quit(code);
 }
}
#endif
