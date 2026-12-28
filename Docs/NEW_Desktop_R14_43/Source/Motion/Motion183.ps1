param([Parameter(Mandatory=$true)][string]$Source)
$ErrorActionPreference='Stop'
$cs=[IO.File]::ReadAllText((Resolve-Path -LiteralPath $Source).Path)
$fragment=[regex]::Match($cs,'(?s)// BEGIN motion(.+?)// END motion')
if(!$fragment.Success){throw 'Motion fragment not found'}
$stub=@'
using System;
public static class DriftModel183{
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
$test=@'
 static void Check(bool ok,string issue){if(!ok)throw new Exception(issue);}
 public static string Run(){
  const float dt=1f/120f;
  int total=0,good=0,negative=0,swap=0,unwind=0,guard=0;
  foreach(var tune in profiles){
   foreach(int dir in new[]{1,-1}){
    foreach(bool soft in new[]{false,true}){
     foreach(int hz in new[]{60,72,90,120,144,165,240,360}){
      Motion m=new Motion();m.Reset();float min=1;
      // Accepted short tap. Handbrake has already been released, turn is held.
      // Physics callback receives the most recent render sample at each tick.
      for(int i=0;i<28;i++){
       int frame=1+i*hz/120;
       float wheel=dir*Math.Min(1f,frame*5.5f/hz);
       if(!m.Step(tune,dt,13.4f,0,0,0,wheel,1,0,false,i==0,dir,true,false,soft,.2f))break;
       min=Math.Min(min,m.grip);
      }
      if(min<.75f&&m.entries==1&&m.dir==dir)good++;
      total++;
     }
     Motion n=new Motion();n.Reset();
     Check(!n.Step(tune,dt,13.4f,0,0,0,dir,1,0,false,false,dir,true,false,soft,0),"gas triggered");negative++;
     Check(!n.Step(tune,dt,13.4f,0,0,0,dir,1,.6f,true,false,dir,true,false,soft,0),"brake");negative++;
     Check(!n.Step(tune,dt,13.4f,0,0,0,dir,1,0,false,true,dir,true,true,soft,0),"wall");negative++;
     Check(!n.Step(tune,dt,13.4f,0,0,0,dir,1,0,true,true,dir,false,false,soft,0),"unsafe");negative++;
     Check(!n.Step(tune,dt,2f,0,0,0,dir,1,0,true,true,dir,true,false,soft,0),"slow");negative++;
     Check(!n.Step(tune,dt,13.4f,0,0,0,0,1,0,true,false,0,true,false,soft,0),"straight");negative++;
     for(int i=0;i<95;i++){
      n.Step(tune,dt,18,0,0,0,i<40?dir:-dir,.85f,0,true,i==0,i<40?dir:-dir,true,false,soft,.41f);
      Check(n.grip>=.25f&&n.grip<=1f&&n.drag>=0f&&n.target>=0&&n.target<=tune.angle+.0001f&&
            Mathf.Abs(n.yawAccel)<=(soft?7.5001f:14.0001f),"limits");guard++;
     }
     Check(n.transfers==1&&n.dir==-dir,"transfer");swap++;
     for(int i=0;i<200;i++)if(!n.Step(tune,dt,18,0,0,0,0,0,0,false,false,0,true,false,soft,.05f))break;
     Check(n.dir==0&&n.grip==1&&n.blend==0,"release");unwind++;
    }
   }
  }
  return $"slots={profiles.Length} buffered={good}/{total} vetoes={negative} checks={guard} transfers={swap} returns={unwind}";
 }
}
'@
Add-Type -TypeDefinition ($stub+[Environment]::NewLine+$fragment.Groups[1].Value+[Environment]::NewLine+$test)
[DriftModel183]::Run()
