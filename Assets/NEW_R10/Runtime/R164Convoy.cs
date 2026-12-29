using UnityEngine;

namespace VRRacing.Desktop
{
    // Positions remain relative to the common two-metre course marks. A
    // negative station in Pace.s is simply before the R06 entrance.
    public sealed partial class R162Rivals
    {
        const float Gate=1218,Arrival=1236,DeepGate=18058,Cloud=18090;
        const float BayMark=4553.624f;
        static float Stall(Pace a)=>a.rank>=4?BayMark-10:BayMark;
        public bool Parked(int i)=>i>=0&&i<field&&cars[i].s>=Stall(cars[i])-.001f&&cars[i].speed<.01f;
        float lastCourse;
        int challenge;
        bool grid;
        public bool ThroughRace {get;private set;}
        public int CoursePlace=>DriverFinishPlace>0?DriverFinishPlace:Position;
        // R06 uses horizontal station on the original two-metre mesh;
        // routeL includes grade length. Convert both displays and gaps.
        float Survey(float q)=>ThroughRace?4.273f*Ramp(2020,2360,q)+.137f*Ramp(2640,3380,q)
                                           :4.41f*Ramp(96,2880,q);
        public float CourseProgress=>ThroughRace?lastCourse:Cloud+PlayerProgress+Survey(PlayerProgress);
        public Vector3 WorldPosition(int i)=>i>=0&&i<field&&cars[i].root?cars[i].root.position:Vector3.zero;
        public float CourseMetres(int i)=>i>=0&&i<field?Cloud+cars[i].s+Survey(cars[i].s):0;
        public float GapMetres(int i)=>CourseMetres(i)-CourseProgress;
        public int Stage(int i)=>ThroughRace?R164Course.Stage(CourseMetres(i)):6;
        public bool OceanRight(int i)=>i>=0&&i<field&&ThroughRace&&cars[i].alternate;
        public int PortalCount {get;private set;}
        public int GridLaunches {get;private set;}
        public int StageMask {get;private set;}
        public int CoursePasses {get;private set;}
        public bool Visible(int i)=>i>=0&&i<field&&cars[i].root&&cars[i].root.gameObject.activeInHierarchy;
        static readonly float[,] Trim={
            {.08f,.12f,-.14f,.19f,-.21f,.1f,.02f},
            {-.04f,.06f,.21f,.14f,.33f,-.15f,.08f},
            {-.12f,.37f,.26f,-.27f,-.31f,-.09f,.1f},
            {-.12f,.90f,.06f,.21f,.12f,-.28f,-.12f},
            {.03f,.29f,.26f,.08f,.19f,.16f,.11f},
            {-.11f,.46f,.49f,-.22f,-.36f,.31f,.21f},
            { .02f,.34f,.12f, .38f, .42f,.10f,.23f}
        };
        static float Strip(int i)=>i==0||i==5?3.85f:i==1||i==4?-6.82f:i==3?7.05f:-3.42f;

        void SetGrid(float metres,Vector3 local){
            ThroughRace=true;
            grid=true;PortalCount=StageMask=CoursePasses=0;
            Begin(metres-Cloud,0,Vector3.zero);
            challenge=Mathf.Clamp(R164Course.Difficulty,0,2)-1;
            Position=field==7?4:3;lastCourse=metres;
            for(int i=0;i<field;i++){
                var a=order[i]=cars[i];
                a.number=a.rank=i;
                a.lane=a.startLane=i==0?1:i==1||i==4?-1:0;
                a.s=metres-Cloud+GridOffset(i);
                a.s=Mathf.Max(2.6f-Cloud,a.s);
                a.ability=SpeedProfile(a);
                a.lateral=Strip(i);a.hold=a.battle=a.rest=0;
                a.alternate=i==0||i==3||i==5;
                a.joining=a.passing=a.portal=false;
                a.root.gameObject.SetActive(true);
                Travel(a,local,0,0);
            }
        }

