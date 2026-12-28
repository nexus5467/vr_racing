param([Parameter(Mandatory=$true)][string]$CurrentAssets,[Parameter(Mandatory=$true)][string]$PreviousAssets)
$ErrorActionPreference='Stop'
function Select-MotionBlock([string]$code,[string]$first,[string]$last){
 $a=$code.IndexOf($first,[StringComparison]::Ordinal)
 $b=$code.IndexOf($last,$a,[StringComparison]::Ordinal)
 if($a -lt 0 -or $b -le $a){throw "Missing $first or $last"}
 $code.Substring($a,$b-$a)
}
function Get-TurnCode([string]$assets,[string]$name){
 $rig=Get-Content -Raw -LiteralPath (Join-Path $assets '_Game/Scripts/View/VrCockpitRig.cs')
 $drift=Get-Content -Raw -LiteralPath (Join-Path $assets 'NEW_R10/Runtime/R168Drift.cs')
 $slides=Select-MotionBlock $drift '// BEGIN motion' '// END motion'
 $turn=Select-MotionBlock $rig 'float BankLimit =>' 'RoadResponse response;'
 $road=Select-MotionBlock $drift 'float excess=Mathf.Abs(change)' 'body.AddTorque(-up'
 $road=$road -replace '(?m)^.*if\(!wheels\[i\].*$','' -replace '(?m)^.*for\(int i=0;i<4;i\+\+\).*$',''
 $road=$road -replace 'return;','return 0;'
 if($drift.Contains('float fast=Mathf.InverseLerp(14f,42f,speed)')){$road='float fast=Mathf.InverseLerp(14f,42f,speed);'+$road}
 @"
class $name {
 float stableDeck,edge; public float CurrentEdge=>edge;
 $slides
 $turn
 public static float Load(float s,float y,float slip)=>TurnDemand(s,y,slip);
 public static float Bank(float d,float e)=>new $name {stableDeck=d,edge=e}.BankLimit*12;
 public static float Trim(float change,float yaw,float speed){ $road return trim;}
 public static float[] Envelope(int hz){
  var road=new RoadResponse();
  float edge=0,mid=1,after=0,peak=0,grade=0;
  for(int frame=0;frame<3*hz;frame++){
   float t=frame/(float)hz;
   float yaw=t>=.30f&&t<1.00f?.48f:t>=1.18f&&t<1.80f?-.48f:0;
   edge=road.Next(45,t>1.4f?5f:0,TurnDemand(45,yaw,0),t,1f/hz,edge);
   if(t>=1&&t<1.18f)mid=Math.Min(mid,edge);
   if(t>2.83f)after=Math.Max(after,edge);
   peak=Math.Max(peak,edge);
   if(t>2.85f)grade=Math.Max(grade,Math.Abs(road.PitchRelief));
  }
  return new[]{mid,after,peak,grade};
 }
 // Identical prescribed yaw and slip isolate the assist, not tyre motion.
 public static float[] Sample(int slot,int hz,float speed,bool soft){
  var m=new Motion();m.Reset();
  float[] arr=new float[2*hz];float dt=1f/hz;
  for(int j=0;j<arr.Length;j++){
   float t=j*dt;
   float w=t<.5f?1:t<1f?-1:t<1.5f?1:0;
   float v=(float)Math.Sin(t*Math.PI*2);
   float yaw=.7f*v;
   float beta=-5*v;
   m.Step(profiles[slot],dt,speed,beta,yaw,.42f*v,w,.82f,0,t<1.5f,j==0,w,true,false,soft,.36f);
   arr[j]=m.yawAccel;
   if(!float.IsFinite(m.yawAccel)||!float.IsFinite(m.grip)||m.grip<0||m.grip>1)throw new Exception("invalid state");
  }
  if(m.entries!=1||m.transfers<1)throw new Exception("handover");
  return arr;
 }
}
"@
}
$code=@'
using System;
static class Mathf {
 public const float Deg2Rad=.01745329252f;
 public static float Min(float x,float y)=>Math.Min(x,y);
 public static float Max(float x,float y)=>Math.Max(x,y);
 public static float Clamp(float x,float a,float b)=>Min(b,Max(a,x));
 public static float Clamp01(float x)=>Clamp(x,0,1);
 public static float Exp(float x)=>(float)Math.Exp(x);
 public static float Abs(float x)=>Math.Abs(x);
 public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
 public static float InverseLerp(float a,float b,float v)=>a==b?0:Clamp01((v-a)/(b-a));
 public static float SmoothStep(float a,float b,float u){u=Clamp01(u);return Lerp(a,b,u*u*(3-2*u));}
 public static float MoveTowards(float a,float b,float d)=>a+Clamp(b-a,-d,d);
 public static float DeltaAngle(float a,float b)=>(b-a+540)%360-180;
}
'@
$code+=(Get-TurnCode $CurrentAssets 'This187')
$code+=(Get-TurnCode $PreviousAssets 'Last186')
$code+=@'
public static class Turn187Test {
 static void Verify(bool value,string message){if(!value)throw new Exception(message);}
 public static string Check(){
  var output=new System.Text.StringBuilder();
  int trials=0,samples=0;
  foreach(int hz in new[]{60,72,90,120,144}){
   var before=Last186.Envelope(hz);var after=This187.Envelope(hz);
   Verify(after[0]>.94f&&after[1]<.001f&&after[3]<.002f,"mask held, clear and grade stable");
   output.AppendLine($"{hz} Hz S turn min old {before[0]:F4} new {after[0]:F4} straight {after[1]:F4}");
   foreach(int speed in new[]{15,22,35,45,60}){
    for(int slot=0;slot<12;slot++){
     var x=This187.Sample(slot,hz,speed,false);var y=Last186.Sample(slot,hz,speed,false);
     for(int i=0;i<x.Length;i++)Verify(x[i]==y[i],"desktop command changed");
     x=This187.Sample(slot,hz,speed,true);y=Last186.Sample(slot,hz,speed,true);
     float a=0,b=0;
     for(int i=0;i<x.Length;i++){
      a=Math.Max(a,Math.Abs(x[i]));b=Math.Max(b,Math.Abs(y[i]));
     }
     Verify(a<=4.71f&&a<b,"VR peak command");
     trials++;samples+=x.Length;
    }
   }
  }
  for(int s=0;s<75;s++)Verify(This187.Load(s,.06f,.1f)==0,"straight draw");
  Verify(This187.Load(45,.4f,0)>This187.Load(20,.4f,0)+.4f,"speed weighting");
  Verify(This187.Trim(0,.7f,45)==0&&This187.Trim(25,1,45)==0,"steady and collision");
  output.AppendLine($"VR cases {trials}, steps {samples} per profile set, equal desktop samples. Neutral bank {This187.Bank(0,0):F3}/{This187.Bank(1,0):F3} loaded {This187.Bank(0,1):F3}/{This187.Bank(1,1):F3}");
  output.AppendLine($"Demand 45 m/s @0.4 rad/s {Last186.Load(45,.4f,0):F4} -> {This187.Load(45,.4f,0):F4}. Road trim @4 rad/s2, 0.5 rad/s, 45 m/s {Last186.Trim(4,.5f,45):F3} -> {This187.Trim(4,.5f,45):F3}");
  return output.ToString();
 }
}
'@
Add-Type -TypeDefinition $code -Language CSharp
[Turn187Test]::Check()
