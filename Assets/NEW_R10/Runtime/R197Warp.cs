using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing.Desktop
{
    // NEW R14.57. Keep the in-scene seven-stop itinerary of main bcffc112's
    // RaceModeManager. The existing navigator, grid interlock and recovery
    // service own the vehicle. No second race manager, loader or camera.
    public static class R197Warp
    {
        static R195Recovery Owner=>R195Recovery.Current;
        public static bool CanWarp=>Owner&&Owner.CanSeek;
        public static bool Busy=>Owner&&Owner.Seeking;
        public static bool Failed=>Owner&&Owner.SeekFailed;
        public static int Stage=>Owner?Owner.Destination:-1;
        public static string Hint=>Owner?Owner.SeekHint:"";
        public static bool Go(int stage)=>Owner&&Owner.StartSeek(stage);
    }

    public sealed partial class R195Recovery
    {
        enum Step { Idle, Waiting, Contact, Return, Reveal }
        Step hop;
        R164Race trip;
        Vector3 source;
        Quaternion sourceFacing;
        float sourceMetres,coveredAt,bound,placedAt,revealAt,previousTick;
        int sourceStage,stable;
        internal int Destination {get;private set;}=-1;
        internal bool Seeking=>hop!=Step.Idle;
        internal bool SeekFailed {get;private set;}
        internal string SeekHint {get;private set;}="";

        bool RoadContact(){
            if(!driver||!body||body.isKinematic||wheels==null||driver.transform.up.y<.7f)return false;
            int n=0;
            for(int i=0;i<wheels.Length;i++)
                if(wheels[i]&&wheels[i].isGrounded&&++n==3)return true;
            return false;
        }
        internal bool CanSeek {
            get{
                var race=R164Race.Current;
                var finish=R164Finish.Current;
                return isActiveAndEnabled&&R195Session.Enabled&&R195Session.Configured&&
                    race&&race.EventMode==3&&!race.Finished&&!R196Practice.Active&&
                    (!finish||(!finish.Loading&&!finish.Crossed))&&
                    !Busy&&!R148Drive.Starting&&R164Course.Ready&&roster&&
                    roster.CurrentCar==driver&&!Locked()&&RoadContact();
            }
        }

        internal bool StartSeek(int target){
            if(Seeking)return false;
            if((uint)target>=7||!CanSeek||Time.timeScale<=0){
                SeekFailed=true;
                SeekHint=R195Event.Free&&!R196Practice.Active?"请在车辆接地并离开传送门后重试":"仅自由驾驶可快速传送";
                return false;
            }
            trip=R164Race.Current;
            Destination=target;
            source=body.position;sourceFacing=body.rotation;
            sourceMetres=R164Course.PlayerMetres;sourceStage=R164Course.PlayerStage;
            SeekFailed=false;
            SeekHint="正在准备"+R164Race.StageName(target)+"路面";
            hop=Step.Waiting;
            coveredAt=Time.unscaledTime+.16f;
            bound=Time.unscaledTime+9f;
            trip.HoldSeek(true);
            body.velocity=body.angularVelocity=Vector3.zero;
            hintUntil=0;
            dropped=overturned=stranded=0;
            Shade(.01f);
            return true;
        }
        static bool SceneReady(int section){
            if(section>=4&&!SceneManager.GetSceneByName("Bridge_Standalone").isLoaded)return false;
            if(section>=5&&!SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded)return false;
            return true;
        }
        bool DestinationPose(out Vector3 p,out Quaternion q){
            float s=R196Practice.StartFor(Destination);
            var centre=R164Course.Point(s);
            var along=R164Course.Point(s+2)-R164Course.Point(s-2);
            p=default;q=Quaternion.identity;
            if(along.sqrMagnitude<.01f)return false;
            q=Quaternion.LookRotation(along,Vector3.Cross(along,R164Course.Right(s)));
            if((q*Vector3.up).y<.7f)return false;
            var side=q*Vector3.right*3.15f;
            return Clear(centre,q,out p)||Clear(centre-side,q,out p)||Clear(centre+side,q,out p);
        }
        void DropAt(Vector3 p,Quaternion q,bool rollback){
            stage=rollback?sourceStage:Destination;
            station=rollback?sourceMetres:R196Practice.StartFor(stage);
            alternate=safe=false;lane=0;
            trip.HoldSeek(false);
            Place(p,q);
            // Arm again at the new origin, so the grid's displacement guard
            // does not release the car during the first suspension step.
            trip.HoldSeek(true);
            placedAt=previousTick=Time.fixedTime;
            stable=0;
            hop=rollback?Step.Return:Step.Contact;
            bound=Time.unscaledTime+2.5f;
            SeekHint=rollback?"目标路面不可用，正在返回":"正在确认车辆接地";
        }
        void Settle(bool success,bool relocated){
            SeekFailed=!success;
            if(relocated){
                trip.Seeked();
                retryTime=Time.time+1;
                checkpointTime=0;
            }
            SeekHint=success?"已到达"+R164Race.StageName(Destination):"传送未完成，已保留原路段";
            revealAt=Time.unscaledTime;
            hop=Step.Reveal;
        }
        void EndSeek(bool completed){
            if(trip)trip.HoldSeek(false);
            trip=null;
            hop=Step.Idle;
            if(cover)cover.Cover(0);
            if(!completed){
                SeekFailed=true;
                SeekHint="传送中止，请重试";
                return;
            }
            Debug.Log($"R197 WARP from={sourceStage} target={Destination} stage={R164Course.PlayerStage} station={R164Course.PlayerMetres:F2} ready={!SeekFailed} ticks={stable} grounded={RoadContact()}");
        }
        void UpdateSeek(){
            if(!trip||!roster||roster.CurrentCar!=driver||Locked()||!R164Course.Ready||
               R196Practice.Active||trip.Finished||trip.EventMode!=3){
                EndSeek(false);
                return;
            }
            float now=Time.unscaledTime;
            if(hop==Step.Reveal){
                float fade=(now-revealAt)/.24f;
                Shade(1-Mathf.SmoothStep(0,1,fade));
                if(fade>=1)EndSeek(true);
                return;
            }
            // Only cover the actual move. Long streaming waits leave the
            // menu's progress text visible, with the original car on its road.
            if(hop==Step.Waiting){
                if(now>=bound){Settle(false,false);return;}
                if(now<coveredAt){
                    Shade(Mathf.SmoothStep(0,1,1-(coveredAt-now)/.16f));
                    return;
                }
                if(!SceneReady(Destination)||!DestinationPose(out var p,out var q)){
                    Shade(.75f);
                    return;
                }
                Shade(1);
                DropAt(p,q,false);
                return;
            }
            Shade(1);
            if(Time.fixedTime>previousTick){
                previousTick=Time.fixedTime;
                bool landed=Time.fixedTime>placedAt+.05f&&!R164Course.Relocated&&
                    R164Course.PlayerStage==stage&&Mathf.Abs(R164Course.PlayerMetres-station)<2f&&
                    RoadContact()&&body.velocity.sqrMagnitude<1f&&body.angularVelocity.sqrMagnitude<.5f;
                stable=landed?stable+1:0;
                if(stable>=3){
                    body.velocity=body.angularVelocity=Vector3.zero;
                    Settle(hop==Step.Contact,true);
                    return;
                }
            }
            if(now<bound)return;
            if(hop==Step.Contact){
                DropAt(source+sourceFacing*Vector3.up*.06f,sourceFacing,true);
                return;
            }
            // If the original collider also disappeared, do not release
            // controls into an invalid world. Re-enter the existing hall.
            EndSeek(false);
            if(!Reload(true))Reload(false);
        }
    }
}
