using System;
using UnityEngine;
using UnityEngine.Rendering;
using D=VRRacing.Desktop.R198Desert;
using S=VRRacing.Desktop.R195Session;
using P=VRRacing.Desktop.R196Practice;
using C=VRRacing.Desktop.R164Course;

namespace VRRacing.Desktop
{
    // NEW R14.59. One short-course grid. The normal seven-stage AI and records
    // stay dormant while this independently timed route owns the race clock.
    [DisallowMultipleComponent]
    public sealed class R199SandRace:MonoBehaviour
    {
        [Serializable] sealed class Pilot
        {
            public float station,speed,lane,goal,spin,decision,finish=-1,brake;
            public bool ahead;
            public int outPlace;
            public float cut;
            public float steer,shove,recovery,commit,hold;
            public int intent;
        }
        [Serializable] sealed class State
        {
            public int version=2,cars,passes,kind,laps,gates;
            public bool caught;
            public float elapsed;
            public Pilot[] rivals;
        }
        const float Start=D.StartAt;
        static float End=>R200Event.EndAt;
        static bool Knockout=>R200Event.Kind==2;
        static bool Chase=>R200Event.Kind==3;
        static float Gap(float delta)=>R200Event.Circuit?R200Circuit.Gap(delta):delta;
        // NEW R14.60. Stations remain unwrapped for standings. Only the
        // collision envelope and visibility wrap across the circuit seam.
        public static bool PlayerOut=>Racing&&current&&current.outPlace!=0;
        public static bool Eliminated(int id)=>Racing&&current&&current.Out(id)!=0;
        public static float CutAt(int id)=>!Eliminated(id)?-1:id==-1?current.cut:current.state.rivals[id].cut;
        public static int GateIndex=>Racing&&current?current.state.gates:0;
        public static int Remaining=>Cars-GateIndex;
        public static float NextGate=>Knockout&&Remaining>2?Start+(End-Start)*(GateIndex+1)/(Cars-1):End;
        public static float GateGap=>Racing&&current?Mathf.Max(0,NextGate-current.Leader()):0;
        public static int Target=>0;
        public static float TargetGap=>Racing&&current&&Chase?current.state.rivals[Target].station-current.player:0;
        public static bool ChaseWon=>Racing&&current&&Chase&&current.crossed>=0&&current.Ahead(-1,Target);
        public static bool ChaseCaught=>Racing&&current&&Chase&&(current.state.caught||ChaseWon);
        static int count=1;
        static State resume;
        static R199SandRace current;
        public static int Cars=>D.Active?count:1;
        public static bool Racing=>Cars>1;
        public static int Rank=>Racing&&current?current.place:1;
        public static int Passes=>Racing&&current?current.state.passes:0;
        public static int Finishers=>Racing&&current?current.finished:0;
        internal static int Models=>Racing&&current?current.mounted:0;
        public static int DriverAt(int oneBased)=>current&&oneBased>=1&&oneBased<=Cars?current.order[oneBased-1]:-2;
        public static float FinishTime(int id)=>!current?-1:id==-1?current.crossed:
            (uint)id<(uint)current.state.rivals.Length?current.state.rivals[id].finish:-1;
        public static Vector3 WorldPosition(int id)=>current&&(uint)id<(uint)current.state.rivals.Length&&current.models[id]?
            current.models[id].transform.position:Vector3.zero;
        public static float Station(int id)=>current&&(uint)id<(uint)current.state.rivals.Length?current.state.rivals[id].station:Start;

