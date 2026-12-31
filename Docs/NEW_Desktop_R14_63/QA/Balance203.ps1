# NEW RC1. Compare the production sand / circuit AI with the R14.62 formulas
# in the same process. Includes Grid201 contact & snapshot regression guards.
# pwsh -NoProfile -File Balance203.ps1 -Runtime <project runtime folder>
# Convert output using ConvertFrom-Csv -Delimiter ' '. Synthetic motion only.
# Matrix covers 4, 6, 8 cars, 30/144 Hz, wet/dry, protection, steering, tiers,
# plus a smaller 8-car sweep at 89/91/94/97/103/107 percent reference speed.
# Placement is computed by the same sort / knockout rules across all speeds.
param([string]$Runtime=(Join-Path $PSScriptRoot '../../../Assets/NEW_R10/Runtime'))
$ErrorActionPreference='Stop'
$p=Join-Path $PSScriptRoot 'R199SandRace.cs'
if(!(Test-Path $p)){$p=Join-Path $Runtime 'R199SandRace.cs'}
$s=[IO.File]::ReadAllText($p).Replace("`r","")
$circuit=if(Test-Path (Join-Path $Runtime 'R200Circuit.cs')){$Runtime}else{Join-Path $PSScriptRoot '../Circuit/Assets/NEW_R10/Runtime'}
$d=[IO.File]::ReadAllText((Join-Path $circuit 'R198Desert.cs'))
$ring=[IO.File]::ReadAllText((Join-Path $circuit 'R200Circuit.cs'))
$ring=$ring.Substring($ring.IndexOf('namespace VRRacing.Desktop'))
$limits=($d.Split("`n") | Where-Object {$_ -match 'static float Speed\('}) -replace 'static float Speed','internal static float Speed'
$core=$s.Substring(0,$s.IndexOf('        internal static void Create('))
$fn=$s.Substring($s.IndexOf('            state=resume??'),$s.IndexOf('                var go=new GameObject')-$s.IndexOf('            state=resume??'))
$simulation=$s.Substring($s.IndexOf('        public static bool Resolve('),$s.IndexOf('        static Vector3 Asphalt')-$s.IndexOf('        public static bool Resolve('))
$grip=[IO.File]::ReadAllText((Join-Path $Runtime 'R167Grip.cs'))
$impulse=$grip.Substring($grip.IndexOf('        internal static void ResolveImpulse('),$grip.IndexOf('        public static void Contact(')-$grip.IndexOf('        internal static void ResolveImpulse('))
$mock=@"
namespace UnityEngine {
 public class Transform{public Vector3 position; }
 public enum ForceMode{VelocityChange}
 public class Rigidbody : MonoBehaviour{ public float mass=1400;public bool isKinematic; public Vector3 delta;
 public void AddForce(Vector3 dv,ForceMode mode){delta=delta+dv;} }
 public static class Time{public static float fixedDeltaTime=.02f,timeScale=1;}
}
namespace UnityEngine.XR { public static class XRSettings{public static bool isDeviceActive;} }
namespace PG { public class CarController : MonoBehaviour{public bool isActiveAndEnabled=true,FlightHold=false;} }
namespace VRRacing.Desktop {
 public class R164Race:MonoBehaviour {
 public static R164Race Current=new R164Race();
 public bool Started=true,ContactProtected;
 }
 public static class R199Resume{public static bool Pending;}
 public static class R167Grip{
   public static void Contact(PG.CarController a,float b,float c,int d){}
 $impulse
 }
 public static class R166Impact{public static void Emit(int i,Vector3 p,Vector3 axis,float e,int kind,bool player,int j){}}
}
namespace UnityEngine {
 public class MonoBehaviour { public static implicit operator bool(MonoBehaviour v)=>v!=null; }
 public class DisallowMultipleComponent:Attribute {}
 public enum RuntimeInitializeLoadType { SubsystemRegistration }
 public class RuntimeInitializeOnLoadMethod:Attribute { public RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType t){} }
 public struct Vector3 {
  public static Vector3 up=>new Vector3(0,1,0);
  public static Vector3 Cross(Vector3 a,Vector3 b)=>new Vector3(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);
  public static Vector3 operator*(Vector3 a,float k)=>new Vector3(a.x*k,a.y*k,a.z*k);
  public float x,y,z;
  public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
  public static Vector3 zero=>new Vector3();
  public static Vector3 operator+(Vector3 a,Vector3 b)=>new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);
  public static Vector3 operator-(Vector3 a,Vector3 b)=>new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);
  static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
  public static float Angle(Vector3 a,Vector3 b)=>MathF.Acos(Math.Clamp(Dot(a,b)/MathF.Sqrt(Dot(a,a)*Dot(b,b)),-1,1))/Mathf.Deg2Rad;
 }
 public struct Vector2 { public Vector2(float x,float y){} }
 public class Mesh {}
 public class MeshRenderer {}
 public static class JsonUtility {
  static System.Text.Json.JsonSerializerOptions opts=new System.Text.Json.JsonSerializerOptions{IncludeFields=true};
  public static string ToJson(object v)=>System.Text.Json.JsonSerializer.Serialize(v,opts);
  public static T FromJson<T>(string s) {
   try{return System.Text.Json.JsonSerializer.Deserialize<T>(s,opts);}catch{throw new ArgumentException();}
  }
 }
 public static class Mathf{
  public const float Deg2Rad=PI/180;
  public static float Cos(float f)=>MathF.Cos(f);
  public static float Floor(float f)=>MathF.Floor(f);
  public static int FloorToInt(float f)=>(int)MathF.Floor(f);
  public static int RoundToInt(float f)=>(int)MathF.Round(f);
  public static int Clamp(int f,int a,int b)=>Math.Clamp(f,a,b);
  public static float Abs(float v)=>MathF.Abs(v);
  public static float Min(float a,float b)=>MathF.Min(a,b);
  public static float Max(float a,float b)=>MathF.Max(a,b);
  public static float Sign(float v)=>v>=0?1:-1;
  public static float Sqrt(float v)=>MathF.Sqrt(v);
  public static float Sin(float v)=>MathF.Sin(v);
  public static float Clamp(float v,float l,float r)=>Math.Clamp(v,l,r);
  public static float Clamp01(float v)=>Math.Clamp(v,0,1);
  public static float MoveTowards(float from,float to,float step)=>from+Math.Clamp(to-from,-step,step);
  public static float InverseLerp(float a,float b,float t)=>Math.Clamp((t-a)/(b-a),0,1);public static float Lerp(float a,float b,float t)=>a+(b-a)*t;
  public static float Repeat(float a,float b)=>a-MathF.Floor(a/b)*b;
  public const float PI=MathF.PI;
 }
}
namespace UnityEngine.Rendering { public class Mock {} }
namespace VRRacing.Desktop {
 public static class R198Desert { public static bool Active=true;public const float StartAt=1240,FinishAt=6440;
 $limits
 }
 public class R163Models:UnityEngine.MonoBehaviour{
  public Transform transform=new Transform();public int Slot;public float HalfLength=2.38f,HalfWidth=1.06f;public UnityEngine.Vector3 position=>default;public float Radius=>.35f;
 }
 public static class R195Session { public static bool Blocked;public static int Difficulty; }
 public static class R196Practice {public static bool Completed;}
 public static class R200Event {
  public static int Kind,Laps;
  public static bool Circuit=>Kind==1;
  public static float EndAt=>Circuit?1240+Laps*1700:6440;
 }
 public static class R164Course {public static bool Relocated;public static Vector3 Right(float s)=>new Vector3(1,0,0);
  static float[] limits=new float[3446];
  static R164Course(){R200Circuit.Populate(new Vector3[3446],limits,new float[3446]);}
  public static float SpeedLimit(float s)=>R200Event.Circuit?limits[Mathf.Clamp((int)MathF.Round(s*.5f),612,3444)]:D.Speed(s-D.StartAt);
 }
 public static class R170Weather { public static float Wet; }
 public static class R198Drivers { public static int Style(int k)=>k==0||k==3||k==5?2:k==1||k==4||k==6?1:0; }
}
"@
$qa=@'
        public static float ReferenceSpeed=1f;
        static Vector3 Asphalt(float m,float lane)=>new Vector3(lane,0,m);
        void Grid(){
            driver=new PG.CarController();chassis=new Rigidbody();
            for(int i=0;i<count-1;i++)models[i]=new R163Models();

'@+"`n"+$fn+"`n"+@'
            }
            resume=null;
            Sort(Start);
        }
        static R199SandRace ForceGrid(bool xr,int mode){
            Select(4);
            R200Event.Kind=1;R200Event.Laps=2;
            var r=current=new R199SandRace();
            r.Grid();r.protectedView=xr;r.level=mode;
            r.player=Start+1697;r.side=1.5f;r.velocity=35;r.state.elapsed=50;
            var a=r.state.rivals[0];a.lane=1.5f;a.station=Start+2.2f;a.speed=29;
            return r;
        }
        public static void Trials(){
            foreach(float timestep in new[]{.01f,.02f,.033333f}){
                Time.fixedDeltaTime=timestep;
                for(int mode=0;mode<3;mode++)foreach(bool xr in new[]{true,false}){
                    for(int test=0;test<18;test++){
                        var r=ForceGrid(xr,mode);
                        var a=r.state.rivals[0];
                        if(test==1){a.station=Start+1698;a.lane=3.96f;r.lateralVelocity=3;}
                        if(test==2)a.outPlace=4;
                        if(test==3)a.finish=1;
                        if(test==4)r.playerLock=60;
                        if(test==5)r.velocity=22;
                        S.Blocked=test==6;
                        P.Completed=test==7;
                        C.Relocated=test==8;
                        r.driver.FlightHold=test==9;
                        UnityEngine.XR.XRSettings.isDeviceActive=test==10;
                        r.chassis.isKinematic=test==11;
                        R199Resume.Pending=test==12;
                        Time.timeScale=test==13?0:1;
                        if(test==14)r.side=a.lane=7.5f;
                        if(test==15)r.velocity=1;
                        if(test==16){
                            a.station=Start+1698;a.lane=3.96f;r.lateralVelocity=3;
                            var third=r.state.rivals[2];third.lane=-1.5f;third.station=r.player;
                        }
                        r.Advance(50.001f,true);
                        if(test==17)R164Race.Current.ContactProtected=true;
                        for(int k=0;k<22;k++)r.FixedUpdate();
                        S.Blocked=P.Completed=C.Relocated=UnityEngine.XR.XRSettings.isDeviceActive=R199Resume.Pending=R164Race.Current.ContactProtected=false;Time.timeScale=1;
                        bool expect=!xr&&mode>0&&test<2;
                        if((PlayerHits==1)!=expect)throw new Exception($"pulse test {test} {xr} {mode}");
                        var impulse=r.chassis.delta;
                        if(Math.Abs(impulse.y)>.0001f||Math.Abs(impulse.x+impulse.z+PeakPush)>.0001f
                            ||PeakPush>(mode==1?.48f:.86f))throw new Exception("velocity change");
                        if(expect&&((test==1?impulse.x:impulse.z)>=0))throw new Exception("pulse sign");
                    }
                    // XR activated after the first impulse increment cancels all
                    // remaining increments. Unprotecting cannot resurrect it.
                    var toggle=ForceGrid(xr,mode);
                    toggle.Advance(50.001f,true);toggle.FixedUpdate();
                    float partial=toggle.chassis.delta.z;
                    UnityEngine.XR.XRSettings.isDeviceActive=true;toggle.FixedUpdate();
                    UnityEngine.XR.XRSettings.isDeviceActive=false;
                    for(int k=0;k<22;k++)toggle.FixedUpdate();
                    if(partial!=toggle.chassis.delta.z)throw new Exception("cancelled pulse");
                    var g=ForceGrid(xr,mode);
                    var b=g.state.rivals[1];
                    b.station=g.player;b.lane=g.side;b.speed=36;
                    g.Advance(50.001f,false);
                    if((RivalHits==1)!=(mode>0)||PlayerHits!=0)throw new Exception("AI response");
                    for(int n=0;n<150;n++)g.Advance(g.state.elapsed+.01f,false);
                    if(mode>0&&Returns<2)throw new Exception("recovery");
                }
            }
        }
        public static string CheckGrid(int kind,int laps,int field,int diff,float rain,bool xr,float dt,bool weaving){
            R200Event.Kind=kind;
            R200Event.Laps=laps;
            Select(field);
            S.Difficulty=diff;R170Weather.Wet=rain;
            var race=current=new R199SandRace();
            race.Grid();race.protectedView=xr;race.level=(field/2+diff+(weaving?1:0))%3;race.playerLock=2;
            float nearest=100,front=100,lateral=100,smallest=100;
            int overlaps=0,playerOverlaps=0;
            float speed=0,m=Start;
            bool restored=false;
            int step=0,previousGate=0;
            for(;step<360/dt&&m<End&&!PlayerOut;step++){
                speed=Mathf.MoveTowards(speed,C.SpeedLimit(m)*ReferenceSpeed*(1-rain*.12f),dt*7);
                race.player=m=Mathf.Min(End,m+speed*dt);
                float oldSide=race.side;
                race.side=weaving?Mathf.Sin((m-Start)*.013f)*5:0;
                race.velocity=speed;
                race.lateralVelocity=(race.side-oldSide)/dt;
                Time.fixedDeltaTime=dt;
                race.FixedUpdate();
                race.Advance(race.state.elapsed+dt,true);
                race.Sort(m);
                if(GateIndex<previousGate||GateIndex>previousGate+1)throw new Exception("gate order");
                previousGate=GateIndex;
                if(!PlayerOut&&(!restored&&m>Start+210||Knockout&&GateIndex>0&&step%121==0)){
                    string blob=Snapshot();
                    if(!Restore(blob))throw new Exception("snapshot");
                    var sav=current=new R199SandRace();sav.Grid();sav.protectedView=xr;
                    if(Snapshot()!=blob||Restore("invalid")||Restore("{}"))throw new Exception("replay");
                    R200Event.Kind=kind==3?2:3;
                    if(Restore(blob))throw new Exception("wrong race restored");
                    R200Event.Kind=kind;
                    if(kind==0){
                        var legacy=JsonUtility.FromJson<State>(blob);legacy.version=1;
                        if(!Restore(JsonUtility.ToJson(legacy)))throw new Exception("legacy");
                    }
                    if(Knockout&&GateIndex>0){
                        var bad=JsonUtility.FromJson<State>(blob);bad.gates=0;
                        if(Restore(JsonUtility.ToJson(bad)))throw new Exception("inconsistent cut");
                    }
                    resume=null;
                    sav.velocity=speed;sav.side=race.side;sav.Sort(m);
                    if(sav.place!=race.place||sav.state.gates!=race.state.gates)throw new Exception("rank");
                    sav.level=race.level;sav.playerLock=race.state.elapsed+1;
                    sav.rivalHits=race.rivalHits;sav.playerHits=race.playerHits;
                    sav.attacks=race.attacks;sav.defenses=race.defenses;sav.returns=race.returns;sav.peakPush=race.peakPush;
                    race=sav;restored=true;
                }
                for(int i=0;i<field-1;i++){
                    Pilot a=race.state.rivals[i];
                    if(a.finish>=0||a.outPlace!=0)continue;
                    if(!(Mathf.Abs(a.lane)<8.25f&&a.speed>=0&&a.speed<80))throw new Exception("lane");
                    float dx=Mathf.Abs(Gap(a.station-m)),dy=Mathf.Abs(a.lane-race.side);
                    if(dx<5&&dy<2.35f)playerOverlaps++;
                    smallest=Mathf.Min(smallest,Mathf.Sqrt(dx*dx+dy*dy));
                    for(int j=0;j<i;j++){
                        Pilot b=race.state.rivals[j];if(b.finish>=0||b.outPlace!=0)continue;
                        float u=Mathf.Abs(Gap(a.station-b.station)),v=Mathf.Abs(a.lane-b.lane);
                        nearest=Mathf.Min(nearest,Mathf.Sqrt(u*u+v*v));
                        if(u<5&&v<2.35f)overlaps++;
                        if(v<2.35f)front=Mathf.Min(front,u);
                        if(u<5)lateral=Mathf.Min(lateral,v);
                    }
                }
            }
            if(!PlayerOut){
                if(m!=End)throw new Exception("player timeout");
                race.crossed=race.state.elapsed;
            }
            race.Sort(m);
            int rank=Rank;
            for(int i=0;i<240&&Finishers<field;i++)Resolve();
            if(!restored||Finishers!=field||Rank!=rank||DriverAt(rank)!=-1)throw new Exception("standings");
            var ids=new System.Collections.Generic.HashSet<int>();
            float prior=0,priorCut=999999;
            for(int i=1;i<=count;i++){
                int id=DriverAt(i);float t=FinishTime(id);
                if(!ids.Add(id))throw new Exception("repeat id");
                if(Knockout&&i>2){
                    if(!Eliminated(id)||CutAt(id)>=priorCut||t>=0)throw new Exception("cut order");
                    priorCut=CutAt(id);
                }else{
                    if(Eliminated(id)||t<prior||t<=0)throw new Exception("finish order");
                    prior=t;
                }
            }
            if(Knockout&&(Remaining!=2||GateIndex!=field-2||PlayerOut!=(rank>2)))throw new Exception("survivors");
            if(Chase&&ChaseWon!=(FinishTime(-1)<=FinishTime(Target)))throw new Exception("quarry");
            if(overlaps+playerOverlaps>0)throw new Exception("clearance");
            if((xr||race.level==0)&&PlayerHits!=0)throw new Exception("protected player");
            if(PeakPush>(race.level==1?.48f:.86f))throw new Exception("impulse cap");
            return $"{DriverAt(1)} {kind} {laps} {field} {diff} {rain} {xr} {dt} {weaving} {Rank} {Passes} {nearest:F2} {front:F2} {lateral:F2} {smallest:F2} {overlaps} {prior:F3} {GateIndex} {PlayerOut} {ChaseWon} {race.level} {Attacks} {Defenses} {RivalHits} {PlayerHits} {Returns} {PeakPush:F3} {playerOverlaps}";
        }
    }
}
'@
$script=$core+$simulation+$qa+$mock+$ring
$old=$script.Replace('S.Difficulty==0?.910f:S.Difficulty==2?1.040f:.992f','S.Difficulty==0?.905f:S.Difficulty==2?1.071f:1')
$old=$old.Replace('(tier-(R200Event.Circuit?.011f:0))','tier').Replace('int setup=(3*i+2*R200Event.Kind+1)%7-3;','int setup=i%3-1;')
$old=$old.Replace('(style==2?.005f:style==1?.002f:-.009f)+.008f*setup','(style==2?.009f:style==1?.004f:-.015f)+.007f*setup')
$old=$old.Replace('desired*=scale*(1+ability+pace);','desired*=scale*(1.014f+ability+pace);')
if($script -eq $old -or $old.Contains('tier-(') -or $old.Contains('3*i+2*R200Event.Kind') -or $old.Contains('.008f*setup') -or $old.Contains('1+ability+pace')){throw "Baseline patch mismatch"}
'version pace winner kind laps cars difficulty wet XR step weave rank passes aiDistance aiFront aiSide playerDistance overlaps last gates out won level attacks defenses rivalHits playerHits returns peakPush playerOverlaps'
foreach($version in 'RC1','R14.62'){
    $code=if($version -eq 'RC1'){$script}else{$old.Replace('VRRacing.Desktop','VRRacing.Prior').Replace('UnityEngine','PriorEngine').Replace('PG.','PriorPG.').Replace('namespace PG ','namespace PriorPG ')}
    Add-Type -TypeDefinition $code -CompilerOptions '/nowarn:0649,0169,0414'
    $sim=if($version -eq 'RC1'){[VRRacing.Desktop.R199SandRace]}else{[VRRacing.Prior.R199SandRace]}
    $sim::Trials()
    foreach($pace in 100,89,91,94,97,103,107){
        $sim::ReferenceSpeed=$pace*.01
        $fields=if($pace -eq 100){4,6,8}else{8}
        $steps=if($pace -eq 100){(1/30),(1/144)}else{1/60}
        foreach($kind in 0,1,2,3){$laps=if($kind -eq 1){@(2,3)}else{0}
        foreach($n in $laps){foreach($field in $fields){foreach($difficulty in 0,1,2){foreach($rain in 0,.75){foreach($xr in $false,$true){foreach($step in $steps){foreach($weave in $false,$true){
          $row=$sim::CheckGrid($kind,$n,$field,$difficulty,$rain,$xr,$step,$weave)
          "$version $pace $row"
        }}}}}}}}
    }
}
