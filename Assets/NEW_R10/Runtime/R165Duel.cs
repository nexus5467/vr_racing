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
            return grounded>=3&&Mathf.Abs(Vector3.Dot(body.velocity,pushAxis))<1.5f&&
                Vector3.Dot(body.transform.up,Vector3.up)>.975f;
        }
        void Follow(Pace a,Pace b,float s,int stage,float gap,ref float target,ref bool occupied){
            if(Mathf.Abs(gap)>55)return;
            bool queue=a.number==4&&b.number==1;
            bool bend=stage==0&&s>25&&s<1175&&
                (a.number==4&&b.number==2||a.number==3&&b.number==0);
            if(RunningPair(a,b,s)&&s<19400)return;
            // The two right runners exchange line at the final approach.
            // Arrange longitudinal separation first, whichever is leading.
            if(s>19400&&s<20650&&a.number==3&&b.number==0&&Mathf.Abs(gap)<27){
                if(gap>0)target=Mathf.Min(target,Mathf.Max(0,b.speed+(gap-21)*.78f));
                else target=Mathf.Max(target,b.speed+Mathf.Max(0,(21+gap)*.38f));
                occupied=true;return;
            }
            if(!queue&&!bend&&Mathf.Abs(a.lateral-b.lateral)>2.58f)return;
            if(gap<=0&&!queue&&!bend)return;
            float closing=Mathf.Max(0,a.speed-b.speed);
            float reserve=bend?19f:queue?11.8f+a.speed*.23f:6.9f+a.speed*.20f;
            reserve+=closing*.32f+closing*closing/20;
            if(gap>=reserve+3)return;
            if(a.draft<=0)FollowingCount++;
            a.draft=.72f;
            occupied=true;
            target=Mathf.Min(target,Mathf.Max(0,b.speed+(gap-reserve)*.9f));
        }
        bool SideBySide(Pace a,float s,float lead,float side,float speed)=>
            a.number==0&&OpenStraight(s)&&!ComfortProtected&&touchCooldown<=0&&side>2.04f&&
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
                if(a.speed>cap+1.1f&&rate>cap+.52f){
                    if(a.lift<=0)LiftOffCount++;
                    a.lift=.52f;rate=Mathf.Min(rate-.09f,v-.24f);
                }
            }
            if(s<1700||s>19350||s>14430&&s<16460)return;
            float lateral=Mathf.Abs(side);
            bool pressure=lead>7.8f&&lead<23&&lateral>3.35f&&lateral<8.5f&&speed>a.speed-.24f;
            if(pressure&&a.rest<=0&&a.draft<=0&&a.number!=4&&a.number!=3){
                a.shield=1.34f;a.rest=6.8f;DefenseCount++;BlockCount++;
            }
            if(a.shield>0){
                if(lead<6.7f||lateral<2.92f||lead>32)a.shield=0;
                else{
                    float dir=side>0?1:-1;
                    float close=(a.style==1?1.17f:.78f)*Ramp(0,.38f,a.shield);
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
                    float separation=OpenStraight(s)||stage==1?2.214f:3.28f;
                    aim=Mathf.Max(inside.lateral+separation,5.56f);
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
                float goal=brush?SideGap(a)+.054f:3.87f;
                aim=Mathf.Clamp(a.lateral-side+goal,2.06f,5.55f);
                shift=brush?1.15f:2.25f;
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
                   Mathf.Abs(a.speed-inside.speed)<6.8f&&d.sqrMagnitude<7.5f){
                    a.scuff=.5f;inside.scuff=.24f;a.speed*=.983f;inside.speed*=.994f;
                    rubCooldown=8.5f;RivalRubCount++;
                }
            }
            if(!OpenStraight(s)||ComfortProtected||touchCooldown>0||speed<20||
               Mathf.Abs(a.speed-speed)>6||Vector3.Dot(driver.transform.forward,forward)<.995f)return;
            var delta=a.root.position-body.position;
            float side=Vector3.Dot(delta,right);
            // Any opponent can brush either side. Only the inside driver
            // deliberately approaches the player. A third car on the escape
            // side or a nearby barrier vetoes the response.
            float width=Mathf.Abs(side);
            if(width<1.98f||width>SideGap(a)+.085f||Mathf.Abs(Vector3.Dot(delta,forward))>1.14f||
                Mathf.Abs(delta.y)>.4f||Mathf.Abs(a.curveYaw*a.speed-Vector3.Dot(body.velocity,right))>.69f)return;
            var away=side>0?-right:right;
            if(Mathf.Abs(Vector3.Dot(body.position-Axis(a,s),right))>6.45f)return;
            for(int k=0;k<field;k++){
                var other=cars[k];
                if(other==a||other.portal)continue;
                Vector3 nearby=other.root.position-body.position;
                if(Mathf.Abs(Vector3.Dot(nearby,forward))<5.6f&&
                   Vector3.Dot(nearby,away)>0&&nearby.sqrMagnitude<46)return;
            }
            pushAxis=Vector3.ProjectOnPlane(away,Vector3.up).normalized;
            if(!SafeRub(R161Flight.Current))return;
            courseRub=true;touchCooldown=7.4f;pulseTime=.18f;pulseApplied=0;
            pulse=Mathf.Min(.225f,.155f+.011f*Mathf.Abs(a.speed-speed));
            LastTouchDriver=a.number;LastTouchStation=s;LastTouchSide=side>0?1:-1;
            a.scuff=.52f;a.action=6;a.speed=Mathf.Max(0,a.speed-.46f);
            ContactCount++;CourseTouchCount++;LastContactZ=a.p.z;
        }
    }
}