        static bool Allowed(int n)=>n==1||n==4||n==6||n==8;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState(){Select(1);current=null;}
        internal static void Select(int n){count=Allowed(n)?n:1;resume=null;}
        public static void Cycle(int dir){
            if(R200Event.Kind>0){
                if(R200Event.Kind!=4)Select(4+2*((count/2-2+3+(dir<0?-1:1))%3));
                return;
            }
            int k=count==1?0:count/2-1;
            k=(k+4+(dir<0?-1:1))%4;
            Select(k==0?1:2*(k+1));
        }
        public static string Snapshot(){
            if(!D.Active||PlayerOut)return "";
            if(!Racing)return "solo-1";
            return current&&current.state!=null?JsonUtility.ToJson(current.state):"";
        }
        // Consume only the snapshot for this heat. Restart always builds a fresh grid.
        public static bool Restore(string json){
            resume=null;
            if(!D.Active)return false;
            if(!Racing)return string.IsNullOrEmpty(json)||json=="solo-1";
            try{
                if(string.IsNullOrEmpty(json)||json.Length>32768)return false;
                var saved=JsonUtility.FromJson<State>(json);
                // v1 was the single straight-line race. A v1 grid can
                // never resume into a different event or a circuit.
                if(saved==null||!((saved.version==1&&R200Event.Kind==0)||saved.version==2)||
                    saved.kind!=R200Event.Kind||saved.laps!=(R200Event.Circuit?R200Event.Laps:0)||
                    saved.gates<0||saved.gates>(Knockout?count-2:0)||(!Chase&&saved.caught)||
                    saved.cars!=count||saved.passes<0||
                    saved.rivals==null||saved.rivals.Length!=count-1||!(saved.elapsed>=0&&saved.elapsed<86400))return false;
                int mask=0;
                foreach(var a in saved.rivals){
                    if(a==null||!(a.station>=Start-14&&a.station<=End&&a.speed>=0&&a.speed<=90&&
                       Mathf.Abs(a.lane)<=8.5f&&Mathf.Abs(a.goal)<=8.5f&&a.spin>=0&&a.spin<=6.29f&&
                       a.brake>=0&&a.brake<=1&&Mathf.Abs(a.decision)<=2&&
                       Mathf.Abs(a.steer)<=6&&Mathf.Abs(a.shove)<=2&&a.recovery>=0&&a.recovery<=1&&
                       a.commit>=0&&a.commit<=2&&a.hold>=0&&a.hold<=5&&(uint)a.intent<=2&&
                       (a.station<End?a.finish==-1:a.finish>0&&a.finish<=saved.elapsed+.001f)))return false;
                    if(a.outPlace!=0){
                        int index=count-a.outPlace;
                        if(index<0||index>=saved.gates||a.finish>=0||!(a.cut>0&&a.cut<=saved.elapsed)||
                            (mask&(1<<index))!=0)return false;
                        mask|=1<<index;
                    }else if(a.cut!=0)return false;
                }
                if(mask!=(1<<saved.gates)-1)return false;
                saved.version=2;resume=saved;return true;
            }catch(ArgumentException){return false;}
        }
        State state;
        readonly int[] order=new int[8];
        readonly R163Models[] models=new R163Models[7];
        readonly MeshRenderer[] shadows=new MeshRenderer[7];
        Mesh shadow;
        int place,finished,mounted,outPlace;
        float cut;
        float crossed=-1,lastPlayer=Start,player,side,velocity;
        bool protectedView,holding;
        static float Lane(int index)=>index==0?-6.4f:index==1?-3.35f:index==2?3.35f:6.4f;

        // NEW R14.61. Counts are per grid session. Impulses are never restored
        // across a pause/reload, so a saved contact cannot hit the driver twice.
        public static int PlayerHits=>Racing&&current?current.playerHits:0;
        public static int RivalHits=>Racing&&current?current.rivalHits:0;
        public static int Attacks=>Racing&&current?current.attacks:0;
        public static int Defenses=>Racing&&current?current.defenses:0;
        public static int Returns=>Racing&&current?current.returns:0;
        public static float PeakPush=>Racing&&current?current.peakPush:0;
        public static float Offset(int id)=>Racing&&current&&(uint)id<(uint)current.state.rivals.Length?current.state.rivals[id].lane:0;
        internal static Transform Root201(int id)=>Racing&&current&&(uint)id<(uint)current.state.rivals.Length&&current.models[id]?current.models[id].transform:null;
        internal static float Speed201(int id)=>Racing&&current&&(uint)id<(uint)current.state.rivals.Length?current.state.rivals[id].speed:0;
        int playerHits,rivalHits,attacks,defenses,returns,level;
        float peakPush,playerLock,lateralVelocity,lastSide;
        readonly float[] pairUntil=new float[64];

