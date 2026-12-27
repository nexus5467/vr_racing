param([Parameter(Mandatory=$true)][string]$AssetsNEW_R10)
$ErrorActionPreference='Stop'
# Desktop-free motor regression. Compiles the actual gameplay class with
# data-only substitutes for engine timing/input. No editor or player launch.
$src=[IO.File]::ReadAllText((Resolve-Path "$AssetsNEW_R10/Runtime/R170Glass.cs"))
$mock=@"
namespace UnityEngine.InputSystem {
 public class Keyboard { public static Keyboard current; public Keyboard iKey; public bool wasPressedThisFrame; }
}
namespace UnityEngine {
 public static class Time {public static float deltaTime,unscaledTime;public static int frameCount;}
 public class Vector4 {public Vector4(float x,float y,float z,float w){} public static Vector4 zero;}
 public static class Shader { public static int PropertyToID(string s)=>0;public static void SetGlobalVector(int k,Vector4 v){} }
 public class Rect { public Rect(int a,int b,int c,int d){} }
 public static class GUI { public static void Box(Rect r,string s){} }
 public static class Mathf {
   public static float Clamp01(float x)=>System.Math.Clamp(x,0f,1f);
   public static int Clamp(int x,int a,int b)=>System.Math.Clamp(x,a,b);
   public static float MoveTowards(float a,float b,float d)=>a+System.Math.Clamp(b-a,-d,d);
   public static float Max(float a,float b)=>System.Math.Max(a,b);
   public static float Min(float a,float b)=>System.Math.Min(a,b);
   public static float InverseLerp(float a,float b,float x)=>Clamp01((x-a)/(b-a));
   public static float Lerp(float a,float b,float x)=>a+(b-a)*Clamp01(x);
 }
}
namespace VRRacing.Desktop {
 public static class R164Race { public static void Toast(string s){} }
 public static class R170Weather {public static float Rain;}
 public static class TestWiper {
  static void Advance(int n,float rain,float speed) {
   R170Weather.Rain=rain;
   for(int i=0;i<n;i++){
    Time.frameCount++;R170Glass.Tick(speed,true);
    var phase=R170Glass.Phase;R170Glass.Tick(speed,true);
    if(phase<0||phase>=1||phase!=R170Glass.Phase)throw new System.Exception("phase");
   }
  }
  static int Count(int hz,int mode,float rain,float kph) {
   R170Glass.Reset();R170Glass.Mode=mode;
   Time.deltaTime=1f/hz;Advance(hz*30,rain,kph);return R170Glass.Sweeps;
  }
  public static string Run(int hz){
   int dry=Count(hz,0,0,90),mist=Count(hz,0,.35f,0),moving=Count(hz,0,.35f,120),storm=Count(hz,0,1,120);
   int off=Count(hz,1,1,120),pulse=Count(hz,2,1,120),low=Count(hz,3,1,120),high=Count(hz,4,1,120);
   if(dry!=0||off!=0||mist<=0||moving<=mist||storm<=moving||pulse>=low||low>=high||storm!=high)
     throw new System.Exception("cadence");
   R170Glass.Reset(); R170Glass.Mode=0;Advance(hz/2,1,40);
   if(!R170Glass.Moving)throw new System.Exception("start");
   R170Glass.Mode=1;Advance(hz,0,40);
   if(R170Glass.Moving||R170Glass.Phase!=0||R170Glass.Sweeps!=1||R170Glass.Water<=0)throw new System.Exception("park");
   Advance(6*hz,0,40);
   if(R170Glass.Water!=0)throw new System.Exception("dry");
   return string.Join(" ",hz,dry,mist,moving,storm,off,pulse,low,high,"PASS");
  }
 }
}
"@
Add-Type -TypeDefinition ($src+[Environment]::NewLine+$mock)
'Hz auto-dry auto-light-0 auto-light-120 auto-heavy off intermittent low high park/dry'
foreach($hz in 30,60,72,90,120) { [VRRacing.Desktop.TestWiper]::Run($hz) }
