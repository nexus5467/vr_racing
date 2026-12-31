using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.29. Each contact patch supplies tyre work, rotor work and the
    // shared signed slip signal. No extra casts or per-camera simulation.
    [DisallowMultipleComponent, DefaultExecutionOrder(1662)]
    public sealed class R169Thermal : MonoBehaviour
    {
        public static R169Thermal Current {get;private set;}
        public int Slot {get;private set;}
        public int Epoch {get;private set;}
        public float PeakTyreC {get;private set;}
        public float PeakDiscC {get;private set;}
        public float PeakSlip {get;private set;}
        public float MinGrip {get;private set;}=1;
        public float MinBrake {get;private set;}=1;
        public float PeakGlow {get;private set;}

        public struct Patch {
            public bool Grounded;
            public Vector3 Point,Normal,Forward,Velocity;
            public float Slip,Side,Longitudinal,Load,TyreC,DiscC,Grip,Brake,Glow,Width;
            public float Fade,BrakeWatts,TreadWatts;
        }
        // FL FR RL RR. Width is the nominal contact band, in metres.
        public readonly Patch[] Wheels=new Patch[4];

        // BEGIN MODEL
        // Game calibration for one effective surface layer. SI inputs,
        // capacities in J/K. Brake hardware follows the chassis, not the
        // player's cosmetic wheel selection.
        internal readonly struct Setup {
            public readonly float faceJ,discJ,duct,optimum,width;
            public Setup(float t,float d,float k,float peak,float mm){
                faceJ=t;discJ=d;duct=k;optimum=peak;width=mm*.001f;
            }
        }
        internal static readonly Setup[] profiles={
            new Setup(2700,3120,1.19f,72,266), // 812
            new Setup(2530,2910,.96f,64,237),  // V8
            new Setup(2780,3360,1.12f,65,248), // EV
            new Setup(2640,3240,1.24f,78,263), // hypercar
            new Setup(2110,2260,.90f,60,194),  // pocket
            new Setup(2410,2890,1.06f,61,215), // rally
            new Setup(2480,2930,1.02f,67,229), // targa
            new Setup(2600,3200,1.30f,80,256), // track
            new Setup(2660,2760,1.00f,68,251), // widebody
            new Setup(2250,2350,.96f,62,208),  // PG86
            new Setup(2530,3010,1.11f,70,239), // S34
            new Setup(3200,3770,.94f,58,256)   // 4x4
        };
        internal const float AirC=22f;
        internal static float Ramp(float lo,float hi,float x){
            float t=Mathf.Clamp01((x-lo)/(hi-lo));
            return t*t*(3-2*t);
        }
        // Edge response and a gated kinetic slip signal. The PG slip
        // channels alone also spike when stopped on kerbs.
        internal static float Activity(float side,float longitudinal,float across,
                                      float rolling,float tread,float load,float speed){
            float lat=Ramp(.48f,1.28f,Mathf.Abs(side))*Ramp(.23f,3.15f,Mathf.Abs(across));
            float spin=Ramp(.58f,1.48f,Mathf.Abs(longitudinal))*
                Ramp(1.1f,6.1f,Mathf.Abs(tread-rolling));
            return Mathf.Max(lat,spin)*Ramp(.08f,.65f,load)*Ramp(1.5f,6.0f,Mathf.Max(speed,tread));
        }
        internal struct Energy {
            public float tyre,disc,grip,fade,heat;
            public void Start(){
                tyre=47;disc=32;grip=fade=1;heat=0;
            }
            public void Integrate(Setup profile,bool rear,float dt,float speed,
                                  float tyreWatts,float brakeWatts,bool comfortable){
                // Brake conduction is internal, subtracted on one side
                // and added on the other. Cooling uses implicit Euler.
                float wind=Mathf.Clamp(speed,0,95);
                float capacity=profile.discJ*(rear?.78f:1);
                float bridge=1.8f*(disc-tyre);
                float tCool=9f+.68f*wind;
                float dCool=(9f+1.17f*wind)*profile.duct+.000035f*disc*disc;
                float input=Mathf.Clamp(tyreWatts,0,42000)+bridge;
                tyre=AirC+((tyre-AirC)*profile.faceJ+dt*input)/(profile.faceJ+dt*tCool);
                float q=Mathf.Clamp(brakeWatts,0,320000)*.88f-bridge;
                disc=AirC+((disc-AirC)*capacity+dt*q)/(capacity+dt*dCool);
                tyre=Mathf.Clamp(tyre,AirC,174);
                disc=Mathf.Clamp(disc,AirC,935);
                float hot=Ramp(profile.optimum+14,profile.optimum+67,tyre);
                float cold=1-Ramp(23,46,tyre);
                float target=1+.009f*Ramp(48,profile.optimum,tyre)-.026f*cold-.117f*hot;
                if(comfortable)target=Mathf.Max(.963f,target);
                grip=Mathf.MoveTowards(grip,target,dt*.037f);
                float fadeTarget=1-(comfortable?.042f:.15f)*Ramp(505,805,disc);
                fade=Mathf.MoveTowards(fade,fadeTarget,dt*.062f);
                // Existing R155 shader: temper colour from 110 C, red
                // annulus above about 450 C. Never light a cold rotor.
                heat=.38f*Ramp(90,450,disc)+.62f*Ramp(450,815,disc);
            }
        }
        // END MODEL

        struct Corner {
            public PG.Wheel wheel;
            public WheelCollider collider;
            public float maxTorque;
            public Energy state;
        }
        readonly Corner[] axles=new Corner[4];
        PG.CarController driver;
        Rigidbody body;
        Vector3 previous;
        bool held=true;
        Setup config;

        internal static void Install(PG.CarController car,int slot,WheelCollider[] hubs){
            if(!car||(uint)slot>=profiles.Length||car.GetComponent<R169Thermal>())return;
            var self=car.gameObject.AddComponent<R169Thermal>();
            self.driver=car;self.body=car.GetComponent<Rigidbody>();
            self.Slot=slot;self.config=profiles[slot];
            self.PeakTyreC=47;self.PeakDiscC=32;
            foreach(var wc in hubs){
                var v=car.transform.InverseTransformPoint(wc.transform.position);
                int k=(v.z<0?2:0)+(v.x>0?1:0);
                ref var c=ref self.axles[k];
                c.wheel=wc.GetComponent<PG.Wheel>();c.collider=wc;
                c.maxTorque=c.wheel.MaxBrakeTorque;
                c.state.Start();
                self.Wheels[k]=new Patch{TyreC=47,DiscC=32,Grip=1,Fade=1,
                    Width=self.config.width*(k>=2?1.02f:.94f)};
            }
            if(self.isActiveAndEnabled)R171ABS.Select(car);
            car.gameObject.AddComponent<R171ABS>();
            R169Effects.Install(self);
        }
        void OnEnable(){Current=this;held=true;Epoch++;if(driver)R171ABS.Select(driver);}
        void OnDisable(){
            if(Current==this){Current=null;R171ABS.Select(null);}
            for(int i=0;i<4;i++){
                ref var c=ref axles[i];
                if(c.wheel&&c.maxTorque>0)c.wheel.MaxBrakeTorque=c.maxTorque;
                R170Weather.ResetWheel(i);
                Clear(ref Wheels[i]);
            }
        }
        static void Clear(ref Patch p){
            p.Grounded=false;
            p.Slip=p.Side=p.Longitudinal=p.Load=p.Brake=0;
            p.BrakeWatts=p.TreadWatts=0;
            p.Point=p.Forward=p.Normal=p.Velocity=Vector3.zero;
        }
        void FixedUpdate(){
            if(!driver||!body)return;
            float dt=Time.fixedDeltaTime;
            var flight=R161Flight.Current;
            var race=R164Race.Current;
            // F10 changes the flight policy. A dry/wet tyre must not switch
            // its road calibration when desktop drivers change that setting.
            bool soft=R168Drift.ProtectedView(race);
            bool cut=body.isKinematic||R164Course.Relocated||driver.FlightHold||
                (flight&&(flight.InAir||flight.LockVehicle))||
                (body.position-previous).sqrMagnitude>100f;
            if(cut!=held){held=cut;Epoch++;}
            previous=body.position;
            var up=transform.up;
            float speed=body.velocity.magnitude;
            bool regulate=R171ABS.Begin(driver,cut,dt);
            // NEW R14.61. One equipment snapshot per player physics tick.
            // Keep the original brake fade, rain, ABS and tyre work channels.
            var kit=R201Tune.Resolve(Slot);
            float service=cut||driver.InHandBrake?1f:kit.Service(speed,soft);
            for(int i=0;i<4;i++){
                ref var c=ref axles[i];
                ref var p=ref Wheels[i];
                var wc=c.collider;var w=c.wheel;
                bool contact=!cut&&w&&wc&&wc.enabled&&w.isActiveAndEnabled&&w.IsGrounded;
                WheelHit hit=contact?w.GetHit:default;
                contact=contact&&hit.force>0&&Vector3.Dot(hit.normal,up)>.47f;
                if(!contact){Clear(ref p);R170Weather.ResetWheel(i);R171ABS.Free(i);}
                else{
                    p.Grounded=true;p.Point=hit.point;p.Normal=hit.normal;
                    p.Forward=hit.forwardDir;p.Velocity=body.GetPointVelocity(p.Point);
                    float sprung=wc.sprungMass;
                    float force=Mathf.Clamp(hit.force,0,Mathf.Max(1,sprung)*22.6f);
                    p.Load=force/Mathf.Max(1,sprung*9.81f);
                    R170Weather.Contact(i,Slot,p.Point,speed,p.Load,soft,dt);
                    float across=Vector3.Dot(hit.sidewaysDir,p.Velocity);
                    float rolling=Mathf.Abs(Vector3.Dot(p.Forward,p.Velocity));
                    float rate=Mathf.Abs(wc.rpm)*(Mathf.PI/30f);
                    float tread=rate*wc.radius;
                    float side=w.SidewaysSlipNormalized* Mathf.Sign(hit.sidewaysSlip);
                    float longitudinal=w.ForwardSlipNormalized*Mathf.Sign(hit.forwardSlip);
                    // Some controllers soften the WheelHit signal while
                    // yawing. Also retain the kinematic slip angle channel.
                    float kinematic=across/Mathf.Max(4f,rolling*.185f);
                    if(Mathf.Abs(kinematic)>Mathf.Abs(side))side=kinematic;
                    p.Side=Mathf.Clamp(side,-1,1);
                    p.Longitudinal=Mathf.Clamp(longitudinal,-1,1);
                    float desired=Activity(side,longitudinal,across,rolling,tread,p.Load,speed);
                    p.Slip=Mathf.MoveTowards(p.Slip,desired,dt*(desired>p.Slip?13f:8f));
                    float speedSlip=Mathf.Abs(across)*Ramp(.15f,.88f,Mathf.Abs(side))+
                        Mathf.Abs(rolling-tread)*Ramp(.24f,1.04f,Mathf.Abs(longitudinal));
                    p.TreadWatts=force*(.009f*Mathf.Min(rolling,65f)+.62f*Mathf.Min(speedSlip,17f));
                    float torque=Mathf.Max(0,wc.brakeTorque);
                    if(regulate){
                        float limited=R171ABS.Limit(i,torque,w.MaxBrakeTorque,rolling,tread,
                            w.ForwardSlipNormalized,p.Load,soft,dt);
                        if(limited<torque)wc.brakeTorque=torque=limited;
                    }else R171ABS.Free(i);
                    p.Brake=Mathf.Clamp01(torque/Mathf.Max(1,c.maxTorque));
                    p.BrakeWatts=(rate>.5f&&speed>.22f)?torque*rate:0;
                    PeakSlip=Mathf.Max(PeakSlip,p.Slip);
                }
                c.state.Integrate(config,i>=2,dt,speed,p.TreadWatts,p.BrakeWatts,soft);
                p.TyreC=c.state.tyre;p.DiscC=c.state.disc;p.Glow=c.state.heat;
                p.Fade=c.state.fade;p.Grip=c.state.grip;
                if(contact&&kit.Grip>1f)p.Grip*=kit.Contact(speed,R171ABS.HydroAt(i));
                // Work from the immutable configured torque, never the
                // previous wheel's ramped or ABS-modulated brakeTorque.
                float lateral=R170Weather.GripAt(i),drive=R170Weather.LongitudinalAt(i);
                if(w&&c.maxTorque>0)w.MaxBrakeTorque=c.maxTorque*p.Fade*(.24f+.76f*drive)*service;
                if(contact&&speed>3f&&(Mathf.Abs(p.Grip-1)>.0008f||drive<.9999f)){
                    // PG.Wheel resets both base curves every FixedUpdate,
                    // R168Drift and R167Grip finish before this component.
                    var s=wc.sidewaysFriction;var f=wc.forwardFriction;
                    s.stiffness*=p.Grip*lateral;f.stiffness*=p.Grip*drive;
                    wc.sidewaysFriction=s;wc.forwardFriction=f;
                }
                PeakTyreC=Mathf.Max(PeakTyreC,p.TyreC);
                PeakDiscC=Mathf.Max(PeakDiscC,p.DiscC);
                PeakGlow=Mathf.Max(PeakGlow,p.Glow);
                MinGrip=Mathf.Min(MinGrip,p.Grip);
                MinBrake=Mathf.Min(MinBrake,p.Fade);
            }
            R171ABS.End();
        }
    }
}