        PG.CarController driver;
        Rigidbody chassis;
        Vector3 pushAxis;
        float push,pushAge;
        int pushKind;
        const float PulseTime=.16f;
        bool Protected=>protectedView||level==0;
        bool CanPush(){
            var race=R164Race.Current;
            return !Protected&&!UnityEngine.XR.XRSettings.isDeviceActive&&
                current==this&&Racing&&driver&&driver.isActiveAndEnabled&&!driver.FlightHold&&
                chassis&&!chassis.isKinematic&&race&&!race.ContactProtected&&race.Started&&
                !S.Blocked&&!P.Completed&&!C.Relocated&&outPlace==0&&crossed<0&&
                !R199Resume.Pending&&Time.timeScale>0;
        }
        // One finite, horizontal pulse on the real chassis. The same impulse
        // is integrated across fixed ticks at every display frame rate.
        void FixedUpdate(){
            if(push<=0)return;
            if(!CanPush()){push=0;return;}
            float u=pushAge/PulseTime;
            pushAge=Mathf.Min(PulseTime,pushAge+Time.fixedDeltaTime);
            float v=pushAge/PulseTime;
            if(u==0){
                R167Grip.Contact(driver,push,0,pushKind);
                playerHits++;peakPush=Mathf.Max(peakPush,push);
            }
            chassis.AddForce(pushAxis*(push*(v*v*(3-2*v)-u*u*(3-2*u))),ForceMode.VelocityChange);
            if(v>=1)push=0;
        }
        bool Strike(int i,int j,bool rear,float sign,float closure,float strength,bool onscreen){
            if(j>=0&&(!onscreen||Mathf.Abs(Gap(Progress(i)-player))>52))return true;
            if(j<0&&(push>0||!CanPush()||velocity<3||Mathf.Abs(side)>7.4f))return false;
            var model=models[i];
            if(!model)return j>=0;
            var a=state.rivals[i];
            var right=C.Right(a.station);
            var axis=(rear?Vector3.Cross(right,Vector3.up):right)*sign;
            int kind=rear?2:1;
            Vector3 point=Asphalt(a.station,a.lane)+Vector3.up*.52f+axis*(rear?model.HalfLength:model.HalfWidth);
            if(j<0){
                // No sideways kick into a wall or a third car. A rear impact
                // may only reduce closing speed, never act as a boost pad.
                if(!rear){
                    if(sign*side>6.1f)return false;
                    for(int k=0;k<state.rivals.Length;k++){
                        var b=state.rivals[k];
                        if(k!=i&&b.finish<0&&b.outPlace==0&&Mathf.Abs(Gap(b.station-player))<5.7f&&
                           (b.lane-side)*sign>0&&Mathf.Abs(b.lane-side)<3.8f)return false;
                    }
                }
                float dv=strength,yaw=0;
                // Centre-of-mass transfer only. These roads have no flight
                // controller and never use flight mode to choose an impulse.
                R167Grip.ResolveImpulse(chassis.mass,model.Slot==9?1200:1400,0,0,
                    kind,level,closure,ref dv,ref yaw);
                if(dv<=0)return false;
                push=Mathf.Min(Mathf.Min(dv,closure*.45f),level==1?.48f:.86f);
                pushAxis=axis;pushKind=kind;pushAge=0;
            }
            R166Impact.Emit(i,point,axis,strength,kind,j<0,j);
            return true;
        }

