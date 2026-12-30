using System;
using System.IO;
using System.Text;
using UnityEngine;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.56. Read the same crossing, drift and order events as R164Race.
    // No extra HUD, physics pass, input listener or scene-persistent GameObject.
    [DisallowMultipleComponent, DefaultExecutionOrder(2050)]
    public sealed class R196Career : MonoBehaviour
    {
        public const int TaskCount=6, BadgeCount=8, CarCount=12;
        const int Limit=720;
        static readonly string[] tasks={"七段远征","登上领奖台","穿行车阵","雨夜归航","分秒必争","弯道艺术"};
        static readonly string[] goals={
            "完成七段全程","全程竞速进入前三","全程竞速超车 3 次并完赛",
            "城市雨夜跑完全程","计时挑战 12 分钟内完赛","漂移挑战有效漂移 1 次并完赛"
        };
        static readonly string[] badges={
            "初次冲线","冠军车手","左右开弓","迎战秒表","不惧风雨","三车随行","百折不挠","全能车手"
        };
        static readonly string[] criteria={
            "首次正式完赛","全程竞速夺冠","正式完赛且漂移连段达到 2",
            "完成一次计时挑战","城市雨夜正式完赛","用 3 款车分别正式完赛",
            "累计正式完赛 10 次","六项挑战各完成一次"
        };

        [Serializable]
        public struct Stats {
            public int Starts,Finishes,Wins,BestDrift;
            public double Metres,Seconds;
            public float TopKmh;
            public float Kilometres=>(float)(Metres/1000);
            public float Hours=>(float)(Seconds/3600);
            internal bool Valid=>Starts>=Finishes&&Finishes>=Wins&&Wins>=0&&BestDrift>=0&&
                Metres>=0&&Metres<float.MaxValue&&Seconds>=0&&Seconds<float.MaxValue&&
                TopKmh>=0&&TopKmh<=600;
        }
        [Serializable]
        sealed class Profile {
            public int version,selected,unlocked;
            public int[] completed;
            public Stats[] cars;
            public string end;
        }
        static Profile profile;
        static R196Career active;
        static string path;
        static bool dirty,restored;
        public static bool Failed {get;private set;}
        public static int Selected=>profile!=null?profile.selected:-1;
        public static bool Won {get;private set;}
        public static int NewBadges {get;private set;}
        public static string Progress {get;private set;}="";
        public static string Summary {get;private set;}="";
        public static string TaskName(int i)=>(uint)i<TaskCount?tasks[i]:"";
        public static string TaskGoal(int i)=>(uint)i<TaskCount?goals[i]:"";
        public static int TaskWins(int i)=>profile!=null&&(uint)i<TaskCount?profile.completed[i]:0;
        public static string BadgeName(int i)=>(uint)i<BadgeCount?badges[i]:"";
        public static string BadgeGoal(int i)=>(uint)i<BadgeCount?criteria[i]:"";
        public static bool Unlocked(int i)=>profile!=null&&(uint)i<BadgeCount&&(profile.unlocked&(1<<i))!=0;
        public static int UnlockedCount {
            get{
                int count=0;
                for(int i=0;i<BadgeCount;i++)if(Unlocked(i))count++;
                return count;
            }
        }
        public static Stats Car(int slot)=>profile!=null&&(uint)slot<CarCount?profile.cars[slot]:default;
        public static bool Fits(int i)=>!R196Practice.Active&&Matches(i,S.Mode,S.Weather);
        static bool Matches(int i,int mode,int weather){
            if((uint)mode>=3)return false;
            switch(i){
                case 0:return true;
                case 1:case 2:return mode==0;
                case 3:return weather==R171Event.Night;
                case 4:return mode==1;
                case 5:return mode==2;
                default:return false;
            }
        }
        public static bool Select(int index){
            if(profile==null||index< -1||index>=TaskCount||(active&&active.launched&&!active.settled))return false;
            if(profile.selected!=index){profile.selected=index;dirty=true;}
            Save();
            return true;
        }

        static void ClearReport(){Won=false;NewBadges=0;Summary=Progress="";}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Boot(){
            profile=null;path=null;active=null;
            dirty=restored=Failed=false;
            ClearReport();
        }
        static Profile Read(string file){
            try{
                if(!File.Exists(file)||new FileInfo(file).Length>32768)return null;
                var p=JsonUtility.FromJson<Profile>(File.ReadAllText(file,Encoding.UTF8));
                if(p==null||p.version!=1||p.end!="complete"||p.selected< -1||p.selected>=TaskCount||
                    (uint)p.unlocked>=(1<<BadgeCount)||p.completed==null||p.completed.Length!=TaskCount||
                    p.cars==null||p.cars.Length!=CarCount)return null;
                foreach(int n in p.completed)if(n<0)return null;
                foreach(var car in p.cars)if(!car.Valid)return null;
                return p;
            }catch(Exception){return null;}
        }
        public static void Load(){
            if(!S.Enabled)return;
            string folder=S.Testing?S.TestDirectory:Path.Combine(Application.persistentDataPath,"Career");
            string file=string.IsNullOrEmpty(folder)?null:Path.Combine(folder,"progress-v1.json");
            if(profile!=null&&path==file)return;
            Boot();
            path=file;
            if(path!=null){
                profile=Read(path);
                if(profile==null){
                    profile=Read(path+".bak");
                    restored=dirty=profile!=null;
                    Failed=!restored&&(File.Exists(path)||File.Exists(path+".bak"));
                }
            }
            if(profile==null)profile=new Profile{version=1,end="complete",completed=new int[TaskCount],cars=new Stats[CarCount]};
            // R14.55 knows career totals but has no per-car history or selected tasks.
            // Credit only proven milestones. Never guess which cars earned them.
            Unlock(0,S.Finishes>0);
            Unlock(1,S.Wins>0);
            Unlock(2,S.Longest>=2);
            Unlock(6,S.Finishes>=10);
        }
        static void Save(){
            if(!dirty||profile==null||path==null)return;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp=path+".tmp",backup=path+".bak";
                File.WriteAllText(temp,JsonUtility.ToJson(profile),new UTF8Encoding(false));
                if(File.Exists(path))File.Replace(temp,path,restored?null:backup);
                else File.Move(temp,path);
                if(!File.Exists(backup))File.Copy(path,backup);
                restored=dirty=Failed=false;
            }catch(Exception e){
                Failed=true;
                Debug.LogWarning("R196 progress save "+e.GetType().Name);
            }
        }

        R164Race race;
        PlayerVehicleSwitcher roster;
        bool launched,settled,invalid,paused;
        int firstSlot,weather,task=-1,lastValue=-1;
        float sampledAt;
        public static void Bind(R164Race owner){
            if(!owner||!S.Enabled||active&&active.race==owner)return;
            if(active)Save();
            Load();
            ClearReport();
            var tracker=owner.GetComponent<R196Career>();
            if(!tracker)tracker=owner.gameObject.AddComponent<R196Career>();
            tracker.race=owner;
            active=tracker;
        }
        void Start(){roster=FindObjectOfType<PlayerVehicleSwitcher>();}
        void OnDisable(){if(active==this)Save();}
        void OnDestroy(){
            if(active!=this)return;
            Save();active=null;Progress="";
        }
        void OnApplicationPause(bool pause){if(pause&&active==this)Save();}
        void OnApplicationQuit(){if(active==this)Save();}

        bool Valid=>race.ConfiguredRace&&S.Configured&&!S.Recovered&&!race.Practising&&
            !R196Practice.Active&&R164Course.ValidRun&&(uint)race.EventMode<3&&
            race.EventMode==S.Mode&&race.Slot==firstSlot&&weather==R170Weather.Mode;
        void Begin(){
            launched=dirty=true;
            firstSlot=race.Slot;
            weather=R170Weather.Mode;
            task=Matches(Selected,race.EventMode,weather)?Selected:-1;
            if(profile.cars[firstSlot].Starts<int.MaxValue)profile.cars[firstSlot].Starts++;
        }
        void Sample(){
            // Integrate the physical speed against race time, never a jump in world
            // coordinates. The same sample can cover several physics ticks in VR.
            int slot=race.Slot;
            float elapsed=race.Elapsed;
            float dt=elapsed-sampledAt;
            sampledAt=elapsed;
            if((uint)slot>=CarCount||!(dt>0&&dt<=1))return;
            ref Stats car=ref profile.cars[slot];
            car.Seconds+=dt;
            dirty=true;
            if(R164Course.Relocated||!roster||roster.CurrentIndex!=slot)return;
            var driver=roster.CurrentCar;
            if(!driver||!driver.RB||driver.RB.isKinematic)return;
            float speed=driver.RB.velocity.magnitude;
            float kmh=speed*3.6f;
            if(!(kmh>=0&&kmh<=600))return;
            car.Metres+=speed*dt;
            if(kmh>car.TopKmh)car.TopKmh=kmh;
        }
        void LateUpdate(){
            if(active!=this||!race||settled||!race.Started)return;
            if(launched&&!Valid){invalid=true;Progress="";}
            if(R196Practice.Active&&R196Practice.Completed){Settle();return;}
            if(race.Finished){Finish(race);return;}
            if(S.Blocked||Time.timeScale<=0||AudioListener.pause){
                if(!paused){paused=true;Save();}
                sampledAt=race.Elapsed;
                return;
            }
            paused=false;
            if(!launched){
                if((uint)race.Slot>=CarCount)return;
                Begin();
                invalid=!Valid;
            }
            Sample();
            if(invalid||task<0)return;
            // Format only when the displayed value changes.
            int value=Value();
            if(lastValue==value)return;
            lastValue=value;
            switch(task){
                case 1:Progress="领奖台  P"+value+" / 前三";break;
                case 2:Progress="超车  "+Math.Min(value,3)+" / 3";break;
                case 4:Progress=value>Limit?"计时超时":(Limit-value)/60+":"+((Limit-value)%60).ToString("00")+"  剩余";break;
                case 5:Progress=value>0?"有效漂移  1 / 1":"有效漂移  0 / 1";break;
                default:Progress=TaskName(task)+"  "+value+" / 7";break;
            }
        }
        int Value(){
            switch(task){
                case 1:return race.Position;
                case 2:return race.Passes;
                case 4:return race.Elapsed>Limit?Limit+1:(int)race.Elapsed;
                case 5:return race.CleanDrifts;
                default:return race.CompletedStages;
            }
        }
        bool Reached(){
            switch(task){
                case 0:case 3:return true;
                case 1:return race.Position>=1&&race.Position<=3;
                case 2:return race.Passes>=3;
                case 4:return race.Elapsed<=Limit;
                case 5:return race.CleanDrifts>=1;
                default:return false;
            }
        }
        static void Unlock(int i,bool earned){
            if(!earned||Unlocked(i))return;
            profile.unlocked|=1<<i;
            dirty=true;
        }
        public static void Finish(R164Race owner){
            if(!active||active.race!=owner||!owner||!owner.Finished||active.settled)return;
            active.Settle();
        }
        void Settle(){
            settled=true;
            Progress="";
            if(launched)Sample();
            if(!launched||invalid||!Valid||race.CompletedStages!=7||
                !(race.Elapsed>0&&race.Elapsed<float.PositiveInfinity)){
                Summary="本次仅统计驾驶使用";
                Save();
                return;
            }
            ref Stats car=ref profile.cars[firstSlot];
            dirty=true;
            if(car.Finishes<car.Starts)car.Finishes++;
            bool first=race.EventMode==0&&race.Position==1;
            if(first&&car.Wins<car.Finishes)car.Wins++;
            car.BestDrift=Math.Max(car.BestDrift,race.DriftScore);

            Won=Reached();
            if(Won&&profile.completed[task]<int.MaxValue)profile.completed[task]++;
            int used=0,prior=UnlockedCount;
            bool all=true;
            foreach(var record in profile.cars)if(record.Finishes>0)used++;
            foreach(int count in profile.completed)if(count==0)all=false;
            Unlock(0,true);
            Unlock(1,first);
            Unlock(2,race.DriftChain>=2);
            Unlock(3,race.EventMode==1);
            Unlock(4,weather==R171Event.Night);
            Unlock(5,used>=3);
            // R195Session.Record runs after this callback.
            Unlock(6,S.Finishes>=9);
            Unlock(7,all);
            NewBadges=UnlockedCount-prior;
            Summary=task<0?"正式完赛":TaskName(task)+(Won?"  已完成":"  未达成");
            if(NewBadges>0)Summary+="    新成就 +"+NewBadges;
            Save();
        }
    }
}
