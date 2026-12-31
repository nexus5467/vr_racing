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
        // NEW RC1. One pace per tier for cruise, braking preview and the final
        // island. Driver style, slipstream, weather and landing limits still apply.
        static float RoadFactor203(int tier)=>tier<0?.948f:tier>0?1.023f:1f;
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

        // NEW R14.43. A deliberate corner slide is independent of the
        // collision kick. The route still owns longitudinal progress, and
        // the same chassis transform feeds the pose, cameras and pair SAT.
        struct CornerSlide {
            public int direction,sample;
            public float yaw,curve,age,rest,drive;
            public bool shown;
        }
        public int DriftEntries {get;private set;}
        public int DriftExits {get;private set;}
        public int DriftDrivers {get;private set;}
        public int DriftStageMask {get;private set;}
        public float DriftPeak {get;private set;}
        public float DriftDegrees(int i)=>i>=0&&i<Count?cars[i].corner.yaw*Mathf.Rad2Deg:0;
        public float DriftAmount(int i)=>i>=0&&i<Count?
            Ramp(.028f,.23f,Mathf.Abs(cars[i].corner.yaw))*(.68f+.32f*cars[i].corner.drive):0;
        public Vector3 RearPatch(int i,int side){
            if(i<0||i>=Count)return Vector3.zero;
            var a=cars[i];
            if(!a.model||!a.root)return Vector3.zero;
            var axle=a.model.RearAxle;
            return a.root.TransformPoint(new Vector3(side<0?-axle.x:axle.x,0,axle.y));
        }

        // Two eight-metre chords centered a fraction of a second ahead.
        // Cache by distance, not by frame: seven racers also share this
        // path at high refresh rates. Never sample across a portal.
        static float CornerBend(Pace a,float s){
            int cell=(int)((s+Mathf.Min(a.speed*.22f,6f))*.5f);
            ref var c=ref a.corner;
            if(cell!=c.sample){
                c.sample=cell;
                float at=cell*2f;
                Vector3 center=Axis(a,at);
                Vector3 incoming=center-Axis(a,at-8);
                Vector3 outgoing=Axis(a,at+8)-center;
                float turn=incoming.z*outgoing.x-incoming.x*outgoing.z;
                float along=incoming.x*outgoing.x+incoming.z*outgoing.z;
                c.curve=along>0?Mathf.Atan2(turn,along)*.125f:0;
            }
            return c.curve;
        }

        // The longitudinal gap can close before the next steering change.
        // Reserve each neighbour's yawed silhouette and lateral motion.
        static float SweepRoom(Pace a,float dx,float gap,float dv,float width,float reach,float pad){
            float after=gap+dv*.50f;
            float closest=gap*after>0?Mathf.Min(Mathf.Abs(gap),Mathf.Abs(after)):0;
            if(closest>=reach+4)return 5;
            float opening=Mathf.Max(0,Mathf.Abs(dx)-a.model.HalfWidth-width-pad);
            return Mathf.Lerp(opening,5,Ramp(reach,reach+4,closest));
        }
        float DriftClearance(Pace a,float s,float side,float playerSpeed,Vector3 right,float dt,bool comfort){
            float wall=s<1224?9.45f:s<R164Course.End(1)?9.30f:8.76f;
            float extra=wall-Mathf.Abs(a.lateral)-a.model.HalfWidth-.31f;
            float lead=a.s-PlayerProgress;
            if(Mathf.Abs(lead)<41){
                float travel=Vector3.Dot(body.velocity,right);
                float skew=Mathf.Abs(Vector3.Dot(driver.transform.forward,right));
                float lateral=SideGap(a)-a.model.HalfWidth+skew*PlayerHalfLength;
                float length=PlayerHalfLength+a.model.HalfLength+2.6f;
                float pad=(comfort?1.05f:.59f)+Mathf.Min(1.6f,Mathf.Abs(travel)*.27f);
                float free=SweepRoom(a,side,lead+a.speed*dt,a.speed-playerSpeed,lateral,length,pad);
                extra=Mathf.Min(extra,free);
            }
            for(int j=0;j<field&&extra>0;j++){
                var b=cars[j];
                if(a==b||b.portal||b.air)continue;
                float gap=b.s-a.s;
                if(Mathf.Abs(gap)>36)continue;
                // Earlier slots have already advanced this simulation step.
                if(j<a.number)gap-=b.speed*dt;
                float width=b.model.HalfWidth+b.model.HalfLength*
                    (Mathf.Abs(b.curveYaw)+Mathf.Abs(b.slip)+Mathf.Abs(b.corner.yaw));
                float reach=a.model.HalfLength+b.model.HalfLength+2.15f;
                float free=SweepRoom(a,a.lateral-b.lateral,gap,b.speed-a.speed,width,reach,
                                     (comfort?.76f:.43f)+Mathf.Min(.62f,Mathf.Abs(b.curveYaw)*b.speed*.35f));
                // Split unused space with a neighbour who might also turn in.
                extra=Mathf.Min(extra,free*.67f);
            }
            return Mathf.Max(0,extra/a.model.HalfLength-Mathf.Abs(a.curveYaw)-.025f);
        }

        void CornerAttack(Pace a,float s,int stage,float side,float playerSpeed,Vector3 right,
                          bool occupied,float dt,ref float rate,ref float aim){
            ref var c=ref a.corner;
            c.rest=Mathf.Max(0,c.rest-dt);
            // No manoeuvre on the grid, around gates, on the bridge, in
            // the forked tunnel, during flight, or while recovering a hit.
            bool clear=stage<=2&&s>R164Course.Start(stage)+(stage==0?39:stage==1?165:60)&&
                       s<R164Course.End(stage)-74;
            if(!clear||a.portal||a.air||a.impactLock>0||a.skidTime>0){
                if(c.shown)DriftExits++;
                c=default;return;
            }
            if(c.direction==0&&c.yaw==0&&(c.rest>0||a.speed<10f||s>R164Course.End(stage)-94))return;
            float bend=CornerBend(a,s);
            // Offset lanes at the inside of a city hairpin travel less
            // distance than the centre-line station speed would suggest.
            float load=a.speed*a.speed*Mathf.Abs(bend)*Mathf.Clamp(1-bend*a.lateral,.60f,1.38f);
            float risk=a.weatherRisk;
            float threshold=(a.style==0?9.2f:a.style==1?6.15f:6.95f)+
                            (a.number==5?-.92f:a.number==6?-.46f:0)+risk*.72f-challenge*.32f;
            // On a tightening climb use a short, low-angle rotation
            // when there is a real exit to contest on the dry surface.
            bool climb=stage==1&&!driftComfort&&!ComfortProtected&&Level>0&&risk<.20f&&
                       a.style!=0&&a.speed>27&&load>4.8f&&craft[a.number].attack<=0;
            if(climb){
                for(int j=0;j<field;j++){
                    var b=cars[j];
                    float gap=craft[j].station-a.s,span=Mathf.Abs(a.lateral-b.lateral);
                    if(gap<2.65f||gap>8||span<3.2f||span>11.05f||b.speed>a.speed+.32f||
                       b.portal||b.air||b.impactLock>0||b.tow.state!=0||
                       a.rank>=4&&IsLeader(a,b)||ExitClaimed(j)||!FreshCorner(a,j,s))continue;
                    threshold=Mathf.Min(threshold,5.08f);break;
                }
            }
            if(c.direction==0&&c.yaw==0&&load<threshold)return;
            bool comfort=driftComfort;
            bool safe=!occupied&&a.battle<=0&&a.shield<=0&&a.scuff<=0&&
                       a.tow.state==0&&a.speed>9&&risk<(a.style==0?.54f:.87f)&&
                       (!comfort||Mathf.Abs(a.s-PlayerProgress)>17);
            if(!safe&&c.direction==0&&c.yaw==0){c.rest=.14f;return;}
            float room=DriftClearance(a,s,side,playerSpeed,right,dt,comfort);
            if(room<=.092f&&c.direction==0&&c.yaw==0){c.rest=.12f;return;}
            if(c.direction==0&&c.yaw==0){
                c.direction=bend<0?-1:1;
                c.age=0;c.drive=0;
            }
            float wanted=0;
            if(c.direction!=0){
                c.age+=dt;
                float time=a.number==5?1.55f:a.style==1?1.30f:1.08f;
                if(!safe||room<.055f||c.age>time||bend*c.direction<=0||load<threshold*.63f||
                    s>R164Course.End(stage)-94){
                    c.direction=0;
                    c.rest=(a.style==0?7.3f:a.style==1?3.35f:4.55f)+risk*2.4f;
                }else{
                    float push=Ramp(.01f,.38f,c.age)*(1-Ramp(time-.34f,time,c.age));
                    c.drive=Mathf.MoveTowards(c.drive,push,dt*4.8f);
                    float angle=a.number==5?.345f:a.number==6?.277f:a.model.Slot==5?.194f:
                                a.model.Slot==1?.256f:.235f;
                    float limit=angle*(comfort?.46f:1)*(1-.54f*risk)*(1+.075f*challenge);
                    if(stage==1&&!comfort)limit=Mathf.Min(limit,.152f);
                    float force=.52f+.48f*Ramp(threshold*.84f,threshold+3.3f,load);
                    wanted=c.direction*limit*force*(.48f+.52f*c.drive);
                }
            }else c.drive=Mathf.MoveTowards(c.drive,0,dt*3.4f);
            float response=wanted==0?(safe?1.04f:1.62f):a.number==5?.96f:.78f;
            c.yaw=Mathf.Clamp(Mathf.MoveTowards(c.yaw,wanted,dt*response),-room,room);
            float amount=Mathf.Abs(c.yaw);
            if(!c.shown&&amount>=.035f){
                c.shown=true;DriftEntries++;
                DriftDrivers|=1<<a.number;DriftStageMask|=1<<stage;
            }
            if(amount==0){
                if(c.shown){c.shown=false;DriftExits++;}
                return;
            }
            DriftPeak=Mathf.Max(DriftPeak,amount*Mathf.Rad2Deg);
            // A small loss of road speed during the lift followed by power
            // pickup. Traffic braking and lane reservations still win.
            float weight=Ramp(.01f,.24f,amount);
            rate=Mathf.Max(0,rate-weight*(.40f-.29f*c.drive));
            if(safe&&room>.19f&&Mathf.Abs(aim-a.lateral)<.32f)
                aim-=c.yaw*Mathf.Min(.62f,room)*(1-.58f*c.drive);
        }
        bool driftComfort;

        // NEW R14.44. Measure progress along the road, so a drift or a
        // spin cannot be mistaken for a faster driver. Do not train on the
        // launch, a stationary player, pause, a gate jump or a reset.
        float roadPace=1;
        public float MeasuredPace=>roadPace;
        void ObservePace(float station,float previous,float dt){
            if(!R164Course.ValidRun||R164Course.Relocated||station<38||station>=17450||
                (station>1160&&station<1345)||dt<=0||station<=previous)return;
            float reference=R164Course.SpeedLimit(station);
            float sample=(station-previous)/dt;
            if(reference<5||sample<reference*.54f||sample>reference*1.55f)return;
            // Recover the steady pace after the slow first city corners.
            float factor=station<Gate?.36f:.57f;
            roadPace=Mathf.Lerp(roadPace,Mathf.Clamp(sample/reference,.81f,1.115f),dt*factor);
        }

        // 12 and 34 cover the two approach corridors. Each can use a
        // wider throttle window on a clear straight. Number 57 can conserve
        // tyres when far ahead. Everyone else runs the original schedule.
        // Longitudinal braking, traffic, contact and acceleration still apply.
        float ApproachPace(Pace a,float s,float road,float lead,int stage,float risk,float rate){
            if(a.number>2||stage>5||s>=17450||!R164Course.ValidRun||s<35||
                a.impactLock>0||a.skidTime>0||a.portal||a.air)return rate;
            float bias=challenge;
            float fade=1-Ramp(17000,17450,s);
            if(a.number==2){
                // Keep a genuine race lead: moderate the next cruise target,
                // never wait for a stopped driver or cut into a braking zone.
                float reserve=25+9*bias;
                if(lead<reserve||roadPace>1.02f)return rate;
                float lift=Ramp(reserve,reserve+34,lead)*(1-Ramp(.94f,1.02f,roadPace));
                float economy=road*Mathf.Max(.773f,roadPace-.052f+.012f*bias);
                return Mathf.Lerp(rate,Mathf.Min(rate,economy),lift*fade);
            }
            // A staggered cruise allows the gap to breathe on a constant-radius
            // road. It grants no position change or pass priority.
            float rhythm=stage<1?0:(driftComfort?.62f:1f)*(Mathf.Sin(s*.0098f+a.number*1.87f)+
                .42f*Mathf.Sin(s*.0162f+a.number));
            float wanted=21+8*bias+5.6f*Mathf.Sin(s*.0079f)+4.5f*rhythm;
            // A fast lead car can use a smaller throttle opening well
            // before the fork. Neither entry nor exit changes the lane.
            // Fade the adjustment out before the final rift and sprint.
            // Dry runners can arrive at the fork hundreds of metres early.
            // Start conserving in clear mountain sectors. Leave other racers
            // free to pass and never coast below a plausible cruising pace.
            float reserveLead=30f+4f*bias+5f*Mathf.Sin(s*.0058f+a.number*2.14f)+6.1f*rhythm;
            if(stage>=1&&lead>reserveLead&&a.battle<=0&&a.shield<=0){
                float save=Ramp(reserveLead,reserveLead+22,lead)*Ramp(1370,1600,s);
                float margin=.026f+.077f*Ramp(67f,168f,lead);
                float cruise=road*Mathf.Clamp(roadPace-margin,.765f,1.09f);
                return Mathf.Lerp(rate,Mathf.Min(rate,cruise),save*fade);
            }
            // The original right-side racer only uses the larger throttle
            // window if falling behind. Preserve its existing bridge duels.
            float press=-18+6*rhythm;
            if(a.number==0&&stage<5&&lead>press)return rate;
            if(a.number==0&&stage==5)wanted=27+4*bias+6*Mathf.Sin(.0068f*s)+4*rhythm;
            if(lead>wanted+19||a.battle>0||a.shield>0||a.scuff>0||(stage==0&&s>1198)||(s>Gate&&s<Arrival+4))return rate;
            float opportunity=a.number==0&&stage<5?1-Ramp(press-21,press,lead):1-Ramp(wanted,wanted+19,lead);
            float bend=Mathf.Abs(CornerBend(a,s));
            float ceiling;
            if(stage==0){
                // Retain the original wet limit on tight, low-radius bends.
                float load=road*road*bend;
                float straight=1-Ramp(4.9f,9f,load);
                float reach=road*(1.159f+.016f*bias-.078f*risk);
                if(load>6.9f)reach=Mathf.Min(reach,road*(1-.035f*risk));
                ceiling=Mathf.Lerp(rate,reach,straight);
            }else{
                // Speed on the climb is a design cruise, not a racing line
                // speed limit. Bound lateral acceleration and wet grip too.
                float lateral=Mathf.Sqrt((8.6f-1.54f*risk)/Mathf.Max(.0001f,bend*(1+bend*Mathf.Abs(a.lateral))));
                ceiling=Mathf.Min(road*(1.154f+.013f*bias-.052f*risk),lateral);
            }
            float demandSpeed=road*roadPace+Mathf.Clamp((wanted-lead)*.105f,0,5.6f);
            float higher=Mathf.Max(rate,Mathf.Min(demandSpeed,ceiling));
            return Mathf.Lerp(rate,higher,opportunity*fade);
        }

        // NEW R14.47. Shape the approach while the two groups are still on the same
        // road. The rear guard conserves tyres before an empty crest rather than
        // trying to repair a 100 m gap after both cars have already crossed.
        float CrestPace(Pace a,float s,float lead,float road,float rate,float risk,int stage){
            if(stage>1||s<175||s>5100||!R164Course.ValidRun||R164Course.Relocated||
                a.impactLock>0||a.skidTime>0||a.scuff>0||a.air||a.portal)return rate;
            if(a.number==(field==7?6:2)&&s>740&&lead>14&&roadPace<.975f){
                float save=Ramp(740,980,s)*(1-Ramp(3500,5100,s))*
                    Ramp(14,39,lead)*(1-Ramp(.925f,.975f,roadPace));
                // Keep a free-running minimum even if the player comes to a halt.
                float economy=road*Mathf.Clamp(roadPace-.054f,.755f,.944f);
                return Mathf.Lerp(rate,Mathf.Min(rate,economy),save);
            }
            if(a.number!=1||a.battle>0||a.shield>0||a.tow.state!=0||lead>12||s>2570)return rate;
            float urge=Ramp(175,360,s)*(1-Ramp(2050,2570,s))*(1-Ramp(-12,12,lead));
            if(urge<=0)return rate;
            // Preserve wet grip and check the actual next apex, not just the
            // road limit on the fast strip beyond it. Don't sample through a rift.
            float bend=s>1200&&s<Arrival?0:Mathf.Abs(CornerBend(a,s));
            float lat=Mathf.Sqrt((9.56f-1.65f*risk)/Mathf.Max(.001f,bend*(1+bend*Mathf.Abs(a.lateral))));
            float dist=Mathf.Clamp(a.speed*.64f,9,22);
            float next=R164Course.SpeedLimit(stage==0?Mathf.Min(Gate,s+dist):s+dist);
            float brake=Mathf.Sqrt(next*next+(15-4*risk)*dist);
            float reach=stage==0?road*(1.163f-.066f*risk):road*(1.164f-.075f*risk);
            float cap=Mathf.Min(lat,Mathf.Min(reach,brake));
            return Mathf.Lerp(rate,Mathf.Max(rate,cap),urge);
        }

        // NEW R14.48. Rain makes the easy city schedule lose time at
        // each throttle reapplication. On a free strip use the actual lane
        // radius, including its sign. Keep the wet brake preview downstream.
        public float CityPushSeconds {get;private set;}
        public float CityExitLead {get;private set;}
        public int DriftAlongside {get;private set;}
        public int DriftTimeouts {get;private set;}
        public int BendAborts {get;private set;}
        public int ImpactReturns {get;private set;}
        float SmallFieldPace(Pace a,float s,float lead,float road,float rate,float cap,float risk,float dt){
            if(field!=3||challenge>=0||s<70||s>4500||dt<=0||driftComfort||ComfortProtected||
               !R164Course.ValidRun||R164Course.Relocated||a.impactLock>0||a.skidTime>0||
               a.battle>0||a.shield>0||a.scuff>0||a.tow.state!=0||a.yieldTime>0||
               craft[a.number].recover>0||a.portal||a.air)return rate;
            bool city=s<Gate;
            if(city&&(a.number!=1||s>1200)||!city&&s<Arrival+8)return rate;
            // Once the field has stretched out, let a distant trailing car
            // run a steady climb. Do not dictate the order or a finish gap.
            float reach=a.number==1?1-Ramp(1,24,lead):1-Ramp(-98,-38,lead);
            float urge=reach*Ramp(70,220,s)*(1-Ramp(3600,4500,s))*Ramp(.15f,.74f,risk);
            if(urge<=0)return rate;
            float k=CornerBend(a,s);
            float curve=Mathf.Abs(k)*Mathf.Clamp(1-k*a.lateral,.67f,1.38f);
            float grip=Mathf.Sqrt((10.40f-1.75f*risk)/Mathf.Max(.001f,curve));
            float cruise=road*(city?1.060f-.061f*risk:a.number==1?1.174f-.058f*risk:1.065f-.057f*risk);
            float target=Mathf.Min(cap,Mathf.Min(grip,cruise));
            if(target<=rate)return rate;
            if(city)CityPushSeconds+=dt;
            return Mathf.Lerp(rate,target,urge);
        }

        // NEW R14.45. Keep overtakes, mistakes and gate carry separate
        // from contact slides. All distances are along integrated progress.
        struct Racecraft {
            public int rival,chaseTarget;
            public bool closed,retry,driven;
            public float pursuit,startGap,spent;
            public float attack,recover,carry;
            public bool defending,drifting;
            public bool bend,paired,covered,impact;
            public int threat;
            public float guard,cover,line,pause,station;
            public bool assessedExit,loser,powered,following,guarding;
            public float waitClear,linkUntil,defendAfter,coast,release;
            public int previousOpponent;
            public bool released193,relay193;
            public bool counter;
            public int original,section;
            public float rememberUntil;
            public bool sawGap;
        }
        readonly Racecraft[] craft=new Racecraft[7];
        public int DriftChallenges {get;private set;}
        public int DriftPasses {get;private set;}
        public int DriftDefenses {get;private set;}
        public int ChaseReturns {get;private set;}
        public int GateCarries {get;private set;}
        public float LastGateSpeed {get;private set;}
        public float ChasePhase(int i)=>i>=0&&i<Count?craft[i].recover:0;

        bool ArrivalClear(Pace a){
            for(int j=0;j<field;j++){
                var b=cars[j];
                if(a==b||b.portal||b.s+Cloud<Arrival||b.s+Cloud>Arrival+12)continue;
                if(Mathf.Abs(b.lateral-a.lateral)<a.model.HalfWidth+b.model.HalfWidth+.63f)return false;
            }
            if(Mathf.Abs(R164Course.PlayerMetres-Arrival)<14){
                var offset=driver.transform.position-Axis(a,Arrival);
                var right=Across(a,Arrival,Direction(a,Arrival));
                if(Mathf.Abs(Vector3.Dot(offset,right)-a.lateral)<SideGap(a)+1.10f)return false;
            }
            return true;
        }

        // NEW R14.46. An attack has to finish on the same piece of road.
        // Carry the exit line for a few seconds but leave every ordinary
        // following, braking, avoidance and contact constraint downstream.
        public int DriftExitsDriven {get;private set;}
        public int DriftAborts {get;private set;}
        public int ChaseGains {get;private set;}
        public int ChaseStarts {get;private set;}
        public int ChaseStops {get;private set;}
        public int ChaseDrives {get;private set;}
        public int LostLeadStarts {get;private set;}
        public int LostLeadGains {get;private set;}
        public int ExitReleases193 {get;private set;}
        public int RelayHolds193 {get;private set;}
        public int LinkedChallenges {get;private set;}
        public int ImpactStops {get;private set;}
        public int MissedChaseDrives {get;private set;}
        public int PairHolds {get;private set;}
        public int RecoveryLifts {get;private set;}
        public float PeakChaseGain {get;private set;}
        public int DriftOpponent(int i)=>i>=0&&i<Count&&craft[i].attack>0?craft[i].rival:-2;

        // NEW R14.51. Look for two clear outside strips around the player.
        // Evaluate once per pack step, never open a shared contact/shove plan.
        // A wait is one continuous delayed opening, not one physics tick.
        // ExitReads counts committed player re-attacks after unloading in town.
        public int PincerWaits {get;private set;}
        public int ExitReads {get;private set;}
        public int PincerStarts {get;private set;}
        public int PincerOverlaps {get;private set;}
        public int PincerBreaks {get;private set;}
        public int RepassStarts {get;private set;}
        public int MissRepassWins {get;private set;}
        public int MissRepassStarts {get;private set;}
        public int RepassWins {get;private set;}
        int wingL=-1,wingR=-1;
        float pairClock,pairRest;
        bool met,waiting;
        // Each driver budgets only part of its available acceleration for the approach.
        static float Pickup(Pace a)=>(a.style==1?1.94f:a.style==2?1.73f:1.49f)*(1-a.weatherRisk);
        float WingETA(int i,float speed){
            float behind=PlayerProgress-craft[i].station;
            if(behind<=3.35f)return 0;
            var a=cars[i];
            float closing=a.speed-speed+Pickup(a)*.71f;
            return closing<=.04f?10:(behind-3.35f)/closing;
        }
        bool SameWindow(int l,int r,float speed,float s){
            float lt=WingETA(l,speed),rt=WingETA(r,speed);
            float arrive=Mathf.Max(lt,rt);
            if(arrive>3.1f||arrive>.3f&&speed<14.5f)return false;
            if(arrive<.15f)return true;
            // If the front runner would have cleared before its teammate arrives,
            // wait for another opening. Neither driver brakes for the formation.
            int early=lt<rt?l:r;
            float first=craft[early].station-PlayerProgress+(cars[early].speed-speed)*arrive;
            if(first>2.75f||first< -7.4f)return false;
            float distance=Mathf.Clamp(speed*arrive,7f,54f);
            float before=R164Course.SpeedLimit(s+.5f*distance);
            float after=R164Course.SpeedLimit(s+distance);
            return Mathf.Min(before,after)>Mathf.Max(11f,speed*.74f);
        }
        bool FreeWing(int id,float s,float px,float v,bool open){
            if(id<0||id>=field)return false;
            var a=cars[id];
            ref var m=ref craft[id];
            float lead=m.station-PlayerProgress;
            if(a.air||a.portal||a.skidTime>0||a.impactLock>0||a.scuff>0||
               m.attack>0||m.retry||m.pursuit>0||m.recover>0||m.defending||m.cover>0||m.impact||a.tow.state!=0||
               a.tow.cover>0||a.shield>0||a.yieldTime>0||a.weatherRisk>=.50f||
               a.speed<11||lead< -19||lead>(open?2.4f:6.6f))return false;
            float span=Mathf.Abs(a.lateral-px);
            float yaw=(Mathf.Abs(a.curveYaw+a.slip)+Mathf.Abs(a.corner.yaw))*a.model.HalfLength;
            if(span<Mathf.Max(3.02f,SideGap(a)+yaw+.59f)||span>7.8f)return false;
            if(open&&(a.speed<v-1.7f||lead+(a.speed-v+1.85f)*3.5f< -3.4f))return false;
            return Corridor(a,-2,a.lateral,lead,a.lateral-px,v,.56f);
        }
        void ScanWings(float speed,float dt){
            if(dt<=0)return;
            pairRest=Mathf.Max(0,pairRest-dt);
            if(pairClock<=0&&pairRest>0)return;
            float s=PlayerProgress+Cloud;
            bool section=(s>128&&s<1100)||(s>1600&&s<9480)||(s>10950&&s<12860);
            bool safe=section&&Level==2&&field>=5&&!driftComfort&&!ComfortProtected&&
                      R164Course.ValidRun&&!R164Course.Relocated&&speed>11;
            float x=0;
            if(safe){
                var right=R164Course.Right(s);
                x=Vector3.Dot(body.position-R164Course.Point(s),right);
                safe=Mathf.Abs(Vector3.Dot(body.velocity,right))<2.15f&&Mathf.Abs(x)<2.25f;
            }
            if(pairClock>0){
                bool overlap=safe&&FreeWing(wingL,s,x,speed,false)&&FreeWing(wingR,s,x,speed,false)&&
                             cars[wingL].lateral<x&&cars[wingR].lateral>x;
                if(overlap&&!met&&Mathf.Abs(craft[wingL].station-PlayerProgress)<3.65f&&
                   Mathf.Abs(craft[wingR].station-PlayerProgress)<3.65f){
                    met=true;PincerOverlaps++;
                }
                pairClock=Mathf.Max(0,pairClock-dt);
                if(overlap&&pairClock>0)return;
                if(!overlap&&pairClock>0&&!met)PincerBreaks++;
                wingL=wingR=-1;pairClock=0;pairRest=7.5f;return;
            }
            pairRest=.21f;
            if(!safe){waiting=false;return;}
            int left=-1,rightId=-1;
            for(int i=0;i<field;i++){
                if(!FreeWing(i,s,x,speed,true))continue;
                if(cars[i].lateral<x){
                    if(left<0||craft[i].station>craft[left].station)left=i;
                }else if(rightId<0||craft[i].station>craft[rightId].station)rightId=i;
            }
            if(left<0||rightId<0||Mathf.Abs(craft[left].station-craft[rightId].station)>9||
               Mathf.Min(craft[left].station,craft[rightId].station)>PlayerProgress-2.8f){waiting=false;return;}
            if(!SameWindow(left,rightId,speed,s)){
                if(!waiting)PincerWaits++;
                waiting=true;return;
            }
            waiting=false;
            wingL=left;wingR=rightId;met=false;pairClock=3.75f;PincerStarts++;
        }
        void HoldWings(Pace a,float side,float lead,float road,float cap,bool occupied,
                       float baseRequest,ref float rate,ref float aim){
            if(pairClock<=0||a.number!=wingL&&a.number!=wingR||occupied||driftComfort||ComfortProtected||
               a.skidTime>0||a.impactLock>0||a.weatherRisk>=.5f||a.tow.state!=0||a.shield>0)return;
            float dir=a.number==wingL?-1:1;
            if(dir*side<3.0f)return;
            // Stop closing sideways when the player is between both cars.
            aim=dir<0?Mathf.Min(aim,a.lateral):Mathf.Max(aim,a.lateral);
            if(met||lead> -1.3f||rate<baseRequest-.01f||rate<a.speed-.45f||a.battle>0||
               a.corner.shown||a.yieldTime>0||a.draft>0||a.lift>0||a.scuff>0)return;
            float rise=a.style==1?.46f:a.style==2?.63f:.77f;
            float t=Ramp(0,rise,3.75f-pairClock)*Ramp(0,.48f,pairClock);
            int other=a.number==wingL?wingR:wingL;
            float ahead=craft[a.number].station-craft[other].station;
            float sync=1-.8f*Ramp(.8f,3.2f,ahead);
            float room=Pickup(a)*Ramp(1.3f,5,-lead)*t*sync;
            float limit=Mathf.Min(cap,road*1.087f);
            rate+=Mathf.Max(0,Mathf.Min(limit-rate,room));
        }

        // Remember the original opponent, including losses caused by a
        // missed pass. A new road section is required before committing.
        void CounterRun(Pace a,float s,int stage,float side,float playerSpeed,bool clear,float dt){
            ref var m=ref craft[a.number];
            if(m.rememberUntil<=0||m.counter||m.attack>0)return;
            int id=m.original;
            if(!R164Course.ValidRun||R164Course.Relocated||driftComfort||ComfortProtected||
               s>m.rememberUntil||a.portal||a.air||a.skidTime>0||a.impactLock>0||
               stage!=m.section||id>=0&&(cars[id].portal||cars[id].air||cars[id].skidTime>0||cars[id].impactLock>0)){
                m.rememberUntil=0;return;
            }
            float d=(id<0?PlayerProgress:craft[id].station)-a.s;
            if(d< -5.3f||d>36){m.rememberUntil=0;return;}
            // A missed attack can leave cars running on two completely separate
            // city strips. Remember a proper deficit before considering the exit.
            if(clear&&d>=2.8f&&d<=10.5f)m.sawGap=true;
            if(d<0)m.sawGap=false;
            bool exit=stage==0&&id<0&&!m.loser&&m.sawGap;
            if(!clear||Level==0||m.recover>0||m.retry||m.pursuit>0||m.coast>0||
               m.defending||m.cover>0||a.rest>0||a.yieldTime>0||a.lift>0||a.draft>0||
               a.speed<12||a.tow.state!=0||a.tow.cover>0||!FreshCorner(a,id,s)||ExitClaimed(id)||
               s>=R164Course.End(stage)-95||d<(exit?1.25f:2.8f)||d>10.5f||a.weatherRisk>=.48f)return;
            if(id>=0&&(craft[id].attack>0||cars[id].tow.state!=0||cars[id].scuff>0))return;
            float span=Mathf.Abs(id<0?side:a.lateral-cars[id].lateral);
            float dv=a.speed-(id<0?playerSpeed:cars[id].speed);
            if(span<3.62f||span>11||dv<-.45f||dv>6.5f||
               d+5.3f>(Mathf.Min(dv,3)+(stage==0?2.10f:3.54f))*3.9f||
               !Corridor(a,-2,a.lateral,a.s-PlayerProgress,side,playerSpeed,.84f))return;
            if(exit){
                float load=Mathf.Abs(CornerBend(a,s))*a.speed*a.speed;
                float ceiling=a.style==1?5.1f:a.style==2?4.5f:3.8f;
                if(playerSpeed<9f||span<4.45f||load>ceiling*(1-.46f*a.weatherRisk)||dv<.25f||
                   Mathf.Abs(Vector3.Dot(body.velocity,R164Course.Right(s)))>2.1f)return;
                ExitReads++;
            }
            m.rival=id;m.counter=true;m.rememberUntil=0;m.bend=m.paired=m.driven=false;
            m.attack=4.4f;m.assessedExit=true;
            a.rest=Mathf.Max(a.rest,m.attack);a.tow.lockout=Mathf.Max(a.tow.lockout,m.attack);
            ReserveExit(a,id,s);RepassStarts++;if(!m.loser)MissRepassStarts++;
        }

        float PassingLine(Pace a,float s,int stage,float side,float road,float rate,float previewCap,float playerSpeed){
            ref var m=ref craft[a.number];
            if((m.attack<=0&&m.pursuit<=0&&m.coast<=0)||stage>2||s>R164Course.End(stage)-66||
               driftComfort||ComfortProtected||R164Course.Relocated||!R164Course.ValidRun||a.impactLock>0||a.skidTime>0||
               a.scuff>0||a.weatherRisk>=.57f||a.battle>0||a.shield>0||a.yieldTime>0||
               a.speed<9||a.tow.state!=0)return rate;
            // Only subtract the exit reserve actually delivered last step.
            // A falling target or any other source of overspeed still brakes.
            if(rate<a.speed-m.spent-.40f)return rate;
            bool chase=m.pursuit>0;
            bool coast=!chase&&m.attack<=0&&m.coast>0;
            int id=chase?m.chaseTarget:m.rival;
            var b=id<0?null:cars[id];
            if(b!=null&&(b.portal||b.air||b.skidTime>0||b.impactLock>0))return rate;
            if(chase&&(a.draft>0||a.tow.cover>0||ExitClaimed(a.number)))return rate;
            float span=Mathf.Abs(id<0?side:a.lateral-b.lateral);
            // Most of the staggered city strips are 3.4 m apart. Check actual
            // swept widths, so a narrow car can still accelerate on a clear exit.
            float width=b==null?SideGap(a):a.model.HalfWidth+b.model.HalfWidth+
                b.model.HalfLength*(Mathf.Abs(b.curveYaw+b.slip)+Mathf.Abs(b.corner.yaw));
            width+=a.model.HalfLength*(Mathf.Abs(a.curveYaw+a.slip)+Mathf.Abs(a.corner.yaw));
            float use=Ramp(Mathf.Max(2.96f,width+.43f),Mathf.Max(3.42f,width+.93f),span);
            if(use<=0)return rate;
            // Only spend traction that the current bend does not need. A
            // short in-field check catches another car on the exit strip.
            float gap=(id<0?PlayerProgress:craft[id].station)-a.s;
            bool crossing=m.attack>0&&id>=0&&gap< -5.3f;
            if(coast||crossing){
                if(gap> -5.3f||gap< -18)return rate;
            }else if(gap>26||gap< -5.3f||chase&&gap<6)return rate;
            if(!Corridor(a,id,a.lateral,a.s-PlayerProgress,side,playerSpeed,.53f))return rate;
            float signed=CornerBend(a,s);
            float k=Mathf.Abs(signed);
            // On the inside the same angular speed needs less lateral
            // acceleration. Outside lines retain the full radius penalty.
            float g=k*Mathf.Clamp(1-signed*a.lateral,.67f,1.38f);
            float lateral=Mathf.Sqrt((10.45f-1.95f*a.weatherRisk)/Mathf.Max(.001f,g));
            float next=R164Course.SpeedLimit(s+15);
            float brake=Mathf.Sqrt(next*next+(14f-3f*a.weatherRisk)*15);
            float normalCap193=Mathf.Min(previewCap,Mathf.Min(lateral,Mathf.Min(brake,road*1.168f)));
            if(!chase&&!coast&&!crossing&&!m.bend&&!m.counter&&b!=null&&stage==1&&Level>0&&
               m.attack>0&&a.weatherRisk<.20f&&use>.84f&&next>=road-.15f&&rate>=road-.3f&&
               lateral>brake&&previewCap>brake){
                // Dry exit on a sustained plateau. Check the whole braking
                // sight line before using an extra four metres of clear road.
                float distal=R164Course.SpeedLimit(s+19);
                float end=R164Course.SpeedLimit(s+24);
                if(distal>=next-.1f&&end>=distal-.1f){
                    float weight=Ramp(.45f,1.30f,4.4f-m.attack)*(1-Ramp(.02f,.15f,Mathf.Abs(a.corner.yaw)));
                    // Keep the slower limit. Even over the original 15 m,
                    // this requires <= 8.87 m/s² against >10.5 available.
                    float slower=Mathf.Min(distal,next);
                    float late=Mathf.Sqrt(slower*slower+(14f-3f*a.weatherRisk)*19);
                    brake=Mathf.Lerp(brake,late,weight);
                }
            }
            float cap=Mathf.Min(previewCap,Mathf.Min(lateral,Mathf.Min(brake,road*1.168f)));
            if(cap<=rate)return rate;
            // Ease out of a completed pass without requesting any new
            // acceleration. A tighter bend, traffic or a hit cancels it.
            if(crossing||coast){
                float reserve=(crossing?m.spent:m.coast)*use;
                return Mathf.Max(rate,Mathf.Min(cap,Mathf.Min(a.speed,rate+reserve)));
            }
            float traction=(1-.50f*a.weatherRisk)*(1-.40f*Ramp(.12f,.31f,Mathf.Abs(a.corner.yaw)));
            float window=chase?Ramp(0,.5f,m.pursuit)*Ramp(0,.72f,3.3f-m.pursuit):
                Ramp(0,.24f,m.attack)*Ramp(0,.26f,4.4f-m.attack);
            float room=chase?3.08f*Ramp(6,7.6f,gap):(a.style==1?4.63f:a.style==2?4.31f:3.78f);
            // Release the reserve as steering unwinds. The brake preview,
            // swept width and load limits still take precedence.
            if(!chase&&!m.bend&&stage>=1)
                room+=.63f*(1-Ramp(.03f,.15f,Mathf.Abs(a.corner.yaw)));
            float request=rate+Mathf.Min(room*traction,cap-rate)*use*window;
            // NEW R14.53. Progressively return throttle as the rear settles.
            // The current bend limit, 15 m brake preview, traffic reservations
            // and the car's own acceleration still apply. No pursuit stacking.
            if(!chase&&!m.bend&&!m.counter&&b!=null&&stage>=1&&Level>0&&
               m.attack>0&&a.tow.cover<=0&&m.recover<=0&&a.weatherRisk<.35f){
                float unwind=(1-Ramp(.035f,.17f,Mathf.Abs(a.corner.yaw)))*
                    Ramp(.48f,1.06f,4.4f-m.attack)*(1-Ramp(.12f,.35f,a.weatherRisk));
                if(unwind>0){
                    float strength=a.style==1?1.03f:a.style==2?.94f:.78f;
                    float available=(room+strength*unwind)*traction;
                    float throttle=Mathf.Max(window,unwind*Ramp(0,.11f,m.attack));
                    float candidate=rate+Mathf.Min(available,cap-rate)*use*throttle;
                    float ordinary=rate+Mathf.Max(0,Mathf.Min(room*traction,normalCap193-rate))*use*window;
                    if(candidate>ordinary+.001f){
                        if(!m.released193){m.released193=true;ExitReleases193++;}
                        request=candidate;
                    }
                }
            }
            return request;
        }

        // NEW R14.49. Rebuild grip before following the original rival.
        // A failed pass and losing the lead are logged separately. Neither
        // opens a new pass window or reserves a different strip of road.
        void Regroup(Pace a,int target,bool lost){
            ref var m=ref craft[a.number];
            if(m.impact||m.retry||m.pursuit>0||m.attack>0||a.portal||a.air||
               a.skidTime>0||a.impactLock>0||a.weatherRisk>=.57f||a.tow.state!=0||
               a.battle>0||a.shield>0||driftComfort||ComfortProtected||
               !R164Course.ValidRun||R164Course.Relocated)return;
            m.rememberUntil=a.s+Cloud+1350f;m.original=target;m.sawGap=false;m.section=R164Course.Stage(a.s+Cloud);
            m.chaseTarget=target;m.loser=lost;m.retry=true;m.following=false;
            m.coast=0;m.recover=2.4f;m.waitClear=2.2f;
            m.defending=false;m.cover=0;
            a.rest=Mathf.Max(a.rest,2.6f);
            a.tow.lockout=Mathf.Max(a.tow.lockout,2.6f);
        }
        void ResumeChase(Pace a,float s,int stage,bool clear,float dt){
            ref var m=ref craft[a.number];
            int id=m.chaseTarget;
            var b=id<0?null:cars[id];
            float ahead=(id<0?PlayerProgress:craft[id].station)-a.s;
            bool unsafeRoad=driftComfort||ComfortProtected||!R164Course.ValidRun||
                R164Course.Relocated||stage>2||s>R164Course.End(stage)-66||
                a.weatherRisk>=.57f||a.skidTime>0||a.impactLock>0||
                (b!=null&&(b.air||b.portal||b.skidTime>0||b.impactLock>0));
            if(m.retry){
                m.waitClear-=dt;
                if(unsafeRoad||ahead<5||ahead>29||m.waitClear<=0||a.tow.state!=0){
                    m.retry=false;return;
                }
                if(!clear||a.yieldTime>0||a.draft>0||a.tow.cover>0||ahead>=26||
                   ExitClaimed(a.number)||s>=R164Course.End(stage)-100)return;
                m.startGap=ahead;m.pursuit=3.3f;m.closed=m.powered=m.retry=false;
                a.rest=Mathf.Max(a.rest,m.pursuit);
                a.tow.lockout=Mathf.Max(a.tow.lockout,m.pursuit);
                ChaseStarts++;if(m.loser)LostLeadStarts++;
                return;
            }
            if(unsafeRoad||!clear||a.tow.state!=0||a.tow.cover>0||
               a.yieldTime>0||ExitClaimed(a.number)){
                ChaseStops++;m.pursuit=0;return;
            }
            float gain=m.startGap-ahead;
            PeakChaseGain=Mathf.Max(PeakChaseGain,gain);
            if(!m.closed&&gain>=2){
                ChaseGains++;if(m.loser)LostLeadGains++;
                m.closed=true;
            }
            m.pursuit=ahead<5||ahead>29?0:Mathf.Max(0,m.pursuit-dt);
        }

        void FinishAttempt(Pace a,ref Racecraft m,bool aborted,float gap){
            if(m.attack<=0)return;
            m.attack=0;
            if(m.counter){
                m.counter=false;m.spent=m.coast=0;
                if(!aborted&&gap>5.3f){RepassWins++;if(!m.loser)MissRepassWins++;}
                return;
            }
            bool bend=m.bend;
            m.bend=false;
            if(!aborted){
                if(m.original==m.rival)m.rememberUntil=0;
                if(bend)BendPasses++;else DriftPasses++;
                if(m.rival>=0){
                    m.coast=Mathf.Min(3.8f,m.spent);
                    a.rest=Mathf.Max(a.rest,1.85f);
                    a.tow.lockout=Mathf.Max(a.tow.lockout,1.85f);
                    Regroup(cars[m.rival],a.number,true);
                }
                return;
            }
            if(bend)BendAborts++;else DriftAborts++;
            // A failed attempt can end side-by-side. Retain the rival
            // through the next turn even if the pair is too close to draft.
            if(!m.impact&&Mathf.Abs(gap)<24f&&a.skidTime<=0&&a.impactLock<=0&&
               !a.air&&!a.portal&&!driftComfort&&!ComfortProtected&&!R164Course.Relocated&&
               R164Course.ValidRun&&(m.rival<0||!cars[m.rival].portal&&cars[m.rival].impactLock<=0)){
                m.original=m.rival;m.sawGap=false;m.rememberUntil=a.s+Cloud+1350f;
                m.section=R164Course.Stage(a.s+Cloud);m.loser=false;
            }
            // Only try again after a genuine lost opportunity. A driver on
            // another road or already ahead is no longer a chase target.
            if(!m.impact&&(m.rival<0||cars[m.rival].skidTime<=0&&cars[m.rival].impactLock<=0)&&
               gap< -4f&&gap> -25f&&!driftComfort&&!ComfortProtected&&a.weatherRisk<.57f&&
               !a.portal&&!a.air&&!R164Course.Relocated){
                Regroup(a,m.rival,false);
            }
        }

        // NEW R14.47. Distinguish clean linked-corner passes from deliberate
        // drifts. One challenger at a time may claim a given exit. The same
        // 4.4 second clock and 5.3 m clearance apply to either manoeuvre.
        public int BendChallenges {get;private set;}
        public int BendAlongside {get;private set;}
        public int BendPasses {get;private set;}
        public int BendCovers {get;private set;}
        // A pair needs fresh road before it contests another corner.
        // Measure distance on this layout so pauses do not reset a duel.
        readonly float[] nextCorner=new float[64];
        bool FreshCorner(Pace a,int j,float s){
            return s>=nextCorner[PairKey(a.number,j<0?7:j)];
        }
        void ReserveExit(Pace a,int j,float s){
            nextCorner[PairKey(a.number,j<0?7:j)]=s+(s<Gate?187:725);
            if(j<0)return;
            ref var left=ref craft[a.number];
            ref var right=ref craft[j];
            if((left.linkUntil>s&&left.previousOpponent!=j)||
               (right.linkUntil>s&&right.previousOpponent!=a.number))LinkedChallenges++;
            left.relay193=false;
            left.previousOpponent=j;right.previousOpponent=a.number;
            left.linkUntil=right.linkUntil=s+(s<Gate?95:250);
        }
        bool ExitClaimed(int target){
            for(int j=0;j<field;j++)
                if(craft[j].attack>0&&craft[j].rival==target)return true;
            return false;
        }
        void ReadBends(Pace a,float s,int stage,float side,float humanSpeed,float dt,
                       bool clear,ref float aim){
            ref var m=ref craft[a.number];
            m.pause=Mathf.Max(0,m.pause-dt);
            m.cover=Mathf.Max(0,m.cover-dt);
            if(!clear||ComfortProtected||stage<1||stage>2||s<1510||a.speed<15||
               s<R164Course.Start(stage)+42||s>R164Course.End(stage)-150||
               a.tow.state!=0||a.tow.cover>0||a.yieldTime>0||m.recover>0||
               m.pursuit>0||m.retry||!R164Course.ValidRun||R164Course.Relocated){
                m.cover=0;return;
            }
            float playerGap=a.s-PlayerProgress;
            if(m.cover>0){
                var chaser=cars[m.threat];
                float distance=a.s-chaser.s;
                if(distance<5.9f||distance>15||craft[m.threat].attack<=0||
                   !Corridor(a,-2,m.guard,playerGap,side,humanSpeed,.78f))m.cover=0;
                else if(Mathf.Abs(aim-a.lateral)<.65f){
                    aim=m.guard;
                    if(!m.covered){m.covered=true;BendCovers++;}
                }
                return;
            }
            if(m.attack>0){
                if(!m.bend||m.rival<0||m.counter)return;
                var ahead=cars[m.rival];
                float d=ahead.s-a.s;
                float lateral=a.lateral-ahead.lateral;
                // Hold the chosen line while alongside. The usual reservation
                // and avoidance constraints still run after this decision.
                if(Mathf.Abs(d)<3.7f&&Mathf.Abs(lateral)>a.model.HalfWidth+ahead.model.HalfWidth+.28f){
                    if(!m.paired){m.paired=true;BendAlongside++;}
                }
                if(Mathf.Abs(aim-Strip(a.number))>.1f)return;
                float line=Strip(a.number)+m.line*Ramp(0,.55f,m.attack);
                if((line-ahead.lateral)*Mathf.Sign(lateral)>3.35f&&
                   Corridor(a,-2,line,playerGap,side,humanSpeed,.68f))aim=line;
                return;
            }
            if(m.pause>0||m.coast>0||a.corner.shown||a.lift>0||a.draft>0||Level==0||a.rest>0)return;
            // Check every 0.22 s. Use two chords ahead to see the next turn,
            // including a switchback, while still judging the present bend.
            m.pause=.22f;
            float k=CornerBend(a,s);
            float look=Mathf.Clamp(a.speed*1.35f,23,52);
            Vector3 here=Axis(a,s),entry=Axis(a,s+look),exit=Axis(a,s+look*2);
            Vector3 first=entry-here,second=exit-entry;
            float k2=(first.z*second.x-first.x*second.z)/(look*look*look);
            if(Mathf.Max(Mathf.Abs(k),Mathf.Abs(k2))*a.speed*a.speed<2.05f)return;
            int choice=-1;
            float best=100;
            for(int j=0;j<field;j++){
                var b=cars[j];
                if(b==a||b.portal||b.air||b.skidTime>0||b.impactLock>0||b.scuff>0||
                   b.tow.state!=0||craft[j].attack>0||a.rank>=4&&IsLeader(a,b))continue;
                float gap=craft[j].station-a.s;
                float span=Mathf.Abs(a.lateral-b.lateral);
                if(gap<2.75f||gap>11.3f||span<3.35f||span>8.5f)continue;

                float dv=a.speed-b.speed;
                if(dv<-.32f||dv>6.6f||gap+5.3f>(Mathf.Min(2.6f,dv)+3.35f)*3.80f)continue;
                if(ExitClaimed(j)||!FreshCorner(a,j,s))continue;
                // Fighters commit to a closing rival, late-apex drivers
                // prefer a radius advantage. Cautious drivers favour room.
                float closingWeight=a.style==1?1.42f:a.style==2?1.12f:.93f;
                float outside=a.style==2?1.25f:a.style==1?.46f:.72f;
                float cost=gap-dv*closingWeight+(k2*(a.lateral-b.lateral)<0?outside:0);
                if(a.style==0)cost+=Mathf.Max(0,4.9f-span)*.64f;
                if(cost<best){best=cost;choice=j;}
            }
            if(choice<0||!Corridor(a,-2,a.lateral,playerGap,side,humanSpeed,.88f))return;
            var rival=cars[choice];
            m.rival=choice;m.attack=4.4f;m.driven=false;m.bend=true;m.paired=false;
            m.line=Mathf.Sign(k2)*(k*k2<0?.40f:.27f);
            m.pause=8.2f+a.style*.82f;
            a.rest=Mathf.Max(a.rest,m.attack);a.tow.lockout=Mathf.Max(a.tow.lockout,m.attack);
            ReserveExit(a,choice,s);
            BendChallenges++;
            // Commit once, before overlap. Do not track an approaching car
            // laterally once the gap closes, or intrude on a third car.
            ref var front=ref craft[choice];
            float delta=a.lateral-rival.lateral;
            if(rival.s-a.s<=6.45f||Mathf.Abs(delta)<4.05f||front.cover>0||front.pause>.23f||
               front.pursuit>0||front.recover>0||rival.shield>0||rival.battle>0||
               rival.tow.cover>0||rival.weatherRisk>=.57f||rival.corner.shown)return;
            float guard=Strip(choice)+Mathf.Sign(delta)*(Level==2?.47f:.34f);
            if(Mathf.Abs(guard-rival.lateral)>.65f||Mathf.Abs(guard-a.lateral)<3.53f||
               !Corridor(rival,-2,guard,rival.s-PlayerProgress,side-delta,humanSpeed,.91f))return;
            front.threat=a.number;front.guard=guard;front.cover=.92f;front.pause=4.8f;
            rival.tow.lockout=Mathf.Max(rival.tow.lockout,1.05f);
            front.covered=false;
        }

        void CornerDuel(Pace a,float s,int stage,float side,float playerSpeed,bool occupied,float dt,
                        ref float aim,ref float rate){
            ref var m=ref craft[a.number];
            bool clear=!a.portal&&!a.air&&a.skidTime<=0&&a.impactLock<=0&&!occupied&&
                       !ComfortProtected&&R164Course.ValidRun&&!R164Course.Relocated&&
                       a.weatherRisk<.57f&&!driftComfort&&a.scuff<=0&&a.shield<=0&&a.battle<=0;
            bool interrupted=(m.attack>0||m.defending)&&m.drifting&&a.corner.shown&&
                         (occupied||a.scuff>0||a.impactLock>0||a.battle>0||a.shield>0);
            // Cancel an old plan when either car has been hit. Return
            // steering first and rebuild throttle before re-entering traffic.
            if(a.skidTime>0&&!m.impact){
                ImpactStops++;
                if(m.pursuit>0)ChaseStops++;
                m.impact=true;m.retry=false;m.cover=0;m.defending=false;
                m.linkUntil=0;m.spent=m.coast=0;a.passing=false;
                a.tow.deny=Mathf.Max(a.tow.deny,4.15f);
                a.tow.brake=0;
                a.blockRest=Mathf.Max(a.blockRest,4.15f);
                a.battle=a.shield=a.tow.cover=0;
                a.rest=Mathf.Max(a.rest,4.15f);
                a.tow.lockout=Mathf.Max(a.tow.lockout,4.15f);
            }
            if(a.skidTime>0||interrupted){
                m.recover=2.4f;
                m.pursuit=0;
            }
            // R14.50. Ease off after a failed exit instead of lunging back
            // into overlap while the other driver is still braking. The
            // normal braking / following envelope can only become stricter.
            if(m.retry&&!m.loser&&m.recover>0&&stage<=2&&!m.impact&&
               !driftComfort&&!ComfortProtected&&!R164Course.Relocated&&R164Course.ValidRun){
                int id=m.chaseTarget;
                var leader=id<0?null:cars[id];
                float gap=(id<0?PlayerProgress:craft[id].station)-a.s;
                float closing=a.speed-(id<0?playerSpeed:leader.speed);
                if(gap>0&&gap<10&&closing> -1.9f&&(leader==null||!leader.portal&&!leader.air)){
                    float lift=Ramp(0,.42f,2.4f-m.recover)*Ramp(0,.36f,m.recover);
                    float space=Mathf.Clamp(8.9f-gap,0,3.5f);
                    float target=a.speed-Mathf.Clamp(closing+space*.83f,0,3.2f);
                    if(rate>target&&lift>0){
                        if(!m.following){RecoveryLifts++;m.following=true;}
                        rate=Mathf.Lerp(rate,target,lift);
                    }
                }
            }
            if(m.recover>0&&a.impactLock<=0&&a.skidTime<=0){
                m.recover=Mathf.Max(0,m.recover-dt);
                if(m.recover==0){
                    ChaseReturns++;
                    if(m.impact){m.impact=false;ImpactReturns++;}
                }
                rate=Mathf.Max(0,rate-.52f*Ramp(1.5f,2.4f,m.recover));
            }
            if(m.recover<=0&&(m.retry||m.pursuit>0))ResumeChase(a,s,stage,clear,dt);
            if(m.attack>0){
                // Rivals earlier in the step have already integrated. Compare
                // both drivers at the start of the step, including at timeout.
                float gap=m.rival<0?a.s-PlayerProgress:a.s-craft[m.rival].station;
                bool blocked=(m.rival<0?R164Course.Relocated:cars[m.rival].portal)||!clear||gap< -24;
                if(a.tow.state!=0||stage>2||s>R164Course.End(stage)-62||
                   m.rival>=0&&(cars[m.rival].skidTime>0||cars[m.rival].impactLock>0))blocked=true;
                if(!blocked&&!m.bend&&!m.counter){
                    if(!m.paired&&Mathf.Abs(gap)<3.7f){
                        float x=m.rival<0?side:a.lateral-cars[m.rival].lateral;
                        float w=m.rival<0?SideGap(a):a.model.HalfWidth+cars[m.rival].model.HalfWidth;
                        if(Mathf.Abs(x)>w+.28f){m.paired=true;DriftAlongside++;}
                    }
                    if(m.attack<=dt&&gap<=5.3f)DriftTimeouts++;
                }
                if(blocked||gap>5.3f||m.attack<=dt)
                    FinishAttempt(a,ref m,blocked||gap<=5.3f,gap);
                else m.attack-=dt;
            }
            // NEW R14.52. Do not bid for a different exit halfway through
            // an active wing approach. Braking, following, reservations,
            // impact recovery and the next per-step abort check still run.
            if(clear&&pairClock>0&&(a.number==wingL||a.number==wingR)&&
               m.attack<=0&&m.pursuit<=0&&!m.retry&&!m.defending&&m.cover<=0){
                m.drifting=a.corner.shown;
                m.pause=Mathf.Max(0,m.pause-dt);
                return;
            }
            CounterRun(a,s,stage,side,playerSpeed,clear,dt);
            // Re-assess once as the slide unwinds. A clear exit can
            // appear after turn-in without starting a second timed attempt.
            if(!a.corner.shown)m.assessedExit=false;
            bool exiting=m.drifting&&!m.assessedExit&&!m.defending&&a.corner.direction==0;
            if(a.corner.shown&&(!m.drifting||exiting)&&clear&&m.attack<=0&&m.cover<=0&&m.recover<=0&&m.pursuit<=0&&!m.retry&&m.coast<=0&&
               a.yieldTime<=0&&a.tow.state==0&&a.tow.cover<=0&&
               s<R164Course.End(stage)-80){
                if(exiting)m.assessedExit=true;
                float best=100;
                int target=-2;
                bool defend=false;
                for(int j=-1;j<field;j++){
                    if(j==a.number)continue;
                    // Do not use a generic drift pass to bypass the scheduled exit.
                    if(j<0&&stage==0&&m.original==j&&m.rememberUntil>s&&m.sawGap&&!m.loser)continue;
                    var b=j<0?null:cars[j];
                    if(j<0?R164Course.Relocated:b.portal||b.air||b.skidTime>0)continue;
                    float span=Mathf.Abs(j<0?side:a.lateral-b.lateral);
                    // The left-hand strips are 3.40 m apart. Measure
                    // the projected corners instead of rejecting the lane.
                    float swept=b==null?SideGap(a):a.model.HalfWidth+b.model.HalfWidth+
                        b.model.HalfLength*(Mathf.Abs(b.curveYaw+b.slip)+Mathf.Abs(b.corner.yaw));
                    swept+=a.model.HalfLength*(Mathf.Abs(a.curveYaw+a.slip)+Mathf.Abs(a.corner.yaw));
                    if(span<Mathf.Max(j<0?3.65f:3.15f,swept+.56f)||span>(stage==0?9.8f:11.05f))continue;
                    float lead=a.s-(j<0?PlayerProgress:craft[j].station);
                    float ahead=Mathf.Abs(lead);
                    if(ahead<2.65f||ahead>=20)continue;
                    float dv=a.speed-(j<0?playerSpeed:b.speed);
                    if(lead<0?dv<-.32f:dv>-.20f)continue;
                    if(lead>0&&(m.release>0||s<m.defendAfter||lead<5.9f||lead>15||span>8.5f||
                       a.rest>0||!Corridor(a,-2,aim,a.s-PlayerProgress,side,playerSpeed,.78f)))continue;
                    if(lead<0){
                        if(b!=null&&(a.rank>=4&&IsLeader(a,b)||craft[j].attack>0||
                           b.impactLock>0||b.scuff>0||b.tow.state!=0))continue;
                        // A short city straight ends sooner than a forest
                        // exit. Reject gaps outside the available pickup.
                        float pickup=stage==0?1.80f:3.45f;
                        if(ahead+5.3f>(pickup+Mathf.Min(dv,3f))*3.86f)continue;
                        if(stage==0&&a.number==2&&j==1&&s<1170)continue;
                        if(ExitClaimed(j)||!FreshCorner(a,j,s)||
                           !Corridor(a,j,a.lateral,a.s-PlayerProgress,side,playerSpeed,.86f))continue;
                    }
                    // Select a reachable opening rather than a marginally
                    // closer rival receding on a different line.
                    float score=ahead-1.35f*Mathf.Min(5,Mathf.Abs(dv))+(lead>0?3.4f:0);
                    if(score>=best)continue;
                    best=score;target=j;defend=lead>0;
                }
                m.defending=target!=-2&&defend;
                if(m.defending){m.threat=target;m.covered=false;}
                else if(target!=-2){
                    m.assessedExit=true;ReserveExit(a,target,s);
                    m.released193=false;
                    m.rival=target;m.attack=4.4f;m.driven=m.bend=m.paired=false;DriftChallenges++;
                    // Do not replace a chosen exit with the generic
                    // overtaking or tow plan halfway through the corner.
                    a.rest=Mathf.Max(a.rest,m.attack);
                    a.tow.lockout=Mathf.Max(a.tow.lockout,m.attack);
                }
            }
            ReadBends(a,s,stage,side,playerSpeed,dt,clear,ref aim);
            m.drifting=a.corner.shown;
            if(!m.drifting)m.defending=false;
            if(!clear||!m.drifting||m.bend||m.cover>0||m.recover>0||Mathf.Abs(aim-a.lateral)>.24f)return;
            float bite=Mathf.Clamp(a.corner.yaw,-.24f,.24f);
            if(m.defending){
                float distance=a.s-(m.threat<0?PlayerProgress:craft[m.threat].station);
                if(distance<5.9f||distance>16){m.defending=false;return;}
                float guard=aim+bite*.59f;
                if(!Corridor(a,-2,guard,a.s-PlayerProgress,side,playerSpeed,.78f))return;
                aim=guard;
                if(!m.covered){
                    m.covered=true;DriftDefenses++;
                    m.defendAfter=s+(stage==0?125:340);
                }
            }
            else if(m.attack>0)aim+=bite*.88f;
        }


        void SetGrid(float metres,Vector3 local){
            System.Array.Clear(craft,0,craft.Length);
            System.Array.Clear(nextCorner,0,nextCorner.Length);
            wingL=wingR=-1;pairClock=pairRest=0;met=waiting=false;
            ExitReleases193=RelayHolds193=0;
            PincerWaits=ExitReads=PincerStarts=PincerOverlaps=PincerBreaks=RepassStarts=RepassWins=MissRepassStarts=MissRepassWins=0;
            MissedChaseDrives=PairHolds=RecoveryLifts=0;
            ChaseStarts=ChaseStops=ChaseDrives=LostLeadStarts=LostLeadGains=LinkedChallenges=ImpactStops=0;
            DriftExitsDriven=DriftAborts=ChaseGains=0;PeakChaseGain=0;
            BendChallenges=BendAlongside=BendPasses=BendCovers=0;
            DriftAlongside=DriftTimeouts=BendAborts=ImpactReturns=0;
            CityExitLead=CityPushSeconds=0;
            DriftChallenges=DriftPasses=DriftDefenses=ChaseReturns=GateCarries=0;LastGateSpeed=0;
            roadPace=1;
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

        // Re-form at rest, with the original time gaps expressed in road metres.
        bool staged199;
        internal R199Resume.Pack[] Save199(){
            if(!ThroughRace||!Running)return null;
            var data=new R199Resume.Pack[field];
            for(int i=0;i<field;i++){
                var a=cars[i];if(a.finished||a.portal||a.air)return null;
                data[i]=new R199Resume.Pack{distance=CourseMetres(i),offset=a.lateral,lane=a.lane,right=a.alternate};
            }
            return data;
        }
        void Place199(Vector3 local){
            var x=R199Resume.Data;
            if(Running)StopRace();
            float at=R164Course.PlayerMetres;
            SetGrid(at,local);
            PlayerProgress=at-Cloud-Survey(at-Cloud);
            for(int i=0;i<field;i++){
                var a=cars[i];var item=x.pack[i];
                float gap=item.distance-x.station;
                float next=Mathf.Clamp(at+gap,2.6f,R164Course.Finish-1);
                float side=item.offset;
                if(Mathf.Abs(gap)<6&&Mathf.Abs(side)<3.3f)
                    side=(side<0?-1:1)*3.75f;
                for(int turn=0;turn<field;turn++){
                    bool blocked=false;
                    for(int j=0;j<i;j++)if(Mathf.Abs(next-CourseMetres(j))<5.5f&&Mathf.Abs(side-cars[j].lateral)<2.5f){blocked=true;break;}
                    if(!blocked)break;
                    next=Mathf.Clamp(next+(gap>=0?5.8f:-5.8f),2.6f,R164Course.Finish-1);
                }
                a.s=next-Cloud-Survey(next-Cloud);
                a.lane=a.startLane=item.lane;a.alternate=item.right;a.speed=0;a.lateral=side;
                Travel(a,local,0,0);
            }
            Position=x.position;touchCooldown=rubCooldown=2f;staged199=true;
        }
        bool DriveCourse(R161Flight ride,Vector3 local){
            if(!R164Course.Ready)return false;
            float metres=R164Course.PlayerMetres;
            bool active=R164Course.Active;
            if(R199Resume.Pending){
                if(R199Resume.Grounded&&!staged199)Place199(local);
                return true;
            }
            if(R199Resume.Resumed&&!staged199)Place199(local);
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
            ObservePace(metres,priorMetres,dt);
            var velocity=frame.InverseTransformDirection(body.velocity);
            float speed=finale?Mathf.Clamp(Vector3.Dot(velocity,(Road(PlayerProgress+2)-Road(PlayerProgress-2)).normalized),0,68):body.velocity.magnitude;
            touchCooldown=Mathf.Max(0,touchCooldown-dt);rubCooldown=Mathf.Max(0,rubCooldown-dt);ComfortProtected=Protected(ride);
            if(local.z>2940&&local.z<3008)mainLine=Mathf.MoveTowards(mainLine,local.x<Centre-7?3.65f:-3.65f,dt*4.6f);
            if(!seedBridge&&local.z<3000&&cars[0].p.z>=2998&&cars[0].p.z<3018){
                RequestBridge=ride.Mode==2||(finale&&(speed*3.6f<R161Flight.MinSpeed+1||speed*3.6f>R161Flight.MaxSpeed-2));
                R161Isles.SetBypass(RequestBridge);seedBridge=true;
            }
            driftComfort=!view||view.XrActive||UnityEngine.XR.XRSettings.isDeviceActive||
                         (R164Race.Current&&R164Race.Current.ContactProtected);
            int place=1;bool reveal=false;
            for(int j=0;j<field;j++)craft[j].station=cars[j].s;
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
                bool show=!a.portal&&((a.s+Cloud>=1224)==(metres>=1224))&&Mathf.Abs(a.s-PlayerProgress)<(R160Quality.Tier==0?165:305)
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
        // NEW R14.53. A driver attempting a pass should not immediately
        // move back across another challenger's line. Retain the occupied
        // strip while the next car catches up on the opposite flank.
        void Relay193(Pace a,float s,float side,float humanSpeed,ref float aim){
            ref var m=ref craft[a.number];
            if(m.linkUntil<=s||m.rival<0||m.rival>=field||m.previousOpponent<0||m.previousOpponent>=field||
               m.attack<=0||m.counter||Level==0||s<1510||s>9650||driftComfort||
               ComfortProtected||!R164Course.ValidRun||R164Course.Relocated||
               a.portal||a.air||a.weatherRisk>=.57f||a.impactLock>0||a.skidTime>0||
               a.tow.state!=0||a.tow.cover>0||a.shield>0||a.battle>0||
               m.recover>0||a.yieldTime>0||a.scuff>0||Mathf.Abs(aim-a.lateral)>.48f)return;
            var rival=cars[m.rival];
            float offset=a.lateral-rival.lateral;
            float gap=craft[m.rival].station-a.s;
            if(rival.air||rival.portal||rival.impactLock>0||rival.skidTime>0)return;
            if(!m.bend&&gap> -4f&&gap<9&&Mathf.Abs(offset)>3.10f&&Mathf.Abs(offset)<3.66f){
                // Stay off the rival's door as both straighten out. Do
                // not erase a wider line that is already being requested.
                float wide=Strip(a.number)+Mathf.Sign(offset)*.31f;
                if(Mathf.Abs(wide)<=7.23f&&(wide-aim)*offset>0&&
                   Corridor(a,-2,wide,a.s-PlayerProgress,side,humanSpeed,.87f))aim=wide;
            }
            for(int j=0;j<field;j++){
                if(j==a.number||j==m.rival)continue;
                var next=cars[j];
                if(next.air||next.portal||next.impactLock>0||next.skidTime>0)continue;
                float behind=a.s-craft[j].station;
                float span=next.lateral-a.lateral;
                if(behind< -5.3f||behind>12f||span*(aim-a.lateral)<=0||
                   Mathf.Abs(span)>5.5f||Mathf.Abs(span)<a.model.HalfWidth+next.model.HalfWidth+.65f||
                   behind>6&&next.speed<a.speed-.2f)continue;
                if(!Corridor(a,-2,a.lateral,a.s-PlayerProgress,side,humanSpeed,.56f))return;
                aim=a.lateral;
                if(!m.relay193){m.relay193=true;RelayHolds193++;}
                break;
            }
        }
        // Protect a committed outside line through the crossover. A
        // third car can still force an outward move or an earlier brake.
        void HoldFlank(Pace a,float s,ref float aim,ref float rate){
            ref var m=ref craft[a.number];
            if(s<1500||s>9650||a.air||a.portal||a.speed<12||a.skidTime>0||
               driftComfort||ComfortProtected||R164Course.Relocated||!R164Course.ValidRun){
                m.guarding=false;return;
            }
            bool guarded=false;
            float left=-8f,right=8f;
            for(int j=0;j<field;j++){
                if(j==a.number)continue;
                var b=cars[j];
                if(b.portal||b.air||(!m.impact&&!craft[j].impact&&m.attack<=0&&craft[j].attack<=0))continue;
                float offset=a.lateral-b.lateral;
                if(Mathf.Abs(offset)>4.1f||Mathf.Abs(offset)<1.52f)continue;
                float d=craft[j].station-a.s;
                float future=d+(b.speed-a.speed)*.44f;
                if(Mathf.Min(Mathf.Abs(d),Mathf.Abs(future))>5.6f&&d*future>0)continue;
                float yaw=(Mathf.Abs(a.curveYaw+a.slip)+Mathf.Abs(a.corner.yaw))*a.model.HalfLength+
                          (Mathf.Abs(b.curveYaw+b.slip)+Mathf.Abs(b.corner.yaw))*b.model.HalfLength;
                float separation=a.model.HalfWidth+b.model.HalfWidth+.44f+Mathf.Min(.72f,yaw);
                // Never push towards a car on the opposite flank.
                float reserve=Mathf.Min(Mathf.Abs(offset),separation);
                if(offset>0)left=Mathf.Max(left,b.lateral+reserve);
                else right=Mathf.Min(right,b.lateral-reserve);
                if(d>0&&future<d&&Mathf.Abs(offset)<separation){
                    rate=Mathf.Min(rate,Mathf.Max(0,b.speed+Mathf.Max(0,d-4.8f)*.6f));
                    guarded=true;
                }
            }
            float safe=Mathf.Clamp(aim,left,right);
            if(Mathf.Abs(safe-aim)>.001f)guarded=true;
            if(guarded&&!m.guarding)PairHolds++;
            m.guarding=guarded;aim=safe;
        }

        void Travel(Pace a,Vector3 local,float playerSpeed,float dt){
            float s=a.s+Cloud;
            int i=a.number,stage=R164Course.Stage(s);
            if(i==0)ScanWings(playerSpeed,dt);
            if(a.portal){
                a.hold-=dt;
                if(a.hold>0||!GateClear(a)||!ArrivalClear(a))return;
                s=Arrival;a.s=s-Cloud;a.portal=false;
                a.speed=Mathf.Min(driftComfort?9f:11f,craft[i].carry);
                LastGateSpeed=a.speed;if(a.speed>0)GateCarries++;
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
            // limit. The base schedule is still determined by car and road.
            float factor=RoadFactor203(challenge);
            float rate=road*factor+style+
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
            float soon=R164Course.SpeedLimit(s+24)*factor;
            float previewCap=Mathf.Sqrt(soon*soon+480);
            rate=Mathf.Min(rate,previewCap);
            if(risk>0){
                rate*=1-risk*(a.style==1?.087f:a.style==2?.094f:.105f);
            }
            if(i<=2)rate=Mathf.Min(previewCap,ApproachPace(a,s,road,lead,stage,risk,rate));
            if(risk>0){
                float look=Mathf.Clamp(a.speed*(1.05f+.52f*risk),16,64);
                float corner=R164Course.SpeedLimit(s+look)*factor*(1-.13f*risk);
                previewCap=Mathf.Min(previewCap,Mathf.Sqrt(corner*corner+look*(14-4.7f*risk)));
                rate=Mathf.Min(rate,previewCap);
            }
            if(stage<=1){
                rate=Mathf.Min(previewCap,CrestPace(a,s,lead,road,rate,risk,stage));
                if(field==3)rate=SmallFieldPace(a,s,lead,road,rate,previewCap,risk,dt);
            }
            if(a.skidTime>0||a.impactLock>0){
                // A collision may have arrived after the previous Travel.
                // Cancel stale passes before evaluating this frame's lead.
                a.passing=false;a.battle=a.shield=a.tow.cover=0;
                a.rest=Mathf.Max(a.rest,.20f);
                a.blockRest=Mathf.Max(a.blockRest,.20f);
            }
            float line=TrackLine(a,s);
            float contactSide=Vector3.Dot(centre+right*a.lateral-driver.transform.position,right);
            float roadRequest=rate;
            bool chasing=craft[i].pursuit>0;
            bool coasting=craft[i].coast>0;
            if(coasting)craft[i].coast=Mathf.Max(0,craft[i].coast-dt*2.1f);
            if(dt>0&&(craft[i].attack>0||chasing||coasting))
                rate=PassingLine(a,s,stage,contactSide,road,rate,previewCap,playerSpeed);
            float requestedExtra=Mathf.Max(0,rate-roadRequest);
            bool committed=rate>roadRequest+.001f;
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
            // a traffic constraint and no waiting for a stopped player.
            if(near&&a.rest<=0&&!occupied&&i!=4&&lead< -4&&lead> -20&&
                craft[i].recover<=0&&a.skidTime<=0&&a.impactLock<=0&&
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
            // Both player-cover systems share a single move until the cars
            // separate. Leave all ordinary braking and avoidance active.
            bool held=a.shield>0;
            if(dt>0&&craft[i].release>0){
                bool pressure=lead>0&&lead<32&&Mathf.Abs(contactSide)<10;
                craft[i].release=pressure?1.2f:Mathf.Max(0,craft[i].release-dt);
                if(craft[i].release>0){
                    a.rest=Mathf.Max(a.rest,.15f);
                    a.blockRest=Mathf.Max(a.blockRest,.15f);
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
                if(a.shield>0)a.blockRest=Mathf.Max(a.blockRest,.15f);
                AdjustTraffic(a,s,lead,contactSide,playerSpeed,dt,ref aim,ref rate,ref shiftRate);
                if(!held&&a.shield>0){
                    craft[i].release=1.2f;
                    a.rest=Mathf.Max(a.rest,6.8f);
                    a.blockRest=Mathf.Max(a.blockRest,6.8f);
                }
                CornerAttack(a,s,stage,contactSide,playerSpeed,right,occupied,dt,ref rate,ref aim);
                if(stage<=2||craft[i].retry||craft[i].recover>0||craft[i].attack>0||craft[i].pursuit>0||a.skidTime>0)
                    CornerDuel(a,s,stage,contactSide,playerSpeed,occupied,dt,ref aim,ref rate);
                if(craft[i].attack>0&&craft[i].rival>=0)Relay193(a,s,contactSide,playerSpeed,ref aim);
                ReserveCorners(a,s,dt,ref aim,ref shiftRate);
                HoldWings(a,contactSide,lead,road,previewCap,occupied,roadRequest,ref rate,ref aim);
                HoldFlank(a,s,ref aim,ref rate);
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
            // V8 short-gear response out of city corners. No change to
            // grid launch, grip penalties or braking authority.
            if(i==1&&s>35&&s<1335&&rate>a.speed&&a.impactLock<=0&&a.skidTime<=0)
                acceleration+=1.22f*(1-Ramp(19,28,a.speed))*(1-Ramp(1270,1335,s));
            if(craft[i].recover>0&&rate>a.speed){
                // Even when the contact lock expires before the full
                // recovery, keep the throttle continuous through re-entry.
                float recovery=craft[i].impact?.48f*Ramp(.25f,2.15f,craft[i].recover):
                    .27f*Ramp(1.35f,2.4f,craft[i].recover);
                acceleration*=1-recovery;
            }
            acceleration=Reapply(a,s,rate,dt,acceleration);
            a.speed=Mathf.MoveTowards(old,rate,dt*(rate<old?11-2.2f*risk:acceleration*(1-.14f*risk)));
            craft[i].spent=Mathf.Clamp(a.speed-roadRequest,0f,requestedExtra);
            if(coasting)craft[i].coast=craft[i].attack>0||chasing?0:
                Mathf.Min(craft[i].coast,craft[i].spent);
            if(chasing&&committed&&craft[i].pursuit>0&&!craft[i].powered&&
               a.speed>old+.001f&&a.speed>roadRequest+.001f){
                ChaseDrives++;if(!craft[i].loser)MissedChaseDrives++;craft[i].powered=true;
            }
            if(committed&&craft[i].attack>0&&!craft[i].counter&&!craft[i].bend&&!craft[i].driven&&a.speed>old+.001f&&a.speed>roadRequest+.001f){
                craft[i].driven=true;DriftExitsDriven++;
            }
            float ds=a.speed*dt;
            if(dt>0)AdvanceSafely(a,s,facing,right,centre,dt,oldX,ref ds);
            float next=s+ds;
            if(s<Gate&&next>=Gate){
                if(i==1)CityExitLead=Gate-lastCourse;
                craft[i].carry=Mathf.Min(11f,a.speed*.59f)*(1-.16f*a.weatherRisk);
                craft[i].spent=0;
                a.portal=true;a.hold=1.1f;a.s=Gate-Cloud;a.speed=0;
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
            if(a.corner.yaw!=0)yaw*=Quaternion.AngleAxis(a.corner.yaw*Mathf.Rad2Deg,Vector3.up);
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
                // Counter-lock increases as the rear steps out. The contact patch
                // stays on the road as only the sprung shell compresses.
                float counter=a.corner.yaw*(1.11f-.23f*a.corner.drive);
                a.model.Pose(a.spin,steer+a.curveYaw*.55f-a.slip*.7f-counter,a.brake,
                             -.032f*Mathf.Abs(a.corner.yaw),sq);
                a.contact.enabled=sq<(i<3?125*125:36*36);
            }
        }
    }
}
