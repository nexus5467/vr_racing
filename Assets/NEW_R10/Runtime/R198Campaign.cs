using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.58. The separate championship is the only mode with a restricted garage.
    // Do not persist Active. A new session always returns to the unrestricted showroom.
    public static class R198Campaign
    {
        static readonly int[] requirements={0,100,240,420,660,960};
        // Same stable vehicle slots as R147Showroom.Names and the player's per-car statistics.
        static readonly int[] tiers={1,2,4,6,2,1,3,5,5,1,3,4};
        public static bool Active {get;set;}
        public static int XP=>R196Career.CampaignXP;
        public static int Level=>LevelAt(XP);
        public static int MaxLevel=>requirements.Length;
        public static int Available=>CountAt(Level)+(R202Finale.Cleared&&Level<UnlockLevel(3)?1:0);
        public static string Summary=>"Lv. "+Level+"    /    "+XP+" XP    /    "+Available+" 辆已开放";
        public static int UnlockLevel(int slot)=>(uint)slot<tiers.Length?tiers[slot]:int.MaxValue;
        public static bool Allowed(int slot)=>(uint)slot<tiers.Length&&(!Active||(UnlockLevel(slot)<=Level||slot==3&&R202Finale.Cleared)&&R201Bank.Owned(slot));
        internal static int Threshold(int level)=>requirements[System.Math.Max(1,System.Math.Min(level,MaxLevel))-1];
        static int LevelAt(int xp){
            int level=1;
            while(level<MaxLevel&&xp>=requirements[level])level++;
            return level;
        }
        static int CountAt(int level){
            int count=0;
            foreach(int tier in tiers)if(tier<=level)count++;
            return count;
        }
        internal static int Points(int place,int difficulty){
            int bonus=place==1?40:place==2||place==3?20:0;
            return 100+bonus+10*difficulty;
        }
        internal static string Reward(int previous){
            int old=LevelAt(previous);
            string result="+"+(XP-previous)+" XP    Lv. "+Level;
            if(Level>old)result+="    新开放 "+(CountAt(Level)-CountAt(old))+" 辆车";
            return result;
        }

        // Apply only the fields required by the chosen task. Grid edits remain possible.
        public static void MatchTask(int id){
            if((uint)id>=R196Career.TaskCount)return;
            Active=false;
            S.Mode=id==4||id==8?1:id==5||id==9?2:0;
            switch(id){
                case 3:S.Weather=R171Event.Night;break;
                case 6:S.Field=8;break;
                case 7:S.Weather=2;break;
                case 10:S.Weather=3;break;
                case 11:S.Difficulty=2;break;
            }
        }
    }
}
