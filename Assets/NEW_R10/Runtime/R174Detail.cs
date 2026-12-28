using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.34. Render-only budgets. One selector runs after all race drivers.
    // Do not create, disable, move or reparent any collider or race participant.
    public static class R174Detail
    {
        static R147Showroom hall;
        static R155Wheels driver;
        static Transform playerRoot;
        static R148Door moving;
        static int doorId=-1;
        static MeshFilter displayBody,driverBody;
        static Mesh stock,studio;
        static readonly R163Models[] grid=new R163Models[7];
        static readonly int[] sorted=new int[7];
        static readonly float[] priority=new float[7];
        static readonly float[] distances=new float[7];
        static int stationary;
        public static bool GalleryXR{get;private set;}
        public static bool DriveXR{get;private set;}
        public static int ExhibitSwitches{get;private set;}
        public static int PlayerSlot{get;private set;}=-1;
        public static int PlayerLevel=>driver?driver.Fidelity:-1;
        public static bool PlayerCabin{get;private set;}
        public static int PlayerSwitches{get;private set;}
        public static int PlayerBodyFaces=>Faces(driverBody);
        public static int PlayerWheelFaces=>driver?driver.FaceCount(false):0;
        public static int PlayerDrawWheelFaces=>driver?driver.FaceCount(true):0;
        public static int ExhibitBodyFaces=>Faces(displayBody);
        public static int RivalBudget{get;private set;}
        public static int RivalSwitches{get;private set;}
        public static int RivalHigh{get;private set;}
        public static int RivalMedium{get;private set;}
        public static int RivalLow{get;private set;}
        public static int RivalTotal{get;private set;}
        internal static int Faces(MeshFilter filter){
            if(!filter)return 0;
            var mesh=filter.sharedMesh;
            if(!mesh)return 0;
            int n=0;
            for(int j=0;j<mesh.subMeshCount;j++)n+=(int)mesh.GetIndexCount(j)/3;
            return n;
        }
        static R155Wheels Kit(int i)=>hall&&hall.Garage&&(uint)i<12?hall.Garage.Axles[i]:null;
        public static int ExhibitLevel(int slot){
            var kit=Kit(slot);
            return kit?kit.Fidelity:-1;
        }
        public static int ExhibitWheelFaces(int slot){
            var kit=Kit(slot);
            return kit?kit.FaceCount(false):0;
        }
        public static int ExhibitDrawWheelFaces(int slot){
            var kit=Kit(slot);
            return kit?kit.FaceCount(true):0;
        }
        static bool CompetitorActive(int i)=>(uint)i<7&&grid[i]&&grid[i].isActiveAndEnabled;
        public static int RivalLevel(int i)=>CompetitorActive(i)?grid[i].Detail:-1;
        public static int RivalFaces(int i)=>CompetitorActive(i)?grid[i].MountedFaces:0;
        internal static void Competitor(int i,R163Models m){if((uint)i<7)grid[i]=m;}

        internal static void Open(R147Showroom room){
            hall=room;ExhibitSwitches=0;GalleryXR=false;
        }
        internal static void Body(MeshFilter body,Mesh original,Mesh fine){
            displayBody=body;stock=original;studio=fine;
        }
        internal static void Close(){
            hall=null;displayBody=null;stock=studio=null;GalleryXR=false;moving=null;doorId=-1;
        }
        // The opening-door renderer takes a reference to this same mesh.
        // Promote before splitting and pin the selected car during boarding.
        internal static void Pin(int id,R148Door door=null){
            if(door){moving=door;doorId=id;}
            var kit=Kit(id);
            if(kit){Promote(kit,id,0);kit.Detail(0);}
        }
        static void Promote(R155Wheels kit,int slot,int level){
            if(kit.Fidelity!=level){kit.SetFidelity(level);ExhibitSwitches++;}
            if(slot==0&&displayBody){
                var next=level==0&&studio?studio:stock;
                if(next&&displayBody.sharedMesh!=next)displayBody.sharedMesh=next;
            }
        }
        internal static void Display(){
            if(!hall||!hall.Eye||!hall.Garage)return;
            GalleryXR=hall.Eye.stereoEnabled||UnityEngine.XR.XRSettings.isDeviceActive||hall.Garage.InVR;
#if UNITY_EDITOR
            if(hall.Visitor&&hall.Visitor.Preview)GalleryXR=true;
#endif
            var eye=hall.Eye.transform.position;
            for(int i=0;i<12;i++){
                var kit=Kit(i);
                if(!kit)continue;
                float sq=(eye-kit.transform.position).sqrMagnitude;
                bool pin=i==hall.Garage.Active||i==hall.Selected||(i==doorId&&moving&&moving.Hinge);
                float close=(GalleryXR?3.9f:5.6f)+(kit.Fidelity==0?.9f:0);
                float medium=(GalleryXR?8.2f:12f)+(kit.Fidelity<2?1.7f:0);
                Promote(kit,i,pin||sq<close*close?0:sq<medium*medium?1:2);
                kit.Detail(pin?0:sq);
            }
        }

        internal static void EndRace(){
            playerRoot=null;driver=null;driverBody=null;PlayerSlot=-1;
            DriveXR=PlayerCabin=false;PlayerSwitches=RivalBudget=RivalSwitches=0;
            RivalTotal=RivalHigh=RivalMedium=RivalLow=0;
            System.Array.Clear(grid,0,grid.Length);
        }
        internal static void Driver(PG.CarController car,int slot){
            playerRoot=car?car.transform:null;
            PlayerSlot=slot;driver=car?car.GetComponent<R155Wheels>():null;
            driverBody=null;stationary=0;
            if(!car)return;
            // In the three split imports expose the largest primary body panel.
            int best=0;
            foreach(var f in car.GetComponentsInChildren<MeshFilter>()){
                string n=f.name;
                if(slot==0?n!="R10_Enamel":slot<9?n!="Body":
                   !(n.StartsWith("PG86_Body")||n.StartsWith("G34_Body")||n.StartsWith("GMS_4x4_Body")))continue;
                int size=Faces(f);
                if(size>best){driverBody=f;best=size;}
            }
        }
        internal static void Drive(XrViewDirector view,bool cabin,Mesh original,Mesh fitted){
            DriveXR=view.XrActive||UnityEngine.XR.XRSettings.isDeviceActive;
            PlayerCabin=cabin;
            int tier=R160Quality.Tier;
            bool lean=DriveXR||tier==0;
            var camera=view.ActiveCamera;
            if(!camera||!playerRoot)return;
            Vector3 eye=camera.transform.position;
            float ds=(eye-playerRoot.position).sqrMagnitude;
            bool parked=R164Finish.Current&&R164Finish.Current.Showing;
            // Preview the highest wheel detail for the close-up finish camera.
            // A hidden wheel never needs to upgrade just for a head turn.
            bool exhibit=parked&&!lean&&!cabin&&ds<(stationary==1?64:49);
            stationary=exhibit?1:0;
            int wanted=exhibit?0:(lean||ds>(PlayerLevel==2?289:400))?2:1;
            if(driver&&driver.Fidelity!=wanted){driver.SetFidelity(wanted);PlayerSwitches++;}
            if(PlayerSlot==0&&driverBody){
                var next=tier>0&&fitted?fitted:original;
                if(next&&driverBody.sharedMesh!=next)driverBody.sharedMesh=next;
            }

            // Distance is the better of the actual eye and the driver. A
            // following rival can be large in a mirror while behind the eye.
            RivalBudget=DriveXR?2:tier==0?1:tier==1?3:tier==2?4:6;
            float close=DriveXR?17:tier==0?14:tier==1?25:tier==2?37:49;
            float far=DriveXR?61:tier==0?46:tier==1?78:tier==2?105:138;
            RivalHigh=RivalMedium=RivalLow=RivalTotal=0;
            int count=0;
            Vector3 origin=playerRoot.position;
            for(int i=0;i<7;i++){
                if(!CompetitorActive(i))continue;
                var rival=grid[i];var pos=rival.transform.position;
                float d=Mathf.Min((eye-pos).sqrMagnitude,(origin-pos).sqrMagnitude);
                distances[i]=d;
                // NEW R14.42. Prevent a pair following side by side on
                // the grid from exchanging detailed meshes every few frames.
                // A car inside six metres retains raw proximity priority.
                bool gridClose=R164Course.Ready && R164Course.PlayerStage==0 &&
                    R164Course.PlayerMetres<193 && d>36;
                float score=rival.Near?(gridClose?.64f:.74f)*d:d;
                int j=count++;
                while(j>0&&priority[j-1]>score){
                    priority[j]=priority[j-1];sorted[j]=sorted[j-1];j--;
                }
                sorted[j]=i;priority[j]=score;
            }
            for(int k=0;k<count;k++){
                int id=sorted[k];
                var rival=grid[id];
                float nearLimit=close+(rival.Near?4:0);
                float midLimit=far+(rival.Detail!=2?10:0);
                float d=distances[id];
                int level=RivalHigh<RivalBudget&&d<nearLimit*nearLimit?0:d<midLimit*midLimit?1:2;
                if(rival.SelectDetail(level))RivalSwitches++;
                if(rival.Detail==0)RivalHigh++;
                else if(rival.Detail==1)RivalMedium++;
                else RivalLow++;
                RivalTotal+=rival.Triangles(rival.Detail);
            }
        }
    }
}
