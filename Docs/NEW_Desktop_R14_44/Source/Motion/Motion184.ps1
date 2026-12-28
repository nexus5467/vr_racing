param([Parameter(Mandatory=$true)][string]$Previous,[Parameter(Mandatory=$true)][string]$Current)
$ErrorActionPreference='Stop'
function Read-SlideDynamics([string]$Asset){
 $src=[IO.File]::ReadAllText((Resolve-Path -LiteralPath $Asset).Path)
 $motion=[regex]::Match($src,'(?s)// BEGIN motion(.+?)// END motion')
 if(!$motion.Success){throw "No motion code in $Asset"}
 return $motion.Groups[1].Value
}
$math=@'
using System;
static class Mathf{
 public const float Deg2Rad=(float)(Math.PI/180.0);
 public static float Abs(float v)=>Math.Abs(v);
 public static float Min(float a,float b)=>Math.Min(a,b);
 public static float Max(float a,float b)=>Math.Max(a,b);
 public static float Clamp(float v,float a,float b)=>Min(Max(a,v),b);
 public static float Clamp01(float v)=>Clamp(v,0,1);
 public static float MoveTowards(float v,float target,float delta)=>Abs(target-v)<=delta?target:v+Math.Sign(target-v)*delta;
 public static float Lerp(float a,float b,float x)=>a+(b-a)*Clamp01(x);
 public static float InverseLerp(float a,float b,float x)=>a==b?0:Clamp01((x-a)/(b-a));
}
'@
$pair=@'
public static class CompareRoad184 {
 static bool Same(float a,float b)=>BitConverter.SingleToInt32Bits(a)==BitConverter.SingleToInt32Bits(b);
 public static string Run(){
  const float dt=1/120f;
  int checkedPC=0,checkedXR=0,changedXR=0;
  for(int slot=0;slot<12;slot++)
  foreach(bool soft in new[]{false,true})
  foreach(float speed in new[]{13.4f,25f,40f})
  foreach(int direction in new[]{-1,1})
  for(int k=0;k<6;k++){
   var a=new Before184.Motion();var b=new After184.Motion();
   a.Reset();b.Reset();
   for(int i=0;i<180;i++){
    float steer=direction*(i<54?Math.Min(1f,(i+1)*5.5f*dt):i<96?-1f:0);
    bool reverse=k==2||k==4;
    bool hb=i<(k==0?6:reverse?102:54);
    float request=i<54?direction:i<96?-direction:0;
    float gas=k==3&&i>=17?0:i<100?1:.4f;
    bool wall=k==5&&i>=38&&i<57;
    float brake=k==4&&i>=84&&i<98?.6f:0;
    bool legal=k!=3||i<116;
    double t=Math.Min(1,i/118d);
    float w=(float)Math.Sin(t*Math.PI);
    float yaw=direction*(float)Math.Sin(t*Math.PI*2)*1.4f;
    float turn=yaw*.71f;
    float slip=-direction*w*(k==1?18f:7f);
    bool l=a.Step(Before184.profiles[slot],dt,speed,slip,yaw,turn,steer,gas,brake,hb,i==0,request,legal,wall,soft,w);
    bool r=b.Step(After184.profiles[slot],dt,speed,slip,yaw,turn,steer,gas,brake,hb,i==0,request,legal,wall,soft,w);
    if(l!=r||a.dir!=b.dir||a.settling!=b.settling||a.entries!=b.entries||
       a.transfers!=b.transfers||a.catches!=b.catches||!Same(a.turnRate,b.turnRate)||
       !Same(a.target,b.target)||!Same(a.grip,b.grip)||!Same(a.throttle,b.throttle)||
       !Same(a.drag,b.drag)||!Same(a.lateral,b.lateral)||!Same(a.blend,b.blend))
      throw new Exception("Unexpected state change, slot "+slot+", tick "+i);
    bool changed=!Same(a.yawAccel,b.yawAccel);
    if(!soft){
     if(changed)throw new Exception("Desktop yaw changed");
     checkedPC++;
    }else{
     if(float.IsNaN(b.yawAccel)||Math.Abs(b.yawAccel)>7.5001f)throw new Exception("XR torque range");
     if(changed)changedXR++;
     checkedXR++;
    }
   }
  }
  return $"desktopIdentical={checkedPC} headsetChecked={checkedXR} changedYawRequests={changedXR}";
 }
}
'@
$src=$math+" static class Before184 {"+(Read-SlideDynamics $Previous)+"} static class After184 {"+(Read-SlideDynamics $Current)+"} "+$pair
Add-Type -TypeDefinition $src
[CompareRoad184]::Run()
