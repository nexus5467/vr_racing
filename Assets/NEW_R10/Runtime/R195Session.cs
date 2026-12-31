using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.55. Career settings belong to this player, never to a scene or build.
    public static class R195Session
    {
        public static int Mode,Field=8,Difficulty=1,Contact=1,Weather,Car;
        public static bool Configured,Blocked,Recovered;
        public static bool Testing {get;private set;}
        internal static int LastClose=-1;
        internal static bool Consumes=>Blocked||Time.frameCount<=LastClose;
        internal static bool Enabled {get;private set;}
        internal static bool Guided,Failed,Restored;
        internal static int Finishes,Wins,Longest,LastCar,LastMode,LastPosition,LastPoints;
        internal static float LastSeconds;
        internal static string TestDirectory;
        static bool loaded,damaged203;
        static int regularMode;
        internal static int Regular199=>R196Practice.Active?regularMode:Mode;
        internal static void BeginPractice(int stage){
            if(!R196Practice.Active)regularMode=Mode;
            R196Practice.Stage=stage;Mode=3;
        }
        internal static void EndPractice(){
            if(R196Practice.Active)Mode=regularMode;
            R196Practice.Stage=-1;R198Desert.Active=false;
        }

        [Serializable] sealed class Data {
            public int version,mode,car,field,level,contact,weather;
            public bool guided;
            public int finishes,wins,longest,lastCar,lastMode,lastPosition,lastPoints;
            public float lastSeconds;
            public string end;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Boot(){
            var args=Environment.GetCommandLineArgs();
            Testing=Application.isBatchMode||Array.IndexOf(args,"-r160probe")>=0;
            Enabled=!Testing||Array.IndexOf(args,"-journey195")>=0;
            TestDirectory=null;LastClose=-1;
            Configured=Blocked=Recovered=Guided=Failed=Restored=loaded=damaged203=false;
            Field=8;Difficulty=Contact=1;Mode=Weather=Car=0;
            Finishes=Wins=Longest=LastCar=LastMode=LastPosition=LastPoints=0;LastSeconds=0;
        }
        static string Folder=>R199Profiles.Root;
        static bool Read(string file){
            try{
                R199Profiles.Guard(file);
                if(!File.Exists(file)||new FileInfo(file).Length>16384)return false;
                var a=JsonUtility.FromJson<Data>(File.ReadAllText(file,Encoding.UTF8));
                if(a==null||a.version!=1||a.end!="finish"||(uint)a.mode>=4||(uint)a.car>=12||
                   (a.field!=4&&a.field!=6&&a.field!=8)||(uint)a.level>2||(uint)a.contact>2||(uint)a.weather>4||
                   a.finishes<0||(uint)a.wins>a.finishes||a.longest<0||(uint)a.lastCar>=12||
                   (uint)a.lastMode>=4||(uint)a.lastPosition>8||a.lastPoints<0||
                   float.IsNaN(a.lastSeconds)||float.IsInfinity(a.lastSeconds)||a.lastSeconds<0)return false;
                Mode=a.mode;Car=a.car;Field=a.field;Difficulty=a.level;Contact=a.contact;Weather=a.weather;
                Guided=a.guided;Finishes=a.finishes;Wins=a.wins;Longest=a.longest;LastCar=a.lastCar;
                LastMode=a.lastMode;LastPosition=a.lastPosition;LastSeconds=a.lastSeconds;LastPoints=a.lastPoints;
                return true;
            }catch(Exception){return false;}
        }
        internal static void SwitchSlot199(){
            loaded=Guided=Recovered=Failed=Restored=damaged203=false;
            Mode=Car=regularMode=Finishes=Wins=Longest=LastCar=LastMode=LastPosition=LastPoints=0;
            LastSeconds=0;EndPractice();Load();Configured=true;Blocked=true;
        }
        internal static void Load(){
            if(loaded||!Enabled)return;
            loaded=true;
            Field=R164Race.FieldSize; if(Field!=4&&Field!=6&&Field!=8)Field=8;
            Difficulty=R164Race.Difficulty;Contact=R164Race.ContactLevel;Weather=R170Weather.Mode;
            if(string.IsNullOrEmpty(Folder))return;
            string f=Path.Combine(Folder,"career-v1.json");
            if(Read(f))return;
            Restored=Read(f+".bak");
            Failed=damaged203=!Restored&&(File.Exists(f)||File.Exists(f+".bak"));
        }
        public static void Save(){
            if(!loaded||!Enabled||string.IsNullOrEmpty(Folder))return;
            try{
                var a=new Data{version=1,end="finish",mode=R196Practice.Active?regularMode:Mode,car=Car,field=Field,level=Difficulty,contact=Contact,
                    weather=Weather,guided=Guided,finishes=Finishes,wins=Wins,longest=Longest,lastCar=LastCar,
                    lastMode=LastMode,lastPosition=LastPosition,lastSeconds=LastSeconds,lastPoints=LastPoints};
                string f=Path.Combine(Folder,"career-v1.json");
                bool repairPair=damaged203;
                if(damaged203){
                    // NEW RC1. If both copies were bad, keep their original
                    // bytes outside the save rotation before writing defaults.
                    var suffix=".invalid-"+Guid.NewGuid().ToString("N");
                    foreach(string source in new[]{f,f+".bak"}){
                        R199Profiles.Guard(source);
                        if(!File.Exists(source))continue;
                        if(new FileInfo(source).Length>8388608)throw new IOException("oversize career");
                        File.Copy(source,source+suffix);
                    }
                    damaged203=false;
                }
                R199Profiles.Atomic(f,JsonUtility.ToJson(a),Restored,repairPair);
                Failed=Restored=false;
            }catch(Exception e){Failed=true;Debug.LogWarning("R195 career save "+e.GetType().Name);}
        }
        internal static void RecordSand200(R164Race r){
            if(!Configured||!r||!R199Season.Sand||!R196Practice.Completed||Recovered||r.CompletedStages!=1)return;
            int p=R199SandRace.Rank;
            Finishes++;if(p==1)Wins++;
            LastCar=Car;LastPosition=p;LastMode=0;
            LastSeconds=r.Elapsed;LastPoints=0;Save();
        }
        internal static void Record(R164Race r){
            if(!Configured||!r||!r.Finished||r.Practising||Recovered||Mode==3||r.CompletedStages!=7)return;
            Finishes++;if(Mode==0&&r.Position==1)Wins++;
            Longest=Math.Max(Longest,r.DriftChain);
            LastCar=Car;LastMode=Mode;LastPosition=Mode==0?r.Position:0;
            LastSeconds=r.Elapsed;LastPoints=r.DriftScore;
            Save();
        }
    }
}
