// NEW R14.28. Player-only, handbrake-authorised slip and recovery control.
// Wheel and ArcadeDriftController supply tyre and keyboard input in this physics step.
using UnityEngine;
namespace VRRacing.Desktop
{
    [DisallowMultipleComponent]
    public sealed class R168Drift : MonoBehaviour
    {
        public static R168Drift Current {get;private set;}
        public int Slot {get;private set;}
        public int Entries=>m.entries;
        public int Transfers=>m.transfers;
        public int Catches=>m.catches;
        public int Direction=>m.dir;
        public bool Active=>m.dir!=0&&!m.settling;
        public bool Settling=>m.settling;
        public float TargetDeg=>m.dir*m.target;
        public float SlipDeg {get;private set;}
        public float PeakDeg=>m.peak;
        public float YawDeg {get;private set;}
        public float GripRear=>m.grip;
        public float Throttle=>m.throttle;
        public float RestoreSeconds=>m.lastSettle;
        public float CounterSeconds=>m.counter;
        public float RearTyreSlip {get;private set;}

        // BEGIN motion
        // Degrees at full pedal, rear tyre multiplier, lateral acceleration
        // budget (m/s²), steering response, rear recovery time, power sensitivity.
        internal readonly struct Tune {
            public readonly float angle,rear,arc,response,returnTime,power,yawLimit,reverseHold;
            public Tune(float a,float r,float c,float k,float t,float p,float maxYaw=2.66f,float change=.115f){
                angle=a;rear=r;arc=c;response=k;returnTime=t;power=p;yawLimit=maxYaw;reverseHold=change;
            }
        }
        internal static readonly Tune[] profiles={
            new Tune(33,.323f,21.5f,6.4f,.49f,.76f), // 812
            new Tune(36,.301f,19.8f,5.8f,.58f,.89f), // V8
            new Tune(29,.368f,20.6f,6.2f,.44f,.95f), // EV
            new Tune(30,.359f,22.8f,6.8f,.43f,.70f), // Hyper
            new Tune(28,.363f,20.2f,6.9f,.40f,.56f), // Pocket
            new Tune(32,.344f,22.0f,6.7f,.42f,.69f), // Rally
            new Tune(32,.336f,21.1f,6.2f,.50f,.73f), // Targa
            new Tune(29,.371f,23.2f,7.1f,.39f,.66f), // Track
            new Tune(37,.293f,20.9f,6.0f,.60f,.92f), // Widebody
            // The lighter PG86 turns faster than the 1.4 t cars on throttle.
            // Retain its high target angle while slowing the approach to it.
            new Tune(35,.353f,20.5f,6.05f,.46f,.81f,2.21f), // PG86
            new Tune(34,.327f,21.8f,6.4f,.47f,.81f), // S34
            new Tune(24,.419f,15.9f,4.9f,.68f,.53f,2.66f,.285f)  // GMS
        };
        internal struct Motion {
            internal int dir,entries,catches,transfers;
            internal bool settling;
            internal float target,grip,throttle,peak,counter,lastSettle,steer,angleCap;
            internal float turnRate,yawAccel,lateral,drag,blend;
            internal float reverse,life,release,caught,steady,lockout,unload;
            internal void Reset(){
                dir=0;settling=false;target=turnRate=yawAccel=lateral=drag=blend=0;
                grip=1;reverse=life=release=caught=steady=lockout=unload=0;
            }
            internal bool Step(Tune p,float dt,float speed,float beta,float yaw,float courseYaw,
                     float wheel,float gas,float brake,bool held,bool keyStart,float keyTurn,
                     bool legal,bool wall,bool soft,float tyre){
                if(!legal||dt<=0||speed<2.9f){Reset();return false;}
                float abs=Mathf.Abs(beta);
                if(dir==0){
                    if(wall||brake>.15f||(!held&&!keyStart)||
                        (Mathf.Abs(wheel)<.085f&&!keyStart&&abs<6))return false;
                    dir=keyStart?(keyTurn>0?1:-1):Mathf.Abs(wheel)>=.085f?(wheel>0?1:-1):(beta>0?-1:1);
                    throttle=gas;steer=wheel;lastSettle=-1;entries++;
                    turnRate=courseYaw;
                }
                life+=dt;
                throttle=Mathf.MoveTowards(throttle,gas,dt*(gas>throttle?4.6f:6.9f));
                steer=Mathf.MoveTowards(steer,wheel,dt*(wheel*steer<0?13f:8.5f));
                lockout=Mathf.Max(0,lockout-dt);
                peak=Mathf.Max(peak,abs);
                float slip=-beta*dir;
                float inside=steer*dir;
                bool opposing=wheel*dir<-.105f;
                bool correct=opposing&&slip>3.2f;
                if(correct){counter+=dt;caught+=dt;}
                // A tap still has enough time to load the front axle; braking,
                // lifting the steering key or grazing a wall always cancels the kick.
                bool flick=life<.188f&&inside>.09f&&!opposing;
                bool stop=brake>.14f||wall||abs>51f||speed<3.4f;
                if(stop||(!held&&!flick))settling=true;
                else if(settling&&held&&Mathf.Abs(wheel)>.15f){
                    settling=false;steady=release=0;
                }
                reverse=opposing&&held&&!settling&&lockout<=0 ? reverse+dt : 0;
                // A brief countersteer catches a slide. Sustained opposite lock
                // with the brake still held requests the next bend near neutral.
                if(reverse>p.reverseHold&&slip<(p.yawLimit<2.4f?10f:7.2f)&&abs<11&&Mathf.Abs(yaw)<1.45f){
                    dir=-dir;transfers++;lockout=.235f;
                    reverse=caught=target=0;life=.1f;inside=-inside;slip=-slip;
                }
                // R14.29. On the two sensitive racks keep the tyres loaded
                // across a rapid reversal. React to driver input only, with
                // no knowledge of the lane or scripted manoeuvre.
                bool light=p.yawLimit<2.4f;
                bool utility=p.reverseHold>.24f;
                bool reversal=(light||utility)&&held&&(reverse>.052f||lockout>.09f);
                unload=Mathf.MoveTowards(unload,reversal?1f:0f,dt*(reversal?14f:4f));
                float fast=Mathf.InverseLerp(20,49,speed);
                float low=.58f+.42f*Mathf.InverseLerp(3.4f,12.8f,speed);
                float power=throttle*(.82f+.18f*throttle);
                angleCap=p.angle*(1-.45f*fast)*low*(soft?.68f:1);
                float drive=.46f+.54f*power;
                float into=Mathf.Clamp01(inside);
                float requested=angleCap*drive*(.62f+.38f*into);
                if(opposing)requested=0;
                if(settling){
                    release+=dt;
                    requested=0;
                    if(abs<2.8f&&Mathf.Abs(yaw-courseYaw)<.35f)steady+=dt;
                    else steady=0;
                    if((steady>.065f&&release>.10f)||release>1.35f){
                        if(steady>.065f){lastSettle=release;if(caught>.048f)catches++;}
                        Reset();return false;
                    }
                }
                float fall=p.returnTime*(soft?.8f:1);
                float unwind=Mathf.Clamp01(release/fall);
                blend=settling?Mathf.MoveTowards(blend,0,dt*(1+1.14f*(correct?1:0))/fall):
                    Mathf.MoveTowards(blend,1,dt*9.5f);
                target=Mathf.MoveTowards(target,requested,dt*(opposing||settling?165:120)*(soft?.72f:1));
                float pressure=p.rear+.115f*(1-power)+.06f*fast+(soft?.10f:0);
                pressure-=.043f*tyre*power*p.power;
                if(correct)pressure+=.108f;
                grip=Mathf.Lerp(1,Mathf.Clamp(pressure,.25f,.68f),blend);
                // Limit curvature by vehicle speed. Feed the measured heading
                // rate back to the lateral controller; yaw tracks body slip.
                // At full lock the tyres need capacity for sliding, not just
                // heading change. Taper the extra turn as steering saturates.
                float curve=p.arc*(.61f+.32f*into)*(.87f+.13f*power)*(soft?.80f:1);
                if(opposing)curve*=Mathf.Lerp(.68f,.16f,Mathf.Clamp01(-inside));
                float goal=dir*Mathf.Min(curve/Mathf.Max(7,speed),soft?1.12f:1.66f);
                if(settling)goal=courseYaw;
                turnRate=Mathf.MoveTowards(turnRate,goal,dt*(soft?3.1f:5.6f));
                float gain=p.response*(soft?.78f:1);
                float err=(beta+dir*target)*Mathf.Deg2Rad;
                float cap=soft?1.42f:p.yawLimit;
                // If the chassis still yaws into the old bend after release,
                // don't follow that stale heading rate against the driver's
                // correction. Roll out once the lateral velocity has caught up.
                float catchDemand=settling&&opposing&&!stop?
                    Mathf.Clamp01(-wheel*dir*1.8f)*Mathf.Clamp01(.2f+release*8f):0;
                // The heavy GMS has short steering travel and crosses a small
                // sideslip angle early. Let the previous turn unload before
                // feeding in lateral force and yaw on the opposite lock.
                float heavy=Mathf.InverseLerp(.115f,.285f,p.reverseHold);
                float transfer=heavy*Mathf.Clamp01(lockout/.22f);
                float remaining=Mathf.Max(0,dir*courseYaw);
                float neutralise=remaining*catchDemand*(soft?.54f:.83f);
                float desired=Mathf.Clamp(courseYaw+gain*err-dir*neutralise,-cap,cap);
                if(transfer>0)desired*=1-.69f*transfer;
                float limit=(soft?7.5f:14f)*(wall?.38f:1);
                yawAccel=Mathf.Clamp((desired-yaw)*(correct?17:13),-limit,limit);
                float speedErr=(turnRate-courseYaw)*speed;
                lateral=Mathf.Clamp(speedErr*.85f+curve*dir*.46f,-curve,curve)*blend;
                drag=(.64f+Mathf.InverseLerp(4,31,abs)*2.3f+fast*3.3f)*(1-.56f*power*p.power)*blend;
                if(heavy>0&&!settling){
                    float loading=Mathf.Max(transfer,heavy*Mathf.Clamp01(reverse*9));
                    drag+=loading*3.3f*Mathf.InverseLerp(6f,14f,speed);
                    lateral*=1-.76f*transfer;
                }
                if(unload>0f){
                    float x=unload*Mathf.InverseLerp(6f,14f,speed);
                    // Progressive return of rear lateral capacity and scrub
                    // before the tyre takes load on the other shoulder.
                    drag+=x*(utility?12f:11f);
                    grip=Mathf.Lerp(grip,1f,x*(utility?.47f:0.4f));
                    float limitRate=utility?.88f:1.10f;
                    float stabilize=Mathf.Clamp((Mathf.Clamp(courseYaw,-limitRate,limitRate)-yaw)*12f,-limit,limit);
                    yawAccel=Mathf.Lerp(yawAccel,stabilize,x*(soft?.72f:utility?.81f:(lockout>0f?0.9f:0.6f)));
                    if(lockout>0f)lateral*=1-.85f*x;
                }
                if(settling){
                    lateral=-dir*Mathf.Min(soft?3.5f:6f,neutralise*speed*.53f);
                    drag*=.35f;
                    yawAccel*=1-.75f*unwind;
                }
                return true;
            }
        }
        // END motion

