using System;
using System.IO;
using System.Text;
using UnityEngine;
using S=VRRacing.Desktop.R195Session;
using P=VRRacing.Desktop.R196Practice;
using H=VRRacing.Desktop.R198History;

namespace VRRacing.Desktop
{
    // NEW R14.59. A checkpoint owns a single event. It is consumed only on a
    // successful launch, never when the file is previewed or the car is loaded.
    internal static class R199Resume
    {
        [Serializable] internal sealed class Save
        {
            public int regular,version=1,car,mode,field,weather,level,contact,stage,course,position,passes,passed,task;
            public int points,chain,clean,lane;
            public float elapsed,station,high;
            public float[] splits,marks;
            public int kind,laps;
            public string history,season,sand;
            public bool career,recovered,alternate,consumed;
            public long utc;
            public Pack[] pack;
            public string end;
            internal bool Valid(){
                if(end!="grid199"||version!=1||consumed||utc<1||utc>DateTime.MaxValue.Ticks||
                    (uint)car>=12||(uint)mode>=4||(uint)weather>=5||(uint)level>=3||(uint)contact>=3||
                    (field!=4&&field!=6&&field!=8&&!(course==-2&&field==1))||
                    (uint)regular>=4||course< -2||course>6||(uint)stage>=7||course>=0&&course!=stage||
                    course!=-1&&mode!=3||course==-2&&stage!=1||
                    !(elapsed>=0&&elapsed<1000000)||!(station>=0&&station<R164Course.Finish)||
                    station<R164Course.Start(stage)||station>=R164Course.End(stage)||course==-2&&
                    (station<R198Desert.StartAt||station>=R198Desert.FinishAt)||
                    task< -1||task>=R196Career.TaskCount||chain<0||points<0||clean<0||passes<0||passed<0||
                    splits==null||splits.Length!=7||lane< -1||lane>1||
                    string.IsNullOrEmpty(history)||history.Length!=57||history[19]!='_'||
                    !long.TryParse(history.Substring(0,19),System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture,out long ts)||ts<=0||ts>DateTime.MaxValue.Ticks||
                    !Guid.TryParseExact(history.Substring(20,32),"N",out _)||
                    !history.EndsWith(".json",StringComparison.Ordinal))return false;
                if(!R200Event.Valid(kind,laps,field,course,elapsed,station,marks,level,false))return false;
                float total=0;
                for(int i=0;i<7;i++){
                    if(course==-1&&i<stage){if(!(splits[i]>=0))return false;total+=splits[i];}
                    else if(splits[i]!=-1)return false;
                }
                if(total>elapsed+.02f||!(high>=0&&high<30000))return false;
                if(mode==0){
                    if(pack==null||pack.Length!=field-1||position<1||position>field)return false;
                    foreach(var p in pack)if(p==null||!(p.distance>=0&&p.distance<R164Course.Finish)
                        ||!(Mathf.Abs(p.offset)<50)||p.lane< -1||p.lane>1)return false;
                }
                return true;
            }
            public string Track=>course==-2?R200Event.Name(kind):R164Race.StageName(stage);
        }
        [Serializable] internal sealed class Pack {public float distance,offset;public int lane;public bool right;}
        static string FilePath=>string.IsNullOrEmpty(R199Profiles.Root)?null:Path.Combine(R199Profiles.Root,"resume199.json");
        public static Save Saved {get;private set;}
        public static Save Data {get;private set;}
        public static bool Pending=>Data!=null&&!Resumed;
        public static bool Resumed {get;private set;}
        public static bool Grounded,Failed,Stowing;
        public static string Issue="";
        static bool neutral;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset(){
            Data=Saved=null;Resumed=Grounded=Failed=neutral=Stowing=false;Issue="";
        }
        internal static void Retry(){Data=null;Grounded=Failed=Resumed=neutral=Stowing=false;}
        internal static void Hall(){
            Reset();
            string f=FilePath;
            if(f==null||!File.Exists(f))return;
            try{
                R199Profiles.Guard(f);
                if(new FileInfo(f).Length>131072)throw new IOException();
                var x=JsonUtility.FromJson<Save>(File.ReadAllText(f));
                if(x!=null&&x.consumed)return;
                if(x==null||!x.Valid())throw new IOException();
                if(!string.IsNullOrEmpty(x.season)&&!R199Season.ValidTicket(x.season)){
                    Issue="该站已计分或赛季已更换";return;
                }
                Saved=x;
            }catch(Exception){Issue="续赛文件异常，请尝试恢复档案备份";}
        }
        static bool Write(Save x){
            try{
                string f=FilePath;
                if(f==null)return false;
                // NEW RC1. A consumed ticket must never fall back to a previous
                // checkpoint. Only replace its single live file after verification.
                R199Profiles.Guard(f);
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                string temp=f+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{
                    string text=JsonUtility.ToJson(x);
                    File.WriteAllText(temp,text,new UTF8Encoding(false));
                    if(new FileInfo(temp).Length>131072||File.ReadAllText(temp)!=text)return false;
                    if(File.Exists(f))File.Replace(temp,f,null);else File.Move(temp,f);
                    return true;
                }finally{if(File.Exists(temp))File.Delete(temp);}
            }catch(Exception e){Debug.LogWarning("R199 checkpoint "+e.GetType().Name);return false;}
        }
        public static bool CanStop(R164Race race){
            return race&&race.Started&&!race.Finished&&!P.Completed&&!P.Failed&&!Pending&&!R197Warp.Busy&&
                race.Elapsed>.15f&&!R164Course.Relocated&&race.Stage==R164Course.PlayerStage&&
                race.Progress<(P.Active?P.EndMetres:R164Course.Finish)-12;
        }
        public static bool Suspend(R164Race race,R195Recovery recovery){
            Issue="请驶过过渡区域，在路面上停赛";
            if(!CanStop(race)||!recovery||recovery.Busy||!recovery.Road199(out var lane,out var right))return false;
            var x=new Save{
                utc=DateTime.UtcNow.Ticks,end="grid199",regular=S.Regular199,car=race.Slot,mode=race.EventMode,stage=race.Stage,
                course=R198Desert.Active?-2:P.Active?P.Stage:-1,career=R198Campaign.Active,
                field=R198Desert.Active?R199SandRace.Cars:race.EventMode==0?R164Race.FieldSize:S.Field,
                level=R164Race.Difficulty,contact=R164Race.ContactLevel,weather=R170Weather.Mode,
                position=race.Position,elapsed=race.Elapsed,station=race.Progress,lane=lane,alternate=right,
                passes=race.Passes,passed=race.Passed,points=race.DriftScore,chain=race.DriftChain,
                high=race.High199,clean=race.CleanDrifts,task=R196Career.Selected,
                recovered=S.Recovered||(!P.Active&&race.Practising),season=R199Season.Token,
                kind=R200Event.Kind,laps=R200Event.Laps,marks=R200Event.Snapshot(),
                sand=R198Desert.Active?R199SandRace.Snapshot():"",splits=new float[7]
            };
            if(x.mode==0){
                var r=R162Rivals.Current;
                if(!r||r.Count!=x.field-1||(x.pack=r.Save199())==null){Issue="对手正在过门或冲线，请稍后再试";return false;}
            }
            for(int i=0;i<7;i++)x.splits[i]=race.Split(i);
            x.history=H.Checkpoint199(race);
            if(!x.Valid()){Issue="当前赛段无法保存，请驶至下一个安全位置";return false;}
            if(!Write(x)){Issue="无法写入续赛档，比赛仍暂停";return false;}
            Saved=x;Stowing=true;Issue="";
            R202Tape.Suspend(race,x);
            Debug.Log($"R199 SAVED car={x.car} course={x.course} field={x.field} stage={x.stage} at={x.station:F2} clock={x.elapsed:F3}");
            return true;
        }
        public static bool Arm(){
            var x=Saved;
            if(x==null||!x.Valid())return false;
            S.EndPractice();S.Car=x.car;S.Field=x.field==1?8:x.field;S.Mode=x.course==-1?x.mode:x.regular;S.Weather=x.weather;S.Contact=x.contact;S.Difficulty=x.level;
            S.Configured=true;S.Recovered=false;
            if(x.course==-2){R198Desert.Select(x.field,x.kind,x.laps);if(!R199SandRace.Restore(x.sand))return false;}
            else if(x.course>=0)S.BeginPractice(x.course);
            if(!string.IsNullOrEmpty(x.season)&&!R199Season.Restore(x.season))return false;
            R198Campaign.Active=x.career;
            if(!R198Campaign.Allowed(x.car))return false;
            R196Career.Select(x.task);
            Data=x;Resumed=neutral=Grounded=Failed=false;return true;
        }
        public static bool ReadyToDrive(float gas){
            if(!Grounded||Failed)return false;
            if(gas<=.045f)neutral=true;
            return neutral;
        }
        public static bool Consume(){
            if(!Pending||!Write(new Save{consumed=true,end="grid199"})){Failed=true;return false;}
            Resumed=true;Saved=null;
            S.Recovered=Data.recovered;
            Debug.Log($"R199 CONTINUE stage={Data.stage} at={R164Course.PlayerMetres:F2} clock={Data.elapsed:F3}");
            return true;
        }
    }
}
