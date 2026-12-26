using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    // Independent, visual-only pacing for the three city liveries. Local
    // metres refer to the original R06 deck, never to the headset or its yaw.
    [DefaultExecutionOrder(1862)]
    public sealed class R162Rivals : MonoBehaviour
    {
        public static R162Rivals Current {get;private set;}
        public int Count=>Running?3:0;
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
        public int Lane(int i)=>i>=0&&i<3?cars[i].lane:0;
        public Vector3 LocalPosition(int i)=>i>=0&&i<3?cars[i].p:Vector3.zero;
        public float Speed(int i)=>i>=0&&i<3?cars[i].speed:0;
        public bool Airborne(int i)=>i>=0&&i<3&&cars[i].air;
        public float Progress(int i)=>i>=0&&i<3?cars[i].s:0;
        public float FinishTime(int i)=>i>=0&&i<3?cars[i].finishTime:-1;
        public int Rank(int i)=>i>=0&&i<3?cars[i].rank:-1;
        public int PlayerLane {get;private set;}
        public float PlayerProgress {get;private set;}
        public int RaceNumber {get;private set;}
        const float Lip=R161Isles.LipZ,Land=R161Isles.LandZ;
        const float Centre=R161Isles.CentreX;
        static readonly int Gear=Shader.PropertyToID("_Gear");
        sealed class Pace {
            public Transform root;
            public Material finish;
            public MeshFilter filter;
            public MeshRenderer contact;
            public int lane,rank,startLane;
            public bool air,flew,merged,finished,near;
            public float speed,s,spin,brake,sink,launch,airTime;
            public float finishTime=-1,ability,avoid;
            public Vector3 p;
        }
        readonly Pace[] cars={new Pace(),new Pace(),new Pace()};
        readonly Pace[] order=new Pace[3];
        readonly Mesh[] levels=new Mesh[2];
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
                foreach(var a in cars)if(a.lane==1&&a.p.z>=2998&&a.p.z<=3145)return true;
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
            var pack=Resources.Load<TextAsset>("R162Pack");
            var shader=Resources.Load<Shader>("R162Rival");
            var bank=Resources.Load<R09AudioBank>("R09Mix");
            if(!pack||!shader||!shader.isSupported||!bank||bank.liveries.Length<3){
                if(pack)Resources.UnloadAsset(pack);Debug.LogWarning("R162 rival sources unavailable");return;
            }
            using(var read=new BinaryReader(new MemoryStream(pack.bytes,false))){
                for(int j=0;j<2;j++)levels[j]=R10Fleet.Decode(read,"R162 812 "+j);
            }
            Resources.UnloadAsset(pack);
            group=new GameObject("R162 final sector rivals");group.transform.SetParent(frame,false);
            group.SetActive(false);
            shadow=new Mesh{name="R162 contact"};
            shadow.vertices=new[]{new Vector3(-1.32f,0,-2.34f),new Vector3(-1.32f,0,2.34f),
                                  new Vector3(1.32f,0,2.34f),new Vector3(1.32f,0,-2.34f)};
            shadow.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            shadow.triangles=new[]{0,1,2,2,3,0};shadow.UploadMeshData(true);
            for(int k=0;k<3;k++){
                var a=cars[k];var g=new GameObject("R162 812 "+(k+1));
                a.root=g.transform;a.root.SetParent(group.transform,false);
                a.finish=new Material(shader){name="R162 "+bank.liveries[k].name};
                a.finish.SetVector("_Pigment",bank.liveries[k].GetColor("_Tint"));
                a.filter=g.AddComponent<MeshFilter>();a.filter.sharedMesh=levels[1];
                Draw(g,a.finish);
                var pad=new GameObject("Axle contact");pad.transform.SetParent(a.root,false);
                pad.transform.localPosition=Vector3.down*.019f;
                pad.AddComponent<MeshFilter>().sharedMesh=shadow;
                a.contact=Draw(pad,bank.contact);
            }
            built=true;
            Debug.Log("R162 rivals ready 3 shared 812 proxies");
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
            float ready=Ramp(2510,2770,p.z);
            float spread=track*(6.45f+1.15f*ready);
            if(p.z<2765)return p+across*(spread+(a.lane==0?-3.24f*ready:0)+a.avoid);
            float z=p.z;
            // Fold in the outside line before the old barrier ends. Widen
            // only when the island has its full six metre shoulder.
            float offset=7.6f-4.7f*(Ramp(2855,2920,z)-Ramp(3260,3320,z))
                       +.89f*(Ramp(2943,2998,z)-Ramp(3205,3242,z));
            var pos=R161Isles.DrivePath(a.lane,z);
            float centreTrack=Mathf.Lerp(-3.24f,mainLine,Ramp(3002,3188,z));
            pos.x+=(a.lane==0?centreTrack:offset*track)+a.avoid;
            pos=Vector3.Lerp(p+across*(spread+(a.lane==0?-3.24f:0)+a.avoid),pos,Ramp(2765,2835,z));
            if(z>3845)pos.x+=a.lane*10*Ramp(3845,3878,z);
            return pos;
        }
        void Begin(float at,float speed,Vector3 player){
            approach=player.z>2500;
            gridAt=at;mainLine=-3.65f;entrySpeed=turnLoss=0;
            released=!approach&&speed>1;seedBridge=false;RequestBridge=false;
            Position=3;DriverFinishPlace=LeadChanges=Passes=0;
            RaceNumber++;Running=true;committed=false;stopped=0;
            DecisionMask=MergeCount=FinishCount=Lifts=Landings=0;
            LaunchZ=LandingZ=0;ClosestPair=ClosestPlayer=999;previous=at;
            int head=(Mathf.FloorToInt(speed*.18f)+roster.CurrentIndex+RaceNumber)%3;
            for(int k=0;k<3;k++){
                var a=order[k]=cars[(head+k)%3];a.rank=k;
                a.startLane=a.lane=k==0?1:k==1?0:-1;
                a.s=at+(k==0?16.7f:k==1?7.4f:-15.0f);a.speed=released?speed:0;a.avoid=0;
                a.air=a.flew=a.finished=a.merged=false;
                a.finishTime=-1;
                a.sink=a.brake=a.spin=a.airTime=0;
            }
            if(player.z>2500)Decide(speed,player);
            group.SetActive(true);
        }
        void Decide(float speed,Vector3 player){
            committed=true;DecisionZ=player.z;
            // Reserve a unique route per rival. A driver attacking from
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
            for(int i=0;i<3;i++){
                var a=order[i];DecisionMask|=1<<(a.lane+1);
                // Per-driver engine trim sampled once, independent of player pace.
                a.ability=(Array.IndexOf(cars,a)-1)*.19f+Mathf.Clamp((gap-10)*.018f,-.12f,.12f);
                if(player.z>=2765)a.startLane=a.lane;
            }
        }
        void LateUpdate(){
            if(!built)return;
            var ride=R161Flight.Current;
            var current=roster?roster.CurrentCar:null;
            if(!ride||!current||!frame||!R161Isles.Ready){StopRace();return;}
            if(current!=driver){StopRace();driver=current;body=driver.GetComponent<Rigidbody>();}
            if(!body)return;
            var p=frame.InverseTransformPoint(driver.transform.position);
            if(p.z<42||p.z>3848||p.y< -5||p.y>159||ride.Recovering){StopRace();return;}
            float at=Locate(p);
            if((Road(at)-p).sqrMagnitude>42*42){StopRace();return;}
            var velocity=frame.InverseTransformDirection(body.velocity);
            float speed=Mathf.Clamp(Vector3.Dot(velocity,(Road(at+2)-Road(at-2)).normalized),0,68);
            PlayerProgress=at;PlayerLane=ride.Lane;
            if(Running&&(Mathf.Abs(previous-at)>22||(!released&&at<gridAt-2)))StopRace();
            if(!Running)Begin(at,speed,p);
            if(!committed&&p.z>2500)Decide(speed,p);
            float dt=Mathf.Clamp(Time.deltaTime,0,.08f);
            previous=at;
            if(speed<.3f)stopped+=dt;else stopped=0;
            if(p.z>2940&&p.z<3008)mainLine=Mathf.MoveTowards(mainLine,p.x<Centre-7?3.65f:-3.65f,dt*4.6f);
            if(!released&&speed>1&&(!approach||at-gridAt>=4)){
                released=true;entrySpeed=speed;
                // Direct grid starts give every car the same launch signal.
                // When starting from rest they each use their own acceleration.
                foreach(var a in cars)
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
            for(int i=0;i<3;i++){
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
            float free=committed?EaseThrough(q.z):0;
            float target=a.rank==0?17.2f:a.rank==1?7.3f:-13.8f;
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
                float rate=cruise+a.ability-demand;
                if(right)rate-=turnLoss*(Ramp(2862,2886,q.z)-Ramp(3013,3054,q.z));
                if(q.z<2765)rate=Mathf.Max(rate,40.46f+a.ability);
                if(q.z>3120)rate+=a.lane==0?.37f:right?1.25f:.63f;
                desired=Mathf.Lerp(desired,rate,free);
            }
            if(canJump&&q.z>Lip-18&&q.z<Lip)desired=Mathf.Clamp(desired,34,42);
            if(q.z>3695)desired=Mathf.Min(desired,Mathf.Sqrt(Mathf.Max(0,3880-q.z)*9));
            if(!released)desired=0;
            // No station clamp to the player or another opponent. Forecast a
            // closing pair along shared pavement and yield via braking only.
            if(released&&!a.air){
                var trackDirection=(Road(a.s+2)-Road(a.s-2)).normalized;
                var lateral=Vector3.Cross(Vector3.up,trackDirection).normalized;
                var posNow=Route(a,a.s);
                float separation=Vector3.Dot(posNow-player,lateral);
                float need=0;
                // Yield before a player cuts across the middle line.
                // Brake for closing speed, reserving room to decelerate
                // rather than correcting an already integrated position.
                if(lead<0&&lead>-23&&Mathf.Abs(separation)<5.25f){
                    float closing=Mathf.Max(0,a.speed-playerSpeed);
                    float margin=8.6f+.32f*closing+closing*closing/27;
                    if(-lead<margin&&Mathf.Abs(separation)<(a.lane==0&&player.z>2860&&player.z<2940?5.2f:3.3f))
                        desired=Mathf.Min(desired,Mathf.Max(0,playerSpeed+(-lead-8.6f)*.78f));
                }
                if(lead>=0&&lead<10&&Mathf.Abs(separation)<3.48f&&a.lane!=0)
                    desired=Mathf.Max(desired,playerSpeed+2.6f);
                if(Mathf.Abs(lead)<18&&Mathf.Abs(separation)<4.5f){
                    float dir=separation<0?-1:1;
                    float available=free>.96f?.65f:.52f;
                    if(a.lane*dir>0)available=.33f;
                    need=dir*Mathf.Clamp(3.62f-dir*separation+dir*a.avoid,0,available);
                    if(Mathf.Abs(separation)<2.86f){
                        if(lead<0)desired=Mathf.Min(desired,Mathf.Max(0,playerSpeed+(-lead-7.3f)*1.8f));
                        else if(lead<7.3f)desired=Mathf.Max(desired,playerSpeed+2.1f);
                    }
                }
                a.avoid=Mathf.MoveTowards(a.avoid,need,dt*1.46f);
                foreach(var rival in cars){
                    if(rival==a)continue;
                    float delta=rival.s-a.s;
                    if(delta<=0||delta>13)continue;
                    if(Mathf.Abs(Vector3.Dot(Route(rival,rival.s)-posNow,lateral))<3)
                        desired=Mathf.Min(desired,Mathf.Max(0,rival.speed+(delta-6.3f)*1.4f));
                }
            }
            float old=a.speed;
            if(!a.air)a.speed=Mathf.MoveTowards(a.speed,desired,dt*(desired>a.speed?8.35f:15));
            float next=Mathf.Min(a.s+a.speed*dt,4536-a.rank*3);
            float ds=next-a.s;a.s=next;
            float oldZ=q.z;
            var pos=Route(a,next);float z=pos.z;
            Vector3 tangent=Route(a,next+1)-Route(a,next-1);
            if(a.s>=4535-a.rank*3)a.speed=0;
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
            a.spin=Mathf.Repeat(a.spin+ds/.36f,Mathf.PI*2);
            float steer=Vector3.SignedAngle(tangent,Route(a,next+5)-pos,Vector3.up)*Mathf.Deg2Rad;
            a.brake=Mathf.MoveTowards(a.brake,old>a.speed+.002f?1:0,dt*6);
            a.p=pos+Vector3.up*.036f;
            a.root.SetLocalPositionAndRotation(a.p,Quaternion.LookRotation(tangent,Vector3.up));
            float d=(pos-player).sqrMagnitude;
            float near=R160Quality.Tier==0?19:R160Quality.Tier==1?42:65;
            if(a.near?d>(near+6)*(near+6):d<near*near){
                a.near=!a.near;a.filter.sharedMesh=levels[a.near?0:1];
            }
            a.finish.SetVector(Gear,new Vector4(a.spin,a.air?0:steer,a.brake,-a.sink));
            a.contact.enabled=!a.air&&d<125*125;
        }
        void StopRace(){
            if(!Running)return;
            Running=false;JumpOpen=false;RequestBridge=false;R161Isles.SetRivalGap(false);
            if(group)group.SetActive(false);
        }
        void OnDisable(){
            StopRace();if(Current==this)Current=null;
        }
        void OnDestroy(){
            if(group)Destroy(group);
            foreach(var m in levels)if(m)Destroy(m);
            foreach(var a in cars)if(a.finish)Destroy(a.finish);
            if(shadow)Destroy(shadow);
        }
    }
}
