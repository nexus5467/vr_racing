using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using S=VRRacing.Desktop.R195Session;
using P=VRRacing.Desktop.R196Practice;

namespace VRRacing.Desktop
{
    // NEW R14.58. One file per start keeps a lengthy career off the race hot path.
    // The first checkpoint is already an interruption record if the process dies.
    [DefaultExecutionOrder(2080),DisallowMultipleComponent]
    public sealed class R198History : MonoBehaviour
    {
        public enum Outcome { Interrupted, Leave, Retry, Finish, Practice, Roam, Suspended }
        [Serializable]
        public sealed class Entry {
            public int version;
            public long utc;
            public string id;
            public int car,weather,mode,field,level,contact,course;
            public bool finale;
            public bool career,favourite,archived,recovered,best;
            public Outcome outcome;
            public int kind,laps;
            public float[] marks;
            public bool outOfTime,outOfRace,wonChase;
            public string Label200=>R200Event.Result(kind,outOfTime,outOfRace,wonChase);
            public int position,stage,passes,passed,points,chain;
            public float seconds,station,previous;
            public float[] parts;
            public string end;
            [NonSerialized] internal bool useBackup;
            internal bool Valid(){
                if(version!=1||end!="race"||utc<DateTime.MinValue.Ticks+1||utc>DateTime.MaxValue.Ticks||
                   !Guid.TryParseExact(id,"N",out _)||(uint)car>=12||(uint)weather>=5||(uint)mode>=4||
                   (field!=4&&field!=6&&field!=8&&!(kind==4&&field==1))||(uint)level>2||(uint)contact>2||course< -2||course>6||
                   (uint)outcome>(uint)Outcome.Suspended||(uint)stage>6||(uint)position>8||passes<0||passed<0||
                   points<0||chain<0||!(seconds>=0&&seconds<10000000)||!(station>=0&&station<=25000)||
                   !(previous>=-1&&previous<float.PositiveInfinity)||parts==null||parts.Length!=7)return false;
                if(!R200Event.Valid(kind,laps,field,course,seconds,station,marks,level,true))return false;
                foreach(float t in parts)if(!(t>=-1&&t<=seconds+.05f))return false;
                return true;
            }
            internal string Filename=>utc.ToString("D19",CultureInfo.InvariantCulture)+"_"+id+".json";
            public string Title=>kind!=0?R200Event.Name(kind)+(kind==1?" · "+laps+" 圈":""):course==-2?(mode==0?"绯红沙海 · 竞速":mode==1?"绯红沙海 · 计时":"绯红沙海"):course>=0?R164Race.StageName(course)+"练习":R195Event.ModeName(mode);
            public string Status {
                get {
                    switch(outcome){
                        case Outcome.Suspended:return "已保存进度";
                        case Outcome.Leave:return "中途退出";
                        case Outcome.Retry:return "重新开始";
                        case Outcome.Finish:return kind>0?Label200:"正式完赛";
                        case Outcome.Practice:return "练习完成";
                        case Outcome.Roam:return "漫游完成";
                        default:return "意外中断";
                    }
                }
            }
            public string When=>new DateTime(utc,DateTimeKind.Utc).ToLocalTime().ToString("yyyy.MM.dd  HH:mm",CultureInfo.InvariantCulture);
        }