        bool DriveCourse(R161Flight ride,Vector3 local){
            if(!R164Course.Ready)return false;
            float metres=R164Course.PlayerMetres;
            bool active=R164Course.Active;
            // A direct finale test or a manual warp into the finale keeps
            // the original R162 grid. A real rift skips only 128 metres.
            bool finale=local.z>30&&Mathf.Abs(local.x)<1700&&local.y> -125&&local.y<1700;
            if(finale&&(!ThroughRace||lastCourse<Cloud-500)){
                if(ThroughRace)StopRace();
                return false;
            }
            if(!ThroughRace&&R164Course.PlayerStage==6)return false;
            if(ThroughRace&&((metres<80&&lastCourse>250)||(!active&&released&&metres<100)))StopRace();
            if(!ThroughRace||!grid){
                if(Running)StopRace();
                SetGrid(metres,local);
            }
            PlayerProgress=metres-Cloud-Survey(metres-Cloud);PlayerLane=ride.Lane;
            float priorMetres=lastCourse;
            lastCourse=metres;
            if(!released){
                if(!active)return true;
                released=true;GridLaunches++;
                challenge=Mathf.Clamp(R164Course.Difficulty,0,2)-1;
                // The green frame is time zero, before the next simulation step.
                return true;
            }
            float dt=Mathf.Clamp(Time.deltaTime,0,.08f);
            if(dt<=0)return true;
            var velocity=frame.InverseTransformDirection(body.velocity);
            float speed=finale?Mathf.Clamp(Vector3.Dot(velocity,(Road(PlayerProgress+2)-Road(PlayerProgress-2)).normalized),0,68):body.velocity.magnitude;
            touchCooldown=Mathf.Max(0,touchCooldown-dt);rubCooldown=Mathf.Max(0,rubCooldown-dt);ComfortProtected=Protected(ride);
            if(local.z>2940&&local.z<3008)mainLine=Mathf.MoveTowards(mainLine,local.x<Centre-7?3.65f:-3.65f,dt*4.6f);
            if(!seedBridge&&local.z<3000&&cars[0].p.z>=2998&&cars[0].p.z<3018){
                RequestBridge=ride.Mode==2||(finale&&(speed*3.6f<R161Flight.MinSpeed+1||speed*3.6f>R161Flight.MaxSpeed-2));
                R161Isles.SetBypass(RequestBridge);seedBridge=true;
            }
            int place=1;bool reveal=false;
            for(int i=0;i<field;i++){
                var a=cars[i];float before=a.p.z;
                if(!a.joining&&a.s>=0&&Road(a.s).z>=2470){
                    a.joining=true;
                    if(!committed){committed=true;DecisionZ=local.z;}
                    DecisionMask|=1<<(a.lane+1);
                    a.action=0;a.avoid=a.bias=a.wait=a.curveYaw=0;
                    a.challenged=false;
                }
                if(a.joining){
                    Step(a,local,speed,dt,ride);
                    float z=a.p.z;
                    if(a.lane==1&&z>Lip-22&&z<Land+9&&(a.air||!a.flew)&&!R161Isles.BypassEnabled)reveal=true;
                    if(!a.merged&&z>R161Isles.EndZ){a.merged=true;MergeCount++;}
                    if(!a.finished&&z>=3345.376f){
                        a.finished=true;FinishCount++;
                        a.finishTime=Time.time-dt*(1-Mathf.InverseLerp(before,z,3345.376f));
                    }
                }else Travel(a,local,speed,dt);
                if(CourseMetres(i)>metres)place++;
                StageMask|=1<<Stage(i);
                // Hide competitors on the far side of a rift until both
                // have cleared it. Simulation continues at full cadence.
                bool show=!a.portal&&((a.s+Cloud>=1224)==(metres>=1224))&&Mathf.Abs(a.s-PlayerProgress)<(R160Quality.Tier==0?240:480)
                    &&(a.s>=96)==(local.z>28&&finale);
                if(Parked(i)&&!finale)show=false;
                if(a.root.gameObject.activeSelf!=show)a.root.gameObject.SetActive(show);
                if(show)ClosestPlayer=Mathf.Min(ClosestPlayer,Vector3.Distance(a.p,local));
                for(int j=0;j<i;j++)if(!a.portal&&!cars[j].portal)
                    ClosestPair=Mathf.Min(ClosestPair,Vector3.Distance(a.p,cars[j].p));
            }
            ReviewPack(dt);
            if(place!=Position){
                if(place<Position)Passes+=Position-place;
                if(place==1||Position==1)LeadChanges++;
                Position=place;
            }
            if(DriverFinishPlace==0&&finale&&local.z>=3345.376f){
                float crossed=Time.time-dt*(1-Mathf.InverseLerp(priorMetres,metres,R164Course.Finish));
                DriverFinishPlace=1;
                foreach(var car in cars)if(car.number<field&&car.finished&&car.finishTime<crossed)DriverFinishPlace++;
            }
            bool risk=Mathf.Abs(local.x-Centre-23)<10&&local.z>Lip-39&&local.z<Land+6;
            JumpOpen=reveal&&(!risk||ride.Armed||ride.InAir)&&ride.Mode!=2;
            R161Isles.SetRivalGap(JumpOpen);
            return true;
        }

