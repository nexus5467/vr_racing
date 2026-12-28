$ErrorActionPreference="Stop"
$assets=Join-Path $PSScriptRoot "../../../../Assets"
$drift=Get-Content -LiteralPath "$assets/NEW_R10/Runtime/R168Drift.cs" -Raw
$seat=Get-Content -LiteralPath "$assets/_Game/Scripts/View/VrCockpitRig.cs" -Raw
$inc=Get-Content -LiteralPath "$PSScriptRoot/Seat188.inc.txt" -Raw
$feedback=$drift.Substring($drift.IndexOf("internal struct YawDamper"), $drift.IndexOf("YawDamper damper;")-$drift.IndexOf("internal struct YawDamper"))
$response=$seat.Substring($seat.IndexOf("struct RoadResponse"),$seat.IndexOf("RoadResponse response;")-$seat.IndexOf("struct RoadResponse"))
$old=Get-Content -LiteralPath "$PSScriptRoot/../../QA/Runner187.txt" -Raw
$compat=$old.Substring($old.IndexOf("            foreach(int hz in new[]{60,72,90,120,144})"), $old.IndexOf("        var carry=typeof(HollowRiftTeleportVR)")-$old.IndexOf("            foreach(int hz in new[]{60,72,90,120,144})"))
$compat=$compat.Substring(0,$compat.LastIndexOf("}")).Replace('samples.WriteLine','System.IO.TextWriter.Null.WriteLine')
$turn=$seat.Substring($seat.IndexOf("static float TurnDemand("),$seat.IndexOf("        // NEW R14.45.")-$seat.IndexOf("static float TurnDemand("))
$originalTurn=$old.Substring($old.IndexOf('        Check(D(0,2,0)'),$old.IndexOf('        rigtype.GetField("edge",flags)')-$old.IndexOf('        Check(D(0,2,0)')).Replace("D(","TurnDemand(")
$driverModel=$drift.Substring($drift.IndexOf("// BEGIN motion"),$drift.IndexOf("// END motion")-$drift.IndexOf("// BEGIN motion"))
$body=@"
using System;
using System.Collections.Generic;
class Mathf {
 public const float Deg2Rad=MathF.PI/180f;
 public static float Abs(float n)=>MathF.Abs(n);
 public static float Min(float a,float b)=>MathF.Min(a,b);
 public static float Max(float a,float b)=>MathF.Max(a,b);
 public static float Sign(float n)=>n>=0?1f:-1f;
 public static int RoundToInt(float n)=>(int)MathF.Round(n);
 public static float Clamp(float v,float a,float b)=>Min(b,Max(a,v));
 public static float Clamp01(float n)=>Clamp(n,0f,1f);
 public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
 public static float InverseLerp(float a,float b,float c)=>Clamp01((c-a)/(b-a));
 public static float SmoothStep(float a,float b,float t)=>Lerp(a,b,Clamp01(t)*Clamp01(t)*(3f-2f*Clamp01(t)));
 public static float MoveTowards(float a,float b,float m)=>Abs(a-b)<=m?b:a+Sign(b-a)*m;
 public static float Exp(float a)=>MathF.Exp(a);
 public static float DeltaAngle(float a,float b)=>MathF.IEEERemainder(b-a,360f);
}
class R168Drift {
 $feedback
 $driverModel
}
public class MotionTest188 {
 $response
 $turn
 static List<string> logs=new List<string>();
 static void Check(bool pass,string msg){
    if(!pass)throw new Exception(msg);
    logs.Add("PASS "+msg);
 }
 public static string[] Run(){
    var nested=typeof(RoadResponse);
    var next=nested.GetMethod("Next");
    var relief=nested.GetProperty("PitchRelief");
    $originalTurn
    $compat
    $inc
    // Sweep signed requests and verify dissipation and caps. Reject any
    // re-application of a moment when angular acceleration has stopped.
    int cases=0;
    foreach(var hz in new[]{60,72,90,120,144})
    foreach(var speed in new[]{6,15,22,35,40,47,63})
    foreach(var slip in new[]{-16,-13,-10,-5,0,5,10,13,16})
    foreach(var slide in new[]{false,true})
    foreach(var rev in new[]{false,true})
    for(int i=-64;i<=64;++i){
        float dt=1f/hz;
        float yaw=i*.375f*dt;
        var d=new R168Drift.YawDamper();
        float first=d.Next(dt,speed,-yaw*.5f,slip,slide,rev);
        float v=d.Next(dt,speed,yaw*.5f,slip,slide,rev);
        float tail=d.Next(dt,speed,yaw*.5f,slip,slide,rev);
        float limit=slide?(rev?2.35f:1.05f):2.60f;
        if(first!=0||tail!=0||v*yaw>0||!float.IsFinite(v)||Mathf.Abs(v)>limit+.0001f||
           ((Math.Abs(i*.375f)>16||slide&&Math.Abs(slip)>=16)&&v!=0))throw new Exception("damper sweep");
        ++cases;
    }
    Check(cases==162540,"188 signed damping sweep, no residual moment "+cases);
    int entries=0;
    foreach(var tune in R168Drift.profiles)
    foreach(var hz in new[]{60,72,90,120,144})
    foreach(var sign in new[]{-1,1})
    foreach(var digital in new[]{false,true})
    foreach(var protectedMode in new[]{false,true}){
        var m=new R168Drift.Motion();
        m.Reset();
        float dt=1f/hz;
        bool Step(bool handbrake,bool press,float steer,float brake=0,bool legal=true,bool wall=false){
            return m.Step(tune,dt,38f,0,0,0,steer,1,brake,handbrake,press,sign,legal,wall,protectedMode,0);
        }
        if(Step(false,false,sign)||Step(true,false,0)||Step(true,true,sign,.2f)||
           Step(true,true,sign,0,false)||Step(true,true,sign,0,true,true)||m.entries!=0)
            throw new Exception("Unauthorised drift");
        if(!Step(!digital,digital,digital?.01f*sign:sign)||m.dir!=sign||m.entries!=1||m.target<=0f)
            throw new Exception("Entry");
        for(int k=0;k<hz/4;k++){
           if(!Step(true,false,sign)||m.dir!=sign||m.entries!=1||m.grip>=1f)
               throw new Exception("Hold");
        }
        if(Step(true,false,sign,0,false)||m.dir!=0||m.grip!=1||m.target!=0||m.yawAccel!=0)
            throw new Exception("Reset");
        ++entries;
    }
    Check(entries==480,"188 entry/hold/reset, 12 profiles x 5 rates x 2 directions x 2 inputs x 2 modes "+entries);
    return logs.ToArray();
 }
}
"@
Add-Type -TypeDefinition $body
[MotionTest188]::Run() | Tee-Object -FilePath "$PSScriptRoot/Selftest188.txt"