        Motion m;
        Rigidbody body;
        PG.CarController driver;
        ArcadeDriftController owner;
        readonly PG.Wheel[] wheels=new PG.Wheel[4];
        readonly float[] asym=new float[4];
        public static void Install(PG.CarController c,ArcadeDriftController d,int slot,WheelCollider[] hubs){
            if(!d||!c||c.GetComponent<R168Drift>()||(uint)slot>=profiles.Length)return;
            var r=c.gameObject.AddComponent<R168Drift>();
            r.driver=c;r.body=c.GetComponent<Rigidbody>();r.owner=d;r.Slot=slot;
            foreach(var wc in hubs){
                var v=c.transform.InverseTransformPoint(wc.transform.position);
                int k=(v.z<0?2:0)+(v.x>0?1:0);
                r.wheels[k]=wc.GetComponent<PG.Wheel>();
                r.asym[k]=wc.sidewaysFriction.asymptoteSlip;
            }
            d.SlideModel=r;
            // Keep the PG86 centre below the original high roll axis.
            // Set once per installation; switching cars reuses this component.
            if(slot==9)r.body.centerOfMass-=Vector3.up*.085f;
            r.m.Reset();
        }
        float catchWindow;
        // Stabilise the transition out of a sustained lock reversal. Use
        // ground load and slip, never route, rank, lap or lane information.
        void FixedUpdate(){
            if(Slot!=9||driver==null||!body)return;
            if(m.lockout>.05f&&m.dir!=0)catchWindow=2.12f;
            if(catchWindow<=0)return;
            catchWindow-=Time.fixedDeltaTime;
            if(body.isKinematic||driver.FlightHold||R164Course.Relocated){catchWindow=0;return;}
            if(m.dir!=0&&!m.settling)return;
            int grounded=0;
            for(int i=0;i<4;i++)if(wheels[i]&&wheels[i].IsGrounded)grounded++;
            if(grounded<3)return;
            var t=body.transform;
            var up=t.up;
            var v=Vector3.ProjectOnPlane(body.velocity,up);
            float along=Vector3.Dot(v,t.forward);
            if(along<5)return;
            float slip=Mathf.Atan2(Vector3.Dot(v,t.right),along);
            float r=Vector3.Dot(body.angularVelocity,up);
            float x=Mathf.Clamp01(catchWindow*3)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.048f,.22f,Mathf.Abs(slip)));
            float rate=Mathf.Clamp(slip*49.3f,-10f,10f);
            float brake=Mathf.Clamp01((Mathf.Abs(r)-1.04f)*.96f);
            body.AddTorque(up*(rate-Mathf.Sign(r)*brake*3f)*x,ForceMode.Acceleration);
            var side=Vector3.Cross(up,v.normalized);
            body.AddForce((-Mathf.Sign(slip)*side*(5.075f)-v.normalized*1.75f)*x,ForceMode.Acceleration);
        }
        void OnEnable(){Current=this;}

        void OnDisable(){
            catchWindow=0;
            if(Current==this)Current=null;
            if(m.dir!=0&&owner&&driver){RestoreTyres();driver.Steer.TCS=owner.normalGripTCS;}
            m.Reset();
        }
        void RestoreTyres(){
            for(int i=0;i<4;i++){
                var w=wheels[i];
                if(!w||!w.WheelCollider)continue;
                var sf=w.WheelCollider.sidewaysFriction;
                sf.asymptoteSlip=asym[i];
                w.WheelCollider.sidewaysFriction=sf;
            }
        }
        internal bool Simulate(float dt,float speed,float beta,float courseYaw,float steer,float gas,float brake,
              bool hb,bool keyboardStart,float request,bool wall,bool moving){
            if(m.dir==0&&!hb&&!keyboardStart)return false;
            int contacts=0;float slip=0;
            for(int i=0;i<4;i++){
                var w=wheels[i];
                if(w&&w.isActiveAndEnabled&&w.IsGrounded&&w.WheelCollider.enabled){
                    contacts++;
                    if(i>=2)slip+=Mathf.Clamp01(w.SidewaysSlipNormalized*.7f)*.5f;
                }
            }
            var race=R164Race.Current;
            var flight=R161Flight.Current;
            bool soft=(race&&race.ContactProtected)||(flight&&flight.Mode!=0)||UnityEngine.XR.XRSettings.isDeviceActive;
            var up=transform.up;
            float yaw=Vector3.Dot(body.angularVelocity,up);
            bool safe=moving&&contacts>=3&&!body.isKinematic&&!driver.FlightHold&&
                !R164Course.Relocated&&(!flight||!flight.LockVehicle)&&(!race||!race.Finished);
            bool entry=speed*3.6f>=owner.minDriftSpeedKmh||keyboardStart;
            bool was=m.dir!=0;
            SlipDeg=beta;YawDeg=yaw*Mathf.Rad2Deg;RearTyreSlip=slip;
            if(!m.Step(profiles[Slot],dt,speed,beta,yaw,courseYaw,Mathf.Clamp(steer,-1,1),
                Mathf.Clamp01(gas),brake,hb,keyboardStart,request,safe&&(was||entry),wall,soft,slip)){
                if(was)RestoreTyres();
                return false;
            }
            // Use actual axle positions even on AWD cars. Set absolute values
            // from ground material rather than multiplying last step's grip.
            for(int i=0;i<4;i++){
                var w=wheels[i];var wc=w.WheelCollider;
                var ground=w.CurrentGroundConfig;
                float g=ground!=null&&ground.WheelStiffness>.05f?ground.WheelStiffness:1;
                if(hb&&brake<=.08f&&w.HandBrakeWheel){
                    w.SetBrakeTorque(0);wc.brakeTorque=0;
                }
                float norm=w.HandBrakeWheel||w.DriveWheel?owner.normalRearSideStiffness:owner.normalFrontSideStiffness;
                var sf=wc.sidewaysFriction;
                float mul=i<2?Mathf.Lerp(1,.59f+.07f*(1-m.throttle),m.blend):m.grip;
                sf.stiffness=g*norm*mul;
                if(i>=2)sf.asymptoteSlip=Mathf.Lerp(asym[i],owner.driftRearAsymptoteSlip,m.blend);
                wc.sidewaysFriction=sf;
            }
            driver.Steer.HelpDriftIntensity=owner.driftCountersteerHelp*(soft?.82f:.61f)*m.blend;
            driver.Steer.TCS=Mathf.Lerp(owner.normalGripTCS,.055f,m.blend);
            Vector3 direction=Vector3.ProjectOnPlane(body.velocity,up).normalized;
            // Only additional acceleration across the road and dissipative
            // drag. No speed floor, no velocity replacement, no camera roll.
            body.AddForce(Vector3.Cross(up,direction)*m.lateral-direction*m.drag,ForceMode.Acceleration);
            body.AddTorque(up*m.yawAccel,ForceMode.Acceleration);
            return true;
        }
    }
}