        static Vector3 Axis(Pace a,float at){
            return a.alternate&&at>=13296&&at<Cloud?R164Course.AltPoint(at):R164Course.Point(at);
        }
        static Vector3 Direction(Pace a,float at){
            float left=at-2,right=at+2;
            if(at<1224)right=Mathf.Min(1222,right);
            else left=Mathf.Max(1224,left);
            return (Axis(a,right)-Axis(a,left)).normalized;
        }
        static Vector3 Across(Pace a,float at,Vector3 forward){
            if(a.alternate&&at>13296&&at<Cloud)return Vector3.Cross(Vector3.up,forward).normalized;
            return R164Course.Right(at);
        }
        // City apexes are taken at a reduced lateral offset; the edge pair
        // becomes a staggered line in the narrowest bends.
        static float TrackLine(Pace a,float at){
            int i=a.number;
            float x=Strip(i);
            if(at<1224){
                float clear=Ramp(10,19,R164Course.SpeedLimit(at));
                if(i==1||i==4)x+=.38f*(1-clear);
                if(i==3)x-=.45f*(1-clear);
                if(i==0)x-=.42f*(1-clear);
            }else if(at>Cloud){
                float u=Ramp(Cloud+2060,Cloud+2360,at);
                x=Mathf.Lerp(x,i==0?7.6f:i==1||i==4?-7.6f:RightInside(a)?3.36f:-3.24f,u);
            }
            return x;
        }
        void Travel(Pace a,Vector3 local,float playerSpeed,float dt){
            float s=a.s+Cloud;
            int i=a.number,stage=R164Course.Stage(s);
            if(a.portal){
                a.hold-=dt;
                if(a.hold>0||!GateClear(a))return;
                s=Arrival;a.s=s-Cloud;a.portal=false;
                PortalCount++;
            }
            stage=R164Course.Stage(s);
            var facing=Direction(a,s);
            var right=Across(a,s,facing);
            var centre=Axis(a,s);
            float lead=a.s-PlayerProgress;
            float road=R164Course.SpeedLimit(s);
            float style=Trim[i,stage];
            float slope=stage==0?0:Mathf.Clamp(facing.y,-.16f,.16f);
            // Gear-limited acceleration and anticipation of a lower speed
            // limit. Pace depends on the car and road, not the player's gap.
            float rate=road*(1+challenge*.034f)+style+
                Mathf.Sin(.0105f*s+i*2.14f)*.38f-slope*.85f;
            // The player may already be underwater while a trailing car is
            // still on the exposed bridge. Sample each lane independently.
            float risk=0;
            if(R170Weather.HasFilm&&(stage<5||stage==5&&centre.x> -4599)){
                var at=centre+right*a.lateral;
                float preview=Mathf.Min(R164Course.End(stage)-2,s+Mathf.Clamp(a.speed*.43f,4,20));
                float sampled=R170Weather.Risk(stage,at,Axis(a,preview)+right*a.lateral,a.speed);
                risk=Mathf.MoveTowards(a.weatherRisk,sampled,dt*(sampled>a.weatherRisk?3.9f:1.65f));
            }
            a.weatherRisk=risk;
            if(stage==0)rate-=.17f;
            if(stage==1)rate-=.076f;
            if(stage==5&&a.alternate&&s>14676&&s<16376)rate*=1.0131f;
            // Driver 0 protects the engine after taking the faster branch.
            // Ease off in the last tunnel and the first climbing hairpin.
            if(i==0)rate-=.78f*(Ramp(16500,16700,s)-Ramp(19100,19300,s));
            // Gentle catch-up for trailing rivals after the first portal so later regions keep active racing.
            if(lead<-85f&&stage>0)rate*=1f+Mathf.Clamp((-lead-85f)/380f,0f,.24f);
            float soon=R164Course.SpeedLimit(s+24)*(1+challenge*.034f);
            rate=Mathf.Min(rate,Mathf.Sqrt(soon*soon+480));
            if(risk>0){
                rate*=1-risk*(a.style==1?.087f:a.style==2?.094f:.105f);
                float look=Mathf.Clamp(a.speed*(1.05f+.52f*risk),16,64);
                float corner=R164Course.SpeedLimit(s+look)*(1+.034f*challenge)*(1-.13f*risk);
                rate=Mathf.Min(rate,Mathf.Sqrt(corner*corner+look*(14-4.7f*risk)));
            }
            float line=TrackLine(a,s);
            float contactSide=Vector3.Dot(centre+right*a.lateral-driver.transform.position,right);
            float aim=line;
            a.rest=Mathf.Max(0,a.rest-dt);a.battle=Mathf.Max(0,a.battle-dt);
            a.yieldTime=Mathf.Max(0,a.yieldTime-dt);a.action=0;
            bool near=Mathf.Abs(lead)<34&&Mathf.Abs(contactSide)<11;
            bool occupied=false;
            for(int j=0;j<field;j++){
                var other=cars[j];
                if(j==i||other.portal)continue;
                float d=other.s-a.s;
                Follow(a,other,s,stage,d,ref rate,ref occupied);
                // A radius of only ten metres in the city makes two
                // longitudinally staggered cars on the inside converge.
                if(stage==0&&i==2&&j==1&&d>0&&d<26&&s>40&&s<1170)
                    rate=Mathf.Min(rate,Mathf.Max(0,other.speed+(d-18.8f)*1.15f));
                if(Mathf.Abs(d)>18)continue;
                float across=a.lateral-other.lateral;
                if(Mathf.Abs(across)<3.05f&&Mathf.Abs(d)<9&&!RunningPair(a,other,s)){
                    aim=across>0?Mathf.Max(aim,other.lateral+3.12f):Mathf.Min(aim,other.lateral-3.12f);
                }
                if(d>0&&Mathf.Abs(across)<2.95f&&!RunningPair(a,other,s)&&
                   !(s>1400&&d<6.7f&&Mathf.Abs(across)>a.model.HalfWidth+other.model.HalfWidth+.15f&&
                     Mathf.Abs(Strip(i)-Strip(j))>2.8f)){
                    occupied=true;
                    rate=Mathf.Min(rate,Mathf.Max(0,other.speed+(d-7)*1.2f));
                }
            }
            // Commit only to an unobstructed corridor. No boosts to erase
            // a large deficit and no waiting for a slower or stopped player.
            if(near&&a.rest<=0&&!occupied&&i!=4&&lead< -4&&lead> -20&&
                Mathf.Abs(contactSide)>3.28f&&playerSpeed>12&&
                playerSpeed<rate+1.4f&&s<Cloud+2100&&stage!=0){
                if(risk>.52f&&Mathf.Abs(contactSide)<3.28f+risk*.91f){
                    a.rest=1.1f;R170Weather.AiYields++;
                }else{
                    a.battle=a.style==1?3.4f:2.9f;
                    a.rest=13+i*2;a.passing=true;AttackCount++;
                }
            }
            if(a.battle>0){
                rate+=(a.style==1?2.9f:a.style==2?2.35f:1.85f)*(1-.53f*risk);
                a.action=1;
            }
            if(a.passing&&(lead>3.4f||lead< -29||a.rest<=0)){
                if(lead>3.4f){OvertakeCount++;CoursePasses++;}
                a.passing=false;
            }
            if(near&&Mathf.Abs(lead)<21&&Mathf.Abs(contactSide)<4.5f){
                float dir=contactSide>=0?1:-1;
                float space=ComfortProtected?3.8f:Level==0?3.94f:Level==2?3.20f:3.4f;
                space+=.32f*risk;
                float reserve=dir*(space-Mathf.Abs(contactSide));
                if(Mathf.Abs(contactSide)<space){
                    aim=dir>0?Mathf.Max(aim,a.lateral+reserve):Mathf.Min(aim,a.lateral+reserve);
                    if(Mathf.Abs(lead)<10)GiveSpace(a);
                }
                // When a parallel run has already been accepted, do not
                // accelerate away before the two mirror lines have met.
                if(Mathf.Abs(contactSide)<2.76f&&!SideBySide(a,s,lead,contactSide,playerSpeed)&&
                    !Contested(a,s,lead+a.speed*dt,contactSide,playerSpeed)){
                    float margin=risk*Mathf.Min(9,a.speed*.24f);
                    if(lead<0&&-lead<9+margin+Mathf.Pow(Mathf.Max(0,a.speed-playerSpeed),2)*(.034f+.015f*risk))
                        rate=Mathf.Min(rate,Mathf.Max(0,playerSpeed+(-lead-8-margin)*1.2f));
                    if(lead>=0&&lead<8)rate=Mathf.Max(rate,playerSpeed+1.5f);
                }
            }
            float shiftRate=near?2.45f:1.42f;
            if(dt>0)Duel(a,s,stage,lead,contactSide,playerSpeed,dt,ref rate,ref aim,ref shiftRate);
            // The bank and the driver's lateral displacement change quickly
            // at the reef fork and again at the sweeping exit. Do not let
            // the inside runner yield into the outside runner's corridor.
            // Keep the same centre-line acceleration and lateral speed limit.
            if(field>=5&&stage==5&&(i==0||i==3||i==5)){
                float fan=Ramp(14380,14500,s)-Ramp(17895,18035,s);
                if(i==0||i==5)aim=Mathf.Min(aim,Mathf.Lerp(7.94f,5.00f,fan));
                else aim=Mathf.Max(aim,Mathf.Lerp(5.50f,7.82f,fan));
            }
            if(dt>0){
                Tactics(a,s,lead,contactSide,playerSpeed,occupied,dt,ref rate,ref aim,ref shiftRate);
                RecoverTraction(a,dt);
                AdjustTraffic(a,s,lead,contactSide,playerSpeed,dt,ref aim,ref rate,ref shiftRate);
                ReserveCorners(a,s,dt,ref aim,ref shiftRate);
                ReserveLines(a,s,ref aim,ref rate);
            }
            float room=stage==2?7.28f:7.94f;
            // Use a small strip of the bridge shoulder when a flank is
            // already under load. Reserve projected corners as the pair
            // changes heading; keep a rear approach on its own axis.
            if(near&&s>10920&&s<12970&&Mathf.Abs(lead+a.speed*dt)<3.65f&&
               Mathf.Abs(contactSide)>1.55f&&Mathf.Abs(contactSide)<SideGap(a)+.37f){
                float dir=Mathf.Sign(contactSide);
                float yawReserve=Mathf.Abs(Vector3.Dot(driver.transform.forward,right))*PlayerHalfLength+
                                 Mathf.Abs(a.curveYaw+a.slip)*a.model.HalfLength;
                float clearance=SideGap(a)+.027f+Mathf.Min(.19f,yawReserve);
                if(a.skidTime>0)clearance=Mathf.Max(clearance,SideGap(a)+.124f);
                float needed=clearance-Mathf.Abs(contactSide);
                if(needed>0){
                    if(i==1||i==3||i==4)room+=.48f;
                    float bound=a.lateral+dir*needed;
                    aim=dir>0?Mathf.Max(aim,bound):Mathf.Min(aim,bound);
                    shiftRate=Mathf.Max(shiftRate,3.85f);
                    ReserveLines(a,s,ref aim,ref rate);
                }
            }
            room=Mathf.Max(room,Mathf.Abs(a.lateral)-dt*2.6f);
            aim=Mathf.Clamp(aim,-room,room);
            float oldX=a.lateral;
            a.lateral=Mathf.MoveTowards(a.lateral,aim,dt*Mathf.Min(shiftRate,.165f*a.speed));
            float old=a.speed;
            float acceleration=i==0?6.05f:i==1?6.55f:i==2?6.3f:i==3?5.95f:i==5?5.86f:i==6?6.62f:6.12f;
            acceleration=Reapply(a,s,rate,dt,acceleration);
            a.speed=Mathf.MoveTowards(old,rate,dt*(rate<old?11-2.2f*risk:acceleration*(1-.14f*risk)));
            float ds=a.speed*dt;
            if(dt>0)AdvanceSafely(a,s,facing,right,centre,dt,oldX,ref ds);
            float next=s+ds;
            if(s<Gate&&next>=Gate){
                a.portal=true;a.hold=.25f;a.s=Gate-Cloud;a.speed=Mathf.Max(20f,a.speed*.82f);
                return;
            }
            if(s<DeepGate&&next>=DeepGate){next+=Cloud+96-DeepGate;PortalCount++;}
            a.s=next-Cloud;
            var f=Direction(a,next);var x=Across(a,next,f);
            var up=Vector3.Cross(f,x).normalized;
            var pos=Axis(a,next)+x*a.lateral;
            // The last part of the approach blends into the original R06
            // mesh spline. Both systems refer to the same vehicle instances.
            if(next>Cloud+2020){
                float blend=Ramp(Cloud+2020,Cloud+2360,next);
                pos=Vector3.Lerp(pos,frame.TransformPoint(Route(a,a.s)),blend);
                f=Vector3.Lerp(f,frame.TransformDirection(Route(a,a.s+2)-Route(a,a.s-2)).normalized,blend);
                up=Vector3.Lerp(up,frame.up,blend);
            }
            float angle=Mathf.Clamp((a.lateral-oldX)/Mathf.Max(.12f,ds),-.12f,.12f);
            a.curveYaw=Mathf.MoveTowards(a.curveYaw,angle,dt*.55f);
            var yaw=Quaternion.LookRotation(f+x*(a.curveYaw+a.slip),up);
            a.root.SetPositionAndRotation(pos,yaw);
            a.p=frame.InverseTransformPoint(pos);
            if(dt>0)ResolveDuel(a,next,x,f,playerSpeed,dt);
            float step=ds;
            if(next<1220&&dt>0){
                float turn=Vector3.SignedAngle(facing,f,up)*Mathf.Deg2Rad;
                step=Mathf.Clamp(ds-turn*a.lateral,ds*.4f,ds*1.6f);
            }
            a.spin=Mathf.Repeat(a.spin+step/a.model.Radius,2*Mathf.PI);
            a.brake=Mathf.MoveTowards(a.brake,a.speed<old-.015f?1:0,dt*6);
            float sq=(a.p-local).sqrMagnitude;
            if(sq<330*330){
                float steer=Vector3.SignedAngle(f,Direction(a,next+5),up)*.5f*Mathf.Deg2Rad;
                a.model.Pose(a.spin,steer+a.curveYaw*.55f-a.slip*.7f,a.brake,0,sq);
                a.contact.enabled=sq<(i<3?125*125:36*36);
            }
        }
    }
}
