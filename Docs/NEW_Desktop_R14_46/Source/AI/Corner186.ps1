$ErrorActionPreference='Stop'
$file=Join-Path $PSScriptRoot '../Assets/NEW_R10/Runtime/R164Convoy.cs'
if(-not (Test-Path -LiteralPath $file)){$file=Join-Path $PSScriptRoot '../../../../Assets/NEW_R10/Runtime/R164Convoy.cs'}
$raw=[IO.File]::ReadAllText((Resolve-Path -LiteralPath $file))
function Select-RacecraftSnippet([string]$start,[string]$end){
    $a=$raw.IndexOf($start,[StringComparison]::Ordinal)
    $b=$raw.IndexOf($end,$a,[StringComparison]::Ordinal)
    if($a -lt 0 -or $b -le $a){throw "Missing production method $start"}
    $raw.Substring($a,$b-$a)
}
$fields=Select-RacecraftSnippet 'struct Racecraft {' 'bool ArrivalClear('
$methods=Select-RacecraftSnippet 'public int DriftExitsDriven' 'void SetGrid('
$source=@"
#pragma warning disable 0649
using System;
using Mathf=System.MathF;
public class CurveExit186 {
    static class R164Course {
        public static bool ValidRun=true,Relocated;
        public static float End(int stage)=>1200;
        public static float SpeedLimit(float s)=>28;
    }
    public class Pace{
        public float lateral,yieldTime,impactLock,skidTime,scuff,weatherRisk,battle,shield,speed,s,rest;
        public bool portal,air;
        public int number,style,rank;
        public Tow tow=new Tow();
        public Corner corner=new Corner();
    }
    public class Tow{public int state; public float lockout;}
    public class Corner {public bool shown; public float yaw;}
    int field=2,Count=2;
    bool driftComfort,ComfortProtected,open=true;
    float curvature=.002f;
    float CornerBend(Pace a,float s)=>curvature;
    bool Corridor(Pace a,int id,float x,float lead,float side,float playerSpeed,float seconds)=>open;
    bool IsLeader(Pace a,Pace b)=>false;
    float PlayerProgress=10;
    static float Ramp(float from,float to,float x)=>Math.Clamp((x-from)/(to-from),0,1);
    Pace[] cars={new Pace{number=0,speed=25,s=200,lateral=4,style=1},new Pace{number=1,speed=25,s=204,lateral=-2}};
    $fields
    $methods
    static void Require(bool ok,string name){if(!ok)throw new Exception(name);}
    float Exit(Pace a,float cap=40)=>PassingLine(a,a.s,0,3,25,25,cap,18);
    void Step(Pace a,float dt=.02f){
        float r=25,x=a.lateral;CornerDuel(a,a.s,0,3,18,false,dt,ref x,ref r);
    }
    public static string Run(){return new CurveExit186().Check();}
    string Check(){
        Pace a=cars[0], b=cars[1];
        a.corner.shown=true;a.corner.yaw=.06f;
        Step(a);Require(DriftChallenges==1&&DriftOpponent(0)==1,"target");
        for(int j=0;j<16;j++)Step(a);
        Require(Exit(a)>26&&Exit(a)<29.1f&&Exit(a,25.25f)<=25.25f,"speed budget");
        a.speed=26.75f;craft[0].spent=1.75f;
        Require(Exit(a)>26.75f,"steady outlet does not brake against its own reserve");
        a.speed=27.25f;Require(Exit(a)==25,"overspeed still brakes");
        a.speed=25;craft[0].spent=0;
        a.weatherRisk=.58f;Require(Exit(a)==25,"wet");a.weatherRisk=0;
        driftComfort=true;Require(Exit(a)==25,"XR");driftComfort=false;
        ComfortProtected=true;Require(Exit(a)==25,"shield");ComfortProtected=false;
        open=false;Require(Exit(a)==25,"third car");open=true;
        curvature=.032f;Require(Exit(a)==25,"corner load");curvature=.002f;
        b.lateral=2;Require(Exit(a)==25,"lane occupied");b.lateral=-2;
        R164Course.Relocated=true;Require(Exit(a)==25,"relocated");R164Course.Relocated=false;
        a.s=209.2f;Step(a);Require(DriftPasses==0,"no premature pass");
        a.s=209.4f;Step(a);Require(DriftPasses==1&&DriftOpponent(0)==-2,"pass clearance");
        a.corner.shown=false;Step(a);a.corner.shown=true;b.s=a.s+15;
        Step(a);for(int j=0;j<222;j++)Step(a);
        Require(DriftPasses==1&&DriftAborts==1&&ChasePhase(0)>0,"expiry");
        a.corner.shown=false;
        for(int j=0;j<168;j++)Step(a);
        Require(ChaseReturns==1&&ChaseGains==0&&Exit(a)>25,"recovery");
        a.s+=2.5f;Step(a);Step(a);
        Require(ChaseGains==1&&PeakChaseGain==2.5f&&DriftPasses==1,"real gap gain, single count");
        return "R14.46 corner duel logic OK (mock road and corridor only)";
    }
}
"@
Add-Type -TypeDefinition ($source.Replace('Mathf.Clamp(', 'Math.Clamp(')) -Language CSharp
[CurveExit186]::Run()
