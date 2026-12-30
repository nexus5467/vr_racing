param([string]$Runtime=(Join-Path $PSScriptRoot "../../../Assets/NEW_R10/Runtime"))
# Exercise the production season code in an in-memory assembly, with substitute scene inputs.
$ErrorActionPreference="Stop"
$mock=@"
using System;
using UnityEngine;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Linq;
using Cup=VRRacing.Desktop.R199Season;
using S=VRRacing.Desktop.R195Session;
namespace UnityEngine {
 public enum RuntimeInitializeLoadType {SubsystemRegistration}
 public class RuntimeInitializeOnLoadMethod:Attribute{public RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType t){}}
 public static class Debug{public static void Log(string m){} public static void LogWarning(string m){}}
 public static class Time{public static float time;}
 public static class JsonUtility{
  static JsonSerializerOptions flags=new JsonSerializerOptions{IncludeFields=true};
  public static T FromJson<T>(string text)=>JsonSerializer.Deserialize<T>(text,flags);
  public static string ToJson(object obj)=>JsonSerializer.Serialize(obj,flags);
 }
}
namespace VRRacing.Desktop {
 public static class Directory { public static void CreateDirectory(string path){} }
 public class FileInfo {public long Length;public FileInfo(string path){Length=File.files[path].Length;}}
 public static class File {
  public static Dictionary<string,string> files=new Dictionary<string,string>();
  public static bool blocked;
  public static bool Exists(string p)=>files.ContainsKey(p);
  public static string ReadAllText(string p,Encoding e)=>files[p];
  public static void WriteAllText(string p,string value,Encoding enc){if(blocked)throw new IOException();files[p]=value;}
  public static void Copy(string src,string dst){if(Exists(dst))throw new IOException();files[dst]=files[src];}
  public static void Move(string src,string dst){Copy(src,dst);files.Remove(src);}
  public static void Replace(string src,string dst,string bak){if(bak!=null)files[bak]=files[dst];files[dst]=files[src];files.Remove(src);}
 }
 public static class R195Session{
  public static int Car,Mode,Weather,Difficulty,Contact,Field;
  public static bool Recovered,Testing=true;
  public static void EndPractice(){}
 }
 public static class R198Drivers{public static string Name(int id)=>id.ToString();}
 public static class R198Campaign{
  public static bool Active;
  public static int UnlockLevel(int i)=>i==0?1:3;
  public static int Level=>2;
  public static bool Allowed(int i)=>!Active||i==0;
 }
 public static class R199Profiles{public static string Root="ProfileA";public static string Name=>"TEST";}
 public static class R170Weather{public static int Mode=>S.Weather;}
 public class R164Race{
  public bool Finished=true,Practising;
  public int Position=1,EventMode,Slot,CompletedStages=7,Finishers=8;
  public static int Difficulty=>S.Difficulty;
  public static int ContactLevel=>S.Contact;
  public static int FieldSize=>S.Field;
  public float Elapsed=633;
  public int[] ids=Enumerable.Range(0,8).ToArray();
  public int StandingDriver(int i)=>ids[i-1]-1;
  public float StandingTime(int i)=>i<=Finishers?632+i:-1;
  public static implicit operator bool(R164Race obj)=>obj!=null;
 }
 public static class SeasonRules199{
  static int checks;
  static void Check(bool good,string detail){if(!good)throw new Exception(detail);checks++;}
  static R164Race Start(int place){
   Cup.Hall();S.Car=9;
   Check(Cup.Enter()&&Cup.Active&&R198Campaign.Active&&S.Car==0,"eligible car");
   Check(S.Mode==0&&S.Field==8&&Cup.Round==Cup.Done&&!Cup.Invalid,"fixed rules");
   var race=new R164Race{Position=place};
   race.ids[0]=place-1;race.ids[place-1]=0;
   Cup.Bind(race);
   return race;
  }
  static void Win(int place){
   var race=Start(place);int n=Cup.Done,score=Cup.Points(0);
   Check(Cup.Tick(race)&&Cup.Counted&&Cup.Done==n+1,"accepted");
   Check(Cup.Points(0)==score+Cup.Award(place)&&Cup.Place(n,0)==place,"points");
   Check(!Cup.Tick(race,true)&&Cup.Done==n+1&&Cup.Token=="","idempotent");
  }
  static void Reboot(){Cup.Reset();Cup.Hall();}
  public static string Run(){
   Reboot();
   Check(Cup.Number==1&&Cup.Done==0&&Cup.Titles==0&&!Cup.Active,"empty");
   var test=Start(1);
   string ticket=Cup.Token;
   Cup.Cancel();
   Check(!Cup.Active&&!R198Campaign.Active&&Cup.Done==0,"cancel");
   Check(Cup.ValidTicket(ticket)&&!Cup.ValidTicket(null)&&!Cup.ValidTicket("")&&!Cup.ValidTicket("whatever")&&!Cup.Active&&!R198Campaign.Active,"read only checkpoint preview");
   Check(!Cup.Restore("whatever")&&Cup.Restore(ticket),"valid resume");
   Cup.Bind(test);
   test.Practising=true;
   Check(Cup.Tick(test)&&Cup.Invalid&&Cup.Done==0,"invalid practice");
   test=Start(1);S.Recovered=true;
   Check(Cup.Tick(test)&&Cup.Invalid&&Cup.Done==0,"invalid recovery");
   S.Recovered=false;
   test=Start(1);S.Difficulty=2;
   Check(Cup.Tick(test)&&Cup.Invalid&&Cup.Done==0,"modified rules");
   test=Start(1);test.ids[1]=0;
   Check(Cup.Tick(test)&&Cup.Invalid&&Cup.Done==0,"duplicate driver");
   test=Start(1);
   File.blocked=true;
   Check(Cup.Tick(test)&&Cup.Failed&&Cup.Done==0&&!Cup.Counted,"disk failure");
   Check(!Cup.Tick(test)&&Cup.Failed,"does not continually retry writing");
   File.blocked=false;
   Check(Cup.Tick(test,true)&&Cup.Counted&&Cup.Done==1,"recover disk");
   Reboot();
   Check(!Cup.ValidTicket(ticket)&&!Cup.Restore(ticket)&&Cup.Done==1&&Cup.Points(0)==25,"expired resume");
   Win(2);Check(Cup.Points(0)==Cup.Points(1)&&Cup.Rank(1)==1,"equal wins, latest result");
   Win(2);Win(1);Check(Cup.Points(0)==Cup.Points(1)&&Cup.Rank(0)==1,"reverse order");
   Win(1);Win(1);
   Check(Cup.Complete&&Cup.Champion==0&&Cup.Titles==1&&Cup.Points(0)==136,"title");
   Reboot();Check(Cup.Titles==1&&Cup.Complete&&!Cup.Enter()&&Cup.Champion==0,"title after restart");
   Check(Cup.NewSeason()&&Cup.Number==2&&Cup.Titles==1&&Cup.PreviousChampion==0&&Cup.Points(1)==0,"next year");
   Check(!Cup.NewSeason(),"cannot abandon active season");
   for(int n=0;n<6;n++)Win(8);
   Reboot();Check(Cup.Champion==7&&Cup.Titles==1&&Cup.NewSeason()&&Cup.PreviousChampion==7,"AI champion");
   test=Start(2);test.Finishers=7;UnityEngine.Time.time=10;
   Check(!Cup.Tick(test)&&Cup.Done==0,"wait for trailing cars");
   UnityEngine.Time.time=36;
   Check(!Cup.Tick(test)&&Cup.Done==0,"late eighth car still eligible after 26 seconds");
   UnityEngine.Time.time=56;
   Check(Cup.Tick(test)&&Cup.Counted&&Cup.Points(7)==0&&Cup.Points(0)==18&&Cup.Place(0,7)==9,"time out for DNF");
   string a=Path.Combine(R199Profiles.Root,"season199.json");
   string bytes=File.files[a];
   R199Profiles.Root="ProfileB";Cup.Hall();
   Check(Cup.Done==0&&Cup.Number==1&&Cup.Titles==0&&!Cup.ValidTicket(ticket),"separate profile");
   Win(3);
   R199Profiles.Root="ProfileA";Cup.Hall();
   Check(Cup.Number==3&&Cup.Done==1&&Cup.Points(0)==18&&File.files[a]==bytes,"return to original profile");
   File.files[a]="damaged";Reboot();
   Check(Cup.Restored&&!Cup.Damaged&&Cup.Number==3&&Cup.Done==0,"validated fallback");
   File.files[a+".bak"]="damaged";Reboot();
   Check(Cup.Damaged&&!Cup.Enter()&&File.files[a]=="damaged","do not overwrite broken previous data");
   R199Profiles.Root=null;Reboot();
   Check(!Cup.Enter(),"no persistent root");
   var rng=new Random(199);
   int[] pay={0,25,18,15,12,10,8,6,4};
   for(int y=0;y<100;y++){
    R199Profiles.Root="Fixture"+y;
    int[] sum=new int[8];
    for(int n=0;n<6;n++){
     var a1=Start(1);
     a1.ids=a1.ids.OrderBy(_=>rng.Next()).ToArray();
     a1.Position=Array.IndexOf(a1.ids,0)+1;
     Check(Cup.Tick(a1)&&Cup.Counted&&Cup.Done==n+1,"shuffle");
     for(int p=1;p<=8;p++){
      int id=a1.ids[p-1];sum[id]+=pay[p];Check(Cup.Points(id)==sum[id]&&Cup.Place(n,id)==p,"score sheet");
     }
     var order=Cup.Order();
     Check(order.Distinct().Count()==8&&Enumerable.Range(0,7).All(k=>sum[order[k]]>=sum[order[k+1]]),"sorted");
    }
    Reboot();
    Check(Cup.Complete&&Cup.Titles==(Cup.Champion==0?1:0)&&Cup.Points(Cup.Champion)==sum.Max(),"winner");
   }
   return "PASS "+checks+" season assertions, 100 randomized six-round championships, tie-breaks, DNF, resume, fallback, disk failure, duplicate owner, player and AI titles";
  }
 }
}
"@
$core=[IO.File]::ReadAllText("$Runtime/R199Season.cs")
$code=$mock+[Environment]::NewLine+$core.Substring($core.IndexOf('namespace VRRacing.Desktop'))
Add-Type -TypeDefinition $code -WarningAction SilentlyContinue -IgnoreWarnings
[VRRacing.Desktop.SeasonRules199]::Run()
