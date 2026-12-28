# PowerShell 7. Editor and project writes are not needed. Pass ../Assets/NEW_R10 in the project.
param([Parameter(Mandatory=$true)][string]$R10,[string]$Sources=$R10)
$ErrorActionPreference='Stop'
$Convoy=Get-Content -LiteralPath (Join-Path $Sources 'Runtime/R164Convoy.cs') -Encoding utf8 -Raw
$from=$Convoy.IndexOf('struct CornerSlide')
$to=$Convoy.IndexOf('void SetGrid(')
if($from -lt 0 -or $to -le $from){throw 'missing drift model'}
$part=$Convoy.Substring($from,$to-$from)
$part=$part.Substring(0,$part.IndexOf('public Vector3 RearPatch('))+$part.Substring($part.IndexOf('static float CornerBend('))
$code=@'
using System;
using System.IO;
using Mathf=Corner183.Maths;
using Vector3=System.Numerics.Vector3;
namespace Corner183{
public static class Maths{
    public const float Rad2Deg=57.29578f;
    public static float Min(float a,float b)=>MathF.Min(a,b);
    public static float Max(float a,float b)=>MathF.Max(a,b);
    public static float Abs(float a)=>MathF.Abs(a);
    public static float Atan2(float a,float b)=>MathF.Atan2(a,b);
    public static float Clamp(float x,float a,float b)=>Math.Clamp(x,a,b);
    public static float Lerp(float a,float b,float x)=>a+(b-a)*Math.Clamp(x,0,1);
    public static float MoveTowards(float x,float y,float delta)=>x+Math.Clamp(y-x,-delta,delta);
}
public sealed class Check{
    class R164Course{
       static int[] starts={0,1224,6890,9392,10694,13296,18090,22594};
       static Vector3[] route=new Vector3[11298];
       public static float[] speed=new float[11298];
       public static float Start(int stage)=>starts[stage];
       public static float End(int stage)=>starts[stage+1];
       public static Vector3 Point(float s)=>route[(int)(s*.5f)];
       public static void Load(string file){
         using var b=new BinaryReader(File.OpenRead(file));
         if(b.ReadInt32()!=0x34363152)throw new Exception("route header");
         for(int i=0;i<route.Length;i++){
             route[i]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
             speed[i]=b.ReadSingle();b.ReadSingle();
         }
       }
    }
    sealed class Model{
       public float HalfWidth=1.065f,HalfLength=2.382f;public int Slot=0;
    }
    sealed class Pace{
       public CornerSlide corner=default;
       public int number=0,style=2;
       public bool portal=false,air=false;
       public float s=0,lateral=0,curveYaw=0,slip=0,weatherRisk=0,speed=0;
       public float impactLock=0,skidTime=0,battle=0,shield=0,scuff=0;
       public TestState tow=new TestState(); public Model model=new Model();
    }
    sealed class TestState{
        public Vector3 velocity=Vector3.Zero,forward=Vector3.UnitZ;public int state=0;
        public TestState transform=>this;
    }
    static float Ramp(float a,float b,float v){var x=Math.Clamp((v-a)/(b-a),0,1);return x*x*(3-2*x);}
    TestState body=new TestState(),driver=new TestState();
    float PlayerProgress=0;const float PlayerHalfLength=2.382f;int challenge=0;
    float SideGap(Pace a)=>a.model.HalfWidth+1.065f;
    Pace[] cars={new Pace(),new Pace{number=1}};int field=1;
    int Count=>this.field;
    // INSERT
    public static string Trial(string path,int mode){
       R164Course.Load(path);
       var test=new Check();
       test.driftComfort=mode==1||mode==2;
       var a=test.cars[0];const float dt=1f/60f;
       a.lateral=3.85f;
       if(mode==4)test.field=2;
       if(mode==5)a.impactLock=1;
       if(mode==6)a.weatherRisk=1;
       if(mode==7)a.portal=true;
       if(mode==8)a.air=true;
       if(mode==9){a.number=5;a.model.Slot=9;a.model.HalfLength=2.12f;a.model.HalfWidth=.91f;}
       int stage=0,frames=0;
       float peakCut=0,peakBias=0;
       for(float s=10;s<22540;){
         while(s>=R164Course.End(stage))stage++;
         a.s=s;a.speed=R164Course.speed[(int)(.5f*s)];
         float rate=a.speed,aim=a.lateral;
         test.PlayerProgress=a.s-(mode==2?8:74);
         test.cars[1].s=a.s+2;test.cars[1].lateral=a.lateral-2.1f;
         test.cars[1].speed=a.speed;
         test.CornerAttack(a,s,stage,5,a.speed,Vector3.UnitX,mode==3,dt,ref rate,ref aim);
         if(stage>2&&a.corner.yaw!=0)throw new Exception("protected segment");
         if(rate>a.speed||rate<0||!float.IsFinite(rate)||!float.IsFinite(aim))throw new Exception("pace");
         peakCut=MathF.Max(peakCut,a.speed-rate);peakBias=MathF.Max(peakBias,MathF.Abs(a.lateral-aim));
         if(test.DriftAmount(0)>0)frames++;
         s+=Math.Max(1,a.speed)*dt;
       }
       if(test.DriftEntries!=test.DriftExits)throw new Exception("unbalanced entries");
       if(mode==0||mode==1||mode==9){
         if(test.DriftEntries==0||peakCut<=0||peakBias<=0)throw new Exception("did not move");
       }else if(test.DriftEntries!=0||frames>0)throw new Exception("unsafe trigger");
       return FormattableString.Invariant($"{mode},{test.DriftEntries},{test.DriftExits},{test.DriftStageMask},{test.DriftPeak:F3},{frames},{peakCut:F3},{peakBias:F3}");
    }
}}
'@
$adapt=$part.Replace('.x','.X').Replace('.z','.Z')
Add-Type -TypeDefinition $code.Replace('// INSERT',$adapt)
'case,entries,exits,stageMask,peakDeg,effectFrames,maxTargetCut,maxLineChange'
foreach($mode in 0..9){[Corner183.Check]::Trial((Resolve-Path -LiteralPath (Join-Path $R10 'Resources/R164Line.bytes')).Path,$mode)}
