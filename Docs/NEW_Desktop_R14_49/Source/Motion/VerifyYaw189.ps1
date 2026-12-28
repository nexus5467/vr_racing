#requires -Version 7.0
[CmdletBinding()]
param(
    [string] $DriftSource=(Join-Path $PSScriptRoot '../../../../Assets/NEW_R10/Runtime/R168Drift.cs')
)
$ErrorActionPreference='Stop'
$source=Get-Content -LiteralPath $DriftSource -Raw -Encoding UTF8
$start=$source.IndexOf('internal struct YawDamper {')
$end=$source.IndexOf('YawDamper damper;')
if($start -lt 0 -or $end -lt $start){throw 'YawDamper source missing'}
$core=$source.Substring($start,$end-$start)
$runner=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Runner189.txt') -Raw -Encoding UTF8
# In-memory compilation. The shim supplies only the scalar operations used
# by the real damper and the Runner snippet. No Unity assembly is loaded.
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
    public static float Clamp(float v,float a,float b)=>Min(Max(v,a),b);
    public static float InverseLerp(float a,float b,float v)=>a==b?0:Clamp((v-a)/(b-a),0,1);
    public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp(t,0,1);
    public static float SmoothStep(float a,float b,float t){
        t=Clamp(t,0,1);
        t=-2*t*t*t+3*t*t;
        return b*t+a*(1-t);
    }
}
public static class CheckYaw189 {
    static void Check(bool ok,string text){
        if(!ok)throw new Exception("FAIL "+text);
        Console.WriteLine("PASS "+text);
    }
    public static void Run(){
        $runner
    }
}
"@
Add-Type -TypeDefinition $unit -Language CSharp
[CheckYaw189]::Run()
