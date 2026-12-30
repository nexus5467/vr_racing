using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.56. A practice selection survives a Single restart, never a
    // return to the hall. It is intentionally independent of saved race modes.
    public static class R196Practice
    {
        static int stage=-1;
        public static int Stage {
            get=>stage;
            set {
                int next=(uint)value<7?value:-1;
                if(next==stage)return;
                stage=next;
                ResetRun();
            }
        }
        public static bool Active=>stage>=0;
        public static bool Ready {get;private set;}
        public static bool Failed {get;private set;}
        public static bool Completed {get;private set;}
        public static float StartMetres=>StartFor(stage);
        public static float EndMetres=>EndFor(stage);
        public static float Elapsed=>Active&&R164Race.Current?R164Race.Current.Elapsed:0;

        // Start beyond the previous portal's receiving volume and finish
        // before the next trigger. All other seams use the course station.
        public static float StartFor(int section){
            if(R198Desert.Active&&section==1)return R198Desert.StartAt;
            if((uint)section>=7)return 0;
            float offset=section==0?7:section==1?16:section==6?108:8;
            return R164Course.Start(section)+offset;
        }
        public static float EndFor(int section){
            if(R198Desert.Active&&section==1)return R198Desert.FinishAt;
            if((uint)section>=6)return R164Course.Finish;
            float buffer=section==0?22:section==5?50:0;
            return R164Course.End(section)-buffer;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Boot(){
            stage=-1;
            ResetRun();
        }
        internal static void ResetRun(){Ready=Completed=Failed=false;}
        internal static void Arrive(bool grounded){
            Ready=grounded;
            Failed=!grounded;
            if(grounded)Debug.Log($"R196 PRACTICE ready stage={stage} start={StartMetres:F2} actual={R164Course.PlayerMetres:F2} end={EndMetres:F2}");
            else Debug.LogWarning($"R196 PRACTICE unavailable stage={stage} start={StartMetres:F2}");
        }
        internal static void Complete(float time){
            Completed=true;
            R197Ghost.FinishPractice(time);
            Debug.Log($"R196 PRACTICE complete stage={stage} actual={R164Course.PlayerMetres:F2} end={EndMetres:F2} seconds={time:F3}");
        }
    }
}
