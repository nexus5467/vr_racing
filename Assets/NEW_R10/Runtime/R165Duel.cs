using UnityEngine;

namespace VRRacing.Desktop
{
    public sealed partial class R162Rivals
    {
        public int LastTouchDriver {get;private set;}=-1;
        public int LastTouchSide {get;private set;}
        public float LastTouchStation {get;private set;}
        bool courseRub;
        float rubCooldown;
        Vector3 pushAxis;
        WheelCollider[] wheels;
        static bool ApproachPair(Pace a,Pace b)=>(a.number==3&&b.number==0)||(a.number==0&&b.number==3);
        static bool RunningPair(Pace a,Pace b,float s)=>ApproachPair(a,b)&&s>1600&&s<19700;
        static bool OpenStraight(float s)=>s>9770&&s<10560||s>10920&&s<12970||s>13600&&s<14370;
        bool SafeRub(R161Flight ride){
            if(!Running||!ThroughRace||Protected(ride)||!body||body.isKinematic||wheels==null||
                !OpenStraight(R164Course.PlayerMetres)||R164Course.Relocated||AudioListener.pause)return false;
            int grounded=0;
            foreach(var w in wheels)if(w&&w.isGrounded)grounded++;
            return grounded>=3&&Mathf.Abs(Vector3.Dot(body.velocity,body.transform.right))<5.8f&&
                Vector3.Dot(body.transform.up,Vector3.up)>.975f;
        }
        void Follow(Pace a,Pace b,float s,int stage,float gap,ref float target,ref bool occupied){
            if(Mathf.Abs(gap)>55)return;
            bool queue=a.rank>=4&&IsLeader(a,b);
            bool bend=stage==0&&s>25&&s<1175&&
                (a.number==4&&b.number==2||a.number==3&&b.number==0||a.number==6&&b.number==4||a.number==5&&b.number==3);
            if(RunningPair(a,b,s)&&s<19400)return;
            // The two right runners exchange line at the final approach.
            // Arrange longitudinal separation first, whichever is leading.
            if(s>19400&&s<20650&&a.number==3&&b.number==0&&Mathf.Abs(gap)<27){
                if(gap>0)target=Mathf.Min(target,Mathf.Max(0,b.speed+(gap-21)*.78f));
                else target=Mathf.Max(target,b.speed+Mathf.Max(0,(21+gap)*.38f));
                occupied=true;return;
            }
            if(!queue&&!bend&&Mathf.Abs(a.lateral-b.lateral)>2.58f)return;
            // Drivers already alongside on separate strips hold their
            // lanes. A passing car that is half a metre ahead is not yet
            // the leader of a longitudinal queue.
            if(!queue&&!bend&&s>1400&&s<Cloud+1850&&gap<6.7f&&
               Mathf.Abs(a.lateral-b.lateral)>a.model.HalfWidth+b.model.HalfWidth+.15f&&
               Mathf.Abs(Strip(a.number)-Strip(b.number))>2.8f)return;
            if(gap<=0&&!queue&&!bend)return;
            float closing=Mathf.Max(0,a.speed-b.speed);
            float reserve=bend?19f:queue?11.8f+a.speed*(Level==0?.31f:Level==1?.23f:.19f):6.9f+a.speed*.20f;
            reserve+=closing*.32f+closing*closing/20;
            reserve+=a.weatherRisk*(Mathf.Min(9,a.speed*.22f)+closing*closing*.018f);
            if(gap>=reserve+3)return;
            if(a.draft<=0)FollowingCount++;
            a.draft=.72f;
            occupied=true;
            target=Mathf.Min(target,Mathf.Max(0,b.speed+(gap-reserve)*.9f));
        }
        bool SideBySide(Pace a,float s,float lead,float side,float speed)=>
            Level>0&&a.weatherRisk<.5f&&a.number==0&&s>contestUntil&&OpenStraight(s)&&!ComfortProtected&&touchCooldown<=0&&side>2.04f&&
            Mathf.Abs(speed-a.speed)<5.8f&&speed>22&&Mathf.Abs(lead)<8.4f&&a.scuff<=0;
        void Duel(Pace a,float s,int stage,float lead,float side,float speed,float dt,
                   ref float rate,ref float aim,ref float shift){
            a.draft=Mathf.Max(0,a.draft-dt);
            a.shield=Mathf.Max(0,a.shield-dt);
            a.scuff=Mathf.Max(0,a.scuff-dt);
            a.lift=Mathf.Max(0,a.lift-dt);
            if(a.draft>0&&a.action==0)a.action=5;
            // Brake to a feasible apex speed. Each driver has a different
            // response delay, and the hatch carries speed through tighter turns.
            if(stage==0||stage==2||stage==5||stage==1){
                float look=Mathf.Clamp(a.speed*(a.style==0?1.32f:a.style==1?.96f:1.14f),11,54);
                float cap=R164Course.SpeedLimit(s+look)*(1+.034f*challenge);
                float v=Mathf.Sqrt(cap*cap+(a.style==0?12.3f:a.style==1?15.4f:14.2f)*look);
                // A wake can carry the car above cruise speed on a
                // constant-radius curve. Lift for a lower limit or if the
                // preview braking budget is running out, not for the very
                // speed the slipstream just added on a level speed profile.
                bool braking=a.tow.state==0||cap+.28f<R164Course.SpeedLimit(s)*(1+.034f*challenge)||
                             a.speed>v-.24f;
                if(braking&&a.speed>cap+1.1f&&rate>cap+.52f){
                    if(a.lift<=0)LiftOffCount++;
                    a.lift=.52f;
                    // A committed attacker can brake a little later, still
                    // reserving ~3 m/s² of braking for a closing gap.
                    float early=Mathf.Min(rate-.09f,v-.24f);
                    rate=a.weatherRisk>.5f?early:LateBrake(a,s,lead,side,early,rate,cap,look);
                }
            }
            if(s<1700||s>19350||s>14430&&s<16460)return;
            float lateral=Mathf.Abs(side);
            bool pressure=a.weatherRisk<.54f&&lead>7.8f&&lead<23&&lateral>3.35f&&lateral<8.5f&&speed>a.speed-.24f;
            if(pressure&&a.rest<=0&&a.draft<=0&&a.number!=4&&a.number!=3){
                a.shield=1.34f;a.rest=6.8f;DefenseCount++;BlockCount++;
            }
            if(a.shield>0){
                if(lead<6.7f||lateral<2.92f||lead>32)a.shield=0;
                else{
                    float dir=side>0?1:-1;
                    float close=(a.style==1?1.17f:.78f)*(Level==0?.62f:Level==1?1:1.21f)*Ramp(0,.38f,a.shield);
                    aim-=dir*Mathf.Min(close,Mathf.Max(0,lateral-2.94f));
                    shift=Mathf.Min(shift,1.42f);a.action=2;
                }
            }
            // Running door-to-door on the outer line. The outside car
            // carries the lateral correction. Do not force the inside car
            // into a player's path.
            if(a.number==3){
                var inside=cars[0];
                float dz=inside.s-a.s;
                bool clear=inside.lateral<4.95f&&inside.lateral>2.3f;
                if(clear&&Mathf.Abs(dz)<14&&rubCooldown<=0&&a.scuff<=0){
                    float separation=OpenStraight(s)||stage==1?(Level==0?2.88f:Level==1?2.214f:2.174f):3.28f;
                    aim=Mathf.Max(inside.lateral+separation+.36f*a.weatherRisk,5.56f);
                    shift=Mathf.Min(shift,1.21f);
                    if(dz>0&&dz<12&&a.action==0)a.action=1;
                }
                if(Mathf.Abs(dz)<8){
                    aim=Mathf.Max(aim,inside.lateral+2.205f);
                    if(a.lateral-inside.lateral<2.45f)shift=2.7f;
                }
            }
            // The inside line can contest the bridge, but the centre
            // corridor remains open and there is no shove in XR.
            if(a.number==0&&Mathf.Abs(lead)<13&&OpenStraight(s)&&side>1.82f&&side<5.4f){
                bool brush=SideBySide(a,s,lead,side,speed);
                float goal=brush?SideGap(a)+.077f:3.87f;
                aim=Mathf.Clamp(a.lateral-side+goal,2.06f,5.55f);
                shift=brush?(side<SideGap(a)+.29f?.58f:1.15f):2.25f;
                if(!brush&&Mathf.Abs(lead)<7&&side<3.48f)GiveSpace(a);
            }
            if(a.scuff>0){a.action=6;rate=Mathf.Max(0,rate-1.25f);}
        }
        void ResolveDuel(Pace a,float s,Vector3 right,Vector3 forward,float speed,float dt){
            if(a.number==3&&rubCooldown<=0&&(OpenStraight(s)||s>1800&&s<6400)){
                var inside=cars[0];
                var d=a.root.position-inside.root.position;
                float gap=Vector3.Dot(d,right);
                if(Mathf.Abs(Vector3.Dot(d,forward))<1.48f&&gap>=2.05f&&gap<2.25f&&
                   Mathf.Abs(a.speed-inside.speed)<6.8f&&d.sqrMagnitude<7.5f&&PairReady(a.number,inside.number)){
                    a.scuff=.5f;inside.scuff=.24f;a.speed*=.983f;inside.speed*=.994f;
                    rubCooldown=8.5f;RivalRubCount++;
                    RivalStrike(a,inside,0,-right,.21f);
                }
            }
            if(a.number>=4)TrailingContact(a,s,right,forward);
            if(OpenStraight(s))CheckContact(a,a.root.position,right,forward,speed,true,R161Flight.Current);
        }
    }
}
