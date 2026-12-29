#requires -Version 7.0
param(
    [string] $Assets=(Join-Path $PSScriptRoot '../Assets')
)
$ErrorActionPreference='Stop'
$source=Get-Content -LiteralPath (Join-Path $Assets 'NEW_R10/Runtime/R168Drift.cs') -Raw -Encoding UTF8
$rig=Get-Content -LiteralPath (Join-Path $Assets '_Game/Scripts/View/VrCockpitRig.cs') -Raw -Encoding UTF8
$start=$source.IndexOf('internal struct YawDamper {')
$end=$source.IndexOf('WallCatch afterWall;')
if($start -lt 0 -or $end -lt $start){throw 'WallCatch source missing'}
$core=$source.Substring($start,$end-$start)
$start=$rig.IndexOf('struct RoadResponse')
$end=$rig.IndexOf('RoadResponse response;')
if($start -lt 0 -or $end -lt $start){throw 'RoadResponse source missing'}
$road=$rig.Substring($start,$end-$start)
$runner=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Runner190.txt') -Raw -Encoding UTF8
# Only pure scalar methods in this test. No Unity player or XR runtime needed.
$baseline=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'BaselineChecks.txt') -Raw -Encoding UTF8
$compare=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Reference190.txt') -Raw -Encoding UTF8
$unit=@"
using System;
public static class R168Drift {
    $core
}
static class Mathf {
    public static float Abs(float v)=>Math.Abs(v);
    public static float Min(float a,float b)=>Math.Min(a,b);
    public static float Max(float a,float b)=>Math.Max(a,b);
    public static float Sign(float v)=>v>=0?1:-1;
    public static int RoundToInt(float a)=>(int)Math.Round(a);
    public static float Clamp01(float t)=>Clamp(t,0,1);
    public static float Exp(float v)=>(float)Math.Exp(v);
    public static float MoveTowards(float v,float target,float d)=>Abs(v-target)<=d?target:v+Sign(target-v)*d;
    public static float Clamp(float v,float a,float b)=>Min(Max(v,a),b);
    public static float DeltaAngle(float a,float b){float d=b-a;return d-360f*(float)Math.Floor((d+180f)/360f);}
    public static float InverseLerp(float a,float b,float v)=>a==b?0:Clamp((v-a)/(b-a),0,1);
    public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp(t,0,1);
    public static float SmoothStep(float a,float b,float t){
        t=Clamp(t,0,1);
        t=-2*t*t*t+3*t*t;
        return b*t+a*(1-t);
    }
}
public static class CheckMotion190 {
    $road
    $compare
    static void Check(bool ok,string text){
        if(!ok)throw new Exception("FAIL "+text);
        Console.WriteLine("PASS "+text);
    }
    public static void Run(){
        var nested=typeof(RoadResponse);
        var next=nested.GetMethod("Next");
        var relief=nested.GetProperty("PitchRelief");
        $baseline
        $runner
        Compare();
    }
}
"@
Add-Type -TypeDefinition $unit -Language CSharp
[CheckMotion190]::Run()
