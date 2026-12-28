param([string]$FileName)
$ErrorActionPreference='Stop'
if(!$FileName){
  $FileName=Join-Path $PSScriptRoot '../Assets/NEW_R10/Runtime/R164Convoy.cs'
  if(!(Test-Path -LiteralPath $FileName)){ $FileName=Join-Path $PSScriptRoot '../../../../Assets/NEW_R10/Runtime/R164Convoy.cs' }
}
$original=[IO.File]::ReadAllText((Resolve-Path -LiteralPath $FileName))
function Get-ConvoyMethod([string]$From,[string]$To){
    $start=$original.IndexOf($From,[StringComparison]::Ordinal)
    $end=$original.IndexOf($To,$start,[StringComparison]::Ordinal)
    if($start -lt 0 -or $end -le $start){throw "method not found $From"}
    $original.Substring($start,$end-$start)
}
$code=@"
using System;
using System.Collections.Generic;
#pragma warning disable CS0649
public static class Corner187 {
    class Model {public float HalfLength=2.28f, HalfWidth=1.02f;}
    class Tow {public float cover,lockout;public int state;}
    class Slide {public bool shown;public float yaw;}
    class Pace {
        public int rank,number,style=1;
        public float speed=34,s,lateral,curveYaw,slip,skidTime,scuff,weatherRisk,shield,rest,impactLock,battle,yieldTime,lift,draft;
        public bool air,portal;
        public Tow tow=new Tow();
        public Model model=new Model();
        public Slide corner=new Slide();
    }
    struct Vector3 {
        public float x,z;
        public static Vector3 operator-(Vector3 a,Vector3 b) => new Vector3{x=a.x-b.x,z=a.z-b.z};
    }
    static class R164Course {
        public static bool ValidRun=true, Relocated=false;
        public static float Start(int s)=>s==2?6890:1224;
        public static float End(int s)=>s==2?9392:6890;
        public static float SpeedLimit(float s)=>34;
    }
    static class Mathf {
        public static float Max(float a,float b)=>Math.Max(a,b);
        public static float Min(float a,float b)=>Math.Min(a,b);
        public static float Clamp(float a,float b,float c)=>Math.Clamp(a,b,c);
        public static float Sqrt(float a)=>MathF.Sqrt(a);
        public static float Lerp(float a,float b,float t)=>a+(b-a)*t;
        public static float Abs(float a)=>Math.Abs(a);
        public static float Sign(float a)=>Math.Sign(a);
    }
    static float Ramp(float a,float b,float z){float f=Math.Clamp((z-a)/(b-a),0,1);return f*f*(3-2*f);}
    static float SideGap(Pace a)=>a.model.HalfWidth+1.12f;
    static Vector3 Axis(Pace a,float s)=>new Vector3{x=450*MathF.Cos(s/450),z=450*MathF.Sin(s/450)};
    static bool IsLeader(Pace a,Pace b)=>b.rank<4 && a.rank>3;
    public static string[] Run(){
        var t=new Fixture();
        return t.RunCases();
    }
    class Fixture {
        const float Gate=1218, Arrival=1236;
        int field=7, Count=7, Level=2;
        float PlayerProgress=-100,roadPace=1,bend=.0023f;
        bool ComfortProtected,driftComfort,free=true;
        Pace[] cars=new Pace[7];
        float CornerBend(Pace a,float s)=>bend;
        bool Corridor(Pace a,int id,float lateral,float lead,float side,float speed,float look)=>free;
"@
$code+="`n"+(Get-ConvoyMethod '        static float Strip(' '        // NEW R14.43.')
$code+="`n"+(Get-ConvoyMethod '        float CrestPace(' '        bool ArrivalClear(')
$code+="`n"+(Get-ConvoyMethod '        public int DriftExitsDriven' '        void SetGrid(')
$code+=@"
        List<string> messages=new List<string>();
        void Check(bool yes,string name){
            if(!yes)throw new InvalidOperationException(name);
            messages.Add("PASS "+name);
        }
        void Set(){
            Array.Clear(craft,0,craft.Length);
            for(int i=0;i<7;i++){
                cars[i]=new Pace{number=i,rank=i,lateral=Strip(i),s=-400-30*i};
                craft[i].station=cars[i].s;
            }
            cars[0].s=craft[0].station=0;
            cars[2].s=craft[2].station=7;
            driftComfort=ComfortProtected=false;
            free=true;Level=2;
        }
        void Tick(int i,float at=2600,bool occupied=false){
            var a=cars[i];float aim=a.lateral,rate=34;
            CornerDuel(a,at,1,24,34,occupied,.02f,ref aim,ref rate);
        }
        float Drive(int i=0,float max=48)=>PassingLine(cars[i],2600,1,22,34,34,max,34);
        public string[] RunCases(){
            Set();
            ComfortProtected=true;Tick(0);Check(BendChallenges==0,"protected");
            ComfortProtected=false;driftComfort=true;Tick(0);Check(BendChallenges==0,"XR");
            Set();Level=0;Tick(0);Check(BendChallenges==0,"calm");
            Set();free=false;Tick(0);Check(BendChallenges==0,"third car");
            Set();cars[0].weatherRisk=.64f;Tick(0);Check(BendChallenges==0,"rain");
            Set();cars[0].skidTime=.6f;Tick(0);Check(BendChallenges==0,"loss of control");
            Set();Tick(0,1300);Check(BendChallenges==0,"arrival reserve");
            Set();Tick(0,6780);Check(BendChallenges==0,"segment reserve");
            Set();Tick(0);Tick(2);
            Check(BendChallenges==1 && BendCovers==1 && craft[0].attack==4.4f,"challenge + cover");
            Tick(2);Check(BendCovers==1,"no repeated cover");
            craft[0].attack=3.5f;
            Check(Drive()>34&&Drive(0,34.2f)<=34.2f,"drive and preview");
            free=false;Check(Drive()==34,"abort throttle near third car");free=true;
            cars[0].speed=37;Check(Drive()==34,"brake remains dominant");
            craft[0].spent=3;Check(Drive()>34,"self acceleration allowance");
            cars[0].speed=34;cars[2].s=craft[2].station=1;Tick(0);Tick(0);Tick(2);
            Check(BendAlongside==1 && craft[2].cover==0,"abreast phase and release cover");
            cars[2].s=-8;craft[2].station=-5.3f;Tick(0);
            Check(BendPasses==0 && craft[0].attack>0,"exact 5.3 not enough, common timestamp");
            craft[2].station=-5.4f;Tick(0);
            Check(BendPasses==1 && DriftPasses==0,"pass after full clearance");
            Set();cars[0].corner.shown=true;Tick(0);
            Check(DriftChallenges==1 && !craft[0].bend,"drift only");
            craft[0].attack=.01f;Tick(0);
            Check(DriftAborts==1 && craft[0].retry && craft[0].recover>2,"lost exit and cooldown");
            cars[0].corner.shown=false;
            for(int n=0;n<123;n++)Tick(0);
            Check(craft[0].pursuit>0,"retry window");
            craft[2].station=4.98f;Tick(0);Tick(0);
            Check(ChaseGains==1 && PeakChaseGain>=2,"actual 2 metre gain counted once");
            Set();roadPace=.84f;
            float guard=CrestPace(cars[6],1420,57,34,36,0,1);
            Check(guard>=25.65f&&guard<29,"rolling rear guard");
            Check(CrestPace(cars[0],1420,57,34,36,0,1)==36,"leader keeps pace");
            Check(CrestPace(cars[6],5300,57,34,36,0,1)==36,"assist expiry");
            float demand=CrestPace(cars[1],1500,-33,34,33,0,1);
            Check(demand>33&&demand<=34*1.164f,"catch up within road ceiling");
            bend=.034f;
            Check(CrestPace(cars[1],1500,-33,34,33,.8f,1)==33,"no extra power in tight bend");
            return messages.ToArray();
        }
    }
}
"@
Add-Type -TypeDefinition $code -Language CSharp
[Corner187]::Run()
