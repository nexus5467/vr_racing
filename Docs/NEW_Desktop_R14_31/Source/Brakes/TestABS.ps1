# NEW R14.31. Run in a fresh PowerShell 7 process with the game's Runtime folder.
param([Parameter(Mandatory=$true)][string]$Runtime)
$ErrorActionPreference='Stop'
function Read-Segment([string]$file,[string]$begin,[string]$end){
 $text=[IO.File]::ReadAllText((Join-Path $Runtime $file))
 $start=$text.IndexOf($begin,[StringComparison]::Ordinal)
 if($start -lt 0){throw $file}
 $finish=$text.IndexOf($end,$start,[StringComparison]::Ordinal)
 if($finish -lt 0){throw $file}
 $text.Substring($start,$finish-$start)
}
$abs=Read-Segment 'R171ABS.cs' 'struct Channel' '// Solenoid contact'
$thermal=Read-Segment 'R169Thermal.cs' 'internal static float Ramp' '// Edge response'
$decl=Read-Segment 'R170Weather.cs' 'static readonly float[] evacuation=' 'static bool loaded'
$contact=Read-Segment 'R170Weather.cs' 'internal static void ResetWheel' 'internal static bool HasFilm'
$source=@"
using System;
public static class Mathf {
 public static float Max(float x,float y)=>Math.Max(x,y);
 public static float Min(float x,float y)=>Math.Min(x,y);
 public static float Clamp(float x,float a,float b)=>Max(a,Min(b,x));
 public static float Clamp01(float x)=>Clamp(x,0,1);
 public static float Lerp(float x,float y,float a)=>x+(y-x)*Clamp01(a);
}
public class PG {
 public sealed class CarController {
  public float CurrentSpeed=40,CurrentBrake=.9f;
  public int CurrentGear=4;
  public bool FlightHold,InHandBrake,BlockControl;
 }
}
public class Vector3 {public float film;}
public static class R164Course {public static bool Relocated;}
public sealed class RuntimeInitializeOnLoadMethodAttribute:Attribute {
 public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t){}
}
public enum RuntimeInitializeLoadType{SubsystemRegistration}
public static class R169Thermal {
 $thermal
}
public static class R171ABS {
 $abs
}
public static class BrakeChecks {
 $decl
 static float Wet;
 static float WaterAt(Vector3 p)=>p.film;
 static float Ramp(float a,float b,float s)=>R169Thermal.Ramp(a,b,s);
 $contact
 static void Require(bool condition,string name){if(!condition)throw new Exception(name);}
 static float Run(int slot,int i,int hz,bool soft,float speed,float wet,float force,float pool){
  float dt=1f/hz;Wet=wet;ResetWheel(i);
  var p=new Vector3{film=pool};
  for(int n=0;n<hz;n++)Contact(i,slot,p,speed,force,soft,dt);
  Require(forward[i]>.4f&&forward[i]<=1&&side[i]>.4f&&side[i]<=1,"Grip bounds");
  return R171ABS.HydroAt(i);
 }
 public static string Check(){
  int total=0,cases=0;
  var driver=new PG.CarController();
  foreach(int hz in new[]{50,60,90,120,144}){
   float dt=1f/hz;
   for(int slot=0;slot<12;slot++)for(int i=0;i<4;i++)
   foreach(bool soft in new[]{false,true})foreach(float load in new[]{.38f,1f,1.63f}){
    float dry=Run(slot,i,hz,soft,50,0,load,0);
    Require(dry==0&&forward[i]==1&&side[i]==1,"Dry reset");
    float drizzle=Run(slot,i,hz,soft,50,.35f,load,.1225f);
    float slow=Run(slot,i,hz,soft,12,1,load,1);
    float flat=Run(slot,i,hz,soft,50,1,load,.1f);
    float quiet=side[i];
    float medium=Run(slot,i,hz,soft,31,1,load,1);
    float deep=Run(slot,i,hz,soft,50,1,load,1);
    Require(drizzle==0&&slow==0&&flat==0,"False hydro");
    Require(deep>=medium&&deep>.95f&&side[i]<quiet,"Deep water");
    float prev=deep;
    var p=new Vector3{film=0};
    for(int n=0;n<hz;n++){
     Contact(i,slot,p,50,load,soft,dt);
     float y=R171ABS.HydroAt(i);
     Require(y<=prev&&y>=0,"Film decay");
     if(n==0)Require(y>.4f,"Recovery too fast");
     prev=y;
    }
    Require(prev<.002f,"Tread reattachment");
    total++;
    R171ABS.Select(driver);
    Require(R171ABS.Begin(driver,false,dt),"Service brake");
    Require(R171ABS.Limit(i,1000,2000,40,45,3,load,soft,dt)==1000,"Acceleration");
    Require(R171ABS.Limit(i,1000,2000,3,0,4,load,soft,dt)==1000,"Low speed");
    Require(R171ABS.Limit(i,1000,2000,40,0,4,0,soft,dt)==1000,"Air");
    float cut=R171ABS.Limit(i,1000,2000,40,8,2,load,soft,dt);
    Require(cut<1000&&cut>0&&R171ABS.Releases==1&&R171ABS.Pulse>0,"Release");
    Require(R171ABS.PressureAt((i+1)%4)==1,"Cross-channel leak");
    float q=cut;
    for(int n=0;n<hz;n++){
     R171ABS.Begin(driver,false,dt);
     float next=R171ABS.Limit(i,1000,2000,40,39,.3f,load,soft,dt);
     Require(next>=q&&next<=1000,"Reapply");q=next;
    }
    Require(q==1000&&R171ABS.Pulse==0&&R171ABS.Kick==0,"No recovery");
    driver.InHandBrake=true;Require(!R171ABS.Begin(driver,false,dt),"Handbrake");driver.InHandBrake=false;
    driver.CurrentGear=-1;Require(!R171ABS.Begin(driver,false,dt),"Reverse");driver.CurrentGear=4;
    Require(!R171ABS.Begin(driver,true,dt),"Teleport");
    Require(!R171ABS.Owns(new PG.CarController()),"Wrong owner");
    cases++;
   }
  }
  return "PASS | 12 slots, 4 wheels, 2 assists, 3 loads, 50/60/90/120/144 Hz | "+total+" water series | "+cases+" valve series";
 }
}
"@
Add-Type -TypeDefinition $source -Language CSharp
[BrakeChecks]::Check()