        static readonly List<Entry> entries=new List<Entry>();
        static string folder;
        static bool indexed;
        public static bool Failed {get;private set;}
        public static int Damaged {get;private set;}
        public static int Count {get{Index();return entries.Count;}}
        public static Entry At(int index){Index();return (uint)index<entries.Count?entries[index]:null;}
        static string Root(){
            if(!S.Enabled)return null;
            string p=R199Profiles.Root;
            return string.IsNullOrWhiteSpace(p)?null:Path.Combine(p,"History");
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Boot(){
            folder=null;indexed=Failed=false;Damaged=0;entries.Clear();
        }
        public static void Load(){
            string root=Root();
            if(folder==root)return;
            folder=root;indexed=Failed=false;Damaged=0;entries.Clear();
        }
        // Only called from the history page. A bad row never discards later races.
        static Entry Read(string path,string name){
            try{
                if(!File.Exists(path)||new FileInfo(path).Length>8192)return null;
                var e=JsonUtility.FromJson<Entry>(File.ReadAllText(path,Encoding.UTF8));
                return e!=null&&e.Valid()&&e.Filename==name?e:null;
            }catch(Exception){return null;}
        }
        static void Index(){
            if(indexed)return;
            entries.Clear();Damaged=0;
            if(folder==null)return;
            try{
                if(Directory.Exists(folder)){
                    foreach(string item in Directory.EnumerateFiles(folder,"*.json")){
                        string name=Path.GetFileName(item);
                        var entry=Read(item,name);
                        if(entry==null){
                            entry=Read(item+".bak",name);
                            if(entry==null){Damaged++;continue;}
                            entry.useBackup=true;
                        }
                        entries.Add(entry);
                    }
                    entries.Sort((a,b)=>b.utc.CompareTo(a.utc));
                }
                indexed=true;
            }catch(Exception e){Failure(e);indexed=true;}
        }
        static void Failure(Exception e){
            Failed=true;
            Debug.LogWarning("R198 history "+e.GetType().Name);
        }
        static bool Save(Entry e){
            if(folder==null||folder!=Root()||e==null||!e.Valid()){Failed=true;return false;}
            try{
                Directory.CreateDirectory(folder);
                string path=Path.Combine(folder,e.Filename);
                string tmp=path+".tmp",bak=path+".bak";
                File.WriteAllText(tmp,JsonUtility.ToJson(e),new UTF8Encoding(false));
                if(File.Exists(path))File.Replace(tmp,path,e.useBackup?null:bak);
                else File.Move(tmp,path);
                e.useBackup=Failed=false;
                return true;
            }catch(Exception x){Failure(x);return false;}
        }
        public static bool Mark(Entry row,bool archive){
            if(row==null||!indexed||!entries.Contains(row))return false;
            bool before=archive?row.archived:row.favourite;
            if(archive)row.archived=!before;else row.favourite=!before;
            if(Save(row))return true;
            if(archive)row.archived=before;else row.favourite=before;
            return false;
        }
        public static void Bind(R164Race owner){
            if(!S.Enabled||!owner||!owner.ConfiguredRace)return;
            Load();
            var component=owner.GetComponent<R198History>();
            if(!component)component=owner.gameObject.AddComponent<R198History>();
            component.race=owner;
        }
        public static void Leaving(R164Race owner,bool toHall){
            if(!owner||!owner.TryGetComponent<R198History>(out var tracker))return;
            tracker.Complete(toHall?(R199Resume.Stowing?Outcome.Suspended:Outcome.Leave):Outcome.Retry);
        }
        internal static string Checkpoint199(R164Race owner){
            if(!owner||!owner.TryGetComponent<R198History>(out var t))return null;
            t.Begin();t.Checkpoint();return t.current?.Filename;
        }
        R164Race race;
        Entry current;
        int lastStage=-1;
        float checkpointAt;
        bool settled,paused;
        void Snapshot(){
            if(!race||current==null)return;
            current.position=R199SandRace.Racing?R199SandRace.Rank:race.EventMode==0?Mathf.Clamp(race.Position,1,current.field):0;
            current.stage=Mathf.Clamp(race.Stage,0,6);
            current.passes=R199SandRace.Racing?R199SandRace.Passes:race.Passes;current.passed=race.Passed;
            current.points=race.DriftScore;current.chain=race.DriftChain;
            current.seconds=race.Elapsed;
            current.station=Mathf.Clamp(race.Progress,0,25000);
            current.best=race.NewBest;
            if(current.kind>0){
                if(current.marks==null||current.marks.Length!=R200Event.Checks)current.marks=R200Event.Snapshot();
                current.outOfTime=R200Event.Expired;
                current.outOfRace=R199SandRace.PlayerOut;current.wonChase=R199SandRace.ChaseWon;
            }
            current.recovered|=S.Recovered||(current.course==-1&&race.EventMode!=3&&race.Practising);
            for(int i=0;i<7;i++)current.parts[i]=race.Split(i);
        }
        void Begin(){
            if(current!=null||!race||!race.Started||(uint)race.Slot>=12)return;
            R201Bank.Begin();
            if(R199Resume.Resumed&&folder!=null){
                string file=R199Resume.Data.history,path=Path.Combine(folder,file);
                current=Read(path,file)??Read(path+".bak",file);
                if(current!=null){
                    R202Finale.Engaged=current.finale;current.outcome=Outcome.Interrupted;indexed=false;return;
                }
            }
            current=new Entry{
                version=1,utc=DateTime.UtcNow.Ticks,id=Guid.NewGuid().ToString("N"),end="race",
                car=race.Slot,weather=R170Weather.Mode,mode=R198Desert.Active?(R199SandRace.Racing?0:1):race.EventMode,
                kind=R200Event.Kind,laps=R200Event.Laps,
                field=R200Event.Timed?1:R199SandRace.Racing?R199SandRace.Cars:race.EventMode==0?R164Race.FieldSize:S.Field,level=R164Race.Difficulty,contact=R164Race.ContactLevel,
                course=R198Desert.Active?-2:P.Active?P.Stage:-1,
                finale=R202Finale.Engaged,career=R198Campaign.Active,previous=race.PreviousBest,parts=new float[7]
            };
            // Re-index on the next visit rather than retaining an old open-event view.
            indexed=false;
        }
        void Checkpoint(){
            if(current==null||settled)return;
            Snapshot();
            lastStage=current.stage;checkpointAt=current.seconds+30;
            Save(current);
        }
        void Complete(Outcome reason){
            if(settled)return;
            Begin();
            if(current==null)return;
            Snapshot();
            if(current.course!=-1&&P.Completed)reason=current.course==-2&&!current.recovered?Outcome.Finish:Outcome.Practice;
            else if(race&&race.Finished){
                if(current.mode==3)reason=Outcome.Roam;
                else reason=(current.recovered||race.Practising||race.CompletedStages!=7)?Outcome.Practice:Outcome.Finish;
            }
            current.outcome=reason;
            settled=Save(current);
            if(settled){R201Bank.Settle(current);R202Finale.Depart(current);}
            indexed=false;
            if(S.Testing)Debug.Log($"R198 HISTORY status={reason} mode={current.mode} course={current.course} stage={current.stage} slot={current.car} seconds={current.seconds:F3} saved={settled}");
        }
        void LateUpdate(){
            if(settled||!race||!race.Started)return;
            Begin();
            if(current==null)return;
            if(race.Finished||P.Completed){Complete(Outcome.Interrupted);return;}
            bool hold=S.Blocked||Time.timeScale<=0;
            if(current.stage!=race.Stage||lastStage<0||race.Elapsed>=checkpointAt||(hold&&!paused))Checkpoint();
            paused=hold;
        }
        void OnApplicationPause(bool pause){if(pause)Checkpoint();}
        void OnApplicationQuit(){Complete(Outcome.Interrupted);}
        void OnDisable(){Complete(Outcome.Interrupted);}
    }
}
