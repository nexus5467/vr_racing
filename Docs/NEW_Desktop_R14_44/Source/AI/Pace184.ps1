# Read-only reference integration of the two pace commands on the design course.
# Supply project/Assets/NEW_R10 to -R10 and optionally an AI/Assets/NEW_R10 override to -Sources.
param([Parameter(Mandatory=$true)][string]$R10,[string]$Sources=$R10)
$ErrorActionPreference='Stop'
$src=Get-Content -LiteralPath (Join-Path $Sources 'Runtime/R164Convoy.cs') -Encoding utf8 -Raw
$start=$src.IndexOf("float roadPace=")
$end=$src.IndexOf("void SetGrid(")
$curvature=$src.IndexOf("static float CornerBend(")
$cap=$src.IndexOf("// The longitudinal gap can close")
if($start -lt 0 -or $end -le $start -or $curvature -lt 0 -or $cap -le $curvature){throw "missing ai pace model"}
$filter=$src.Substring($start,$end-$start)
$bend=$src.Substring($curvature,$cap-$curvature).Replace('.x','.X').Replace('.z','.Z')
$code=@'
using System;
using System.IO;
using Vector3=System.Numerics.Vector3;
using Mathf=Pacing184.Maths;
namespace Pacing184{
public static class Maths{
    public static float Min(float a,float b)=>MathF.Min(a,b);
    public static float Max(float a,float b)=>MathF.Max(a,b);
    public static float Sin(float a)=>MathF.Sin(a);
    public static float Abs(float a)=>MathF.Abs(a);
    public static float Atan2(float a,float b)=>MathF.Atan2(a,b);
    public static float Sqrt(float a)=>MathF.Sqrt(a);
    public static float Clamp(float x,float a,float b)=>Math.Clamp(x,a,b);
    public static float Lerp(float a,float b,float x)=>a+(b-a)*Math.Clamp(x,0,1);
}
public sealed class Check{
    const float Gate=1218, Arrival=1236;
    int challenge=0;
    static class R164Course{
        internal static bool ValidRun=true,Relocated=false;
        static Vector3[] points=new Vector3[11298];
        static float[] road=new float[11298];
        public static float End(int stage)=>stage==0?1224:6890;
        public static Vector3 Point(float s)=>points[(int)(s*.5f)];
        public static float SpeedLimit(float s){
           int k=(int)(s*.5f);
           return Mathf.Lerp(road[k],road[k+1],s*.5f-k);
        }
        public static void Init(string file){
           using var bin=new BinaryReader(File.OpenRead(file));
           if(bin.ReadInt32()!=0x34363152)throw new Exception("route signature");
           for(int i=0;i<11298;i++){
              points[i]=new Vector3(bin.ReadSingle(),bin.ReadSingle(),bin.ReadSingle());
              road[i]=bin.ReadSingle();bin.ReadSingle();
           }
        }
    }
    struct Cache{public int sample;public float curve;}
    sealed class Pace{
       internal Cache corner=default;
       internal int number=0;
       internal float speed=0,lateral=0,impactLock=0,skidTime=0,s=0,hold=0,battle=0,shield=0,scuff=0;
       internal bool portal=false,air=false;
    }
    static float Ramp(float a,float b,float s){var t=Math.Clamp((s-a)/(b-a),0,1);return t*t*(3-2*t);}
    // BEND
    // FILTER
    const float dt=.05f;
    void Drive(Pace a,float position,float risk,float factor,bool revised){
       bool rival=a.number!=0;
       if(a.portal){
         a.hold-=dt;
         if(a.hold>0)return;
         a.s=Arrival;a.portal=false;
       }
       float s=a.s, road=R164Course.SpeedLimit(s);
       int stage=s<1224?0:1;
       bool rally=a.number==2;
       float v=rival?road*(1+.034f*challenge)+MathF.Sin(.0105f*s+a.number*2.14f)*.38f+
           (stage==0?(rally?-.31f:-.05f):(rally?.134f:-.016f)):road*factor;
       float acc=rival?rally?6.3f:6.55f:7.5f;
       float dec=11;
       if(rival){
          float soon=R164Course.SpeedLimit(s+24)*(1+challenge*.034f);
          float previewCap=MathF.Sqrt(soon*soon+480);
          v=Math.Min(v,previewCap);
          v*=1-risk*(rally?.105f:.087f);
          if(revised){
             float orig=v;
             v=ApproachPace(a,s,road,s-position,stage,risk,v);
             if(v<0||!float.IsFinite(v)||(!rally&&v<orig-.001f)||(rally&&v>orig+.001f))throw new Exception("range");
          }
          v=Math.Min(v,previewCap);
          if(risk>0){
             float look=Math.Clamp(a.speed*(1.05f+.52f*risk),16,64);
             float corner=R164Course.SpeedLimit(s+look)*(1+.034f*challenge)*(1-.13f*risk);
             v=Math.Min(v,MathF.Sqrt(corner*corner+look*(14-4.7f*risk)));
          }
          float dist=Math.Clamp(a.speed*(rally?1.32f:.96f),11,54);
          float cap=R164Course.SpeedLimit(s+dist)*(1+.034f*challenge);
          float hold=MathF.Sqrt(cap*cap+(rally?12.3f:15.4f)*dist);
          if(a.speed>cap+1.1f&&v>cap+.52f)v=Math.Min(v-.09f,hold-.24f);
          if(revised&&!rally&&s>35&&s<1335&&v>a.speed)
             acc+=1.22f*(1-Ramp(19,28,a.speed))*(1-Ramp(1270,1335,s));
          acc*=1-.14f*risk;dec-=2.2f*risk;
       }
       float old=a.speed;a.speed+=Math.Clamp(v-old,-dt*dec,dt*acc);
       if(a.speed-old>dt*acc+.001f||old-a.speed>dt*dec+.001f)throw new Exception("accel");
       a.s+=dt*a.speed;
       if(s<Gate&&a.s>=Gate){a.s=Gate;a.portal=true;a.hold=1.1f;a.speed=0;}
    }
    public static string Sim(string file,int difficulty,float risk,float scale,bool changed){
       var test=new Check(); test.challenge=difficulty;
       R164Course.Init(file);
       var pl=new Pace{s=7};
       var one=new Pace{s=21,lateral=-6.82f,number=1};
       var two=new Pace{s=14.8f,lateral=-3.42f,number=2};
       int n=0,close=0,ahead=0,onefront=0,twofront=0;float first=0;
       float checkpoint=0,behind=0;
       while(pl.s<6670&&n<12000){
          float prev=pl.s;test.Drive(pl,pl.s,0,scale,false);
          if(changed)test.ObservePace(pl.s,prev,dt);
          test.Drive(one,pl.s,risk,scale,changed);test.Drive(two,pl.s,risk,scale,changed);
          if(prev<1236&&pl.s>=1236)checkpoint=one.s-pl.s;
          if(pl.s<1236)continue;
          n++;
          bool front1=!one.portal&&one.s>pl.s&&one.s-pl.s<100;
          bool front2=!two.portal&&two.s>pl.s&&two.s-pl.s<100;
          if(front1)onefront++;
          if(front2)twofront++;
          if(front1||front2){ahead++;if(first==0)first=pl.s-1224;}
          if(Math.Min(Math.Abs(one.s-pl.s),Math.Abs(two.s-pl.s))<100)close++;
          if(one.s<pl.s-305&&two.s<pl.s-305)behind+=dt;
       }
       if(n==0||n>=12000)throw new Exception("no progress");
       return FormattableString.Invariant($"{difficulty},{risk:F3},{scale:F3},{changed},{checkpoint:F1},{100f*close/n:F1},{100f*ahead/n:F1},{100f*onefront/n:F1},{100f*twofront/n:F1},{first:F1},{behind:F1}");
    }
}}
'@
Add-Type -TypeDefinition $code.Replace('// BEND',$bend).Replace('// FILTER',$filter)
'challenge,risk,pace,new,gateGap34,within100_pct,front100_pct,front34_pct,front57_pct,firstLeadAt,behind305_s'
foreach($difficulty in -1,0,1){
 foreach($risk in 0,.85){
  foreach($speed in .84,1,1.045){
   foreach($revised in $false,$true){
    [Pacing184.Check]::Sim((Resolve-Path -LiteralPath "$R10/Resources/R164Line.bytes").Path,$difficulty,$risk,$speed,$revised)
   }
  }
 }
}
