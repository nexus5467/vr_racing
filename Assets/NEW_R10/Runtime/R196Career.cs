using System;
using System.IO;
using System.Text;
using UnityEngine;
using S=VRRacing.Desktop.R195Session;
using Campaign=VRRacing.Desktop.R198Campaign;

namespace VRRacing.Desktop
{
    // NEW R14.56. Read the same crossing, drift and order events as R164Race.
    // No extra HUD, physics pass, input listener or scene-persistent GameObject.
    [DisallowMultipleComponent, DefaultExecutionOrder(2050)]
    public sealed class R196Career : MonoBehaviour
    {
        // NEW R14.58. Preserve the original six task IDs and eight achievement bits on migration.
        public const int TaskCount=12, BadgeCount=16, CarCount=12;
        const int Limit=720;
        static readonly string[] tasks={
            "七段远征","登上领奖台","穿行车阵","雨夜归航","分秒必争","弯道艺术",
            "车阵突围","暴雨穿行","超越自己","连弯接力","风云变幻","巅峰较量"
        };
        static readonly string[] goals={
            "完成七段全程","全程竞速进入前三","全程竞速超车 3 次并完赛",
            "城市雨夜跑完全程","计时挑战 12 分钟内完赛","漂移挑战有效漂移 1 次并完赛",
            "八车全程竞速进入前四","大雨中跑完全程","计时挑战刷新同车同天气的已有全程纪录",
            "漂移挑战连段达到 2 并完赛","动态天气全程竞速进入前三","挑战难度全程竞速夺冠"
        };
        static readonly string[] badges={
            "初次冲线","冠军车手","左右开弓","迎战秒表","不惧风雨","三车随行","百折不挠","全能车手",
            "群雄逐鹿","雨中行者","突破极限","弯道舞者","一路超越","生涯启程","满座车库","挑战大师"
        };
        static readonly string[] criteria={
            "首次正式完赛","全程竞速夺冠","正式完赛且漂移连段达到 2",
            "完成一次计时挑战","城市雨夜正式完赛","用 3 款车分别正式完赛",
            "累计正式完赛 10 次","前六项挑战各完成一次",
            "八车全程竞速进入前三","大雨中正式完赛","计时挑战打破同车同天气的已有全程纪录",
            "漂移挑战完赛且连段达到 3","全程竞速超车 5 次并完赛","首次完成一场生涯赛事",
            "生涯达到 6 级，解锁全车型购买资格","十二项挑战各完成一次"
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
            public int version,selected,unlocked,campaignXP;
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
        internal static int CampaignXP=>profile!=null?profile.campaignXP:0;
        static int awarded;
        public static bool JustEarned(int i)=>(uint)i<BadgeCount&&(awarded&(1<<i))!=0;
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
        public static bool Fits(int i)=>!R196Practice.Active&&Matches(i,S.Mode,S.Weather,S.Field,S.Difficulty);
        static bool Matches(int i,int mode,int weather,int field,int difficulty){
            if((uint)mode>=3)return false;
            switch(i){
                case 0:return true;
                case 1:case 2:return mode==0;
                case 3:return weather==R171Event.Night;
                case 4:case 8:return mode==1;
                case 5:case 9:return mode==2;
                case 6:return mode==0&&field==8;
                case 7:return weather==2;
                case 10:return mode==0&&weather==3;
                case 11:return mode==0&&difficulty==2;
                default:return false;
            }
        }
        public static bool Select(int index){
            if(profile==null||index< -1||index>=TaskCount||(active&&active.launched&&!active.settled))return false;
            if(profile.selected!=index){profile.selected=index;dirty=true;}
            Save();
            return true;
        }

        static void ClearReport(){Won=false;awarded=NewBadges=0;Summary=Progress="";}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Boot(){
            profile=null;path=null;active=null;Campaign.Active=false;
            dirty=restored=Failed=false;
            ClearReport();
        }
        static Profile Read(string file,int version){
            try{
                if(!File.Exists(file)||new FileInfo(file).Length>32768)return null;
                var p=JsonUtility.FromJson<Profile>(File.ReadAllText(file,Encoding.UTF8));
                int taskCount=version==1?6:TaskCount,badgeCount=version==1?8:BadgeCount;
                if(p==null||p.version!=version||p.end!="complete"||p.selected< -1||p.selected>=taskCount||
                    (uint)p.unlocked>=(1<<badgeCount)||p.completed==null||p.completed.Length!=taskCount||
                    p.cars==null||p.cars.Length!=CarCount||p.campaignXP<0)return null;
                foreach(int n in p.completed)if(n<0)return null;
                foreach(var car in p.cars)if(!car.Valid)return null;
                if(version==1){
                    Array.Resize(ref p.completed,TaskCount);
                    p.version=2;
                    p.campaignXP=0;
                }
                return p;
            }catch(Exception){return null;}
        }
        public static void Load(){
            if(!S.Enabled)return;
            string folder=R199Profiles.Root;
            string file=string.IsNullOrEmpty(folder)?null:Path.Combine(folder,"progress-v2.json");
            if(profile!=null&&path==file)return;
            Boot();
            path=file;
            if(path!=null){
                // Keep v1 intact for rolling back. If v2 exists, only its own backup is authoritative.
                if(File.Exists(path)||File.Exists(path+".bak")){
                    profile=Read(path,2);
                    if(profile==null){
                        profile=Read(path+".bak",2);
                        restored=dirty=profile!=null;
                        Failed=!restored;
                    }
                }else{
                    string legacy=Path.Combine(folder,"progress-v1.json");
                    profile=Read(legacy,1)??Read(legacy+".bak",1);
                    dirty=profile!=null;
                    Failed=!dirty&&(File.Exists(legacy)||File.Exists(legacy+".bak"));
                }
            }
            if(profile==null)profile=new Profile{version=2,end="complete",completed=new int[TaskCount],cars=new Stats[CarCount]};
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
        bool launched,settled,invalid,paused,campaign;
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

        bool SandValid200=>R199Season.Sand&&R199Season.Active&&R198Desert.Active&&R199SandRace.Cars==8&&
            race.ConfiguredRace&&S.Configured&&!S.Recovered&&race.Slot==firstSlot&&weather==R170Weather.Mode&&
            campaign&&Campaign.Active&&Campaign.Allowed(firstSlot);
        bool Valid=>SandValid200||race.ConfiguredRace&&S.Configured&&!S.Recovered&&!race.Practising&&
            !R196Practice.Active&&R164Course.ValidRun&&(uint)race.EventMode<3&&
            race.EventMode==S.Mode&&race.Slot==firstSlot&&weather==R170Weather.Mode&&
            (!campaign||Campaign.Active&&race.EventMode==0&&Campaign.Allowed(firstSlot));
        void Begin(){
            launched=dirty=true;
            firstSlot=race.Slot;
            weather=R170Weather.Mode;
            campaign=Campaign.Active;
            task=!R199Season.Sand&&Matches(Selected,race.EventMode,weather,R164Race.FieldSize,R164Race.Difficulty)?Selected:-1;
            if(!R199Resume.Resumed&&profile.cars[firstSlot].Starts<int.MaxValue)profile.cars[firstSlot].Starts++;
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
                case 6:Progress="八车  P"+value+" / 前四";break;
                case 8:Progress=race.PreviousBest<=0?"先建立计时纪录":value>0?"刷新纪录  剩 "+value+" 秒":"已超时";break;
                case 9:Progress="最高连段  "+Math.Min(2,value)+" / 2";break;
                case 10:Progress="动态天气  P"+value+" / 前三";break;
                case 11:Progress="挑战难度  P"+value+" / 冠军";break;
                default:Progress=TaskName(task)+"  "+value+" / 7";break;
            }
        }
        int Value(){
            switch(task){
                case 1:case 6:case 10:case 11:return race.Position;
                case 2:return race.Passes;
                case 4:return race.Elapsed>Limit?Limit+1:(int)race.Elapsed;
                case 5:return race.CleanDrifts;
                case 8:return Mathf.CeilToInt(Mathf.Max(0,race.PreviousBest-race.Elapsed));
                case 9:return race.DriftChain;
                default:return race.CompletedStages;
            }
        }
        bool ImprovedTrial=>race.EventMode==1&&race.PreviousBest>0&&race.NewBest;
        bool Reached(){
            switch(task){
                case 0:case 3:case 7:return true;
                case 1:case 10:return race.Position>=1&&race.Position<=3;
                case 2:return race.Passes>=3;
                case 4:return race.Elapsed<=Limit;
                case 5:return race.CleanDrifts>=1;
                case 6:return race.Position>=1&&race.Position<=4;
                case 8:return ImprovedTrial;
                case 9:return race.DriftChain>=2;
                case 11:return race.Position==1;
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
        public static void FinishSand200(R164Race owner){
            if(active&&owner&&active.race==owner&&!active.settled&&R199Season.Sand&&R196Practice.Completed)active.Settle();
        }
        void Settle(){
            settled=true;
            Progress="";
            if(launched)Sample();
            if(!launched||invalid||!Valid||race.CompletedStages!=(SandValid200?1:7)||
                !(race.Elapsed>0&&race.Elapsed<float.PositiveInfinity)){
                Summary="本次仅统计驾驶使用";
                Save();
                return;
            }
            ref Stats car=ref profile.cars[firstSlot];
            dirty=true;
            if(car.Finishes<car.Starts)car.Finishes++;
            int place=SandValid200?R199SandRace.Rank:race.Position;
            bool first=(SandValid200||race.EventMode==0)&&place==1;
            if(first&&car.Wins<car.Finishes)car.Wins++;
            car.BestDrift=Math.Max(car.BestDrift,race.DriftScore);

            Won=Reached();
            if(Won&&profile.completed[task]<int.MaxValue)profile.completed[task]++;
            int used=0,prior=profile.unlocked,previous=CampaignXP;
            if(campaign){
                int reward=Campaign.Points(place,R164Race.Difficulty);
                profile.campaignXP=(int)Math.Min(int.MaxValue,(long)previous+reward);
            }
            bool six=true,all=true;
            foreach(var record in profile.cars)if(record.Finishes>0)used++;
            for(int i=0;i<TaskCount;i++)if(profile.completed[i]==0){
                all=false;
                if(i<6)six=false;
            }
            Unlock(0,!SandValid200);
            Unlock(1,first);
            Unlock(2,race.DriftChain>=2);
            Unlock(3,race.EventMode==1);
            Unlock(4,weather==R171Event.Night);
            Unlock(5,used>=3);
            // R195Session.Record runs after this callback.
            Unlock(6,S.Finishes>=9);
            Unlock(7,six);
            Unlock(8,race.EventMode==0&&R164Race.FieldSize==8&&race.Position>=1&&race.Position<=3);
            Unlock(9,weather==2);
            Unlock(10,ImprovedTrial);
            Unlock(11,race.EventMode==2&&race.DriftChain>=3);
            Unlock(12,race.EventMode==0&&race.Passes>=5);
            Unlock(13,campaign);
            Unlock(14,Campaign.Level==Campaign.MaxLevel);
            Unlock(15,all);
            awarded=profile.unlocked&~prior;
            Summary=SandValid200?"分站结算":task<0?"正式完赛":TaskName(task)+(Won?"  已完成":"  未达成");
            if(campaign)Summary+="    "+Campaign.Reward(previous);
            for(int i=0;i<BadgeCount;i++)if(JustEarned(i)){
                if(++NewBadges==1)Summary+="    新成就  "+BadgeName(i);
                else if(NewBadges==2)Summary+="、"+BadgeName(i);
            }
            if(NewBadges>2)Summary+=" 等 "+NewBadges+" 项";
            Save();
            if(campaign&&!Failed)R201Bank.LevelUp();
        }
    }
}
