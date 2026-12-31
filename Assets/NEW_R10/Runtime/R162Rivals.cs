using System;
using UnityEngine;
using UnityEngine.Rendering;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    // Independent path drivers with a restricted side contact response. Local
    // metres refer to the original R06 deck, never to the headset or its yaw.
    [DefaultExecutionOrder(1862)]
    public sealed partial class R162Rivals : MonoBehaviour
    {
        public static R162Rivals Current {get;private set;}
        public int Count=>Running?field:0;
        int field=3;
        public static int SlotFor(int i)=>i==0?0:i==1||i==3?1:i==2||i==4?5:i==5?9:i==6?10:-1;
        public static int NumberFor(int i)=>i==0?12:i==1?34:i==2?57:i==3?81:i==4?96:i==5?28:i==6?73:-1;
        public Transform DriverRoot(int i)=>i>=0&&i<field?cars[i].root:null;
        public int RearCount {get;private set;}
        public int SideHitCount {get;private set;}
        public int RubCount {get;private set;}
        public int RivalHitCount {get;private set;}
        public int SlideCount {get;private set;}
        public int StabilizedCount {get;private set;}
        public float PeakSlip {get;private set;}
        public int LastImpactKind {get;private set;}=-1;
        public int DriverNumber(int i)=>NumberFor(i);
        public int FollowingCount {get;private set;}
        public int BlockCount {get;private set;}
        public int RivalRubCount {get;private set;}
        public int LiftOffCount {get;private set;}
        public int CourseTouchCount {get;private set;}
        public bool Running {get;private set;}
        public int Lifts {get;private set;}
        public int Landings {get;private set;}
        public int DecisionMask {get;private set;}
        public int MergeCount {get;private set;}
        public int FinishCount {get;private set;}
        public bool JumpOpen {get;private set;}
        public float LaunchZ {get;private set;}
        public float LandingZ {get;private set;}
        public float ClosestPlayer {get;private set;}=999;
        public float ClosestPair {get;private set;}=999;
        public int Lane(int i)=>i>=0&&i<field?cars[i].lane:0;
        public Vector3 LocalPosition(int i)=>i>=0&&i<field?cars[i].p:Vector3.zero;
        public float Speed(int i)=>i>=0&&i<field?cars[i].speed:0;
        public bool Airborne(int i)=>i>=0&&i<field&&cars[i].air;
        public float Progress(int i)=>i>=0&&i<field?cars[i].s:0;
        public float FinishTime(int i)=>i>=0&&i<field?cars[i].finishTime:-1;
        public int Rank(int i)=>i>=0&&i<field?cars[i].rank:-1;
        public int PlayerLane {get;private set;}
        public float PlayerProgress {get;private set;}
        public int RaceNumber {get;private set;}
        const float Lip=R161Isles.LipZ,Land=R161Isles.LandZ;
        const float Centre=R161Isles.CentreX;
        // Style: calm / attacker / technical. Action: cruise / attack /
        // defend / missed apex / recover / yield / brush.
        public int ModelSlot(int i)=>i>=0&&i<field&&cars[i].model?cars[i].model.Slot:-1;
        public int Style(int i)=>i>=0&&i<field?cars[i].style:-1;
        public int ActionCode(int i)=>i>=0&&i<field?cars[i].action:-1;
        public float LineOffset(int i)=>i>=0&&i<field?cars[i].bias+cars[i].avoid:0;
        public int AttackCount {get;private set;}
        public int DefenseCount {get;private set;}
        public int OvertakeCount {get;private set;}
        public int MistakeCount {get;private set;}
        public int RecoveryCount {get;private set;}
        public int YieldCount {get;private set;}
        public int ContactCount {get;private set;}
        public int PushCount {get;private set;}
        public float PeakPush {get;private set;}
        public float PeakMistake {get;private set;}
        public float LastContactZ {get;private set;}
        public bool ComfortProtected {get;private set;}
        XrViewDirector view;
        float touchCooldown,pulseTime,pulse,pulseApplied;
        int sequence;
#if UNITY_EDITOR
        int scenario,testSeed;
        // Select the next heat's starting order and opportunity, never
        // change a live car's station or manufacture a contact event.
        public void ConfigureTest(int scenario,int seed=163){
            this.scenario=Mathf.Clamp(scenario,0,4);testSeed=seed&0x7fffffff;
        }
#endif
        sealed class Pace {
            public Transform root;
            public R163Models model;
            public int style,action;
            public float bias,curveYaw,attack,defend,wait,errorTime,yieldTime,brush;
            public bool challenged,passed,slipped,contest,duel;
            public int number;
            public float lateral,hold,battle,rest;
            public CornerSlide corner;
            public float weatherRisk;
            public bool portal,alternate,joining,passing;
            public float draft,shield,scuff,lift;
            public float slip,skidTime,skidAngle,skidAway,impactLock,blockRest;
            public bool overtaking;
            public readonly Slipstream tow=new Slipstream();
            public MeshRenderer contact;
            public int lane,rank,startLane;
            public bool air,flew,merged,finished;
            public float speed,s,spin,brake,sink,launch,airTime;
            public float finishTime=-1,ability,avoid;
            public Vector3 p;
        }
        readonly Pace[] cars={new Pace(),new Pace(),new Pace(),new Pace(),new Pace(),new Pace(),new Pace()};
        readonly Pace[] order=new Pace[7];
        Mesh shadow;
        GameObject group;
        Transform frame;
        PlayerVehicleSwitcher roster;
        PG.CarController driver;
        Rigidbody body;
        Vector3[] line;
        int closest;
        float previous,stopped;
        bool built,committed,released,seedBridge,approach;
        float gridAt,mainLine,entrySpeed,turnLoss;
        public bool RequestBridge {get;private set;}
        public bool OnBridge {
            get {
                if(!Running)return false;
                foreach(var a in cars)if(a.number<field&&a.lane==1&&a.p.z>=2998&&a.p.z<=3145)return true;
                return false;
            }
        }
        public int Passes {get;private set;}
        public int LeadChanges {get;private set;}
        public bool Racing=>released&&committed;
        public int Position {get;private set;}
        public int DriverFinishPlace {get;private set;}
        public float DecisionZ {get;private set;}
        static float EaseThrough(float z)=>Ramp(2550,2690,z);
        void OnEnable()=>Current=this;
        void Start(){
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            var flight=R161Flight.Current;
            if(!roster||!flight||!flight.Frame||!R161Isles.Ready)return;
            frame=flight.Frame;
            foreach(var f in frame.parent.GetComponentsInChildren<MeshFilter>(true)){
                if(f.name!="Road_0001"||!f.sharedMesh||!f.sharedMesh.isReadable||f.sharedMesh.vertexCount!=13508)continue;
                var v=f.sharedMesh.vertices;
                line=new Vector3[2251];
                for(int i=0;i<2250;i++)line[i]=(v[6*i]+v[6*i+1])*.5f;
                line[2250]=(v[13496]+v[13499])*.5f;
                break;
            }
            if(line==null)return;
            view=FindObjectOfType<XrViewDirector>();
            var bank=Resources.Load<R09AudioBank>("R09Mix");
            if(!bank||!bank.contact)return;
            group=new GameObject("R164 course rivals");group.transform.SetParent(transform,false);
            group.SetActive(false);
            shadow=new Mesh{name="R162 contact"};
            shadow.vertices=new[]{new Vector3(-1.32f,0,-2.34f),new Vector3(-1.32f,0,2.34f),
                                  new Vector3(1.32f,0,2.34f),new Vector3(1.32f,0,-2.34f)};
            shadow.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            shadow.triangles=new[]{0,1,2,2,3,0};shadow.UploadMeshData(true);
            field=Mathf.Clamp(R164Race.FieldSize-1,3,7);
            for(int k=0;k<cars.Length;k++){
                var a=cars[k];var g=new GameObject("R163 challenger "+(k+1));
                a.root=g.transform;a.root.SetParent(group.transform,false);
                a.number=k;
                a.model=R163Models.Fit(a.root,k,k==3||k==4?cars[k-2].model:null);
                if(!a.model){Debug.LogWarning("R163 model unavailable");return;}
                a.style=R198Drivers.Style(k);
                a.root.gameObject.SetActive(k<field);
                var pad=new GameObject("Axle contact");pad.transform.SetParent(a.root,false);
                pad.transform.localPosition=Vector3.up*.017f;
                pad.AddComponent<MeshFilter>().sharedMesh=shadow;
                a.contact=Draw(pad,bank.contact);
            }
            // Establish an invisible grid during loading. Initialize wheel poses,
            // steering and route lookup without advancing time or starting a race.
            const float start=96;
            var anchor=Road(start);
            PlayerProgress=Locate(anchor);
            for(int k=0;k<cars.Length;k++){
                var a=cars[k];
                a.rank=k;a.startLane=a.lane=k==0?1:k==1||k==4?-1:0;
                a.s=start+(k==0?16.7f:k==1?7.4f:-15f*k);
                a.p=Route(a,a.s);
            }
            released=true;
            foreach(var a in cars)Step(a,anchor,0,0,flight);
            released=false;
            PlayerProgress=0;closest=0;
            built=true;
            Debug.Log("R166 rivals ready "+field+" drivers, "+(field==7?5:3)+" model sets");
        }
        static MeshRenderer Draw(GameObject g,Material m){
            var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return r;
        }
        // Station is measured along the deck so even the large hairpin before
        // the harbour has a unique longitudinal coordinate.
        float Locate(Vector3 p){
            int a=Running?Mathf.Max(0,closest-10):0,b=Running?Mathf.Min(2250,closest+12):2250;
            float best=float.MaxValue,located=0;
            for(int i=a;i<b;i++){
                var v=line[i+1]-line[i];var q=p-line[i];
                float t=Mathf.Clamp01(Vector3.Dot(q,v)/Mathf.Max(.01f,v.sqrMagnitude));
                float d=(q-v*t).sqrMagnitude;
                if(d<best){best=d;closest=i;located=(i+t)*2;}
            }
            if(Running&&(best>42*42||(closest==a&&a>0)||(closest==b-1&&b<2250))){StopRace();return Locate(p);}
            return located;
        }
        Vector3 Road(float s){
            float q=Mathf.Clamp(.5f*s,0,2250);
            int i=Mathf.Min((int)q,2249);
            var p=Vector3.Lerp(line[i],line[i+1],q-i);
            if(s>4500)p.z+=s-4500;
            return p;
        }
        static float Ramp(float a,float b,float z){
            float f=Mathf.Clamp01((z-a)/(b-a));return f*f*(3-2*f);
        }
        Vector3 Route(Pace a,float s){
            Vector3 p=Road(s);
            var across=Vector3.Cross(Vector3.up,Road(s+2)-Road(s-2)).normalized;
            float assignment=Ramp(2510,2805,p.z);
            float track=Mathf.Lerp(a.startLane,a.lane,assignment);
            float ready=ThroughRace?1:Ramp(2510,2770,p.z);
            float spread=track*(6.45f+1.15f*ready);
            float inner=RightInside(a)?3.36f:-3.24f;
            // Keep the split approaches wide through the survey-to-mesh
            // handoff. Return gradually before the three ramps separate.
            if(ThroughRace&&a.lane==0)
                inner+=Mathf.Sign(inner)*.64f*(Ramp(2010,2200,s)-Ramp(2320,2470,s));
            if(p.z<2765)return p+across*(spread+(a.lane==0?inner*ready:0)+a.avoid+a.bias);
            float z=p.z;
            // Fold in the outside line before the old barrier ends. Widen
            // only when the island has its full six metre shoulder.
            float offset=7.6f-4.7f*(Ramp(2855,2920,z)-Ramp(3260,3320,z))
                       +.89f*(Ramp(2943,2998,z)-Ramp(3205,3242,z));
            var pos=R161Isles.DrivePath(a.lane,z);
            float centreTrack=Mathf.Lerp(inner,RightInside(a)?3.65f:field>3?-3.65f:mainLine,Ramp(3002,3188,z));
            pos.x+=(a.lane==0?centreTrack:offset*track)+a.avoid+a.bias;
            pos=Vector3.Lerp(p+across*(spread+(a.lane==0?inner:0)+a.avoid+a.bias),pos,Ramp(2765,2835,z));
            if(a.rank==5)pos.x=Mathf.Lerp(pos.x,Centre+7.6f,Ramp(3410,3590,z));
            if(z>3845.376f){
                // Independent side bays. Leave the central lane and the driver's
                // inspection camera free even after the timer has stopped.
                float bay=a.rank==5?23f:a.lane==0?(a.rank==3?13.8f:-13.8f):23f*a.lane;
                pos.x=Mathf.Lerp(pos.x,Centre+bay,Ramp(3845.376f,3889,z));
            }
            return pos;
        }
        void Begin(float at,float speed,Vector3 player){
            approach=player.z>2500;
            gridAt=at;mainLine=-3.65f;entrySpeed=turnLoss=0;
            released=!approach&&speed>1;seedBridge=false;RequestBridge=false;
            Position=3;DriverFinishPlace=LeadChanges=Passes=0;
            DriftEntries=DriftExits=DriftDrivers=DriftStageMask=0;DriftPeak=0;
            foreach(var car in cars)car.corner=default;
            ClearImpacts();
            FollowingCount=BlockCount=RivalRubCount=LiftOffCount=CourseTouchCount=0;
            courseRub=false;rubCooldown=0;LastTouchDriver=-1;LastTouchStation=0;LastTouchSide=0;
            for(int i=0;i<cars.Length;i++)cars[i].root.gameObject.SetActive(i<field);
            RaceNumber++;Running=true;committed=false;stopped=0;
            DecisionMask=MergeCount=FinishCount=Lifts=Landings=0;
            LaunchZ=LandingZ=0;ClosestPair=ClosestPlayer=999;previous=at;
            sequence=RaceNumber;
#if UNITY_EDITOR
            if(scenario!=0)sequence=testSeed%100000;
#endif
            AttackCount=DefenseCount=OvertakeCount=MistakeCount=RecoveryCount=YieldCount=ContactCount=PushCount=0;
            PeakMistake=PeakPush=LastContactZ=pulseTime=touchCooldown=0;
            int head=(Mathf.FloorToInt(speed*.18f)+roster.CurrentIndex+sequence)%3;
            for(int k=0;k<field;k++){
                var a=order[k]=cars[k<3?(head+k)%3:k];a.rank=k;
                a.draft=a.shield=a.scuff=a.lift=0;
                a.startLane=a.lane=k==0?1:k==2||k==4?-1:0;
                a.s=at+(k==0?16.7f:k==1?7.4f:k==2?-15:k==3?-28:k==4?-48:k==5?-62:-78);a.speed=released?speed:0;a.avoid=0;
                a.air=a.flew=a.finished=a.merged=false;
                a.finishTime=-1;
                a.action=0;a.bias=a.curveYaw=a.attack=a.defend=a.wait=a.errorTime=a.yieldTime=a.brush=0;
                a.challenged=a.passed=a.slipped=a.contest=a.duel=false;
                a.sink=a.brake=a.spin=a.airTime=0;
            }
            if(player.z>2500)Decide(speed,player);
            group.SetActive(true);
        }
        void Decide(float speed,Vector3 player){
            committed=true;DecisionZ=player.z;
            // Reserve one lead car on each route. A driver attacking from
            // the right makes the leader take the jump; at low closing
            // speeds the second car can claim it and run abreast instead.
            var centre=Road(PlayerProgress);
            float side=Vector3.Dot(player-centre,Vector3.Cross(Vector3.up,Road(PlayerProgress+2)-Road(PlayerProgress-2)).normalized);
            float gap=order[0].s-order[1].s;
            bool first=approach||side>1.8f||speed>36||gap<10||roster.CurrentIndex%2==0;
            bool scenic=side>=-1.2f||speed<29;
            order[0].lane=first?1:(scenic?-1:0);
            order[1].lane=first?(scenic?-1:0):1;
            order[2].lane=scenic?0:-1;
            for(int i=0;i<field;i++){
                var a=order[i];DecisionMask|=1<<(a.lane+1);
                // Per-driver engine trim sampled once, independent of player pace.
                a.ability=(SpeedProfile(a))+Mathf.Clamp((gap-10)*.018f,-.12f,.12f);
                if(player.z>=2765)a.startLane=a.lane;
            }
        }
        void LateUpdate(){
            if(!built)return;
            int chosen=Mathf.Clamp(R164Race.FieldSize-1,3,7);
            if(field!=chosen&&!R164Course.Active){
                StopRace();field=chosen;
            }
            var ride=R161Flight.Current;
            var current=roster?roster.CurrentCar:null;
            if(!ride||!current||!frame||!R161Isles.Ready){StopRace();return;}
            if(current!=driver){if(!ThroughRace)StopRace();driver=current;body=driver.GetComponent<Rigidbody>();wheels=driver.GetComponentsInChildren<WheelCollider>();}
            if(!body)return;
            var p=frame.InverseTransformPoint(driver.transform.position);
            if(DriveCourse(ride,p))return;
            if(p.z<42||p.z>3923||p.y< -5||p.y>159||ride.Recovering){StopRace();return;}
            float at=p.z>3838?4000+p.z-3345.376f:Locate(p);
            if((Road(at)-p).sqrMagnitude>42*42){StopRace();return;}
            var velocity=frame.InverseTransformDirection(body.velocity);
            float speed=Mathf.Clamp(Vector3.Dot(velocity,(Road(at+2)-Road(at-2)).normalized),0,68);
            PlayerProgress=at;PlayerLane=ride.Lane;
            if(Running&&(Mathf.Abs(previous-at)>22||(!released&&at<gridAt-2)))StopRace();
            if(!Running)Begin(at,speed,p);
            if(!committed&&p.z>2500)Decide(speed,p);
            float dt=Mathf.Clamp(Time.deltaTime,0,.08f);
            previous=at;
            touchCooldown=Mathf.Max(0,touchCooldown-dt);
            ComfortProtected=Protected(ride);
            if(speed<.3f)stopped+=dt;else stopped=0;
            if(p.z>2940&&p.z<3008)mainLine=Mathf.MoveTowards(mainLine,p.x<Centre-7?3.65f:-3.65f,dt*4.6f);
            if(!released&&speed>1&&(!approach||at-gridAt>=4)){
                released=true;entrySpeed=speed;
                // Direct grid starts give every car the same launch signal.
                // When starting from rest they each use their own acceleration.
                foreach(var a in cars)if(a.number<field)
                    a.speed=approach&&speed>12?(a.lane==1?39.1f:40.3f)+a.ability:speed;
            }
            // One entry observation on a rolling start. A heavy brake
            // event into the narrowing fork lowers attack speed through
            // that bend only. There is no target distance to the player.
            if(approach&&released&&entrySpeed>36&&p.z>=2854&&p.z<=2870)
                turnLoss=Mathf.Max(turnLoss,Mathf.Clamp((35.9f-speed)*1.17f,0,7.1f));
            // A slow player can be a long way back when another car arrives.
            // Seed the bridge only before the normal player lock window. Never
            // move a driving surface after a competitor reaches either end.
            if(committed&&released&&!seedBridge&&p.z<3000){
                float rightZ=0;
                foreach(var a in cars)if(a.lane==1)rightZ=Road(a.s).z;
                if(rightZ>=2998&&rightZ<3018){
                    RequestBridge=ride.Mode==2||speed*3.6f<R161Flight.MinSpeed+1||speed*3.6f>R161Flight.MaxSpeed-2;
                    R161Isles.SetBypass(RequestBridge);seedBridge=true;
                }
            }
            bool request=false;int place=1;
            for(int i=0;i<field;i++){
                var a=order[i];
                float before=a.p.z;
                Step(a,p,speed,dt,ride);
                float z=a.p.z;
                if(a.lane==1&&z>Lip-22&&z<Land+9&&(a.air||!a.flew)&&!R161Isles.BypassEnabled)
                    request=true;
                if(a.s>PlayerProgress)place++;
                if(!a.merged&&z>R161Isles.EndZ){a.merged=true;MergeCount++;}
                if(!a.finished&&z>=3345.376f){
                    a.finished=true;FinishCount++;
                    a.finishTime=Time.time-dt*(1-Mathf.InverseLerp(before,z,3345.376f));
                }
                ClosestPlayer=Mathf.Min(ClosestPlayer,Vector3.Distance(a.p,p));
                for(int j=0;j<i;j++)ClosestPair=Mathf.Min(ClosestPair,Vector3.Distance(a.p,order[j].p));
            }
            ReviewPack(dt);
            if(place!=Position){
                if(place<Position)Passes+=Position-place;
                if(place==1||Position==1)LeadChanges++;
                Position=place;
            }
            if(DriverFinishPlace==0&&p.z>=3345.376f)DriverFinishPlace=FinishCount+1;
            // A visual reservation never changes the player's collision query.
            bool risk=Mathf.Abs(p.x-Centre-23)<10&&p.z>Lip-39&&p.z<Land+6;
            JumpOpen=request&&(!risk||ride.Armed||ride.InAir)&&ride.Mode!=2;
            R161Isles.SetRivalGap(JumpOpen);
        }
        void Step(Pace a,Vector3 player,float playerSpeed,float dt,R161Flight ride){
            float lead=a.s-PlayerProgress;
            var q=Road(a.s);
            float free=ThroughRace?1:committed?EaseThrough(q.z):0;
            float target=a.rank==0?17.2f:a.rank==1?7.3f:a.rank==2?-13.8f:a.rank==3?-28:a.rank==4?-48:a.rank==5?-62:-78;
            if(a.rank==2&&q.z<2480)target+=12.65f*Ramp(60,220,q.z)*(1-Ramp(2240,2470,q.z));
            float desired=Mathf.Clamp(playerSpeed+(target-lead)*.84f,0,64);
            if(stopped>.32f&&playerSpeed<.3f)desired=0;
            bool right=a.lane==1;
            bool canJump=right&&!R161Isles.BypassEnabled&&ride.Mode!=2;
            if(free>0){
                // The release phase ends at local Z=2690. From there onward
                // no position target or catch-up to the player is applied.
                Vector3 start=Route(a,a.s-6),horizon=Route(a,a.s+32),turn=Route(a,a.s+13);
                float curvature=Vector3.Angle(turn-start,horizon-turn);
                float cruise=right?39.53f:a.lane<0?40.44f:40.25f;
                float gradient=Mathf.Clamp((turn.y-start.y)/19,-.11f,.11f);
                float demand=Mathf.Clamp(curvature*.175f,0,2.5f)+gradient*9.2f;
                float factor=ThroughRace?RoadFactor203(challenge):1f;
                float rate=cruise*factor+a.ability-demand;
                if(right)rate-=turnLoss*(Ramp(2862,2886,q.z)-Ramp(3013,3054,q.z));
                if(q.z<2765)rate=Mathf.Max(rate,40.46f*factor+a.ability);
                if(q.z>3120)rate+=a.lane==0?.37f:right?1.25f:.63f;
                desired=Mathf.Lerp(desired,rate,free);
            }
            if(canJump&&q.z>Lip-18&&q.z<Lip)desired=Mathf.Clamp(desired,34,42);
            if(!released)desired=0;
            // No station clamp to the player or another opponent. Forecast a
            // closing pair along shared pavement and yield via braking only.
            if(released&&!a.air){
                var trackDirection=(Road(a.s+2)-Road(a.s-2)).normalized;
                var lateral=Vector3.Cross(Vector3.up,trackDirection).normalized;
                var posNow=Route(a,a.s);
                float separation=Vector3.Dot(posNow-player,lateral);
                float need=0;
                bool duel=Tactics(a,player,playerSpeed,q.z,lead,separation,dt,ref desired);
                // Yield before a player cuts across the middle line.
                // Brake for closing speed, reserving room to decelerate
                // rather than correcting an already integrated position.
                if(!duel&&lead<0&&lead>-23&&Mathf.Abs(separation)<5.25f){
                    float closing=Mathf.Max(0,a.speed-playerSpeed);
                    float margin=8.6f+.32f*closing+closing*closing/27;
                    if(-lead<margin&&Mathf.Abs(separation)<(a.lane==0&&player.z>2860&&player.z<2940?5.2f:3.3f))
                        desired=Mathf.Min(desired,Mathf.Max(0,playerSpeed+(-lead-8.6f)*.78f));
                }
                // At the spline handoff an inside driver can be caught
                // by the player in the shared bend. Maintain the lead
                // until the lateral line has actually opened up.
                if(ThroughRace&&a.lane==0&&q.z<2930&&lead>0&&lead<9&&Mathf.Abs(separation)<4.65f){
                    float floor=playerSpeed+Mathf.Clamp((8-lead)*.84f,0,2.7f);
                    desired=Mathf.Max(desired,floor);
                }
                if(lead>=0&&lead<10&&Mathf.Abs(separation)<3.48f&&a.lane!=0)
                    desired=Mathf.Max(desired,playerSpeed+2.6f);
                if(!duel&&Mathf.Abs(lead)<18&&Mathf.Abs(separation)<4.5f){
                    float dir=separation<0?-1:1;
                    float available=free>.96f?.65f:.52f;
                    if(a.lane*dir>0)available=.33f;
                    need=dir*Mathf.Clamp(3.62f-dir*separation+dir*a.avoid,0,available);
                    if(Mathf.Abs(separation)<2.86f){
                        if(lead<0)desired=Mathf.Min(desired,Mathf.Max(0,playerSpeed+(-lead-7.3f)*1.8f));
                        else if(lead<7.3f)desired=Mathf.Max(desired,playerSpeed+2.1f);
                    }
                }
                if(Mathf.Abs(need)>.1f&&Mathf.Abs(lead)<9)GiveSpace(a);
                a.avoid=Mathf.MoveTowards(a.avoid,need,dt*1.46f);
                foreach(var rival in cars){
                    if(rival==a||rival.number>=field)continue;
                    float delta=rival.s-a.s;
                    if(delta<=0||delta>13)continue;
                    if(Mathf.Abs(Vector3.Dot(Route(rival,rival.s)-posNow,lateral))<3)
                        desired=Mathf.Min(desired,Mathf.Max(0,rival.speed+(delta-6.3f)*1.4f));
                }
            }
            if(a.rank>=4){
                foreach(var other in cars)if(other!=a&&other.number<field&&IsLeader(a,other)){
                    float gap=other.s-a.s;
                    desired=Mathf.Min(desired,Mathf.Max(0,other.speed+(gap-(q.z>3730?8.5f:11))*1.25f));
                }
            }
            if(a.skidTime>0)desired=Mathf.Max(0,desired-2.8f*Skid(a));
            float stop=Stall(a);
            if(q.z>3580){
                // Brake for the apron first; turn into the stall at <= 11 m/s.
                float remain=Mathf.Max(0,stop-a.s);
                float creep=Mathf.Sqrt(2.22f*remain);
                float approachSpeed=Mathf.Sqrt(Mathf.Max(0,remain-53.624f)*7.8f+119);
                desired=Mathf.Min(desired,remain<53.624f?creep:approachSpeed);
            }
            float old=a.speed;
            if(!a.air)a.speed=Mathf.MoveTowards(a.speed,desired,dt*(desired>a.speed?8.35f:15));
            float next=Mathf.Min(a.s+a.speed*dt,stop);
            float ds=next-a.s;a.s=next;
            if(q.z>3845)ds=Vector3.Distance(Route(a,next-ds),Route(a,next));
            float oldZ=q.z;
            var pos=Route(a,next);float z=pos.z;
            Vector3 tangent=Route(a,next+1)-Route(a,next-1);
            if(a.s>=stop-.001f)a.speed=0;
            if(canJump&&!a.air&&!a.flew&&oldZ<Lip&&z>=Lip&&a.speed>=28){
                a.air=true;a.flew=true;a.launch=Mathf.Clamp(a.speed,31,43);
                a.speed=a.launch;a.airTime=0;Lifts++;LaunchZ=z;
            }
            if(a.air){
                float u=Mathf.Max(0,z-Lip);
                float t=u/a.launch;a.airTime=t;
                float height=R161Isles.LipY+.086f*u-5.9f*t*t;
                float pitch=Mathf.Lerp(.086f,-.055f,Ramp(1,23,u));
                if(z>=Land&&height<=pos.y){
                    a.air=false;a.sink=.046f;Landings++;LandingZ=z;
                }else{
                    pos.y=height;
                    tangent=new Vector3(0,pitch,1);
                }
            }
            a.sink=Mathf.Max(0,a.sink-dt*.22f);
            a.spin=Mathf.Repeat(a.spin+ds/Mathf.Max(.2f,a.model.Radius),Mathf.PI*2);
            float steer=Vector3.SignedAngle(tangent,Route(a,next+5)-pos,Vector3.up)*Mathf.Deg2Rad;
            a.brake=Mathf.MoveTowards(a.brake,old>a.speed+.002f?1:0,dt*6);
            a.p=pos;
            RecoverTraction(a,dt);
            if(a.lane==0&&z>=2990&&z<=3182&&!a.air&&released)
                CheckContact(a,frame.TransformPoint(a.p),frame.right,frame.forward,playerSpeed,false,ride);
            if(!a.air)tangent.x+=a.slip*tangent.z;
            if(!a.air)tangent.x+=a.curveYaw*tangent.z;
            a.root.SetPositionAndRotation(frame.TransformPoint(a.p),frame.rotation*Quaternion.LookRotation(tangent,Vector3.up));
            float d=(pos-player).sqrMagnitude;
            a.model.Pose(a.spin,a.air?0:steer+.47f*a.curveYaw,a.brake,-a.sink,d);
            a.contact.enabled=!a.air&&d<(a.number<3?125*125:36*36);
        }
        bool Protected(R161Flight ride){
#if UNITY_EDITOR
            if(scenario==4)return true;
#endif
            return !view||view.XrActive||UnityEngine.XR.XRSettings.isDeviceActive||
                (R164Race.Current&&R164Race.Current.ContactProtected)||!ride||
                ride.Mode==2||(ride.Mode==1&&Level<2)||ride.LockVehicle;
        }
        void GiveSpace(Pace a){
            if(a.yieldTime<=0)YieldCount++;
            a.yieldTime=.48f;
            if(a.errorTime<=0&&a.brush<=0)a.action=5;
        }
        // Conservative side envelope, including the mirrors on the 812.
        float SideGap(Pace a)=>a.model.HalfWidth+(roster.CurrentIndex==0?1.065f:1.12f);

        // Decisions run in road space. No timers move the vehicle itself:
        // throttle, brake and line changes are integrated in Step.
        bool Tactics(Pace a,Vector3 p,float speed,float z,float lead,float side,float dt,ref float desired){
            float abs=Mathf.Abs(side),next=lead+a.speed*dt;
            float limit=a.style==1?7.1f:a.style==2?6.35f:5.7f;
            float room=a.style==0?4.2f:a.style==2?3.65f:3.35f;
            float lineGoal=0;
            a.duel=false;
            a.wait=Mathf.Max(0,a.wait-dt);
            a.yieldTime=Mathf.Max(0,a.yieldTime-dt);
            a.brush=Mathf.Max(0,a.brush-dt);
            a.action=a.brush>0?6:a.yieldTime>0?5:0;
            bool wide=z>185&&z<2300;
            bool straight=a.lane==0&&a.rank<3&&z>2928&&z<3200&&Mathf.Abs(p.x-Centre)<3.5f;
            bool commit=(sequence+a.rank)%3!=2||a.style==1;
            bool mistake=(sequence+roster.CurrentIndex)%3==1;
#if UNITY_EDITOR
            if(scenario>0){
                commit=scenario!=2;
                mistake=scenario==2;
            }
#endif
            // An open passing corridor is required throughout the approach.
            // Predict the time to draw level, including the driver's throttle
            // reserve. On the split, a car on another deck cannot contest it.
            bool open=abs>2.62f;
            float chasing=999;
            foreach(var other in cars){
                if(other==a||other.number>=field)continue;
                float dz=other.s-a.s;
                if(dz<0&&-dz<chasing&&Mathf.Abs(other.p.x-a.p.x)<17)chasing=-dz;
                if(dz>0&&dz<17&&Mathf.Abs(other.p.x-a.p.x)<3.5f)open=false;
            }
            float available=wide?3.8f:limit;
            float closing=desired+available-speed;
            bool window=wide&&a.rank==2||straight&&z<3015&&p.z>2940;
            if(window&&commit&&!a.challenged&&a.wait<=0&&speed>17&&open&&
                next<-.3f&&next> -26&&closing>.8f&&-next/closing<4.65f){
                a.challenged=true;a.attack=wide?2.25f:4.75f;a.contest=!wide;
                a.passed=false;AttackCount++;
            }
            if(a.attack>0){
                a.attack=Mathf.Max(0,a.attack-dt);
                if(a.contest&&!straight||!a.contest&&!wide)a.attack=0;
                else{
                    if(a.action==0)a.action=1;
                    if(a.contest){
                        desired+=limit;
                        // Reserve the outside half of the main deck, never
                        // squeeze at a fork or the edge of a landing ramp.
                        if(z>2948&&next> -16&&next<9&&Mathf.Abs(p.x-Centre)<1.35f&&abs>1.92f){
                            bool closeRun=Level>0&&next> -15&&next<3&&touchCooldown<=0&&side<0&&
                                !ComfortProtected&&speed>26&&Mathf.Abs(a.speed-speed)<8.2f;
                            float dist=closeRun?SideGap(a)+.056f:room+.28f;
                            float dir=side>0?1:-1;
                            lineGoal=Mathf.Clamp(dir*dist-side+a.bias+a.avoid,-2.65f,2.65f);
                            a.duel=true;
                            if(!closeRun&&next> -7&&next<5)GiveSpace(a);
                        }
                    }else desired=Mathf.Max(desired,speed+available);
                    if(!a.passed&&next>5.2f&&abs>2.25f){
                        a.passed=true;OvertakeCount++;
                    }
                }
                if(a.attack<=0){a.wait=4;a.challenged=a.contest;}
            }
            // One protective move. Leave the full second line free and
            // unwind before the trailing car comes alongside.
            bool pressure=next>7&&next<20&&speed>a.speed-1.4f||chasing<12;
            if(a.defend<=0&&a.wait<=0&&a.attack<=0&&pressure&&next>7&&abs>4.1f&&speed-a.speed<5.5f&&
               ((wide&&a.rank==0)||(z>2830&&z<2870&&a.lane==1))){
                a.defend=1.22f;a.wait=5.5f;DefenseCount++;
            }
            if(a.defend>0){
                a.defend=Mathf.Max(0,a.defend-dt);
                if(next>6.7f&&abs>4.1f){
                    if(a.action==0)a.action=2;
                    lineGoal=-(a.style==1?1.28f:a.style==2?.94f:.72f)*Ramp(0,.26f,a.defend);
                    desired+=a.style==0?.22f:.55f;
                }else a.defend=0;
            }
            // A small missed turn-in on the scenic route. Shed speed,
            // correct the steering, then smoothly pick throttle back up.
            if(mistake&&!a.slipped&&a.rank!=4&&a.lane<0&&z>2880&&z<2915&&abs>5.4f&&speed>18){
                a.slipped=true;a.errorTime=.001f;MistakeCount++;
            }
            if(a.errorTime>0){
                float t=a.errorTime;
                a.action=t<.59f?3:4;
                float drift=Ramp(0,.54f,t)-Ramp(.54f,1.22f,t);
                float unwind=Ramp(.97f,1.23f,t)-Ramp(1.23f,1.52f,t);
                lineGoal=(a.style==1?1.28f:1.09f)*drift-.16f*unwind;
                desired-=drift*(a.style==0?4.15f:3.4f);
                PeakMistake=Mathf.Max(PeakMistake,Mathf.Abs(a.bias));
                a.errorTime+=dt;
                if(a.errorTime>1.53f){a.errorTime=0;RecoveryCount++;}
            }
            // Simultaneous launch is only allowed with separate corridors.
            // Build separation on the approach, never steer or push in air.
            if(a.lane==1&&z>2990&&z<Lip&&p.x>Centre+13&&abs<3.55f&&Mathf.Abs(next)<9){
                if(next>0)desired=Mathf.Max(desired,speed+2.65f);
                else desired=Mathf.Min(desired,Mathf.Max(31,speed-2.4f));
                GiveSpace(a);
            }
            float prev=a.bias;
            float rate=a.errorTime>0?3.45f:a.brush>0?1.65f:a.style==0?1.88f:2.38f;
            // Settle parallel before the mirrors reach one another.
            if(a.duel&&a.brush<=0&&lineGoal>prev&&side<0)rate=1.29f;
            a.bias=Mathf.MoveTowards(prev,lineGoal,dt*rate);
            float yaw=(a.bias-prev)/Mathf.Max(.05f,dt*a.speed);
            a.curveYaw=Mathf.MoveTowards(a.curveYaw,Mathf.Clamp(yaw,-.095f,.095f),dt*.44f);
            return a.duel;
        }
        // Only the isolated, horizontal through deck qualifies.
        bool SafeDeck(Vector3 player,R161Flight ride){
            return Running&&ride&&!Protected(ride)&&ride.Wheels>=3&&ride.Lane==0&&
                player.z>=2990&&player.z<=3182&&Mathf.Abs(player.y-126)<.55f&&
                Mathf.Abs(player.x-Centre)<5.5f&&body&&!body.isKinematic&&
                Vector3.Dot(driver.transform.forward,frame.forward)>.992f&&
                Mathf.Abs(Vector3.Dot(body.velocity,frame.right))<4.5f;
        }
        void FixedUpdate(){
            if(pulseTime<=0)return;
            var ride=R161Flight.Current;
            if(!driver||!body||!roster||roster.CurrentCar!=driver||!frame||
                !(courseRub?SafeRub(ride):SafeDeck(frame.InverseTransformPoint(body.position),ride))){
                pulseTime=0;return;
            }
            pulseTime=Mathf.Max(0,pulseTime-Time.fixedDeltaTime);
            float step=pulse*(1-Ramp(0,.18f,pulseTime));
            if(pulseApplied==0&&step!=0){
                PushCount++;
                R167Grip.Contact(driver,pulse,yawKick,LastImpactKind);
            }
            body.AddForce(pushAxis*(step-pulseApplied),ForceMode.VelocityChange);
            // The reaction is bounded and applied to the chassis only.
            // Apply equal, opposite yaw increments during the same pulse.
            if(yawKick!=0){
                float wave=Mathf.Sin(Mathf.PI*Mathf.Clamp01(1-pulseTime/.18f));
                float target=wave*yawKick;
                body.AddTorque(body.transform.up*(target-lastYaw),ForceMode.VelocityChange);
                lastYaw=target;
            }
            pulseApplied=step;
            PeakPush=Mathf.Max(PeakPush,Mathf.Abs(step));
        }
        void StopRace(){
            ThroughRace=false;grid=false;
            if(!Running)return;
            pulseTime=0;Running=false;JumpOpen=false;RequestBridge=false;R161Isles.SetRivalGap(false);
            if(group)group.SetActive(false);
        }
        void OnDisable(){
            StopRace();if(Current==this)Current=null;
        }
        void OnDestroy(){
            if(group)Destroy(group);
            if(shadow)Destroy(shadow);
        }
    }
}
