# NEW RC1. Compiles production payouts, progression thresholds, vehicle prices
# and first-stage upgrade costs in memory. No profiles are opened or written.
# pwsh -NoProfile -File Payout203.ps1 -Runtime <project runtime folder>
param([string]$Runtime=(Join-Path $PSScriptRoot '../../../Assets/NEW_R10/Runtime'))
$ErrorActionPreference='Stop'
function Source203([string]$file){
    $candidate=Join-Path $PSScriptRoot $file
    if(!(Test-Path $candidate)){$candidate=Join-Path $Runtime $file}
    [IO.File]::ReadAllText($candidate)
}
function Span203([string]$src,[string]$a,[string]$b){
    $i=$src.IndexOf($a)
    $j=$src.IndexOf($b,$i)
    if($i -lt 0 -or $j -lt $i){throw "Missing method $a"}
    $src.Substring($i,$j-$i)
}
$b=Source203 'R201Bank.cs'
$c=Source203 'R198Campaign.cs'
$r=Source203 'R164Convoy.cs'
$code=@'
using System;
public class History {
    public enum Outcome {Interrupted,Leave,Retry,Finish,Practice,Roam,Suspended}
    public sealed class Entry {
        public bool recovered,outOfTime,outOfRace,wonChase,career;
        public float seconds=120;
        public int car,mode,kind,laps=3,weather,course=-1,level,position=1,field=8;
        public Outcome outcome=Outcome.Finish;
    }
}
public static class Career {
'@
$code+=(Span203 $c 'static readonly int[] requirements' 'public static bool Active')
$code+=(Span203 $c 'public static int MaxLevel' 'public static int Available')
$code+=(Span203 $c 'public static int UnlockLevel' 'public static bool Allowed')
$code+=(Span203 $c 'internal static int Threshold' 'static int LevelAt')
$code+=(Span203 $c 'internal static int Points' 'internal static string Reward')
$code+='} public static class RC1 {'
$code+=(Span203 $b 'const int Starter' '[Serializable]')
$code+=(Span203 $b 'public static int Price' 'public static bool Owned')
$code+=(Span203 $b 'public static int Cost' 'public static void Begin')
$code+=(Span203 $b 'public static int RaceReward' '// The validated history')
$code+=(Span203 $r 'static float RoadFactor203' ';')+';'
$code+=@'
    static int checks;
    static void Test(bool pass,string label){
        if(!pass)throw new Exception(label);
        checks++;
    }
    static void TestAward(History.Entry x,int expected){
        Test(RaceReward(x)==expected,"payout mismatch "+RaceReward(x)+" / "+expected);
    }
    public static string Run(){
        foreach(int tier in new int[]{-1,0,1}){
            float f=RoadFactor203(tier);
            Test(f==(tier<0?.948f:tier>0?1.023f:1f),"road pace");
        }
        int resumeBalance=Starter-Price(9)-Cost(9,0,1)-Cost(9,1,1)-Cost(9,2,1);
        Test(Starter==5000 && Price(9)==2800 && Price(1)==6400 && resumeBalance==800,"starter cart");
        int minStart=resumeBalance+RaceReward(new History.Entry{career=true,position=8})+LevelReward(2);
        Test(Career.Points(8,0)>=Career.Threshold(2)&&Career.UnlockLevel(1)==2&&minStart==7200&&minStart-Price(1)==800,"V8 purchase");
        Test(ChapterReward(1)==2000&&ChapterReward(2)==3000&&ChapterReward(3)==4000&&SeasonReward(1)==10000&&SeasonReward(2)==6000&&SeasonReward(7)==3000,"series");
        TestAward(null,0);
        TestAward(new History.Entry{outcome=History.Outcome.Suspended},0);
        TestAward(new History.Entry{outcome=History.Outcome.Retry},0);
        TestAward(new History.Entry{recovered=true},0);
        TestAward(new History.Entry{seconds=float.NaN},0);
        TestAward(new History.Entry{outOfTime=true},0);
        TestAward(new History.Entry{outOfRace=true},0);
        TestAward(new History.Entry{level=3},0);
        TestAward(new History.Entry{course=0},0);
        TestAward(new History.Entry{position=9},0);
        TestAward(new History.Entry{mode=2,level=2,weather=0},4000);
        TestAward(new History.Entry{mode=1,course=-2,kind=4,level=2},2000);
        for(int d=0;d<3;d++)for(int w=0;w<5;w++)foreach(bool career in new bool[]{true,false}){
            int extras=(new int[]{0,250,600})[d]+(new int[]{0,150,300,300,300})[w]+(career?400:0);
            foreach(int field in new int[]{4,6,8})for(int p=1;p<=field;p++){
                int earned=extras+(new int[]{0,1000,600,300,0,0,0,0,0})[p];
                var e=new History.Entry{field=field,position=p,career=career,level=d,weather=w};
                TestAward(e,4000+earned);
                e.course=-2;
                TestAward(e,1400+earned);
                e.kind=1;e.laps=2;TestAward(e,900+earned);
                e.laps=3;TestAward(e,1300+earned);
                e.kind=3;TestAward(e,1400+earned);
                e.wonChase=true;TestAward(e,1900+earned);
                e.wonChase=false;e.kind=2;e.outOfRace=p>2;
                TestAward(e,p>2?(new int[]{180,240,300,360,420,480})[field-p]:1400+earned);
            }
        }
        // Hold R14.61 six-round results constant. Only recompute race income.
        var season=new []{
            new History.Entry{career=true,position=1},
            new History.Entry{career=true,course=-2,position=1,weather=1},
            new History.Entry{career=true,course=-2,kind=1,laps=2,position=7,level=1},
            new History.Entry{career=true,course=-2,kind=3,wonChase=true,position=6,level=1},
            new History.Entry{career=true,course=-2,kind=2,outOfRace=true,position=6,level=2,weather=3},
            new History.Entry{career=true,position=8,level=2}
        };
        var priorPurse=new int[]{4600,3150,1600,2700,450,4000};
        var freshPurse=new int[]{5400,2950,1550,2550,300,5000};
        int oldTotal=0,newTotal=0;
        for(int i=0;i<season.Length;i++){
            var prize=RaceReward(season[i]);
            Test(prize==freshPurse[i],"series round "+(i+1));
            oldTotal+=priorPurse[i];
            newTotal+=prize;
        }
        Test(newTotal-oldTotal==1250,"season delta");
        return "PASS "+checks+" payout, progression and pace checks. Starter 5000, PG86 2800, three parts 1400, first round P8 plus Lv.2 = 7200, V8 6400, remaining 800. Same six placings as R14.61, race income "+oldTotal+" to "+newTotal+" CR, prices and milestone rewards unchanged.";
    }
}
'@
Add-Type -TypeDefinition $code -IgnoreWarnings -WarningAction SilentlyContinue
[RC1]::Run()