        internal static void Create(GameObject road){
            if(!Racing)return;
            current=road.AddComponent<R199SandRace>();
            current.Prepare();
            resume=null;
        }
        void Prepare(){
            var bank=Resources.Load<R09AudioBank>("R09Mix");
            shadow=new Mesh{name="R199 sand tyre contact"};
            shadow.vertices=new[]{new Vector3(-1.3f,.021f,-2.35f),new Vector3(-1.3f,.021f,2.35f),
                new Vector3(1.3f,.021f,2.35f),new Vector3(1.3f,.021f,-2.35f)};
            shadow.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            shadow.triangles=new[]{0,1,2,2,3,0};shadow.UploadMeshData(true);
            state=resume??new State{cars=count,kind=R200Event.Kind,laps=R200Event.Circuit?R200Event.Laps:0,rivals=new Pilot[count-1]};
            for(int i=0;i<count-1;i++){
                if(resume==null){
                    // Player in the centre. Grid has 16 m of road behind the line.
                    float offset=i==0?15:i==1?12:i==2?(count==8?6:-1):i==3?-1:i==4?-4:i==5?-9:-12;
                    if(Chase&&i==Target)offset=42;
                    float lane=i==0?-3:i==1?3:i==2?-6:i==3?6:i==4?-3:i==5?3:-6;
                    lane+=Mathf.Sign(lane)*.35f;
                    state.rivals[i]=new Pilot{station=Start+offset,lane=lane,goal=lane,ahead=offset>0,decision=.7f+i*.04f};
                }
                var go=new GameObject("R199 • "+R198Drivers.Name(i));
                go.transform.SetParent(transform,false);
                go.SetActive(false);
                var model=models[i]=R163Models.Fit(go.transform,i,i==3||i==4?models[i-2]:null);
                if(!model){Debug.LogError("R199 sand car unavailable "+i);continue;}
                mounted++;
                if(!bank||!bank.contact)continue;
                var pad=new GameObject("Contact");pad.transform.SetParent(go.transform,false);
                pad.AddComponent<MeshFilter>().sharedMesh=shadow;
                var layer=shadows[i]=pad.AddComponent<MeshRenderer>();
                layer.sharedMaterial=bank.contact;
                layer.shadowCastingMode=ShadowCastingMode.Off;layer.receiveShadows=false;
                layer.lightProbeUsage=LightProbeUsage.Off;layer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
            holding=true;playerLock=state.elapsed+(resume!=null?1:2);Sort(Start);
            if(S.Testing)Debug.Log($"R199 SAND cars={count} models={mounted} restored={resume!=null} clock={state.elapsed:F3}");
        }
        void OnDestroy(){
            if(current==this)current=null;
            if(shadow)Destroy(shadow);
        }

        public static void Tick(R164Race owner,PG.CarController driver,bool xr){
            if(!Racing||!current||!owner||!driver||!C.Ready||!P.Ready)return;
            if(current.driver!=driver){
                current.driver=driver;current.chassis=driver.GetComponent<Rigidbody>();
                current.push=0;current.holding=true;
            }
            current.level=R164Race.ContactLevel;
            current.Step(owner,driver.transform.position,xr);
        }
        void Step(R164Race race,Vector3 car,bool xr){
            if(crossed>=0||outPlace!=0)return;
            protectedView=xr||race.ContactProtected;
            float at=Mathf.Clamp(race.Progress,Start-6,End);
            float nowSide=Vector3.Dot(car-C.Point(at),C.Right(at));
            side=nowSide;
            if(!race.Started||holding||C.Relocated){
                lastPlayer=at;lastSide=nowSide;velocity=lateralVelocity=0;holding=false;push=0;
                playerLock=Mathf.Max(playerLock,state.elapsed+1);
            }
            player=at;
            if(race.Started){
                float delta=race.Elapsed-state.elapsed;
                if(delta>0){
                    lateralVelocity=Mathf.Lerp(lateralVelocity,Mathf.Clamp((nowSide-lastSide)/delta,-10,10),1-Mathf.Exp(-14*delta));
                    velocity=Mathf.Lerp(velocity,Mathf.Clamp((at-lastPlayer)/delta,-15,80),1-Mathf.Exp(-10*delta));
                    // Restores may intentionally reset the clock to the last good
                    // checkpoint. Never manufacture a large catch-up movement.
                    if(delta>.5f)state.elapsed=race.Elapsed-.5f;
                    float start=state.elapsed;
                    int n=Mathf.Clamp(Mathf.CeilToInt((race.Elapsed-start)*30),1,16);
                    for(int i=1;i<=n;i++){
                        float f=(float)i/n;
                        player=Mathf.Lerp(lastPlayer,at,f);
                        side=Mathf.Lerp(lastSide,nowSide,f);
                        Advance(Mathf.Lerp(start,race.Elapsed,f),true);
                        if(outPlace!=0)break;
                    }
                }
                lastPlayer=at;lastSide=nowSide;side=nowSide;
                if(race.CompletedStages==1&&at>=End-.01f)crossed=race.Elapsed;
            }
            Sort(at);Draw(car);
            if(S.Testing&&(crossed>=0||outPlace!=0))Debug.Log($"R201 GRID kind={R200Event.Kind} field={Cars} level={level} protected={Protected} attacks={Attacks} defenses={Defenses} playerHits={PlayerHits} rivalHits={RivalHits} returns={Returns} peak={PeakPush:F3}");
            if(crossed>=0&&S.Testing)Debug.Log($"R199 SAND finish P={place} time={crossed:F3} finishers={finished} passes={state.passes}");
        }

        // Process only any drivers still racing, with the same integration,
        // pace and lane rules. The player time and place are already final.
        // No scene components, camera or physics are run outside the pause.
        public static bool Resolve(){
            var g=current;
            if(!Racing||!g||(g.crossed<0&&g.outPlace==0)||g.finished==count)return false;
            int before=g.finished;
            for(int i=0;i<45;i++)g.Advance(g.state.elapsed+1f/30,false);
            g.Sort(g.outPlace==0?End:g.player);
            return g.finished!=before;
        }
        float Progress(int i)=>i<0?player:state.rivals[i].station;
        int Out(int i)=>i==-1?outPlace:(uint)i<(uint)state.rivals.Length?state.rivals[i].outPlace:0;
        float Leader(){
            float far=outPlace==0?player:Start;
            foreach(var a in state.rivals)if(a.outPlace==0)far=Mathf.Max(far,a.station);
            return far;
        }
        // Each leader crossing ejects the current tail once. Subsequent gates
        // move forward, so reversing or reloading cannot repeat an ejection.
        void CutLast(float at){
            int loser=outPlace==0?-1:-2;
            for(int i=0;i<state.rivals.Length;i++){
                if(Out(i)!=0)continue;
                if(loser==-2||Progress(i)<=Progress(loser))loser=i;
            }
            if(loser==-2)return;
            int position=count-state.gates;
            if(loser<0){outPlace=position;cut=at;}
            else{
                var retired=state.rivals[loser];
                retired.outPlace=position;retired.cut=at;retired.speed=0;
            }
            state.gates++;
        }
        bool Ahead(int i,int j){
            int p=Out(i),q=Out(j);
            if(p!=0||q!=0)return p<q;
            float a=i<0?crossed:state.rivals[i].finish,b=j<0?crossed:state.rivals[j].finish;
            if(a>=0||b>=0)return a>=0&&(b<0||a<b||a==b&&i<j);
            return Progress(i)>Progress(j);
        }
        void Sort(float at){
            player=at;finished=state.gates+(crossed>=0?1:0);order[0]=-1;
            for(int i=0;i<state.rivals.Length;i++){
                if(state.rivals[i].finish>=0)finished++;
                int n=i+1;
                while(n>0&&Ahead(i,order[n-1])){order[n]=order[n-1];n--;}
                order[n]=i;
            }
            for(int i=0;i<=state.rivals.Length;i++)if(order[i]==-1){place=i+1;break;}
        }

        // Test predicted end-of-substep rectangles before enforcing the final
        // non-overlap guard. The contact normal points from i towards j. j=-1
        // is the player. Signed distances wrap, lap and finish positions don't.
        void Contact(int i,int j,float dt,bool live){
            var a=state.rivals[i];
            var b=j<0?null:state.rivals[j];
            if((b!=null&&(b.outPlace!=0||b.finish>=0||b.recovery>0))||a.recovery>0)return;
            int pair=i*8+(j<0?7:j);
            if(state.elapsed<pairUntil[pair])return;
            float vx=j<0?velocity:b.speed;
            float dz=Gap(Progress(j)-a.station+(j<0?-a.speed:vx-a.speed)*dt);
            float dx=(j<0?side:b.lane)-a.lane;
            float z=Mathf.Abs(dz),x=Mathf.Abs(dx);
            if(z>5.39f||x>2.54f)return;
            bool rear=z>4.05f&&x<2.06f;
            if(!rear&&(x<1.45f||z>4.05f))return;
            float sign=Mathf.Sign(rear?dz:dx);
            float closure=(rear?a.speed-vx:a.steer-(j<0?lateralVelocity:b.steer))*sign;
            if(closure<(rear?.76f:.52f))return;
            float strength=Mathf.Min(1,(rear?.22f+.073f*closure:.16f+.125f*closure)*(level==2?1.18f:1));
            if(!Strike(i,j,rear,sign,closure,strength,live))return;
            float kick=Mathf.Min(rear?2.35f:1.57f,closure*(rear?.39f:.46f))*(1+.09f*R170Weather.Wet);
            Respond(a,rear,-sign*kick);
            if(j<0)playerLock=state.elapsed+(level==2?.88f:1.25f);
            else{Respond(b,rear,sign*kick);rivalHits++;}
            pairUntil[pair]=state.elapsed+1.65f;
        }
        static void Respond(Pilot a,bool rear,float kick){
            if(rear)a.speed=Mathf.Clamp(a.speed+kick,0,72);
            else{
                a.shove=kick;
                a.speed=Mathf.Max(0,a.speed-.27f*Mathf.Abs(kick));
            }
            a.recovery=.48f+Mathf.Abs(kick)*.16f;
            a.commit=0;a.intent=0;a.goal=a.lane;
            a.decision=.13f;
        }

        // Choose one committed passing line or cover a pursuer before it
        // draws alongside. No second blocking move until the cooldown ends.
        int Contest(Pilot self,int id,bool includePlayer,out float blocker){
            float best=35;
            int intent=0;blocker=0;
            if(state.elapsed<1.8f||self.hold>0||self.recovery>0)return 0;
            for(int k=includePlayer?-1:0;k<state.rivals.Length;k++){
                if(k==id||k<0&&Protected)continue;
                var b=k<0?null:state.rivals[k];
                if(b!=null&&(b.finish>=0||b.outPlace!=0))continue;
                float gap=Gap(Progress(k)-self.station);
                float y=k<0?side:b.lane;
                float closure=self.speed-(k<0?velocity:b.speed);
                float span=Mathf.Abs(gap),offset=Mathf.Abs(y-self.lane);
                if(span>=best||offset>4.35f)continue;
                if(gap>5.9f&&gap<32&&offset<2.88f&&closure>.30f){
                    intent=1;
                }else if(level>0&&gap< -9&&gap> -24&&offset>1.1f&&closure<-.45f&&
                         span+closure*1.35f>8.5f&&self.station>Progress(k)&&
                         R198Drivers.Style(id)!=0){
                    intent=2;
                }else continue;
                best=span;blocker=y;
            }
            return intent;
        }
        void Choose(Pilot a,int id,int style,bool includePlayer){
            int move=Contest(a,id,includePlayer,out float target);
            float best=float.MaxValue,goal=a.goal;
            for(int k=0;k<5;k++){
                float lane=k==4?0:Lane(k);
                if(Mathf.Abs(lane-a.lane)>6.1f||k==4&&move==0&&Mathf.Abs(a.goal)>1)continue;
                float cost=Cost(a,id,lane,includePlayer);
                float offset=Mathf.Abs(lane-target);
                if(move==1&&offset<2.87f)cost+=9;
                if(move==2)cost+=Mathf.Min(4.1f,offset)*1.46f;
                if(cost<best){best=cost;goal=lane;}
            }
            float reach=Mathf.Abs(goal-a.lane);
            if(move!=0&&reach>1&&best<30&&
               (move==1?Mathf.Abs(goal-target)>2.87f:Mathf.Abs(goal-target)<Mathf.Abs(a.lane-target))){
                a.intent=move;
                a.commit=Mathf.Clamp(.47f+.23f*reach,.85f,1.75f);
                a.hold=a.commit+(move==2?2.65f:1.05f);
                if(move==1)attacks++;else defenses++;
            }
            a.goal=goal;a.decision=style==1?.28f:style==2?.39f:.5f;
        }

        // Score viable lanes against the next second of traffic. Reserve a
        // chosen lane until the manoeuvre completes to avoid paired cut-ins.
        float Cost(Pilot self,int id,float lane,bool includePlayer){
            float score=Mathf.Abs(lane-self.goal)*.42f+Mathf.Abs(lane)*.17f;
            for(int j=includePlayer?-1:0;j<state.rivals.Length;j++){
                if(j==id)continue;
                Pilot other=j<0?null:state.rivals[j];
                if(other!=null&&(other.finish>=0||other.outPlace!=0))continue;
                float y=j<0?side:other.lane;
                float gap=Gap(Progress(j)-self.station);
                if(gap>56||gap< -22)continue;
                float speed=j<0?velocity:other.speed;
                float future=gap+(speed-self.speed)*.83f;
                float width=j<0&&Protected?3.25f:2.52f;
                bool crossing=(lane-y)*(self.lane-y)<=0;
                if(crossing&&(Mathf.Abs(gap)<8||Mathf.Abs(future)<7))score+=90;
                if(Mathf.Abs(y-lane)>width&&(other==null||Mathf.Abs(other.goal-lane)>width))continue;
                if(Mathf.Abs(gap)<8||Mathf.Abs(future)<8)score+=75;
                else if(gap>0)score+=Mathf.Max(0,32-gap)*.25f+Mathf.Max(0,self.speed-speed)*.48f;
                else if(gap> -16)score+=2;
            }
            return score;
        }
        // If multiple cars move abreast at the same instant, a correction
        // from a later neighbour must not undo a distance check from an earlier
        // one. Test the complete set of occupied intervals, including their
        // boundaries. Free cars keep continuous steering and never enter here.
        bool ClearLane(Pilot self,float x,float y,bool includePlayer){
            if(Mathf.Abs(y)>8.05f)return false;
            if(includePlayer&&Mathf.Abs(Gap(x-player))<(Protected?5.95f:5.09f)&&Mathf.Abs(y-side)<(Protected?3.00f:2.37f))return false;
            foreach(var b in state.rivals){
                if(b!=self&&b.finish<0&&b.outPlace==0&&Mathf.Abs(Gap(x-b.station))<5.06f&&Mathf.Abs(y-b.lane)<2.37f)return false;
            }
            return true;
        }
        float ClearSide(Pilot self,float x,float intended,bool includePlayer){
            if(ClearLane(self,x,intended,includePlayer))return intended;
            float best=float.NaN,price=float.MaxValue;
            for(int j=includePlayer?-1:0;j<state.rivals.Length;j++){
                Pilot b=j<0?null:state.rivals[j];
                if(b==self||b!=null&&(b.finish>=0||b.outPlace!=0)||Mathf.Abs(Gap(Progress(j)-x))>6)continue;
                float mid=j<0?side:b.lane;
                float radius=j<0&&Protected?3.05f:2.41f;
                for(int sign=-1;sign<=1;sign+=2){
                    float candidate=mid+sign*radius;
                    float cost=Mathf.Abs(candidate-intended)+Mathf.Abs(candidate-self.lane);
                    if(cost<price&&ClearLane(self,x,candidate,includePlayer)){price=cost;best=candidate;}
                }
            }
            return best;
        }
        void Advance(float to,bool includePlayer){
            float dt=to-state.elapsed;
            if(dt<=0)return;
            if(level>0){
                for(int i=0;i<state.rivals.Length;i++){
                    var a=state.rivals[i];
                    if(a.finish>=0||a.outPlace!=0)continue;
                    if(includePlayer&&!Protected&&state.elapsed>=playerLock)Contact(i,-1,dt,true);
                    for(int j=i+1;j<state.rivals.Length;j++)Contact(i,j,dt,includePlayer);
                }
            }
            float wet=R170Weather.Wet;
            // NEW RC1. The circuit already has a braking envelope. Allow a
            // small margin for its repeated bends. No player-position multiplier.
            float tier=S.Difficulty==0?.910f:S.Difficulty==2?1.040f:.992f;
            float scale=(tier-(R200Event.Circuit?.011f:0))*(1-.112f*wet);
            for(int i=0;i<state.rivals.Length;i++){
                Pilot a=state.rivals[i];
                if(a.finish>=0||a.outPlace!=0)continue;
                int style=R198Drivers.Style(i);
                float x=a.station-Start;
                float desired=C.SpeedLimit(a.station);
                float grip=(style==1?9.8f:style==2?8.9f:8f)*(1-.26f*wet);
                // Brake before the two descending speed zones.
                if(!R200Event.Circuit&&x<1180)desired=Mathf.Min(desired,Mathf.Sqrt(900+2*grip*(1180-x)));
                if(!R200Event.Circuit&&x<1500)desired=Mathf.Min(desired,Mathf.Sqrt(400+2*grip*(1500-x)));
                // Rotate the small setup advantage across events instead of
                // giving one driver the fastest car across the whole calendar.
                int setup=(3*i+2*R200Event.Kind+1)%7-3;
                float ability=(style==2?.005f:style==1?.002f:-.009f)+.008f*setup;
                float pace=.031f*Mathf.Sin(x*.0067f+i*2.09f)+.011f*Mathf.Sin(x*.015f-i);
                desired*=scale*(1+ability+pace);
                if(!R200Event.Circuit){
                    if(style==2&&x>1450&&x<2900)desired+=.23f;
                    if(style==1&&x>=3800)desired+=.8f;
                    // The quarry gets a real head start and a measured cruise
                    // pace, never a hidden speed boost when the player passes.
                    if(Chase&&i==Target)desired*=S.Difficulty==0?.96f:S.Difficulty==1?.974f:.991f;
                }
                a.hold=Mathf.Max(0,a.hold-dt);
                a.commit=Mathf.Max(0,a.commit-dt);
                if(a.commit==0)a.intent=0;
                if(a.recovery>0){
                    a.recovery=Mathf.Max(0,a.recovery-dt);
                    if(a.recovery==0)returns++;
                    desired*=1-.054f*a.recovery;
                }
                a.decision-=dt;
                if(a.decision<=0&&a.commit==0&&a.recovery==0)Choose(a,i,style,includePlayer);
                float rate=(style==1?4.4f:3.5f)*(1-.17f*wet)*(a.intent==2?.84f:a.intent==1?1.06f:1);
                float steer=a.recovery>0?0:Mathf.Clamp((a.goal-a.lane)*3.7f,-rate,rate);
                a.steer=Mathf.MoveTowards(a.steer,steer,dt*(a.recovery>0?14:9));
                float goalX=Mathf.Clamp(a.lane+dt*(a.steer+a.shove),-8.05f,8.05f);
                a.shove=Mathf.MoveTowards(a.shove,0,dt*4.2f);
                float maxTravel=float.MaxValue;
                for(int j=includePlayer?-1:0;j<state.rivals.Length;j++){
                    if(j==i)continue;
                    Pilot other=j<0?null:state.rivals[j];
                    if(other!=null&&(other.finish>=0||other.outPlace!=0))continue;
                    float y=j<0?side:other.lane;
                    float gap=Gap(Progress(j)-a.station);
                    float lateral=goalX-y;
                    if(gap< -12||gap>40||Mathf.Abs(lateral)>3.7f)continue;
                    float width=j<0&&Protected?3.24f:2.49f;
                    if(Mathf.Abs(gap)<(j<0&&Protected?7:4.75f)&&Mathf.Abs(lateral)<width){
                        float sign=Mathf.Sign(a.lane-y);
                        // Do not turn back into the next car during recovery.
                        if(j<0&&Mathf.Abs(y+sign*width)>8.05f)sign=-sign;
                        float safe=y+sign*width;
                        goalX=Mathf.MoveTowards(goalX,safe,dt*5);
                        goalX=Mathf.Clamp(goalX,-8.05f,8.05f);
                        if(j<0||sign*(a.goal-safe)<0){a.goal=goalX;a.commit=0;}
                    }
                    if(gap<=0||Mathf.Abs(goalX-y)>=width)continue;
                    float frontSpeed=j<0?Mathf.Max(0,velocity):other.speed;
                    float rearGap=j<0&&Protected?7.1f:5.16f;
                    maxTravel=Mathf.Min(maxTravel,Mathf.Max(0,gap-rearGap));
                    desired=Mathf.Min(desired,Mathf.Max(0,frontSpeed+(gap-rearGap-1)*1.4f));
                    if(frontSpeed+1<a.speed&&gap<19)a.decision=Mathf.Min(.06f,a.decision);
                }
                float speed=a.speed;
                float accel=(style==1?7.8f:style==2?7.2f:6.9f)*(1-.25f*wet);
                a.speed=Mathf.MoveTowards(speed,desired,dt*(desired<speed?grip:accel));
                float ds=Mathf.Min(maxTravel,(a.speed+speed)*.5f*dt);
                // A quicker player can contact the tail of a slower car.
                // Transfer that displacement forwards if the lane is clear
                // instead of warping the slower car sideways across traffic.
                if(includePlayer&&Mathf.Abs(goalX-side)<(Protected?3:2.37f)){
                    float dz=Gap(a.station-player),limit=Protected?6:5.14f;
                    if(dz>2&&dz+ds<limit&&ClearLane(a,a.station+limit-dz,goalX,true)){
                        ds=limit-dz;
                        a.speed=Mathf.Min(72,Mathf.Max(a.speed,Mathf.Min(velocity,ds/dt)));
                    }
                }
                float safeLane=ClearSide(a,a.station+ds,goalX,includePlayer);
                if(float.IsNaN(safeLane)){
                    // Two occupied lanes can close on a third car during the
                    // same tick. Preserve the last free station until a gap
                    // exists; never displace the player's camera or car.
                    float want=ds;
                    for(int k=3;k>=0&&float.IsNaN(safeLane);k--){
                        ds=want*(.25f*k);
                        safeLane=ClearSide(a,a.station+ds,a.lane,includePlayer);
                    }
                    if(float.IsNaN(safeLane))safeLane=a.lane;
                    maxTravel=ds;
                }
                a.lane=safeLane;
                if(ds>=maxTravel)a.speed=Mathf.Min(a.speed,ds/dt);
                a.brake=Mathf.MoveTowards(a.brake,desired+1<speed?1:0,dt*6);
                if(a.station+ds>=End){
                    a.finish=Mathf.Lerp(state.elapsed,to,Mathf.Clamp01((End-a.station)/Mathf.Max(.00001f,ds)));
                    a.station=End;
                }else a.station+=ds;
                if(includePlayer){
                    if(a.ahead&&player-a.station>2.3f){a.ahead=false;state.passes++;}
                    else if(!a.ahead&&a.station-player>2.3f)a.ahead=true;
                    float radius=models[i]?models[i].Radius:.34f;
                    a.spin=Mathf.Repeat(a.spin+ds/radius,2*Mathf.PI);
                }
            }
            state.elapsed=to;
            if(Knockout&&state.gates<count-2&&Leader()>=NextGate)CutLast(to);
            if(Chase&&includePlayer&&player-state.rivals[Target].station>1.5f)state.caught=true;
        }
        static Vector3 Asphalt(float m,float lane)=>C.Point(m)+C.Right(m)*lane;
        // NEW R14.62. Capture the same orientation as Draw even while distance
        // culling disables the visible shell. No transform writes from recording.
        internal static bool ReplayPose202(int id,out Vector3 pos,out Quaternion rot,out float station){
            pos=Vector3.zero;rot=Quaternion.identity;station=Start;
            if(!current||current.state==null||(uint)id>=current.state.rivals.Length)return false;
            var a=current.state.rivals[id];
            if(a.outPlace!=0)return false;
            station=a.station+(a.finish>=0?(current.state.elapsed-a.finish)*a.speed:0);
            if(station>=End+125)return false;
            var shell=current.models[id];
            if(shell&&shell.gameObject.activeSelf){
                pos=shell.transform.position;rot=shell.transform.rotation;
            }else{
                pos=Asphalt(station,a.lane);
                var dir=(Asphalt(station+3,a.lane)-Asphalt(station-3,a.lane)).normalized;
                float yaw=Mathf.Clamp((a.steer+.84f*a.shove)/Mathf.Max(28,a.speed),-.122f,.122f);
                var forward=dir+C.Right(station)*yaw;
                if(forward.sqrMagnitude<.001f)return false;
                rot=Quaternion.LookRotation(forward,Vector3.up);
            }
            return true;
        }
        void Draw(Vector3 eye){
            for(int i=0;i<state.rivals.Length;i++){
                R163Models model=models[i];
                if(!model)continue;
                Pilot a=state.rivals[i];
                float s=a.station+(a.finish>=0?(state.elapsed-a.finish)*a.speed:0);
                if(a.outPlace!=0){
                    if(model.gameObject.activeSelf)model.gameObject.SetActive(false);
                    continue;
                }
                bool show=s<End+125&&Mathf.Abs(Gap(s-player))<(protectedView?265:390);
                if(!show&&s<End+125)model.transform.position=Asphalt(s,a.lane);
                if(show){
                    Vector3 pos=Asphalt(s,a.lane);
                    float d2=(eye-pos).sqrMagnitude;
                    // Last-resort close pass protection for reversals, spins or
                    // an instantaneous player recovery inside an AI body.
                    float along=Mathf.Abs(Gap(s-player)),across=Mathf.Abs(a.lane-side);
                    show=d2>(protectedView?8.4f:5.6f)&&!(along<5.05f&&across<(protectedView?2.75f:2.32f));
                    if(show){
                        var dir=(Asphalt(s+3,a.lane)-Asphalt(s-3,a.lane)).normalized;
                        float yaw=Mathf.Clamp((a.steer+.84f*a.shove)/Mathf.Max(28,a.speed),-.122f,.122f);
                        var forward=dir+C.Right(s)*yaw;
                        float steer=Mathf.Clamp(Vector3.Cross(dir,(C.Point(s+12)-C.Point(s)).normalized).y+yaw,-.4f,.4f);
                        model.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(forward,Vector3.up));
                        model.Pose(a.spin,steer,a.brake,-.012f*a.brake,d2);
                        if(shadows[i])shadows[i].enabled=d2<115*115;
                    }
                }
                if(model.gameObject.activeSelf!=show)model.gameObject.SetActive(show);
            }
        }
    }
}
