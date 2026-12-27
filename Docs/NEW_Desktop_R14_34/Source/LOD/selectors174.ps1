# Run outside Unity with PowerShell 7. Extract the selectors from the current
# runtime, substituting only inputs and a tiny set of CPU data containers.
param([string]$Runtime=(Join-Path $PSScriptRoot '../Assets/NEW_R10/Runtime'))
$ErrorActionPreference='Stop'
$raw=Get-Content (Join-Path $Runtime 'R174Detail.cs') -Raw
function Get-SelectorBody([string]$start,[string]$end){
    $a=$raw.IndexOf($start,[StringComparison]::Ordinal)
    $b=$raw.IndexOf($end,$a,[StringComparison]::Ordinal)
    if($a -lt 0 -or $b -le $a){throw $start}
    $raw.Substring($a,$b-$a)
}
$raw=$raw.Replace([string][char]13,'')
$traffic=Get-SelectorBody 'RivalBudget=DriveXR?' "        }`n    }`n}"
$traffic=$traffic.Replace('Vector3 origin=playerRoot.position;','').Replace('Mathf.Min','Math.Min').Replace('.sqrMagnitude','.LengthSquared()')
$gallery=Get-SelectorBody 'float close=(GalleryXR?' 'kit.Detail(pin?0:sq);'
$gallery=$gallery.Replace('Promote(kit,i,','return ').Replace('1:2);','1:2;')
$player=Get-SelectorBody 'bool exhibit=parked' 'if(driver&&driver.Fidelity'
$cs=@"
using System;
using System.Numerics;
public static class Test174 {
 class Node{
  public Vector3 position;
  public Node transform=>this;
  public int Detail=1;
  public bool Near=>Detail==0;
  public bool SelectDetail(int x){int old=Detail;Detail=x;return old!=x;}
  public int Triangles(int level)=>1;
 }
 class Wheel{ public int Fidelity; }
 static bool CompetitorActive(int i)=>grid[i]!=null;
 static Node[] grid=new Node[7];
 static int[] sorted=new int[7];
 static float[] priority=new float[7],distances=new float[7];
 static int RivalBudget,RivalLow,RivalHigh,RivalMedium,RivalTotal,RivalSwitches;
 static int stationary;
 static int Hall(bool GalleryXR,bool pin,float distance,int prior){
  var kit=new Wheel{Fidelity=prior};
  float sq=distance*distance;
  $gallery
 }
 static int Driver(bool parked,bool lean,bool cabin,float distance,int PlayerLevel){
  float ds=distance*distance;
  $player
  return wanted;
 }
 static void Cars(bool DriveXR,int tier,Vector3 eye,Vector3 origin){
  $traffic
 }
 static void Check(bool ok,string text){if(!ok)throw new Exception(text);}
 static int DriveHall(bool xr,float[] trajectory){
    int state=2,switches=0;
    foreach(float x in trajectory){
      int next=Hall(xr,false,x,state);
      if(next!=state)++switches;
      state=next;
    }
    return switches;
 }
 public static string Run(){
  foreach(bool xr in new bool[]{true,false}){
    Check(Hall(xr,true,40,2)==0,"pin");
    Check(Hall(xr,false,2,2)==0,"near");
    Check(Hall(xr,false,7,2)==1,"mid");
    Check(Hall(xr,false,22,0)==2,"far");
    float edge=xr?3.9f:5.6f;
    var motion=new float[]{26,7,edge+.1f,edge-.1f,edge+.1f,edge-.1f,edge+.15f,edge-.2f,7,26};
    Check(DriveHall(xr,motion)==4,"hysteresis");
  }
  Check(Driver(false,false,true,1,1)==1,"cabin");
  Check(Driver(false,true,true,1,1)==2,"lean");
  Check(Driver(false,false,false,28,1)==2,"long");
  Check(Driver(false,false,false,19,2)==2,"hold");
  Check(Driver(false,false,false,15,2)==1,"return");
  Check(Driver(true,false,false,5,1)==0,"finish");
  Check(Driver(true,false,false,7.7f,0)==0,"hold near");
  Check(Driver(true,false,false,8.4f,0)==1,"leave near");
  Check(Driver(true,true,false,4,0)==2,"lean finish");

  int[] budgets={1,3,4,6,2};int checks=0;
  for(int mode=0;mode<5;mode++)for(int n=3;n<=7;n+=2){
   bool xr=mode==4;int tier=mode%4;
   var eye=new Vector3(0,1,0);var origin=Vector3.Zero;
   for(int j=0;j<7;j++)grid[j]=j<n?new Node{position=new Vector3(0,0,1+j)}:null;
   Cars(xr,tier,eye,origin);
   Check(RivalBudget==budgets[mode]&&RivalHigh==Math.Min(n,budgets[mode]),"near cap");
   int before=RivalSwitches;
   for(int f=0;f<120;f++){
    for(int j=0;j<n;j++)grid[j].position.Z=5+.02f*(float)Math.Sin(j+.5*f);
    Cars(xr,tier,eye,origin);
   }
   Check(before==RivalSwitches,"grid chatter");
   for(int j=0;j<n;j++)grid[j].position.Z=240;
   Cars(xr,tier,eye,origin);
   Check(RivalLow==n,"far selection");
   grid[0].position.Z=-2;
   Cars(xr,tier,eye,origin);
   Check(grid[0].Near&&RivalHigh==1,"near rear rival");
   for(int f=0;f<3600;f++){
    for(int j=0;j<n;j++)grid[j].position.Z=183*(float)Math.Sin(j*1.34+f*.004);
    Cars(xr,tier,eye,origin);
    Check(RivalTotal==n&&RivalHigh+RivalMedium+RivalLow==n,"all represented");
    Check(RivalHigh<=budgets[mode],"budget overrun");
    checks++;
   }
  }
  return "R174 selectors PASS. 2 hall trajectories, 9 driver transitions, "+checks+" grid steps, 3/5/7 opponents, high-detail budgets 1/3/4/6 and 2 per XR pair. Close following, pin and equal-distance jitter checks passed.";
 }
}
"@
Add-Type -TypeDefinition $cs
[Test174]::Run()
