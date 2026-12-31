# NEW R14.60. Exercise the same sampled centreline, route projection and
# gate interpolation as the player. Test vectors are synthetic, not physics.
param([string]$Runtime=(Join-Path $PSScriptRoot '../../../Assets/NEW_R10/Runtime'),[string]$Common=(Join-Path $PSScriptRoot '../../../Assets/NEW_R10/Runtime'))
$ErrorActionPreference='Stop'
$body=@'
using System;
using UnityEngine;
using VRRacing.Desktop;
namespace UnityEngine {
 public static class Mathf {
    public const float PI=MathF.PI,Deg2Rad=PI/180f;
    public static float Sqrt(float a)=>MathF.Sqrt(a);
    public static float Sin(float a)=>MathF.Sin(a);
    public static float Cos(float a)=>MathF.Cos(a);
    public static float Round(float a)=>MathF.Round(a);
    public static float Floor(float a)=>MathF.Floor(a);
    public static int FloorToInt(float a)=>(int)MathF.Floor(a);
    public static int RoundToInt(float a)=>(int)MathF.Round(a);
    public static float Clamp01(float v)=>Math.Clamp(v,0f,1f);
    public static int Clamp(int v,int a,int b)=>Math.Clamp(v,a,b);
    public static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b);
    public static float Max(float a,float b)=>Math.Max(a,b);
    public static float Min(float a,float b)=>Math.Min(a,b);
    public static int Max(int a,int b)=>Math.Max(a,b);
    public static int Min(int a,int b)=>Math.Min(a,b);
    public static float Abs(float x)=>Math.Abs(x);
    public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
    public static float InverseLerp(float a,float b,float x)=>a==b?0:Clamp01((x-a)/(b-a));
 }
 public struct Vector2{public float x,y; public Vector2(float a,float b){x=a;y=b;}}
 public struct Vector3 {
   public float x,y,z;
   public Vector3(float a,float b,float c){x=a;y=b;z=c;}
   public float sqrMagnitude=>Dot(this,this);
   public float magnitude=>MathF.Sqrt(sqrMagnitude);
   public Vector3 normalized=>this*(1f/MathF.Max(.00001f,magnitude));
   public static float SqrMagnitude(Vector3 v)=>v.sqrMagnitude;
   public static Vector3 zero=>default;
   public static Vector3 up=>new Vector3(0,1,0);
   public static Vector3 right=>new Vector3(1,0,0);
   public static Vector3 Cross(Vector3 a,Vector3 b)=>new Vector3(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);
   public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>a+(b-a)*Mathf.Clamp01(t);
   public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
   public static float Angle(Vector3 a,Vector3 b)=>MathF.Acos(Math.Clamp(Dot(a,b)/MathF.Sqrt(a.sqrMagnitude*b.sqrMagnitude),-1f,1f))/Mathf.Deg2Rad;
   public static Vector3 operator+(Vector3 a,Vector3 b)=>new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);
   public static Vector3 operator-(Vector3 a,Vector3 b)=>new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);
   public static Vector3 operator*(Vector3 a,float s)=>new Vector3(a.x*s,a.y*s,a.z*s);
 }
 public static class Time {public static float deltaTime=.05f;}
 public static class Debug {public static void Log(string x){}}
 public enum RuntimeInitializeLoadType {SubsystemRegistration}
 public class RuntimeInitializeOnLoadMethodAttribute:Attribute {public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType x){}}
}
namespace VRRacing.Desktop{
 public static class R198Desert{public static bool Active=true; public const float StartAt=1240,FinishAt=6440;}
 public static class R164Race{public static int Difficulty=1;}
 public static class R199Resume{public static bool Pending=false;public static Info Data;public class Info{public bool recovered;public float[] marks;}}
 public static class R199SandRace{public static bool PlayerOut=false,ChaseWon=false;}
 public static class R195Session{public static bool Testing=false;}
 public static class R196Practice{public static bool Active=true;public static float Elapsed;}
}
'@
$nav=[IO.File]::ReadAllText((Join-Path $Runtime 'R164Navigator.cs'))
$nav=$nav.Substring($nav.IndexOf('namespace VRRacing.Desktop'),$nav.IndexOf('[DefaultExecutionOrder')-$nav.IndexOf('namespace VRRacing.Desktop'))+'}'
$nav=$nav.Remove($nav.IndexOf('public static bool Active=>'),$nav.IndexOf('public static int Difficulty')-$nav.IndexOf('public static bool Active=>'))
$nav=$nav.Remove($nav.IndexOf('static Vector3 Read('),$nav.IndexOf('static void Scan(')-$nav.IndexOf('static Vector3 Read(')).Replace('static void Scan(',@'
internal static void Prepare(){
  points=new Vector3[N];limits=new float[N];slopes=new float[N];rightFork=new Vector3[Join-Fork+1];
  R200Circuit.Populate(points,limits,slopes);Ready=true;
}
static void Scan(
'@)
$nav=$nav.Remove($nav.IndexOf('if(s>Start(6)+3610'),$nav.IndexOf('if(recoveryFloor>=0')-$nav.IndexOf('if(s>Start(6)+3610'))
$loop=[IO.File]::ReadAllText((Join-Path $Runtime 'R200Circuit.cs'))
$loop=$loop.Substring($loop.IndexOf('namespace VRRacing.Desktop'))
$app=[IO.File]::ReadAllText((Join-Path $Common 'R200Event.cs'))
$mix=$body.Replace('using System;',$app.Substring(0,$app.IndexOf('namespace VRRacing.Desktop'))+'using System;')+$nav+$loop+$app.Substring($app.IndexOf('namespace VRRacing.Desktop'))
$mix+=@'
public static class LapTrial{
 static int checks;
 static void Verify(bool ok,string msg){checks++;if(!ok)throw new Exception(msg);}
 static float Begin(int laps,float at){
   R200Event.Select(1,laps);
   R164Course.PlacePractice(R164Course.Point(at),at);
   R164Course.Sample(R164Course.Point(at));
   R164Course.Sample(R164Course.Point(at));
   Verify(!R164Course.Relocated&&Math.Abs(R164Course.PlayerMetres-at)<.1f,"start station");
   return at;
 }
 public static string Run(){
    R164Course.Prepare();float d=0,lo=100,hi=0,angle=0,spacing=9999;
    for(int n=0;n<850;n++){
       float m=1240+2*n;
       var a=R164Course.Point(m);
       var b=R164Course.Point(m+2);
       d+=(a-b).magnitude;
       Verify((a-R164Course.Point(m+1700)).magnitude<.001f&&(b-R164Course.Point(m+3402)).magnitude<.001f,"repeated samples");
       float v=R164Course.SpeedLimit(m);lo=Math.Min(v,lo);hi=Math.Max(hi,v);
       angle=Math.Max(angle,Vector3.Angle(a-R164Course.Point(m-2),b-a));
       for(int i=65;i<425;i++)spacing=Math.Min(spacing,(a-R164Course.Point(m+i*2)).magnitude);
       Verify(v>=24&&v<=46,"speed envelope");
    }
    Verify(Math.Abs(d-1700)<.08&&angle<2&&spacing>75,"length, angle, gap");
    Verify(R200Circuit.Gap(-1699)==1&&R200Circuit.Gap(1699)==-1,"wrapped AI gap");
    for(int laps=2;laps<=3;laps++)foreach(float meter in new[]{.23f,.7f,1.4f,2.5f,4.5f,8f}){
       float prev=Begin(laps,1240),clock=0;
       for(int k=1;k<12;k++){R164Course.Sample(R164Course.Point(1240-k));Verify(R164Course.PlayerMetres<1240,"reverse on starting line");}
       R164Course.Sample(R164Course.Point(1240));
       float old=1240;
       for(int n=1;old<=R200Event.EndAt+12;n++){
          float m=1240+n*meter;
          var p=R164Course.Point(m)+R164Course.Right(m)*(7*MathF.Sin(m*.03f));
          R164Course.Sample(p);
          float projected=R164Course.PlayerMetres;
          Verify(Math.Abs(projected-m)<.27f,"projection m="+m+" result="+projected);
          R200Event.Advance(clock,clock+.05f,prev,projected,out _);
          prev=projected;clock+=.05f;
          if(old<3060&&m>=3060){
             float back=m-4;
             R164Course.PlacePractice(R164Course.Point(back),back);
             R164Course.Sample(R164Course.Point(back));
             Verify(Math.Abs(R164Course.PlayerMetres-back)<.05f&&R200Event.Checks==1,"respawn lap two");
             R164Course.Sample(p);
          }
          if(old<2945&&m>=2945){
             for(float back=m-1;back>2920;back-=1){
                R164Course.Sample(R164Course.Point(back));
                R200Event.Advance(clock,clock+.05f,prev,R164Course.PlayerMetres,out _);prev=R164Course.PlayerMetres;clock+=.05f;
             }
             R164Course.Sample(p);
             R200Event.Advance(clock,clock+.05f,prev,R164Course.PlayerMetres,out _);prev=R164Course.PlayerMetres;clock+=.05f;
             Verify(R200Event.Checks==1,"crossing backward and forward on lap two must never double count");
          }
          old=m;
       }
       Verify(R200Event.Checks==laps,"wrong total laps");
       for(int n=0;n<laps;n++)Verify(R200Event.Split(n)>0,"split");
    }
    return $"PASS {checks} checks, 12 continuous synthetic runs with reverse crossings and resets, length={d:F3} m, peak turn per segment={angle:F3} deg, posted speed={lo:F2}..{hi:F2} m/s, nonadjacent centreline gap >= {spacing:F2} m";
 }
}
public static class ClockTrial{
 public static string Run(){
   // Cross exactly on the deadline, one millisecond early or late, reverse or stop.
   var deadlines=new int[,]{{44,93,157,201,231},{36,76,129,165,189},{34,71,121,155,178}};
   int trials=0;
   for(int level=0;level<3;level++)
   for(int i=0;i<5;i++)
   for(int test=0;test<5;test++){
     R164Race.Difficulty=level;
     R200Event.Select(4);
     R199Resume.Pending=i>0;
     var marks=new float[i];
     for(int k=0;k<i;k++) marks[k]=deadlines[level,k]-3;
     R199Resume.Data=new R199Resume.Info{marks=marks};
     R200Event.Begin();
     float gate=R200Event.Next,deadline=deadlines[level,i],before=deadline-.5f;
     if(R200Event.Limit!=deadline||R200Event.Checks!=i||
        !R200Event.Valid(4,3,1,-2,before,gate-1,marks,level,false)||
        R200Event.Valid(4,3,1,-2,deadline,gate-1,marks,level,false)||
        R200Event.Valid(4,3,1,-2,before,gate+1,marks,level,false))
         throw new Exception("gate or save mismatch "+i);
     float t=deadline+(test==0?-.001f:test==2?.001f:0);
     float from=test==3?gate+1:gate-1,to=test>=3?gate-1:gate+1;
     bool passed=R200Event.Advance(t-.015625f,t+.015625f,from,to,out float stamp);
     if(passed!=(test<2)||passed==R200Event.Expired||
        R200Event.Checks!=i+(passed?1:0)||Math.Abs(stamp-(passed?t:deadline))>.0001f)
         throw new Exception($"clock {level} gate {i} test {test} stamp {stamp}");
     trials++;
   }
   R199Resume.Pending=false;
   return $"PASS {trials} deadline trials, 3 difficulties x 5 gates x (1 ms early, exact, 1 ms late, reversed, stationary), including resume validation";
 }
}
'@
Add-Type -TypeDefinition $mix -IgnoreWarnings -WarningAction SilentlyContinue
[LapTrial]::Run()
[ClockTrial]::Run()
