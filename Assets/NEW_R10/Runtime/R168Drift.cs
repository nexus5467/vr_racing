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
        internal bool CanScore=>owner&&owner.ScoreGrounded&&isActiveAndEnabled;
        public float RearTyreSlip {get;private set;}

        // NEW R14.43. Protect actual and simulated headsets on the road.
        // The F10 flight choice remains local to the islands and jump safety.
        public bool ComfortLimited {get;private set;}
        // Read-only cues for the seated comfort rig. Never feed back into input.
        internal float LastContact191 {get;private set;}=-100f;
        internal float LastBrake191 {get;private set;}=-100f;
        internal float ServiceBrake191 {get;private set;}
        public float WeightShift {get;private set;}   // positive right
        public float AxleTransfer {get;private set;}  // positive front
        internal static bool ProtectedView(R164Race race){
            return (race&&race.ContactProtected)||UnityEngine.XR.XRSettings.isDeviceActive;
        }
        void SampleLoads(float dt){
            // Reuse the four previous fixed-step patch loads. Each is already
            // normalised by its own sprung weight. Suppress kerb impulses and
            // airborne readings instead of differentiating world velocity.
            var heat=R169Thermal.Current;
            float side=0,axle=0;
            if(heat&&heat.Slot==Slot){
                var w=heat.Wheels;
                if(w[0].Grounded&&w[1].Grounded&&w[2].Grounded&&w[3].Grounded){
                    float l=w[0].Load,r=w[1].Load,a=w[2].Load,b=w[3].Load;
                    float total=Mathf.Max(2f,l+r+a+b);
                    side=(r+b-l-a)/total;
                    axle=(l+r-a-b)/total;
                }
            }
            float alpha=1-Mathf.Exp(-dt*15f);
            WeightShift=Mathf.Lerp(WeightShift,side,alpha);
            AxleTransfer=Mathf.Lerp(AxleTransfer,axle,alpha);
        }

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
            internal bool settling,keyed;
            internal float offBrake,carry,assist;
            internal float target,grip,throttle,peak,counter,lastSettle,steer,angleCap;
            internal float turnRate,yawAccel,lateral,drag,blend;
            internal float reverse,life,release,caught,steady,lockout,unload;
            internal void Reset(){
                dir=0;settling=keyed=false;target=turnRate=yawAccel=lateral=drag=blend=0;
                offBrake=carry=assist=0;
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
                    keyed=keyStart;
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
                bool digitalOpposite=keyed&&keyTurn*dir<-.5f;
                bool opposing=wheel*dir<-.105f || (digitalOpposite&&inside<.15f);
                bool correct=opposing&&slip>3.2f;
                if(correct){counter+=dt;caught+=dt;}
                // An input frame may be shorter than the steering ramp. A
                // recognised tap stays live while the same key is held even
                // if the first analogue sample is < 0.09 at 120/144/240 Hz.
                bool intoKey=keyed&&keyTurn*dir>.5f;
                bool command=keyed?intoKey:inside>.09f;
                float kick=soft?.205f:Mathf.Lerp(.208f,.268f,p.power);
                bool flick=life<kick&&command&&!opposing;
                bool stop=brake>.14f||wall||abs>51f||speed<3.4f;
                offBrake=held?0:offBrake+dt;
                // Throttle carries a loaded axle after the handbrake opens.
                // Stop carrying on opposite lock, throttle lift, or if no
                // steering input remains. Never start a slide on gas alone.
                float power=throttle*(.82f+.18f*throttle);
                float sustainLoad=Mathf.InverseLerp(6,22,slip);
                float coast=(.075f+(.32f+.13f*sustainLoad)*p.power*power)*(soft?.58f:1);
                bool sustain=command&&!opposing&&throttle>.22f&&gas>.04f&&
                    offBrake<coast&&(keyed||tyre>.09f||slip>2);
                carry=held?1f:Mathf.Clamp01(1-offBrake/coast);
                if(stop||(!held&&!flick&&!sustain))settling=true;
                else if(settling&&held&&Mathf.Abs(wheel)>.15f){
                    settling=false;steady=release=0;
                }
                reverse=opposing&&held&&!settling&&lockout<=0 ? reverse+dt : 0;
                // Flip only on sustained reverse input, once the original
                // corner unloads. The measured yaw must already have turned
                // back for the wider entry gate. A tap remains a rescue.
                bool light=p.yawLimit<2.4f;
                bool utility=p.reverseHold>.24f;
                float turnBack=dir*yaw;
                bool crossing=turnBack<-.12f && !soft && !utility;
                float corridor=soft?8.5f:utility?9.5f:light?11.5f:13f;
                float limitAngle=crossing?corridor:(light?10f:7.2f);
                float wait=p.reverseHold*(utility?.83f:light?.98f:1f);
                if(reverse>wait&&slip<limitAngle&&abs<corridor&&Mathf.Abs(yaw)<(crossing?1.78f:1.45f)){
                    dir=-dir;transfers++;lockout=utility?.27f:.235f;
                    reverse=caught=target=0;life=.1f;inside=-inside;slip=-slip;
                    opposing=correct=false;
                    turnRate=Mathf.Lerp(turnRate,courseYaw,.35f);
                }
                // R14.29. On the two sensitive racks keep the tyres loaded
                // across a rapid reversal. React to driver input only, with
                // no knowledge of the lane or scripted manoeuvre.
                bool reversal=(light||utility)&&held&&(reverse>.052f||lockout>.09f);
                unload=Mathf.MoveTowards(unload,reversal?1f:0f,dt*(reversal?14f:4f));
                float fast=Mathf.InverseLerp(20,49,speed);
                float low=.58f+.42f*Mathf.InverseLerp(3.4f,12.8f,speed);
                angleCap=p.angle*(1-.45f*fast)*low*(soft?.68f:1);
                // The heavy and high-torque cars retain distinct responses.
                float drive=.42f+.58f*power;
                if(!held&&!flick)drive*=.68f+.32f*carry;
                float into=Mathf.Clamp01(inside);
                float requested=angleCap*drive*(.62f+.38f*into);
                if(opposing)requested=0;
                // Unwind depends on measured slip and throttle, avoiding a
                // fixed 250 ms snap to full grip in every vehicle and bend.
                float load=Mathf.InverseLerp(3f,31f,abs);
                float releaseScale=.82f+.26f*power+.20f*load;
                if(light)releaseScale=Mathf.Min(1,releaseScale);
                if(utility)releaseScale=Mathf.Min(.98f,releaseScale);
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
                float fall=p.returnTime*(soft?.8f:releaseScale);
                if(stop)fall=Mathf.Min(fall,.24f);
                float unwind=Mathf.Clamp01(release/fall);
                float catchRate=soft?1.12f:(light||utility)?.96f:.64f;
                blend=settling?Mathf.MoveTowards(blend,0,dt*(1+(correct?catchRate:0))/fall):
                    Mathf.MoveTowards(blend,1,dt*9.5f);
                float unwindRate=opposing||stop?165f:Mathf.Lerp(153f,105f,power*load);
                target=Mathf.MoveTowards(target,requested,dt*(opposing||settling?unwindRate:120f)*(soft?.72f:1));
                float pressure=p.rear+.115f*(1-power)+.06f*fast+(soft?.10f:0);
                pressure-=.043f*tyre*power*p.power;
                assist=Mathf.MoveTowards(assist,correct?1:0,dt*(correct?16f:10f));
                pressure+=assist*(light?.13f:.108f);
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
                // NEW R14.47. Shape the extra yaw moment at the tyres, not
                // the camera heading. Back off progressively at high speed.
                // Keep the existing recovery authority once slip gets large.
                float protection=soft?1f-Mathf.InverseLerp(8f,14f,abs):0f;
                float cap=soft?Mathf.Lerp(Mathf.Lerp(1.31f,1.21f,fast),
                    Mathf.Lerp(1.13f,.87f,fast),protection):p.yawLimit;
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
                if(soft&&!stop){
                    // Release the old yaw request as soon as the driver
                    // countersteers. Don't keep adding it until the rack
                    // physically crosses centre, then abruptly reverse it.
                    if(settling&&(digitalOpposite||opposing)&&turnBack>.22f){
                        float ease=.22f*Mathf.Clamp01(release*23f);
                        desired=dir*Mathf.Min(dir*desired,turnBack-ease);
                    }
                    // With the handbrake still down, start easing out of the
                    // old turn during the digital rack's travel to centre.
                    if(held&&!settling&&digitalOpposite&&turnBack>.22f)
                        desired=dir*Mathf.Min(dir*desired,turnBack-.145f);
                    // Grip recovery supplies part of the rotation. Reserve
                    // full steering authority for the next bend and for rescue.
                    if(abs<13f){
                        // A transfer clears opposing immediately. Keep the
                        // smaller assist across that instant, then open it
                        // smoothly as the new shoulder takes the load.
                        if(lockout>.015f)
                            limit=Mathf.Lerp(4.05f,6.85f,Mathf.InverseLerp(.16f,.015f,lockout));
                        else if(opposing&&held&&!settling)limit=4.25f;
                        else if(settling||opposing)limit=5.65f;
                        else if(turnBack>.48f)limit=6.85f;
                        // Most reversal torque already comes from the tyres.
                        // Reserve extra moment for an actual skid, rather than
                        // adding a second step when the steering rack crosses.
                        float turnLimit=Mathf.Lerp(4.7f,3.75f,fast);
                        float returnLimit=Mathf.Lerp(3.32f,2.8f,fast);
                        float unwindWeight=settling||opposing||digitalOpposite?1f:
                            Mathf.InverseLerp(.01f,.14f,lockout);
                        float comfortLimit=Mathf.Lerp(turnLimit,returnLimit,unwindWeight);
                        limit=Mathf.Lerp(limit,Mathf.Min(limit,comfortLimit),protection);
                    }
                }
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
        // NEW R14.48. One signed body-yaw sample per grounded physics
        // step. The tyre moment often peaks as yaw crosses zero on a fast
        // reversal. Damping that excess must not depend on a large yaw angle.
        internal struct YawDamper {
            bool sampled;
            float lastYaw;
            // Return an additional acceleration in rad/s². No stored torque:
            // a steady turn, a hit or a change of direction cannot replay it.
            internal float Next(float dt,float speed,float yaw,float slip,bool sliding,bool returning){
                float change=sampled?(yaw-lastYaw)/dt:0f;
                sampled=true;
                lastYaw=yaw;
                float accel=Mathf.Abs(change);
                if(accel>16f)return 0f;
                float fast=Mathf.InverseLerp(14f,42f,speed);
                float threshold,limit,gain,weight;
                if(sliding){
                    // Keep initial breakaway. During catch the recovering
                    // rear axle can supply more yaw than the assist itself.
                    threshold=returning?Mathf.Lerp(4.6f,3.15f,fast):Mathf.Lerp(5.8f,4.05f,fast);
                    limit=returning?Mathf.Lerp(1.05f,2.35f,fast):Mathf.Lerp(.42f,1.05f,fast);
                    gain=returning?.62f:.43f;
                    // Let the existing skid recovery take full authority.
                    weight=1f-Mathf.InverseLerp(11f,16f,Mathf.Abs(slip));
                }else{
                    threshold=Mathf.Lerp(2.8f,1.65f,fast);
                    limit=Mathf.Lerp(1.75f,2.6f,fast);
                    gain=Mathf.Lerp(.39f,.72f,fast);
                    float loaded=Mathf.InverseLerp(.02f,.25f,Mathf.Abs(yaw));
                    weight=Mathf.Lerp(loaded,1f,Mathf.InverseLerp(17f,33f,speed));
                }
                if(accel<=threshold)return 0f;
                return -Mathf.Sign(change)*Mathf.Min(limit,(accel-threshold)*gain)*weight;
            }

            // NEW R14.49. Use the driver's signed intent while the rack is
            // crossing centre. Never read or rotate the headset. Accelerations
            // are rad/s², yaw is rad/s and slip is in degrees.
            float previousTrim, counterLoad;
            internal float WithSteer(float dt,float speed,float yaw,float slip,
                                     bool sliding,bool returning,float steer,float request){
                if(dt<=0f||dt>.05f){this=default;return 0f;}
                bool ready=sampled;
                float measured=ready?(yaw-lastYaw)/dt:0f;
                float baseTrim=Next(dt,speed,yaw,slip,sliding,returning);
                float fast=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(22f,34f,speed));
                float authority=fast*(1f-Mathf.InverseLerp(11f,16f,Mathf.Abs(slip)));
                if(!ready||Mathf.Abs(measured)>16f||authority<=0f){
                    counterLoad=0f;
                    previousTrim=baseTrim;
                    return baseTrim;
                }

                // Subtract our own previous contribution before estimating
                // how much rotation the tyres and the regular slide aid supply.
                // This avoids fighting the last correction on the next step.
                float available=measured-previousTrim;
                // Scale the correction with the actual lateral slide load.
                // Small taps need a gentler onset. A loaded rear axle needs
                // more of the unwind before the tyres regain lateral grip.
                float load=sliding?Mathf.SmoothStep(0f,1f,
                    Mathf.InverseLerp(6.3f,7.9f,Mathf.Abs(slip))):0f;
                float ceiling=sliding?(returning?Mathf.Lerp(6.25f,6.55f,load):4.7f):5.05f;
                float extra=Mathf.Clamp(Mathf.Abs(available)-ceiling,0f,sliding?4.65f:3.85f);
                float trim=baseTrim;
                if(measured*available>0f&&extra>Mathf.Abs(trim))
                    trim=-Mathf.Sign(measured)*Mathf.Min(extra,Mathf.Abs(measured)*.86f);

                // Build an early corrective moment only against existing yaw.
                // As tyre force builds, give that moment back before zero.
                // If the car is already rotating out of a large slide, do not
                // oppose that recovery even when the driver changes lock.
                float intent=Mathf.Abs(request)>.5f?request:steer;
                float side=Mathf.Sign(yaw);
                float opposite=Mathf.InverseLerp(.09f,.62f,-side*intent);
                counterLoad=Mathf.Min(opposite,counterLoad+dt*Mathf.Lerp(30f,52f,load));
                float weight=counterLoad*Mathf.InverseLerp(.09f,sliding?.36f:.58f,Mathf.Abs(yaw))*
                             Mathf.InverseLerp(4f,.5f,side*slip);
                float demand=sliding?Mathf.Lerp(4.18f,6.20f,load):5.05f;
                float early=Mathf.Min(Mathf.Lerp(3.65f,4.55f,load),demand+side*available);
                if(early>-side*trim)trim=Mathf.Lerp(trim,-side*early,weight);

                previousTrim=Mathf.Lerp(baseTrim,trim,authority);
                return previousTrim;
            }
        }
        // NEW R14.50. Existing wall grace is 160 ms. Only assist after it
        // clears, and only when body yaw is growing the slide. Keep the
        // recovery tied to the velocity heading, never to the track or HMD.
        internal struct WallCatch {
            float remaining;
            internal bool Armed=>remaining>0f;
            internal float Step(float dt,bool wall,bool safe,float speed,float yaw,
                                float slip,float courseYaw,float intent){
                if(!safe||dt<=0f||dt>.05f||speed<7f){
                    remaining=0f;return 0f;
                }
                if(wall){remaining=.40f;return 0f;}
                if(remaining<=0f)return 0f;
                remaining=Mathf.Max(0f,remaining-dt);
                float sign=Mathf.Sign(yaw);
                float growth=sign*(yaw-courseYaw);
                float excess=Mathf.Min(growth,Mathf.Abs(yaw))-.14f;
                if(excess<=0f || sign*slip>=-1.5f)return 0f;
                float slide=Mathf.Abs(slip);
                float weight=Mathf.InverseLerp(7f,20f,speed)*
                             Mathf.InverseLerp(1.5f,6f,slide)*
                             (1f-Mathf.InverseLerp(12f,16f,slide));
                // Release authority as soon as the driver commits to turning
                // with the car. The correction alone can never reverse yaw.
                weight*=1f-Mathf.InverseLerp(.14f,.62f,sign*intent);
                float ramp=Mathf.Min(Mathf.InverseLerp(.40f,.32f,remaining),
                                     Mathf.InverseLerp(0f,.16f,remaining));
                return -sign*Mathf.Min(1.75f,excess*4.2f)*weight*Mathf.SmoothStep(0f,1f,ramp);
            }
            internal static float Merge(float assist,float trim){
                // Never stack two corrections or override a tyre recovery.
                return trim*assist>=0f&&Mathf.Abs(assist)>Mathf.Abs(trim)?assist:trim;
            }
        }
        WallCatch afterWall;
        float Recover(float dt,float speed,float slip,float courseYaw,float steer,float request,
                      bool wall,bool moving,bool hb,float brake,bool soft){
            if(!soft){afterWall=default;return 0f;}
            if(!wall&&!afterWall.Armed)return 0f;
            var ride=R161Flight.Current;
            bool safe=moving&&!hb&&brake<=.14f&&!driver.FlightHold&&
                      !body.isKinematic&&!R164Course.Relocated&&catchWindow<=0f&&
                      (!ride||(!ride.LockVehicle&&!ride.InAir&&ride.LandingValve<=.01f));
            for(int i=0;safe&&i<4;i++)
                safe=wheels[i]&&wheels[i].isActiveAndEnabled&&wheels[i].IsGrounded&&wheels[i].WheelCollider.enabled;
            float yaw=Vector3.Dot(body.angularVelocity,transform.up);
            return afterWall.Step(dt,wall,safe,speed,yaw,slip,courseYaw,
                                  Mathf.Abs(request)>.5f?request:steer);
        }
        YawDamper damper;
        void EaseRoadTurn(float dt,float speed,float beta,float brake,bool wall,bool moving,R164Race race,
                          float steer,float request,float assist){
            var flight=R161Flight.Current;
            if(!moving||dt<=0||speed<6||wall||brake>.14f||Mathf.Abs(beta)>9f||
               body.isKinematic||driver.FlightHold||R164Course.Relocated||catchWindow>0||
               (race&&race.Finished)||(flight&&(flight.LockVehicle||flight.InAir||flight.LandingValve>.01f))){
                damper=default;return;
            }
            for(int i=0;i<4;i++)
                if(!wheels[i]||!wheels[i].IsGrounded){damper=default;return;}
            var up=transform.up;
            float yaw=Vector3.Dot(body.angularVelocity,up);
            float trim=damper.WithSteer(dt,speed,yaw,beta,false,false,steer,request);
            trim=WallCatch.Merge(assist,trim);
            if(trim!=0f)body.AddTorque(up*trim,ForceMode.Acceleration);
        }
        void OnEnable(){Current=this;}

        void OnDisable(){
            LastContact191=LastBrake191=-100f;ServiceBrake191=0;
            catchWindow=0;damper=default;afterWall=default;
            WeightShift=AxleTransfer=0;ComfortLimited=false;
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
            var race=R164Race.Current;
            bool soft=ProtectedView(race);
            if(wall)LastContact191=Time.fixedTime;
            LastBrake191=Time.fixedTime;ServiceBrake191=Mathf.Clamp01(brake);
            float assist=Recover(dt,speed,beta,courseYaw,steer,request,wall,moving,hb||keyboardStart,brake,soft);
            if(m.dir==0&&!hb&&!keyboardStart){
                if(soft)EaseRoadTurn(dt,speed,beta,brake,wall,moving,race,steer,request,assist);
                else damper=default;
                return false;
            }
            int contacts=0;float slip=0;
            for(int i=0;i<4;i++){
                var w=wheels[i];
                if(w&&w.isActiveAndEnabled&&w.IsGrounded&&w.WheelCollider.enabled){
                    contacts++;
                    if(i>=2)slip+=Mathf.Clamp01(w.SidewaysSlipNormalized*.7f)*.5f;
                }
            }
            var flight=R161Flight.Current;
            ComfortLimited=soft;
            var up=transform.up;
            float yaw=Vector3.Dot(body.angularVelocity,up);
            bool safe=moving&&contacts>=3&&!body.isKinematic&&!driver.FlightHold&&
                !R164Course.Relocated&&(!flight||(!flight.InAir&&!flight.LockVehicle))&&(!race||!race.Finished);
            bool entry=speed*3.6f>=owner.minDriftSpeedKmh||keyboardStart;
            bool was=m.dir!=0;
            SlipDeg=beta;YawDeg=yaw*Mathf.Rad2Deg;RearTyreSlip=slip;
            if(!m.Step(profiles[Slot],dt,speed,beta,yaw,courseYaw,Mathf.Clamp(steer,-1,1),
                Mathf.Clamp01(gas),brake,hb,keyboardStart,request,safe&&(was||entry),wall,soft,slip)){
                damper=default;
                if(was)RestoreTyres();
                WeightShift=AxleTransfer=0;
                return false;
            }
            SampleLoads(dt);
            float lateralTransfer=Mathf.Min(1f,Mathf.Abs(WeightShift)*2.3f);
            float axial=Mathf.Clamp(AxleTransfer,-.45f,.45f);
            float sensitivity=soft?.5f:1;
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
                // Shift marginal grip towards the more heavily loaded axle.
                // Limit the reduction under cross-load, especially in VR.
                float scale=(i<2?axial:-axial)*.109f-lateralTransfer*.026f;
                mul*=1+scale*m.blend*sensitivity;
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
            float moment=m.yawAccel;
            if(soft&&contacts==4&&speed>=6f&&!wall&&brake<=.14f&&catchWindow<=0f&&
               (!flight||flight.LandingValve<=.01f)){
                bool returning=m.settling||m.reverse>0f||m.lockout>0f||
                    steer*m.dir<-.105f||(m.keyed&&request*m.dir<-.5f);
                float trim=damper.WithSteer(dt,speed,yaw,beta,true,returning,steer,request);
                moment+=WallCatch.Merge(m.settling?assist:0f,trim);
            }else damper=default;
            body.AddTorque(up*moment,ForceMode.Acceleration);
            return true;
        }
    }
}
