# NEW R14.59. Runs the actual lane, timing, snapshot and ranking code using
# the same limits as the route generator, in memory. Never opens a player slot.
param([string]$Runtime=(Join-Path $PSScriptRoot '../../../Assets/NEW_R10/Runtime'))
$ErrorActionPreference='Stop'
$s=[IO.File]::ReadAllText((Join-Path $Runtime 'R199SandRace.cs')).Replace("`r","")
$d=[IO.File]::ReadAllText((Join-Path $Runtime 'R198Desert.cs'))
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
 public struct Vector3 { public static Vector3 zero=>new Vector3(); }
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
 public static class R164Course { public static float SpeedLimit(float s)=>D.Speed(s-D.StartAt); }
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
        public static string CheckGrid(int field,int diff,float rain,bool xr,float dt,bool weaving){
            Select(field);
            S.Difficulty=diff;R170Weather.Wet=rain;
            var race=current=new R199SandRace();
            race.Grid();race.protectedView=xr;
            float nearest=100,front=100,lateral=100,smallest=100;
            int overlaps=0;
            float speed=0,m=Start;
            bool restored=false;
            int step=0;
            for(;step<360/dt && m<End;step++){
                speed=Mathf.MoveTowards(speed,C.SpeedLimit(m)*(1-rain*.12f),dt*7);
                race.player=m=Mathf.Min(End,m+speed*dt);
                race.side=weaving?Mathf.Sin((m-Start)*.013f)*5:0;
                race.velocity=speed;
                race.Advance(race.state.elapsed+dt,true);
                if(!restored&&m>Start+1920){
                    string blob=Snapshot();
                    if(!Restore(blob))throw new Exception("snapshot");
                    var sav=current=new R199SandRace();sav.Grid();sav.protectedView=xr;
                    if(Snapshot()!=blob||Restore("invalid")||Restore("{}"))throw new Exception("replay");
                    race=sav;restored=true;
                }
                for(int i=0;i<field-1;i++){
                    Pilot a=race.state.rivals[i];
                    if(a.finish>=0)continue;
                    if(!(Mathf.Abs(a.lane)<8.25f && a.speed>=0&&a.speed<80))throw new Exception("lane");
                    float dx=Mathf.Abs(a.station-m),dy=Mathf.Abs(a.lane-race.side);
                    smallest=Mathf.Min(smallest,Mathf.Sqrt(dx*dx+dy*dy));
                    for(int j=0;j<i;j++){
                        Pilot b=race.state.rivals[j];if(b.finish>=0)continue;
                        float u=Mathf.Abs(a.station-b.station),v=Mathf.Abs(a.lane-b.lane);
                        nearest=Mathf.Min(nearest,Mathf.Sqrt(u*u+v*v));
                        if(u<5 && v<2.35f)overlaps++;
                        if(v<2.35f)front=Mathf.Min(front,u);
                        if(u<5)lateral=Mathf.Min(lateral,v);
                    }
                }
            }
            race.crossed=race.state.elapsed;race.Sort(End);
            int rank=Rank;
            for(int i=0;i<240&&Finishers<field;i++)Resolve();
            if(!restored||Finishers!=field||Rank!=rank||DriverAt(rank)!=-1)throw new Exception("standings");
            var ids=new System.Collections.Generic.HashSet<int>();
            float prior=0;
            for(int i=1;i<=count;i++){
                int id=DriverAt(i);float t=FinishTime(id);
                if(!ids.Add(id)||t<prior||t<=0)throw new Exception("finish order");prior=t;
            }
            return $"{field} {diff} {rain} {xr} {dt} {weaving} {Rank} {Passes} {nearest:F2} {front:F2} {lateral:F2} {smallest:F2} {overlaps} {prior:F3}";
        }
    }
}
'@
$script=$core+$simulation+$qa+$mock
Add-Type -TypeDefinition $script -CompilerOptions '/nowarn:0649,0169,0414'
'cars difficulty wet XR step weave rank passes aiDistance aiFront aiSide playerDistance overlaps last'
foreach($field in 4,6,8){foreach($difficulty in 0,1,2){foreach($rain in 0,.75){foreach($xr in $false,$true){foreach($step in (1/30),(1/144)){foreach($weave in $false,$true){
 [VRRacing.Desktop.R199SandRace]::CheckGrid($field,$difficulty,$rain,$xr,$step,$weave)
}}}}}}
