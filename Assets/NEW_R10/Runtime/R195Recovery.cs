using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing.Desktop
{
    // NEW R14.55. Return to a previously reached stretch of the same road.
    // The race clock keeps running. Never recenter the headset.
    [DisallowMultipleComponent, DefaultExecutionOrder(1840)]
    public sealed partial class R195Recovery : MonoBehaviour
    {
        public static R195Recovery Current { get; private set; }
        public bool Busy => loading || fadeTime > 0 || Seeking;
        public int Resets { get; private set; }
        public string Hint => Time.unscaledTime < hintUntil ? message : "";

        PlayerVehicleSwitcher roster;
        PG.CarController driver;
        Rigidbody body;
        WheelCollider[] wheels;
        XrViewDirector view;
        R149Comfort cover;
        bool loading, moved, alternate, safe;
        int stage = -1, recoveryCount, lane;
        float checkpoint, checkpointTime, fadeTime, retryTime, hintUntil, requested;
        float overturned, stranded, dropped;
        float gridDeadline, station;
        int placedFrame=-1;
        string message, cause;
        readonly RaycastHit[] ground = new RaycastHit[16];
        readonly Collider[] obstacles = new Collider[24];

        void OnEnable(){Current=this;}
        void Start(){
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            view=FindObjectOfType<XrViewDirector>();
        }
        void OnDisable(){
            if(Seeking)EndSeek(false);
            if(Current==this)Current=null;
            if(cover)cover.Cover(0);
            fadeTime=0;
        }
        void OnDestroy(){if(cover)Destroy(cover.gameObject);}
        void Notice(string text){
            message=text;
            hintUntil=Time.unscaledTime+2.15f;
        }

        // Single load recreates the race, car controllers and timing gates.
        // Dispatch the same selection and additive loading path as quick boarding.
        // NEW R14.60. A timeout or an elimination can settle the race in
        // the middle of a recovery fade. There will be no more driving ticks.
        internal void EndRun200(){
            if(loading||Seeking||fadeTime<=0)return;
            fadeTime=0;moved=false;overturned=stranded=dropped=0;
            if(cover)cover.Cover(0);
            if(R195Session.Testing)Debug.Log("R203 pending recovery cancelled");
        }
        public bool Reload(bool toShowroom){
            var finish=R164Finish.Current;
            if(Busy || (finish&&finish.Loading) || R148Drive.Starting)return false;
            string scene=toShowroom?"NEW_R147_Showroom":R147Showroom.Race;
            int slot=roster&&roster.CurrentCar?roster.CurrentIndex:R195Session.Car;
            // Returning to the hall must still work when the car failed to spawn.
            if(toShowroom&&(uint)slot>=R147Showroom.Names.Length)slot=0;
            if(!Application.CanStreamedLevelBeLoaded(scene)||(uint)slot>=R147Showroom.Names.Length){
                Notice("无法加载，请返回展厅重试");
                return false;
            }
            AsyncOperation op;
            try{op=SceneManager.LoadSceneAsync(scene,LoadSceneMode.Single);}
            catch(System.Exception e){
                Debug.LogWarning("R203 reload "+e.GetType().Name);
                Notice("场景加载失败，请重试");return false;
            }
            if(op==null){Notice("场景加载失败");return false;}
            loading=true;
            R195Session.Recovered=false;
            R195Session.Car=slot;
            // OpenHall restores the saved regular mode before clearing the
            // selected practice stage. Do not clear it on the outgoing scene.
            if(toShowroom)R195Session.Configured=false;
            R147Catalogue.RequestRestart(toShowroom?-1:slot);
            if(!toShowroom){
                op.allowSceneActivation=false;
                R170Transit.Board(true);
                R170Transit.Enter(op);
            }
            Shade(1f);
            Debug.Log($"R195 RELOAD scene={scene} car={slot} mode={R195Session.Mode} configured={R195Session.Configured}");
            return true;
        }

        void Shade(float alpha){
            if(!view||!view.ActiveCamera)return;
            if(!cover)cover=R149Comfort.Create(view.ActiveCamera);
            else if(cover.transform.parent!=view.ActiveCamera.transform)
                cover.transform.SetParent(view.ActiveCamera.transform,false);
            cover.Cover(alpha);
        }

        static bool Racing(){
            var race=R164Race.Current;
            if(R196Practice.Active&&(!R196Practice.Ready||R196Practice.Completed))return false;
            return race&&race.Started&&!race.Finished&&R164Course.Ready&&
                !R148Drive.Starting&&!R195Session.Blocked&&Time.timeScale>0;
        }
        bool Locked(){
            var ride=R161Flight.Current;
            return !driver||!body||body.isKinematic||driver.FlightHold||
                   HollowRiftTeleportVR.InTransit||(ride&&ride.LockVehicle);
        }
        public bool ResetCar(){
            if(Busy)return false;
            if(!Racing()){Notice("发车后可复位");return false;}
            Bind();
            if(Locked()||R164Course.Relocated||Time.time<retryTime){
                Notice("请稍后再复位");
                return false;
            }
            Begin("手动");
            return true;
        }

        void Bind(){
            var next=roster?roster.CurrentCar:null;
            if(next==driver)return;
            if(fadeTime>0){Shade(0);fadeTime=0;}
            driver=next;
            body=driver?driver.RB:null;
            wheels=driver?driver.GetComponentsInChildren<WheelCollider>():null;
            stage=-1;safe=false;
            placedFrame=-1;
            overturned=stranded=dropped=0;
        }
        void Begin(string reason){
            cause=reason;
            requested=R164Course.PlayerMetres;
            if(R196Practice.Active){
                if(stage!=R196Practice.Stage){safe=alternate=false;lane=0;}
                stage=R196Practice.Stage;
                // A reverse across a seam must not send us to a prior stage.
                if(requested<R196Practice.StartMetres||requested>R196Practice.EndMetres){
                    requested=safe?checkpoint:R196Practice.StartMetres;
                    if(!safe){alternate=false;lane=0;}
                }
            }
            if(!safe&&stage==5&&R164Course.PlayerStage==5){
                var at=body.position;
                alternate=(R164Course.AltPoint(requested)-at).sqrMagnitude<
                          (R164Course.Point(requested)-at).sqrMagnitude;
            }
            overturned=stranded=dropped=0;
            moved=false;
            fadeTime=.001f;
            Shade(.01f);
        }

        // Remember the last road station with actual wheel contact. Never keep
        // a sample from the other side of a portal or another race segment.
        void Observe(){
            float s=R164Course.PlayerMetres;
            if(R196Practice.Active){
                // Let the race clock resolve the crossing later this frame.
                if(s>=R196Practice.EndMetres&&s<R196Practice.EndMetres+24)return;
                if(s<R196Practice.StartMetres-5||s>R196Practice.EndMetres){
                    if(Time.time>=retryTime)Begin("驶离练习段");
                    return;
                }
            }
            if(stage!=R164Course.PlayerStage||R164Course.Relocated){
                stage=R164Course.PlayerStage;
                safe=alternate=false;lane=0;
                checkpointTime=0;
                overturned=stranded=dropped=0;
            }
            var at=body.position;
            float dt=Mathf.Min(.1f,Time.deltaTime);
            float upright=driver.transform.up.y;
            bool stalled=body.velocity.sqrMagnitude<.46f;
            var controls=driver.CarControl;
            bool throttle=controls!=null&&controls.Acceleration>.58f&&
                          controls.BrakeReverse<.1f&&!controls.HandBrake;
            stranded=stalled&&throttle?stranded+dt:0;
            overturned=upright<.22f?overturned+dt:0;

            Vector3 centre=R164Course.Point(s);
            if(stage==5){
                var branch=R164Course.AltPoint(s);
                if((at-branch).sqrMagnitude<(at-centre).sqrMagnitude)centre=branch;
            }
            if(stage==6&&R161Flight.Current){
                lane=R161Flight.Current.Lane;
                if(lane!=0)centre=Road(s);
            }
            bool lost=at.y<centre.y-3.4f||(at-centre).sqrMagnitude>38f*38f;
            dropped=lost?dropped+dt:0;
            if(Time.time<retryTime)return;
            if(dropped>.24f||overturned>1.1f||stranded>3.5f){
                Begin(dropped>.24f?"偏离赛道":overturned>1.1f?"翻车":"受困");
                return;
            }
            if(Time.time<checkpointTime||upright<.72f||lost||stranded>0)return;
            checkpointTime=Time.time+.12f;
            int contacts=0;
            for(int i=0;i<wheels.Length;i++)if(wheels[i]&&wheels[i].isGrounded)contacts++;
            if(contacts<3||Mathf.Abs(at.y-centre.y)>2.2f||(at-centre).sqrMagnitude>13*13)return;
            checkpoint=s;safe=true;
            alternate=stage==5&&centre==R164Course.AltPoint(s)&&centre!=R164Course.Point(s);
        }

        bool Traffic(Vector3 at,Quaternion facing){
            var grid=R162Rivals.Current;
            if(!grid)return false;
            var back=Quaternion.Inverse(facing);
            for(int i=0;i<grid.Count;i++){
                if(!grid.Visible(i))continue;
                var p=back*(grid.WorldPosition(i)-at);
                if(Mathf.Abs(p.x)<2.65f&&Mathf.Abs(p.y)<2.8f&&p.z<6.5f&&
                   p.z> -6.5f-.4f*Mathf.Max(0,grid.Speed(i)))return true;
            }
            return false;
        }
        bool Clear(Vector3 at,Quaternion facing,out Vector3 spot){
            spot=default;
            if(Traffic(at,facing))return false;
            int hits=Physics.RaycastNonAlloc(at+Vector3.up*1.75f,Vector3.down,ground,3.5f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float offset=.9f;
            for(int i=0;i<hits;i++){
                var g=ground[i];
                if(g.rigidbody==body||g.normal.y<.65f||Mathf.Abs(g.point.y-at.y)>=offset)continue;
                spot=g.point;
                offset=Mathf.Abs(spot.y-at.y);
            }
            if(offset>=.9f)return false;
            var up=facing*Vector3.up;
            int count=Physics.OverlapBoxNonAlloc(spot+up*1.05f,new Vector3(1.16f,.59f,2.6f),
                obstacles,facing,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==obstacles.Length)return false;
            for(int i=0;i<count;i++)
                if(obstacles[i].attachedRigidbody!=body&&!obstacles[i].transform.IsChildOf(driver.transform))return false;
            spot+=up*.18f;
            return true;
        }

        Vector3 Road(float s){
            if(alternate)return R164Course.AltPoint(s);
            var p=R164Course.Point(s);
            var ride=R161Flight.Current;
            if(lane!=0&&ride&&ride.Frame){
                float z=ride.Frame.InverseTransformPoint(p).z;
                if(z>R161Isles.StartZ&&z<R161Isles.EndZ)
                    return ride.Frame.TransformPoint(R161Isles.DrivePath(lane,z));
            }
            return p;
        }
        bool FindReturn(out Vector3 spot,out Quaternion facing){
            spot=default;facing=Quaternion.identity;
            float current=R164Course.PlayerMetres;
            float lo=R164Course.Start(stage),hi=R164Course.End(stage)-2;
            if(stage==0||stage==5)hi-=42;  // leave the trigger volume clear
            if(R196Practice.Active){
                lo=R196Practice.StartMetres;
                hi=Mathf.Min(hi,R196Practice.EndMetres-2);
            }
            float s=Mathf.Clamp(R199Resume.Pending?requested:Mathf.Min(current,requested)-4,lo,hi);
            if(safe)s=Mathf.Max(lo,Mathf.Min(s,checkpoint));
            for(int j=0;j<5;j++){
                station=s;
                Vector3 centre=Road(s);
                Vector3 along=Road(Mathf.Min(hi,s+2))-Road(Mathf.Max(lo,s-2));
                if(along.sqrMagnitude<.01f)return false;
                var up=(alternate||lane!=0)?Vector3.up:Vector3.Cross(along,R164Course.Right(s));
                facing=Quaternion.LookRotation(along,up);
                var lateral=facing*Vector3.right*3.15f;
                if(Clear(centre,facing,out spot)||Clear(centre-lateral,facing,out spot)||
                   Clear(centre+lateral,facing,out spot))return true;
                if(s<=lo)break;
                s=Mathf.Max(lo,s-6);
            }
            return false;
        }
        void Place(Vector3 p,Quaternion q){
            driver.ResetVehicle();
            body.position=p;body.rotation=q;
            body.velocity=body.angularVelocity=Vector3.zero;
            driver.transform.SetPositionAndRotation(p,q);
            body.WakeUp();
            if(R196Practice.Active||Seeking||R199Resume.Pending)R164Course.PlacePractice(p,station);
            else R164Course.MarkRecovery();
        }

        // The single race scene and the normal streamers own the roads. Wait
        // for their colliders, then let the existing grid hold the car while
        // its suspension settles. Never move an XR camera or recenter a rig.
        internal bool Road199(out int route,out bool right){
            route=0;right=false;
            if(Locked()||!R164Course.Ready||driver.transform.up.y<.6f)return false;
            if(R161Flight.Current&&R161Flight.Current.InAir)return false;
            int touch=0;foreach(var w in wheels)if(w&&w.isGrounded)touch++;
            if(touch<2)return false;
            float s=R164Course.PlayerMetres;
            if(R164Course.PlayerStage==6&&R161Flight.Current)route=R161Flight.Current.Lane;
            if(R164Course.PlayerStage==5)right=(R164Course.AltPoint(s)-body.position).sqrMagnitude<
                (R164Course.Point(s)-body.position).sqrMagnitude;
            return true;
        }
        void Continue199(){
            if(R199Resume.Grounded||R199Resume.Failed)return;
            if(gridDeadline==0)gridDeadline=Time.unscaledTime+32;
            if(Time.unscaledTime>gridDeadline){R199Resume.Failed=true;return;}
            if(!R164Course.Ready||Locked()||Time.timeScale<=0||R148Drive.Starting)return;
            var save=R199Resume.Data;
            if(placedFrame<0){
                stage=save.stage;safe=false;alternate=save.alternate;lane=save.lane;
                if(stage>=4&&!SceneManager.GetSceneByName("Bridge_Standalone").isLoaded)return;
                if(stage>=5&&!SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded)return;
                requested=save.station;
                if(!FindReturn(out var p,out var q))return;
                Place(p,q);placedFrame=Time.frameCount;
                return;
            }
            if(Time.frameCount-placedFrame<3||R164Course.Relocated||R164Course.PlayerStage!=stage||
                 Mathf.Abs(R164Course.PlayerMetres-station)>3)return;
            int contacts=0;foreach(var w in wheels)if(w&&w.isGrounded)contacts++;
            if(contacts<3)return;
            checkpoint=station;safe=true;
            if(R196Practice.Active)R196Practice.Arrive(true);
            R199Resume.Grounded=true;
        }
        void PracticeGrid(){
            if(gridDeadline==0)gridDeadline=Time.unscaledTime+20;
            if(Time.unscaledTime>=gridDeadline){R196Practice.Arrive(false);return;}
            if(!R164Course.Ready||Locked()||Time.timeScale<=0)return;
            if(placedFrame<0){
                stage=R196Practice.Stage;
                if(stage>=4&&!SceneManager.GetSceneByName("Bridge_Standalone").isLoaded)return;
                if(stage>=5&&!SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded)return;
                alternate=safe=false;lane=0;
                requested=R196Practice.StartMetres;
                // Reuse the bank-aware projection, ground raycast, shoulder
                // clearance and fallback lanes used by manual recovery.
                if(!FindReturn(out var p,out var q))return;
                Place(p,q);
                placedFrame=Time.frameCount;
                return;
            }
            if(Time.frameCount-placedFrame<2||R164Course.Relocated||
               R164Course.PlayerStage!=stage||Mathf.Abs(R164Course.PlayerMetres-station)>2)return;
            int contacts=0;
            for(int i=0;i<wheels.Length;i++)if(wheels[i]&&wheels[i].isGrounded)contacts++;
            if(contacts<3)return;
            checkpoint=station;safe=true;
            R196Practice.Arrive(true);
        }
        void Return(){
            if(!Racing()||Locked()||(!R196Practice.Active&&stage!=R164Course.PlayerStage)||!FindReturn(out var p,out var q)){
                Notice("复位位置暂时不可用，请稍后重试");
                retryTime=Time.time+1;
                return;
            }
            Place(p,q);
            R195Session.Recovered=true;
            retryTime=Time.time+1.45f;
            safe=false;Resets++;
            Notice(R196Practice.Active?"已复位，练习计时继续":"已复位，本局不更新纪录");
            Debug.Log($"R195 RECOVER reason={cause} stage={stage} s={R164Course.PlayerMetres:F2} pos={p} resets={Resets}");
        }
        void LateUpdate(){
            if(loading)return;
            // NEW RC1. A menu, lost vehicle or interrupted race can stop
            // simulation midway through a reset. Drop only our own shade.
            if(fadeTime>0&&(!driver||!body||R195Session.Blocked||Time.timeScale<=0||
               (!R195Session.Enabled&&!R196Practice.Active)||R199Resume.Pending||
               (R196Practice.Active&&!R196Practice.Ready))){
                EndRun200();
                return;
            }
            if(!R195Session.Enabled&&!R196Practice.Active)return;
            if(Seeking){UpdateSeek();return;}
            Bind();
            if(R199Resume.Pending){Continue199();return;}
            if(R196Practice.Active&&!R196Practice.Ready){
                if(!R196Practice.Failed)PracticeGrid();
                return;
            }
            var flight=R161Flight.Current;
            if(flight&&flight.Recoveries!=recoveryCount){
                recoveryCount=flight.Recoveries;
                if(Racing())R195Session.Recovered=true;
            }
            if(!driver||!body||R195Session.Blocked||Time.timeScale<=0)return;
            if(fadeTime>0){
                fadeTime+=Mathf.Min(Time.unscaledDeltaTime,.055f);
                Shade(Mathf.Min(fadeTime/.125f,(.56f-fadeTime)/.29f));
                if(!moved&&fadeTime>=.16f){moved=true;Return();}
                if(fadeTime>=.56f){fadeTime=0;Shade(0);}
                return;
            }
            if(Locked()||!R164Course.Ready||R148Drive.Starting){
                overturned=stranded=dropped=0;
                return;
            }
            if(Racing())Observe();
        }
    }
}
