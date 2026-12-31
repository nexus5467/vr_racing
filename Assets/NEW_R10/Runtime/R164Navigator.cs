using System.IO;
using UnityEngine;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    // NEW R14.24. Route station is measured on the 2 m design chain.
    // Never interpolate a straight line across a portal or around a hairpin.
    public static class R164Course
    {
        const int N=11298, Fork=7338, Join=8188;
        static readonly int[] starts={0,612,3445,4696,5347,6648,9045};
        public const float Length=22594f, Finish=22094.41f;
        static Vector3[] points,rightFork;
        static float[] limits,slopes;
        static Vector3 last;
        static bool sampled,recoveryPending;
        static float recoveryFloor=-1;
        // Signal even short resets to cameras, tyre marks, impacts and drift chains.
        // Preserve the course high-water mark and all race validation.
        internal static void MarkRecovery(){
            recoveryFloor=Start(PlayerStage);
            recoveryPending=Relocated=true;
        }
        // Seed the selected section before the next normal projection.
        // This avoids taking a nearby switchback or the wrong portal exit.
        internal static void PlacePractice(Vector3 p,float station){
            last=p;
            sampled=true;
            safe=PlayerMetres=station;
            PlayerStage=Stage(station);
            ValidRun=R199Resume.Pending&&!R196Practice.Active&&!R199Resume.Data.recovered;
            MarkRecovery();
        }
        static float safe;
        public static bool Ready {get;private set;}
        public static bool ValidRun {get;private set;}
        public static bool Relocated {get;private set;}
        public static float PlayerMetres {get;private set;}
        public static int PlayerStage {get;private set;}
        public static bool Active=>R164Race.Current&&R164Race.Current.Started;
        public static int Difficulty=>R164Race.Difficulty;
        public static float Start(int stage)=>stage>=7?Length:2*starts[Mathf.Max(0,stage)];
        public static float End(int stage)=>Start(stage+1);
        public static int Stage(float s){
            for(int k=6;k>0;k--)if(s>=starts[k]*2)return k;
            return 0;
        }
        static int Index(float s)=>Mathf.Clamp((int)(s*.5f),0,N-2);
        public static float SpeedLimit(float s){
            if(!Ready)return 0;
            int i=Index(s);return Mathf.Lerp(limits[i],limits[i+1],s*.5f-i);
        }
        public static Vector3 Point(float s){
            if(!Ready)return Vector3.zero;
            int i=Index(s);
            if(i==611)return points[i];
            return Vector3.Lerp(points[i],points[i+1],s*.5f-i);
        }
        public static Vector3 AltPoint(float s){
            if(!Ready||s<=Fork*2||s>=Join*2)return Point(s);
            int i=Index(s)-Fork;
            return Vector3.Lerp(rightFork[i],rightFork[i+1],s*.5f-i-Fork);
        }
        public static Vector3 Right(float s){
            if(!Ready)return Vector3.right;
            int i=Index(s);
            float lo=Start(Stage(s)), hi=End(Stage(s));
            var f=(Point(Mathf.Min(hi-2,s+3))-Point(Mathf.Max(lo,s-3))).normalized;
            var h=Vector3.Cross(Vector3.up,f).normalized;
            if(h.sqrMagnitude<.5f)return Vector3.right;
            var n=Vector3.Cross(f,h);
            float b=Mathf.Clamp(Mathf.Lerp(slopes[i],slopes[i+1],s*.5f-i)/Mathf.Max(.2f,n.y),-.84f,.84f);
            return h*Mathf.Sqrt(1-b*b)+n*b;
        }
        static Vector3 Read(BinaryReader b)=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
        internal static void Clear(){
            Ready=false;sampled=false;ValidRun=true;Relocated=recoveryPending=false;recoveryFloor=-1;
            points=rightFork=null;limits=slopes=null;
            safe=PlayerMetres=0;PlayerStage=0;
        }
        internal static void Load(){
            Clear();
            var src=Resources.Load<TextAsset>("R164Line");
            if(!src){Debug.LogError("R164 line missing");return;}
            try{
                using(var b=new BinaryReader(new MemoryStream(src.bytes,false))){
                    if(b.BaseStream.Length!=4+N*20+(Join-Fork+1)*12||b.ReadInt32()!=0x34363152){
                        Debug.LogError("R164 route data mismatch");return;
                    }
                    points=new Vector3[N];limits=new float[N];slopes=new float[N];
                    for(int i=0;i<N;i++){points[i]=Read(b);limits[i]=b.ReadSingle();slopes[i]=b.ReadSingle();}
                    rightFork=new Vector3[Join-Fork+1];
                    for(int i=0;i<rightFork.Length;i++)rightFork[i]=Read(b);
                }
                if(R198Desert.Active)R198Desert.Build(points,limits,slopes);
                Ready=true;
            }finally{Resources.UnloadAsset(src);}
        }
        static void Scan(Vector3 p,int a,int b,ref float min,ref float station){
            for(int j=a;j<b;j++){
                if(j==611)continue;
                var ab=points[j+1]-points[j];var q=p-points[j];
                float t=Mathf.Clamp01(Vector3.Dot(q,ab)/Mathf.Max(.00001f,ab.sqrMagnitude));
                float d=(q-ab*t).sqrMagnitude;
                if(d<min){min=d;station=(j+t)*2;}
                if(j<Fork||j>=Join)continue;
                int k=j-Fork;
                ab=rightFork[k+1]-rightFork[k];q=p-rightFork[k];
                t=Mathf.Clamp01(Vector3.Dot(q,ab)/Mathf.Max(.00001f,ab.sqrMagnitude));
                d=(q-ab*t).sqrMagnitude;
                if(d<min){min=d;station=(j+t)*2;}
            }
        }
        internal static void Sample(Vector3 p){
            if(!Ready)return;
            bool resetHere=recoveryPending&&sampled;
            Relocated=resetHere||(sampled&&(p-last).sqrMagnitude>38*38);
            recoveryPending=false;
            float min=float.MaxValue,s=PlayerMetres;
            int i=Index(s);
            if(R198Desert.Active&&R200Event.Circuit&&sampled&&PlayerStage==1){
                // NEW R14.60. Identical coordinates exist once per lap. Search
                // only around the last earned station, including after a recovery:
                // PlacePractice already seeds the intended lap on a reset/restore.
                // A jump or off-track shortcut never grants a lap by projection.
                if(resetHere||!Relocated){
                    Scan(p,Mathf.Max(starts[1],i-21),Mathf.Min(starts[2]-1,i+22),ref min,ref s);
                    if(min>24*24||Mathf.Abs(s-PlayerMetres)>38)s=PlayerMetres;
                }
            }else if(resetHere){
                int first=starts[PlayerStage],lastPoint=PlayerStage==6?N-1:starts[PlayerStage+1]-1;
                Scan(p,first,lastPoint,ref min,ref s);
            }else if(!sampled||Relocated){
                if(!sampled&&Vector3.SqrMagnitude(p-points[0])<70*70)Scan(p,0,64,ref min,ref s);
                else if(sampled&&PlayerStage==0&&Vector3.SqrMagnitude(p-points[612])<100*100)
                    Scan(p,612,690,ref min,ref s);
                else if(sampled&&PlayerStage==5&&Vector3.SqrMagnitude(p-points[9045+48])<140*140)
                    Scan(p,9045,9180,ref min,ref s);
                else Scan(p,0,N-1,ref min,ref s);
            }else {
                Scan(p,Mathf.Max(0,i-21),Mathf.Min(N-1,i+22),ref min,ref s);
                if(min>40*40 && (p-last).sqrMagnitude>1)
                    Scan(p,0,N-1,ref min,ref s);
            }
            // On the fork all three lanes share the same station. Project onto
            // the unbranched axis for the last straight, using the measured
            // crossing station rather than a nominal lap length.
            if(s>Start(6)+3610 && R161Flight.Current&&R161Flight.Current.Frame){
                var q=R161Flight.Current.Frame.InverseTransformPoint(p);
                if(q.z>2962&&q.z<3950&&Mathf.Abs(q.x-529.534f)<72)s=Mathf.Min(Length,Finish+q.z-3345.376f);
            }
            // At a grade seam the drop onto the suspension can project a few
            // centimetres behind the line. Keep only the stage already earned
            // until the driver actually travels away from that first metre.
            if(recoveryFloor>=0){
                if(Mathf.Abs(s-recoveryFloor)>1)recoveryFloor=-1;
                else s=Mathf.Max(s,recoveryFloor);
            }
            if(!sampled){ValidRun=s<65;safe=s;}
            else{
                bool city=PlayerMetres>=1160&&PlayerMetres<1225&&s>=1224&&s<1324;
                bool gate=PlayerMetres>=17950&&PlayerMetres<18092&&s>=18090&&s<18275;
                if(s>safe+Mathf.Max(31,Time.deltaTime*100)&&!city&&!gate)ValidRun=false;
                safe=Mathf.Max(safe,s);
            }
            last=p;sampled=true;
            PlayerMetres=s;PlayerStage=Stage(s);
        }
    }

    [DefaultExecutionOrder(1805)]
    public sealed class R164Navigator : MonoBehaviour
    {
        static R164Navigator owner;
        PlayerVehicleSwitcher roster;
        void Awake(){
            owner=this;
            R164Course.Load();
        }
        void Start(){roster=FindObjectOfType<PlayerVehicleSwitcher>();Read();}
        void LateUpdate(){Read();}
        void Read(){
            if(roster&&roster.CurrentCar)R164Course.Sample(roster.CurrentCar.transform.position);
        }
        void OnDestroy(){
            if(owner==this){R164Course.Clear();owner=null;}
        }
    }
}
