using UnityEngine;
using D=VRRacing.Desktop.R198Desert;
using S=VRRacing.Desktop.R195Session;
using Grid=VRRacing.Desktop.R199SandRace;
namespace VRRacing.Desktop
{
    // NEW R14.60. All variants use the projected road station. Absolute
    // deadlines on the race clock also cover menus, saves and photo finishes.
    internal static class R200Event
    {
        static int selected,lapCount=3;
        static readonly float[] cuts={1000,2000,3000,4100,5200};
        static readonly float[] seconds={36,40,53,36,24};
        static readonly string[] names={"绯红沙海","赤湾环线","末位淘汰","沙海追逐","限时穿越"};
        static readonly float[] stamps=new float[5];
        public static int Kind=>D.Active?selected:0;
        public static int Laps=>lapCount;
        public static bool Circuit=>Kind==1;
        public static bool Timed=>Kind==4;
        public static int Checks{get;private set;}
        public static bool Expired{get;private set;}
        public static int Sections=>Circuit?lapCount:Timed?5:0;
        public static int LapNumber=>Mathf.Min(lapCount,Checks+1);
        public static string Name(int kind)=>names[Mathf.Clamp(kind,0,4)];
        public static string Title=>Name(Kind);
        public static float EndAt=>Circuit?D.StartAt+lapCount*1700:D.FinishAt;
        public static float Split(int n)=>n>=0&&n<Checks?stamps[n]-(n>0?stamps[n-1]:0):-1;
        public static float Station(int n)=>D.StartAt+(Circuit?1700*(n+1):cuts[Mathf.Clamp(n,0,4)]);
        public static float Next=>Checks<Sections?Station(Checks):EndAt;
        public static float Budget(int index,int difficulty){
            float total=0;
            for(int i=0;i<=index&&i<seconds.Length;i++)total+=seconds[i];
            return Mathf.Round(total*(difficulty==0?1.22f:difficulty==1?1:.94f));
        }
        public static float Limit=>Budget(Mathf.Min(4,Checks),R164Race.Difficulty);
        public static float Remaining=>Mathf.Max(0,Limit-R196Practice.Elapsed);
        public static string Result(int type,bool outOfTime,bool outOfRace,bool chaseWon){
            switch(type){
                case 1:return "多圈完赛";
                case 2:return outOfRace?"本站出局":"进入决胜";
                case 3:return chaseWon?"追击成功":"追击未成";
                case 4:return outOfTime?"限时耗尽":"限时通过";
                default:return "";
            }
        }
        public static string Outcome=>Result(Kind,Expired,Grid.PlayerOut,Grid.ChaseWon);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Boot(){Select(0,3);}
        public static void Select(int kind,int laps=3){
            selected=Mathf.Clamp(kind,0,4);lapCount=laps==2?2:3;
            Checks=0;Expired=false;
            System.Array.Clear(stamps,0,stamps.Length);
        }
        public static void SetLaps(int laps){lapCount=laps==2?2:3;}
        public static float[] Snapshot(){
            var s=new float[Checks];System.Array.Copy(stamps,s,Checks);return s;
        }
        public static bool Valid(int kind,int laps,int field,int course,float elapsed,float at,float[] times,int level,bool complete){
            if(kind==0)return times==null||times.Length==0;
            if((uint)kind>4||course!=-2||laps!=2&&laps!=3||(uint)level>2||
                (kind==4?field!=1:field!=4&&field!=6&&field!=8))return false;
            int n=times==null?0:times.Length;
            int max=kind==1?laps:kind==4?5:0;
            if(n>max||!complete&&max>0&&n==max)return false;
            float prior=0;
            for(int i=0;i<n;i++){
                if(!(times[i]>prior&&times[i]<=elapsed+.01f)||kind==4&&times[i]>Budget(i,level)+.001f)return false;
                prior=times[i];
            }
            if(!complete&&kind==4&&elapsed>=Budget(n,level))return false;
            if(!complete&&max>0&&at>D.StartAt+(kind==1?1700*(n+1):cuts[n])+.1f)return false;
            return true;
        }
        public static void Begin(){
            Checks=0;Expired=false;System.Array.Clear(stamps,0,stamps.Length);
            if(Sections==0||!R199Resume.Pending)return;
            var saved=R199Resume.Data.marks;
            if(saved==null)return;
            Checks=saved.Length;System.Array.Copy(saved,stamps,Checks);
        }
        public static bool Advance(float previous,float now,float from,float to,out float stamp){
            stamp=0;
            if(Checks>=Sections)return false;
            float gate=Next;
            bool crossed=!R164Course.Relocated&&from<=gate&&to>=gate&&to>from;
            float when=crossed?Mathf.Lerp(previous,now,Mathf.InverseLerp(from,to,gate)):now;
            if(Timed&&(when>Limit||!crossed&&when>=Limit)){
                Expired=true;stamp=Limit;
                return false;
            }
            if(!crossed)return false;
            stamp=when;stamps[Checks++]=when;
            if(S.Testing)Debug.Log($"R200 GATE kind={Kind} gate={Checks} m={gate:F2} at={when:F3} split={Split(Checks-1):F3}");
            return true;
        }
    }
}
