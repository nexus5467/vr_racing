# NEW R14.60. In-memory production driver rules and circuit generator with simulated controls.
param([string]$Runtime=(Join-Path $PSScriptRoot '../../../Assets/NEW_R10/Runtime'))
$ErrorActionPreference='Stop'
$s=[IO.File]::ReadAllText((Join-Path $Runtime 'R199SandRace.cs')).Replace("`r","")
$circuit=if(Test-Path (Join-Path $Runtime 'R200Circuit.cs')){$Runtime}else{Join-Path $PSScriptRoot '../Circuit/Assets/NEW_R10/Runtime'}
$d=[IO.File]::ReadAllText((Join-Path $circuit 'R198Desert.cs'))
$ring=[IO.File]::ReadAllText((Join-Path $circuit 'R200Circuit.cs'))
$ring=$ring.Substring($ring.IndexOf('namespace VRRacing.Desktop'))
$limits=($d.Split("`n") | Where-Object {$_ -match 'static float Speed\('}) -replace 'static float Speed','internal static float Speed'
$core=$s.Substring(0,$s.IndexOf('        internal static void Create('))
$fn=$s.Substring($s.IndexOf('            state=resume??'),$s.IndexOf('                var go=new GameObject')-$s.IndexOf('            state=resume??'))
$simulation=$s.Substring($s.IndexOf('        public static bool Resolve('),$s.IndexOf('        static Vector3 Asphalt')-$s.IndexOf('        public static bool Resolve('))
$mock=@"
namespace UnityEngine {
 public class MonoBehaviour { public static implicit operator bool(MonoBehaviour v)=>v!=null; }
 public class DisallowMultipleComponent:Attribute {}
 public enum RuntimeInitializeLoadType { SubsystemRegistration }
 public class RuntimeInitializeOnLoadMethod:Attribute { public RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType t){} }
 public struct Vector3 {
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
  public static float Lerp(float a,float b,float t)=>a+(b-a)*t;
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
  public R163Models transform=>this;public UnityEngine.Vector3 position=>default;public float Radius=>.35f;
 }
 public static class R195Session { public static int Difficulty; }
 public static class R196Practice {}
 public static class R200Event {
  public static int Kind,Laps;
  public static bool Circuit=>Kind==1;
  public static float EndAt=>Circuit?1240+Laps*1700:6440;
 }
 public static class R164Course {
  static float[] limits=new float[3446];
  static R164Course(){R200Circuit.Populate(new Vector3[3446],limits,new float[3446]);}
  public static float SpeedLimit(float s)=>R200Event.Circuit?limits[Mathf.Clamp((int)MathF.Round(s*.5f),612,3444)]:D.Speed(s-D.StartAt);
 }
 public static class R170Weather { public static float Wet; }
 public static class R198Drivers { public static int Style(int k)=>k==0||k==3||k==5?2:k==1||k==4||k==6?1:0; }
}
"@
$qa=@'
        void Grid(){
'@+"`n"+$fn+"`n"+@'
            }
            resume=null;
            Sort(Start);
        }
        public static string CheckGrid(int kind,int laps,int field,int diff,float rain,bool xr,float dt,bool weaving){
            R200Event.Kind=kind;
            R200Event.Laps=laps;
            Select(field);
            S.Difficulty=diff;R170Weather.Wet=rain;
            var race=current=new R199SandRace();
            race.Grid();race.protectedView=xr;
            float nearest=100,front=100,lateral=100,smallest=100;
            int overlaps=0;
            float speed=0,m=Start;
            bool restored=false;
            int step=0,previousGate=0;
            for(;step<360/dt&&m<End&&!PlayerOut;step++){
                speed=Mathf.MoveTowards(speed,C.SpeedLimit(m)*(1-rain*.12f),dt*7);
                race.player=m=Mathf.Min(End,m+speed*dt);
                race.side=weaving?Mathf.Sin((m-Start)*.013f)*5:0;
                race.velocity=speed;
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
                    race=sav;restored=true;
                }
                for(int i=0;i<field-1;i++){
                    Pilot a=race.state.rivals[i];
                    if(a.finish>=0||a.outPlace!=0)continue;
                    if(!(Mathf.Abs(a.lane)<8.25f&&a.speed>=0&&a.speed<80))throw new Exception("lane");
                    float dx=Mathf.Abs(Gap(a.station-m)),dy=Mathf.Abs(a.lane-race.side);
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
            return $"{kind} {laps} {field} {diff} {rain} {xr} {dt} {weaving} {Rank} {Passes} {nearest:F2} {front:F2} {lateral:F2} {smallest:F2} {overlaps} {prior:F3} {GateIndex} {PlayerOut} {ChaseWon}";
        }
    }
}
'@
$script=$core+$simulation+$qa+$mock+$ring
Add-Type -TypeDefinition $script -CompilerOptions '/nowarn:0649,0169,0414'
'kind laps cars difficulty wet XR step weave rank passes aiDistance aiFront aiSide playerDistance overlaps last gates out won'
foreach($kind in 0,1,2,3){$laps=if($kind -eq 1){@(2,3)}else{0}
foreach($n in $laps){foreach($field in 4,6,8){foreach($difficulty in 0,1,2){foreach($rain in 0,.75){foreach($xr in $false,$true){foreach($step in (1/30),(1/144)){foreach($weave in $false,$true){
 [VRRacing.Desktop.R199SandRace]::CheckGrid($kind,$n,$field,$difficulty,$rain,$xr,$step,$weave)
}}}}}}}}
