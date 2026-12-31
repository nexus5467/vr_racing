# NEW RC1, R14.62 archive regression with updated reward assertions. Compile the actual account, driver archive and campaign in memory.
# Run in a clean PowerShell 7.4+ process. Creates only isolated synthetic saves.
param(
    [string]$Runtime=(Join-Path $PSScriptRoot '../../../Assets/NEW_R10/Runtime'),
    [string]$Career=$Runtime,
    [string]$Output=[IO.Path]::GetTempPath()
)
$ErrorActionPreference='Stop'
$wallet=[IO.File]::ReadAllText((Join-Path $Runtime 'R201Bank.cs'))
$profiles=[IO.File]::ReadAllText((Join-Path $Runtime 'R199Profiles.cs'))
$campaign=[IO.File]::ReadAllText((Join-Path $Career 'R198Campaign.cs'))
$finale=[IO.File]::ReadAllText((Join-Path $Runtime 'R202Finale.cs'))
$code=@'
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using VRRacing.Desktop;
using S=VRRacing.Desktop.R195Session;
using Bank=VRRacing.Desktop.R201Bank;
using F=VRRacing.Desktop.R202Finale;
using Driver=VRRacing.Desktop.R199Profiles;
using Career=VRRacing.Desktop.R198Campaign;
using Cup=VRRacing.Desktop.R199Season;
using History=VRRacing.Desktop.R198History;
namespace UnityEngine {
 public static class Debug {public static void LogWarning(string s){}}
 public static class PlayerPrefs {
   public static float GetFloat(string key,float v)=>v;
   public static int GetInt(string key,int v)=>v;
 }
 public static class JsonUtility {
   static readonly System.Text.Json.JsonSerializerOptions options=new(){IncludeFields=true};
   public static string ToJson(object x)=>System.Text.Json.JsonSerializer.Serialize(x,options);
   public static T FromJson<T>(string s)=>System.Text.Json.JsonSerializer.Deserialize<T>(s,options);
 }
 public enum RuntimeInitializeLoadType {SubsystemRegistration}
 public class RuntimeInitializeOnLoadMethodAttribute:Attribute {
   public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType x){}
 }
 public static class Application {public static string persistentDataPath=>throw new Exception("real profile access");}
}
namespace VRRacing.Desktop{
 public static class R195Session {public const bool Testing=true;public static string TestDirectory;public static int Mode,Weather,Field,Difficulty;}
 public static class R171Event {public const int Night=4;}
 public static class R196Career {public const int TaskCount=12;public static int CampaignXP;public static bool Failed;}
 public static class R199Season {
    public static int Number=1,Done,Position=1,Titles;
    public static bool Active;
    public static bool Complete=>Done==6;
    public static bool Invalid,Failed,Damaged,Counted;
    public static int Rank(int slot)=>Position;
 }
 public class R198History {
    public enum Outcome {Interrupted,Leave,Retry,Finish,Practice,Roam,Suspended}
    public sealed class Entry {
      public string id=Guid.NewGuid().ToString("N");
      public bool recovered,outOfTime,outOfRace,wonChase,career,finale;
      public int contact=1,stage=6,passes,points,chain;
      public float[] parts={12,18,20,12,12,20,26}; public long utc=DateTime.UtcNow.Ticks;
      public float seconds=120;
      public int car,mode,kind,laps=3,weather,course=-1,level,position=1,field=8;
      public Outcome outcome=Outcome.Finish;
    }
 }
}
'@
foreach($source in @($wallet,$profiles,$campaign,$finale)){
 $code+=$source.Substring($source.IndexOf("namespace VRRacing.Desktop"))
}
$code+=@'
public static class BankTrial {
 static int checks;
 static void Test(bool pass,string text){
    checks++;
    if(!pass)throw new Exception(text+" at "+checks+" balance="+Bank.Balance+" note="+Bank.Notice);
 }
 static void Start(string name){
    S.TestDirectory=name;
    Cup.Number=1;Cup.Position=1;Cup.Done=0;Cup.Titles=0;Cup.Active=false;Cup.Invalid=Cup.Failed=Cup.Damaged=Cup.Counted=false;
    R196Career.CampaignXP=0;Career.Active=false;
    Bank.Load();
 }
 static void Reload(){Bank.Reset();Bank.Load();}
 static void Rejected(History.Entry row){
    int v=Bank.Balance;
    Bank.Settle(row);
    Test(Bank.Balance==v,"invalid payment");
 }
 public static string Run(string root){
    Start(Path.Combine(root,"account"));
    var file=Path.Combine(S.TestDirectory,Bank.FileName);
    Test(Bank.Count==1&&Bank.Balance==5000&&Bank.Earned==0&&Bank.Owned(0),"fresh");
    Test(!Bank.Owned(5)&&!Bank.Owned(9)&&Bank.Tier(5,0)==0&&Bank.Equipped(5,0)==0,"not owned");
    Career.Active=true;
    Test(!Career.Allowed(9)&&!Career.Allowed(1)&&Career.Allowed(0),"active");
    Career.Active=false;
    Test(Career.Allowed(9)&&Career.Allowed(1),"free");
    Test(!Bank.Buy(1)&&!Bank.Buy(-1)&&!Bank.Buy(12)&&!Bank.Buy(0),"locked");
    Test(!Bank.Equip(5,0,1)&&!Bank.Equip(0,1,2)&&!Bank.Equip(0,3,1)&&!Bank.Equip(0,2,4),"bad level");
    Test(Bank.Buy(9)&&Bank.Balance==2200&&!Bank.Buy(9)&&!Bank.Buy(5),"payment");
    Test(Bank.Equip(9,0,1)&&Bank.Equip(9,0,2)&&Bank.Balance==550,"upgrade");
    Test(!Bank.Equip(9,0,3)&&Bank.Balance==550,"no debt");
    Test(Bank.Equip(9,0,0)&&Bank.Equipped(9,0)==0&&Bank.Tier(9,0)==2,"stock");
    Test(Bank.Equip(9,0,1)&&Bank.Equip(9,0,2)&&Bank.Balance==550,"free swap");
    Reload();
    Test(Bank.Equipped(9,0)==2&&Bank.Balance==550&&Bank.Owned(9),"reload");
    var sample=new History.Entry();
    foreach(var reason in Enum.GetValues<History.Outcome>()){
       if(reason==History.Outcome.Finish)continue;
       sample.outcome=reason;Rejected(sample);
    }
    Rejected(new History.Entry{recovered=true});
    Rejected(new History.Entry{mode=3});
    Rejected(new History.Entry{course=0});
    Rejected(new History.Entry{course=-2,kind=4,mode=1,outOfTime=true});
    Rejected(new History.Entry{career=true,car=5});
    Rejected(new History.Entry{seconds=float.NaN});
    sample=new History.Entry{career=true};
    Bank.Begin();Bank.Settle(sample);Bank.Settle(sample);
    Test(Bank.RaceBonus==5400&&Bank.Balance==5950,"prize once");
    Reload();Rejected(sample);
    Test(Bank.RaceReward(new History.Entry{kind=2,course=-2,outOfRace=true,position=7})==240,"classified");
    Test(Bank.RaceReward(new History.Entry{kind=3,course=-2,wonChase=true,position=5})==1900,"chase");
    Test(Bank.RaceReward(new History.Entry{kind=4,course=-2,mode=1,level=2})==2000,"clock");
    Test(Bank.RaceReward(new History.Entry{kind=1,course=-2,laps=2,position=4})==900,"circuit");
    Test(Driver.Backup(),"archive");
    int before=Bank.Balance;
    Test(Bank.Buy(5)&&Bank.Balance<before,"purchase after archive");
    Test(Driver.Restore(false),"restore archive");Bank.Load();
    Test(!Bank.Owned(5)&&Bank.Balance==before&&Bank.Equipped(9,0)==2,"snapshot");
    Rejected(sample);
    Test(Driver.Restore(true),"restore before recovery");Bank.Load();
    Test(Bank.Owned(5)&&Bank.Balance==before-3600,"undo");
    for(int i=1;i<3;i++){
       Test(Driver.Select(i),"switch");Bank.Load();
       Test(Bank.Count==1&&Bank.Balance==5000&&!Bank.Owned(9)&&Bank.Equipped(9,0)==0,"isolation");
       Bank.Settle(sample);Test(Bank.Balance==10400,"slot-scoped payment");
    }
    Test(Driver.Select(0),"first");Bank.Load();Rejected(sample);
    Test(Bank.Owned(5)&&Bank.Balance==before-3600,"first unchanged");
    // Simulate write failure by denying replacement of the backup path.
    string bak=file+".bak";
    File.Move(bak,bak+".safe");
    Directory.CreateDirectory(bak);
    int pre=Bank.Balance;
    Test(!Bank.Equip(0,1,1)&&Bank.Equipped(0,1)==0&&Bank.Balance==pre&&Bank.Failed,"I/O failure");
    var claim=new History.Entry();
    Bank.Settle(claim);
    Test(!Driver.Select(1)&&Bank.Balance==pre,"no accidental slot transfer");
    Directory.Delete(bak,false);
    File.Move(bak+".safe",bak);
    Test(Bank.Flush()&&Bank.Balance==pre+5000,"credit retry");
    Rejected(claim);
    Test(Bank.Equip(0,1,1),"fresh primary");
    File.WriteAllText(file,"{broken}");
    Reload();
    Test(!Bank.Failed&&Bank.Balance==pre+5000&&Bank.Tier(0,1)==0,"fallback backup");
    File.WriteAllText(file,"{broken}");File.WriteAllText(bak,"{broken}");
    Reload();
    Test(Bank.Failed&&!Bank.Buy(5)&&!Bank.Equip(0,1,1)&&File.ReadAllText(file)=="{broken}","preserve corrupt");
    // An old driver's eligibility and existing career/season milestones carry over.
    string old=Path.Combine(root,"old");
    Directory.CreateDirectory(old);
    File.WriteAllText(Path.Combine(old,"resume199.json"),"{}");
    Start(old);
    Test(Bank.Count==3&&Bank.Owned(9)&&Bank.Owned(5)&&!Bank.Owned(1),"v60 lv1");
    string high=Path.Combine(root,"high");
    Directory.CreateDirectory(high);
    File.WriteAllText(Path.Combine(high,"progress-v2.json"),"{}");
    S.TestDirectory=high;R196Career.CampaignXP=660;Cup.Done=4;Cup.Counted=true;
    Bank.Load();Bank.LevelUp();Bank.Series();Reload();
    Test(Bank.Count==11&&!Bank.Owned(3)&&Bank.Balance==5000,"legacy unlocks");
    Start(Path.Combine(root,"seasons"));
    R196Career.CampaignXP=100;Bank.LevelUp();Bank.LevelUp();
    Test(Bank.LevelBonus==2000&&Bank.Balance==7000,"single level");
    R196Career.CampaignXP=960;Bank.LevelUp();
    Test(Bank.LevelBonus==20000&&Bank.Balance==25000,"multi level");
    Reload();Bank.LevelUp();
    Test(Bank.LevelBonus==0&&Bank.Balance==25000,"level once");
    Cup.Done=2;Cup.Counted=false;Bank.Series();
    Test(Bank.Last==0,"no invalid chapter");
    Cup.Counted=true;
    for(int i=1;i<=3;i++){
       Cup.Number=i;Cup.Position=i==1?1:i==2?3:5;
       for(int n=1;n<=6;n++){
           Cup.Done=n;Bank.Begin();int prior=Bank.Balance;
           Bank.Series();Bank.Series();
           int bonus=n%2==0?(n/2+1)*1000:0;
           int finish=n==6?(i==1?10000:i==2?6000:3000):0;
           Test(Bank.ChapterBonus==bonus&&Bank.SeasonBonus==finish&&Bank.Balance==prior+bonus+finish,"series");
           int post=Bank.Balance;
           Reload();Bank.Series();Test(Bank.Balance==post,"series restart");
       }
    }
    Cup.Number=4;Cup.Done=2;int priorPending=Bank.Balance;
    Reload();Test(Bank.Balance==priorPending+2000,"recover committed checkpoint");
    Cup.Done=1;Bank.Series();Cup.Done=2;Bank.Series();
    Test(Bank.Balance==priorPending+2000,"stale series");
    for(int i=0;i<90;i++)Bank.Settle(new History.Entry{career=true,level=2,weather=4});
    for(int slot=0;slot<12;slot++){
       if(slot>0)Test(Bank.Buy(slot),"all purchases");
       for(int part=0;part<3;part++){
          for(int tier=1;tier<=3;tier++){
             int balance=Bank.Balance;
             Test(Bank.Equip(slot,part,tier)&&Bank.Tier(slot,part)==tier&&
                 balance-Bank.Balance==Bank.Cost(slot,part,tier),"upgrade all");
          }
          int post=Bank.Balance;
          for(int tier=2;tier>=0;tier--)
             Test(Bank.Equip(slot,part,tier)&&Bank.Tier(slot,part)==3&&Bank.Balance==post,"all swap");
          Test(Bank.Equip(slot,part,3),"all refit");
       }
    }
    Reload();Test(Bank.Count==12&&Bank.Balance>=0,"full garage");
    for(int slot=0;slot<12;slot++)for(int part=0;part<3;part++)
       Test(Bank.Equipped(slot,part)==3&&Bank.Tier(slot,part)==3,"max retained");
    // Preserve a purchased Hypercar and its paid upgrades in the same transaction.
    Cup.Titles=1;Cup.Counted=true;Bank.Series();Bank.Begin();int all=Bank.Balance;
    var champion=new History.Entry{career=true,finale=true,level=2};
    Bank.Settle(champion);
    Test(F.Cleared&&F.FinishedNow&&F.BestLevel==2&&Bank.Count==12&&Bank.Equipped(3,0)==3&&Bank.Balance==all+6000,"pre-owned victory");
    Reload();Rejected(champion);
    Test(F.Cleared&&Bank.Tier(3,0)==3,"upgrade retained");
    // A title without a successful valid finish grants only entry, not a gift.
    Start(Path.Combine(root,"qualifier"));
    Bank.Settle(new History.Entry{career=true,finale=true});
    Test(!Bank.Owned(3)&&!F.Champion&&!F.Cleared,"no championship");
    Cup.Titles=1;Cup.Number=2;
    Reload();
    Test(F.Champion&&!F.Cleared,"existing season title");
    Cup.Titles=0;
    File.WriteAllText(Path.Combine(S.TestDirectory,Bank.FileName),"{broken}");
    Reload();Test(F.Champion&&!F.Cleared,"protected old crown");
    for(int i=0;i<13;i++){
       var x=new History.Entry{career=true,finale=true};
       switch(i){
         case 0:x.field=6;break;
         case 1:x.finale=false;break;
         case 2:x.career=false;break;
         case 3:x.stage=5;break;
         case 4:x.weather=2;break;
         case 5:x.position=2;break;
         case 6:x.contact=2;break;
         case 7:x.recovered=true;break;
         case 8:x.parts[2]=-1;break;
         case 9:x.outcome=History.Outcome.Practice;break;
         case 10:Cup.Active=true;break;
         case 11:x.course=-2;break;
         case 12:x.mode=1;break;
       }
       Bank.Begin();Bank.Settle(x);Cup.Active=false;
       Test(!F.FinishedNow&&!F.Cleared&&!Bank.Owned(3),"no invalid medal "+i);
    }
    var won=new History.Entry{career=true,finale=true};
    int priorWin=Bank.Balance;
    Bank.Settle(won);
    Test(Bank.Balance==priorWin+5400&&F.FinishedNow&&F.Cleared&&F.BestLevel==0&&F.BestTime==120&&Bank.Owned(3),"first clear");
    Bank.Begin();Bank.Settle(won);
    Test(!F.FinishedNow&&Bank.Balance==priorWin+5400,"clear once per ID");
    File.WriteAllText(Path.Combine(S.TestDirectory,Bank.FileName),"broken");
    Reload();Test(Bank.Owned(3)&&F.Cleared&&F.BestLevel==0&&Bank.Balance==priorWin+5400,"protected first medal");
    Career.Active=true;
    Test(Career.Level==1&&Career.Allowed(3)&&!Career.Allowed(2),"gift rank exception");
    var rep=new History.Entry{career=true,finale=true,car=3,seconds=114};
    Bank.Begin();Bank.Settle(rep);
    Test(!F.FinishedNow&&Bank.RaceBonus==5400&&F.BestTime==114&&Bank.Count==2,"same medal faster");
    Bank.Begin();Bank.Settle(new History.Entry{career=true,finale=true,car=3,level=2});
    Test(F.FinishedNow&&F.BestLevel==2&&F.Winner==3&&F.BestTime==120&&F.Title=="浮岛传奇","gold medal");
    Bank.Begin();Bank.Settle(new History.Entry{career=true,finale=true,level=1,seconds=93});
    Test(!F.FinishedNow&&F.BestLevel==2&&F.BestTime==120,"no medal downgrade");
    Start(Path.Combine(root,"goals"));
    for(int i=0;i<12;i++){
       var goal=new History.Entry{car=i,passes=2,weather=2};
       if(i==2)goal.mode=1;
       if(i==5||i==7||i==10)goal.course=-2;
       if(i==7)goal.kind=1;
       if(i==8||i==9){goal.mode=2;goal.points=120;goal.chain=2;}
       if(i==10){goal.kind=3;goal.wonChase=true;}
       Bank.Settle(goal);Bank.Settle(goal);
       Test(F.Master(i)&&F.Mastered==i+1,"model tag "+i);
    }
    Test(F.Streak==9&&F.BestStreak==9&&F.DailyCount==1&&F.TodayDone,"streak and one daily");
    F.Depart(new History.Entry{outcome=History.Outcome.Suspended});
    Test(F.Streak==9,"save preserves streak");
    F.Depart(new History.Entry{outcome=History.Outcome.Leave});
    Test(F.Streak==0&&F.BestStreak==9,"withdrawal breaks streak");
    Bank.Settle(new History.Entry{position=1});Bank.Settle(new History.Entry{position=4});
    Test(F.Streak==0,"loss breaks streak");
    Start(Path.Combine(root,"calendar"));
    for(int i=8;i>=0;i--){
       long when=DateTime.Today.AddDays(-i).AddHours(12).ToUniversalTime().Ticks;
       var run=new History.Entry{utc=when,weather=1};
       Bank.Settle(run);Bank.Settle(new History.Entry{utc=when,weather=1});
       Test(F.DailyCount==9-i,"one stamp/day "+i);
    }
    Bank.Settle(new History.Entry{utc=DateTime.Today.AddDays(2).ToUniversalTime().Ticks,weather=1});
    Bank.Settle(new History.Entry{utc=DateTime.Today.AddDays(-8).ToUniversalTime().Ticks,weather=1});
    Test(F.DailyCount==9,"clock guard");
    // Byte-for-byte replay restore, including the maximum allowed per entry.
    foreach(var filename in new[]{"race202.bin","pending202.bin"}){
       string p=Path.Combine(S.TestDirectory,filename);
       var bytes=new byte[8*1024*1024];
       new Random(857).NextBytes(bytes);
       File.WriteAllBytes(p,bytes);File.WriteAllBytes(p+".bak",new byte[]{3,2,1});
       Test(Driver.Backup(),"archive "+filename);
       File.WriteAllBytes(p,new byte[]{0});File.WriteAllBytes(p+".bak",new byte[]{9});
       Test(Driver.Restore(false),"restore "+filename);
       Bank.Load();
       Test(File.ReadAllBytes(p).AsSpan().SequenceEqual(bytes)&&File.ReadAllBytes(p+".bak")[0]==3&&F.DailyCount==9,"restore replay and medals");
    }
    Test(Driver.Select(1),"different slot");Bank.Load();
    Test(F.DailyCount==0&&!F.Cleared&&F.Mastered==0,"no achievement transfer");
    Test(Driver.Select(0),"original slot");Bank.Load();
    Test(F.DailyCount==9,"restore daily");
    return $"PASS {checks} checks, actual bank, progression and driver archives. Old and new champions, purchase before or after free award, save recovery, deduplication, 12 model goals, daily rollover, streaks, 3 profiles and 8 MiB replay backups.";
 }
}
'@
Add-Type -TypeDefinition $code -IgnoreWarnings -WarningAction SilentlyContinue
$test=[IO.Directory]::CreateDirectory((Join-Path $Output ("garage-"+[guid]::NewGuid().ToString("N"))))
[BankTrial]::Run($test.FullName)
