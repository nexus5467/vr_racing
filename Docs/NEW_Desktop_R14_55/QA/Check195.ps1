# NEW R14.55. Standalone race and record checks, no player data or engine launch.
# Use a fresh PowerShell 7 process. Source can point at the matching checked-in game file.
param([string]$Source=(Join-Path $PSScriptRoot '../Assets/NEW_R10/Runtime/R164Race.cs'))
$ErrorActionPreference='Stop'
$sourceFile=Get-Item -LiteralPath $Source
$game=[IO.File]::ReadAllText($sourceFile.FullName).Replace("`r`n","`n")
function Get-RaceBlock195([string]$begin,[string]$end){
    $first=$game.IndexOf($begin,[StringComparison]::Ordinal)
    if($first -lt 0){throw ('Missing start anchor '+$begin)}
    $last=$game.IndexOf($end,$first,[StringComparison]::Ordinal)
    if($last -lt 0){throw ('Missing end anchor '+$end)}
    return $game.Substring($first,$last-$first)
}
$api=Get-RaceBlock195 '    public static class R195Event' '    // The course tracker'
$fields=(Get-RaceBlock195 '        const string Prefix' '        PlayerVehicleSwitcher roster;').Replace('        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]','')
$fields+=Get-RaceBlock195 '        internal struct DriftRun' '        R168Drift slide;'
$fields+=Get-RaceBlock195 '        public int DriftScore=>' '        public int DriftMultiplier=>'
$methods=Get-RaceBlock195 '        void Awake()' '        void OnEnable()'
$methods+=Get-RaceBlock195 '        void RefreshBest()' '        public static void Toast'
$methods+=Get-RaceBlock195 '        void Go()' '        bool Ahead('
$fixture=@'
using System;
using System.Collections.Generic;
namespace VRRacing.Desktop {
 public static class Mathf {
   public static int Clamp(int n,int lo,int hi)=>Math.Clamp(n,lo,hi);
   public static int Min(int x,int y)=>Math.Min(x,y);
   public static float Min(float x,float y)=>Math.Min(x,y);
   public static int Max(int x,int y)=>Math.Max(x,y);
   public static float Max(float x,float y)=>Math.Max(x,y);
   public static float Abs(float x)=>Math.Abs(x);
   public static int RoundToInt(float x)=>(int)Math.Round(x);
   public static float Lerp(float x,float y,float t)=>x+(y-x)*Math.Clamp(t,0,1);
   public static float InverseLerp(float x,float y,float t)=>Math.Clamp((t-x)/(y-x),0,1);
   public static int CeilToInt(float t)=>(int)Math.Ceiling(t);
 }
 public class MonoBehaviour{
   public static implicit operator bool(MonoBehaviour a)=>a!=null;
   public T GetComponent<T>() where T:new()=>Fake<T>.item;
   public T FindObjectOfType<T>() where T:new()=>Fake<T>.item;
   public bool enabled=true;
 }
 public static class Fake<T> where T:new(){public static T item=new T();}
 public class PlayerVehicleSwitcher:MonoBehaviour {}
 public class XrViewDirector:MonoBehaviour{ public bool XrActive; }
 public class R162Rivals:MonoBehaviour{
   public static R162Rivals Current;
   public bool Running;
   public int Count;
   public float FinishTime(int i)=>-1f;
 }
 public class R162Sprint:MonoBehaviour{}
 public class R164RaceHud{
   public static string Stamp(float t)=>"time";
   public bool Stereo,Visible;
 }
 public class R164RaceCues {public int Reds,Greens,Finishes,Count;public void Play(int id){if(id==0)Greens++;if(id==4)Finishes++;}}
 public class R165StartGate:MonoBehaviour{public bool Holding; public void Release(){}}
 public static class R195Menu {public static void OpenRace(R164Race r){}}
 public static class R195Session { public static bool Testing,Configured,Recovered;public static int Mode,Field,Difficulty,Contact,Weather; }
 public static class R164Course{ public static bool ValidRun=true;public static float PlayerMetres=0;public static int PlayerStage=0;public const int Finish=22094; }
 public static class Time{ public static float time; }
 public static class R170Weather{public static int Mode;public static void SetMode(int v,bool save){Mode=v;}}
 public static class R171Event{public const int WeatherCount=5;}
 public static class PlayerPrefs{
   public static Dictionary<string,float> values=new Dictionary<string,float>();
   public static int saves;
   public static float GetFloat(string key,float alt)=>values.GetValueOrDefault(key,alt);
   public static int GetInt(string key,int alt)=>(int)values.GetValueOrDefault(key,alt);
   public static void SetFloat(string key,float value){values[key]=value;}
   public static void SetInt(string key,int value){values[key]=value;}
   public static void Save(){saves++;}
 }
 // MODE_API
 public sealed class R164Race:MonoBehaviour {
   // FIELDS
   XrViewDirector view;bool simulate;
   PlayerVehicleSwitcher roster;
   R164RaceHud hud=new R164RaceHud();
   R164RaceCues cues=new R164RaceCues();
   R165StartGate gate=new R165StartGate();
   public float green,startedAt,noticeTime,remaining,clock,lastSplit,quiet;
   public int confirmed,candidate;
   public bool justLaunched;
   public void Notify(string text,float t){}
   string notice=>"";
   // DYNAMIC
   public static int checks;
   static void Verify(bool condition,string text){checks++;if(!condition)throw new Exception("FAILED "+text);}
   static R164Race StartTest(int mode,int slot,int weather,int size=4,int diff=0,int level=1,bool test=false){
      R195Session.Testing=test;
      R195Session.Configured=true; R195Session.Mode=mode; R195Session.Field=size;
      R195Session.Difficulty=diff; R195Session.Contact=level; R195Session.Weather=weather;
      Fake<R162Rivals>.item=new R162Rivals();
      Fake<R162Sprint>.item=new R162Sprint();
      var r=new R164Race();
      r.Awake(); r.Slot=slot; r.RefreshBest();
      Verify(R195Event.Mode==mode&&R170Weather.Mode==weather&&FieldSize==(mode==0?size:1)&&ContactLevel==level&&Difficulty==diff,"mode apply");
      Verify(Fake<R162Rivals>.item.enabled==(mode==0)&&Fake<R162Sprint>.item.enabled==(mode==0),"opponents mode "+mode);
      r.Go();
      Verify(r.Started&&r.GreenCues==(mode==3?0:1),"start");
      for(int k=0;k<6;k++)r.CrossStage(k,(k+1)*10f);
      return r;
   }
   public static string Check(){
    var ids=new HashSet<int>();
    for(int w=0;w<5;w++)for(int slot=0;slot<12;slot++)for(int i=0;i<8;i++){
      for(int size=4;size<=8;size+=2)for(int d=0;d<3;d++)for(int c=0;c<3;c++){
        int legacy=((((c==1?0:c==0?1:2)*3+(size-4)/2)*12*3+slot*3+d)*8+i+w*2592);
        int k=Record(0,slot,w,size,d,c,i);Verify(legacy==k&&ids.Add(k)&&Pref(k)=="VRRacing.R164."+legacy,"legacy");
      }
      int t=Record(1,slot,w,4,0,0,i);
      Verify(ids.Add(t)&&t==Record(1,slot,w,8,2,2,i)&&Pref(t).StartsWith("VRRacing.R195.Solo."),"time");
      int drift=Record(2,slot,w,8,2,2,i);
      Verify(i==7?ids.Add(drift)&&drift==Record(2,slot,w,4,0,0,i):drift==-1,"drift");
      Verify(Record(3,slot,w,4,0,0,i)<0,"free");
    }
    Verify(ids.Count==13500&&ids.Contains(0)&&ids.Contains(13499),"13500 keys");
    foreach(int n in new[]{4,6,8}){
      var r=StartTest(0,0,1,n,2,1);
      r.Finish(72f,0);
      Verify(r.NewBest&&r.CompletedStages==7&&r.FinishCues==1&&R195Event.Best(0,0,1,n,2,1)==72,"race");
      Verify(R195Event.Best(0,0,1,n,1,1)<0&&R195Event.Best(0,0,1,n,2,2)<0,"opponent settings");
    }
    var a=StartTest(1,0,1);a.Finish(70f,0);
    Verify(a.NewBest&&a.Finishers==1&&a.StandingDriver(1)==-1&&a.StandingTime(1)==70,"trial result");
    Verify(R195Event.Best(1,0,1,8,2,2)==70&&R195Event.Best(1,1,1,4,0,1)<0&&R195Event.Best(1,0,2,4,0,1)<0,"trial isolation");
    Verify(BestSplit(0,0,6)==10&&Best(0,0)==70,"trial split");
    a=StartTest(1,0,1,6,2,0);a.Finish(73,0);
    Verify(!a.NewBest&&a.PreviousBest==70&&Best(0,0)==70,"slower");
    a=StartTest(1,0,1);a.Finish(66,0);
    Verify(a.NewBest&&Best(0,0)==66&&BestSplit(0,0,6)==6,"faster");
    a=StartTest(2,0,1);a.Finish(67,0);
    Verify(!a.NewBest&&Best(0,0)<0&&a.DriftScore==0,"drift zero");
    a=StartTest(2,0,1);
    for(int i=1;i<=8;i++)a.run.Sample(.05f,i,20,18,true,false,false);
    Verify(a.DriftPending>0&&a.DriftScore==0,"pending");
    a.Finish(68,0);int score=a.DriftScore;
    Verify(a.NewBest&&a.CleanDrifts==1&&score>0&&Best(0,0)==score,"drift bank");
    a=StartTest(2,0,1,8,2,2);a.run.points=score-1;a.Finish(66,0);
    Verify(!a.NewBest&&Best(0,0)==score&&R195Event.Best(1,0,1,4,0,0)==66,"drift separation");
    a=StartTest(2,0,1);a.run.points=score+1;a.Finish(70,0);
    Verify(a.NewBest&&R195Event.Best(2,0,1,4,0,0)==score+1,"drift improved");
    int before=PlayerPrefs.saves;
    a=StartTest(3,0,1);a.Finish(64,0);
    Verify(!a.NewBest&&!a.Practising&&a.FinishCues==0&&R195Event.Best(3,0,1,4,0,0)==-1,"free");
    a=StartTest(1,0,1);R195Session.Recovered=true;a.Finish(63,0);R195Session.Recovered=false;
    Verify(!a.NewBest&&a.Practising&&Best(0,0)==66,"recovery");
    a=StartTest(1,0,1);a.CompletedStages=3;a.Finish(62,0);
    Verify(a.Practising&&!a.NewBest&&Best(0,0)==66,"missing split");
    a=StartTest(1,0,1,4,0,0,true);a.Finish(61,0);
    Verify(a.NewBest&&Best(0,0)==61,"isolated");
    R195Session.Testing=false; Verify(Best(0,0)==66&&PlayerPrefs.saves==before,"unmodified");
    a=StartTest(0,0,1,8,2,1); Verify(a.PreviousBest==72&&FieldSize==8,"back to race");
    return $"PASS assertions={checks}, keys={ids.Count}, isolated test and recovery, pending drift bank={score}, saves={PlayerPrefs.saves}";
   }
 }
}
'@
$code=$fixture.Replace('// MODE_API',$api).Replace('// FIELDS',$fields).Replace('// DYNAMIC',$methods)
Add-Type -TypeDefinition $code -CompilerOptions '/warn:0','/langversion:9.0'
'R164Race.cs SHA256 '+(Get-FileHash -LiteralPath $sourceFile.FullName).Hash
'Source method test with simulated scene, simulated PlayerPrefs and no physical headset'
[VRRacing.Desktop.R164Race]::Check()
