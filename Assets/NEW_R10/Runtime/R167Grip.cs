using UnityEngine;
namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(1658),DisallowMultipleComponent]
    public sealed class R167Grip : MonoBehaviour
    {
        public static R167Grip Current {get;private set;}
        public int Contacts {get;private set;}
        public int Saves {get;private set;}
        public bool InRecovery {get;private set;}
        public float PeakRearLoss {get;private set;}
        public float PeakSlipDeg {get;private set;}
        public float PeakYawDeg {get;private set;}
        public float CounterSeconds {get;private set;}
        public float RecoverySeconds {get;private set;}=-1;
        public float LastKick {get;private set;}
        public float RecoverySteer {get;private set;}
        public float CounterInput {get;private set;}
        public float GripFront {get;private set;}=1;
        public float GripRear {get;private set;}=1;
        public int Slot {get;private set;}
        public float LastLever {get;private set;}
        public float LastDeltaV {get;private set;}
        public float LastLoad {get;private set;}
        public float ContactAge=>age;
        public float SlipDeg {get;private set;}
        public float YawDeg {get;private set;}
        public float PeakTyreLoad {get;private set;}
        public int Completed {get;private set;}
        public int Aborted {get;private set;}
        public float RecoveryLoss=>loss;

        // Gameplay tyre envelopes at high utilisation. Ground, landing and
        // keyboard drift settings are still owned by UVCP and ArcadeDrift.
        readonly struct Setup {
            public readonly float front,rear,load,combined,settle,mass;
            public Setup(float f,float r,float l,float c,float s,float m){
                front=f;rear=r;load=l;combined=c;settle=s;mass=m;
            }
        }
        static readonly Setup[] tunes={
            new Setup(1.013f,1.016f,.034f,.085f,.66f,1400), // 812
            new Setup(.991f,.978f,.044f,.117f,.83f,1400),   // V8
            new Setup(.995f,1.022f,.048f,.098f,.65f,1400),  // electric GT
            new Setup(1.029f,1.037f,.030f,.071f,.54f,1400), // hypercar
            new Setup(.981f,1.005f,.037f,.114f,.72f,1400),  // pocket
            new Setup(1.015f,1.012f,.026f,.079f,.63f,1400), // rally
            new Setup(1.003f,.990f,.036f,.101f,.76f,1400),  // targa
            new Setup(1.039f,1.026f,.028f,.062f,.53f,1400), // track
            new Setup(1.010f,.971f,.039f,.119f,.85f,1400),  // widebody
            new Setup(1.017f,.962f,.033f,.112f,.81f,1200),  // PG86
            new Setup(1.016f,1.024f,.037f,.088f,.61f,1400), // S34
            new Setup(.964f,.993f,.056f,.121f,.92f,2000)    // 4x4
        };

        struct ContactPatch {
            public PG.Wheel wheel;
            public WheelCollider hub;
            public float factor,speedFactor,filteredLoad;
        }
        readonly ContactPatch[] patches=new ContactPatch[4];
        Setup tune;
        PG.CarController driver;
        ArcadeDriftController drift;
        Rigidbody body;
        float age,referenceSlip,referenceYaw,referenceSteer,loss,peak,settled,counter,release,assist,blend,proposedLever;
        public static void Install(PG.CarController car,int index,WheelCollider[] hubs){
            if(!car||(uint)index>=tunes.Length||car.GetComponent<R167Grip>())return;
            var g=car.gameObject.AddComponent<R167Grip>();
            g.driver=car;g.body=car.GetComponent<Rigidbody>();
            g.drift=car.GetComponent<ArcadeDriftController>();
            g.Slot=index;g.tune=tunes[index];
            R168Drift.Install(car,g.drift,index,hubs);
            R169Thermal.Install(car,index,hubs);
            // R157Ride checks a complete, rigidbody-matched set before binding.
            foreach(var c in hubs){
                var local=car.transform.InverseTransformPoint(c.transform.position);
                int k=(local.z<0?2:0)+(local.x>0?1:0);
                g.patches[k]=new ContactPatch{wheel=c.GetComponent<PG.Wheel>(),hub=c,
                    filteredLoad=1,factor=1,speedFactor=1};
            }
        }
        void OnEnable(){Current=this;}
        void OnDisable(){
            if(Current==this)Current=null;
            Cancel();
        }
        void Cancel(){
            if(InRecovery)Aborted++;
            InRecovery=false;counter=loss=assist=CounterInput=RecoverySteer=0;
            if(blend>0){
                // Do not carry stale load through resets, flight or handbrake.
                for(int i=0;i<patches.Length;i++){
                    ref var c=ref patches[i];
                    c.filteredLoad=c.factor=c.speedFactor=1;
                }
            }
            GripFront=GripRear=1;blend=0;
        }
        bool Blocked(){
            var race=R164Race.Current;
            var flight=R161Flight.Current;
            return !body||body.isKinematic||!driver||driver.FlightHold||
                R164Course.Relocated||!race||race.ContactProtected||race.Finished||
                UnityEngine.XR.XRSettings.isDeviceActive||!flight||flight.LockVehicle||
                flight.Mode==2||(flight.Mode==1&&R164Race.ContactLevel<2);
        }
        // Effective inverse inertia along the horizontal yaw impulse.
        static float YawInverse(Rigidbody rb,Vector3 up){
            var principal=Quaternion.Inverse(rb.rotation*rb.inertiaTensorRotation)*up;
            var t=rb.inertiaTensor;
            return principal.x*principal.x/Mathf.Max(1,t.x)+principal.y*principal.y/Mathf.Max(1,t.y)
                +principal.z*principal.z/Mathf.Max(1,t.z);
        }
        public static void Resolve(PG.CarController driver,int opponent,Vector3 point,Vector3 axis,
                                    int kind,int level,float closure,ref float pulse,ref float yawKick){
            var g=Current;
            if(!g||g.driver!=driver||(uint)opponent>=tunes.Length)return;
            if(g.Blocked()){pulse=yawKick=0;return;}
            var rb=g.body;
            var up=driver.transform.up;
            float lever=Vector3.Dot(Vector3.Cross(point-rb.worldCenterOfMass,axis),up);
            g.proposedLever=Mathf.Clamp(lever,-2.7f,2.7f);
            ResolveImpulse(rb.mass,tunes[opponent].mass,YawInverse(rb,up),g.proposedLever,
                kind,level,closure,ref pulse,ref yawKick);
        }
        // J = closing speed / (1/mA + 1/mB + rA² / IA). The original
        // equal-mass central kick remains the reference for each contact type.
        internal static void ResolveImpulse(float mass,float other,float inverseI,float lever,int kind,
                             int level,float closure,ref float pulse,ref float yawKick){
            float scale=2/(1+mass/other+mass*inverseI*lever*lever);
            float max=level==0?.16f:level==1?.72f:1.48f;
            float incidence=kind==0?1:Mathf.Lerp(.78f,1.03f,Mathf.InverseLerp(.4f,4.6f,closure));
            pulse=Mathf.Min(max,Mathf.Max(0,pulse*scale*incidence));
            float yaw=lever*mass*pulse*inverseI;
            // In-plane, finite half-wave only. No roll, tilt or pose writes.
            float cap=level==0?0:level==1?.065f:.139f;
            yawKick=Mathf.Clamp(yaw*(kind==0?.21f:.54f),-cap,cap);
        }
        public static void Contact(PG.CarController driver,float pulse,float yawKick,int kind){
            var g=Current;
            if(!g||g.driver!=driver||pulse<=0||g.Blocked()||g.Drifting())return;
            g.Begin(pulse,yawKick,kind);
        }
        bool Drifting()=>driver.InHandBrake||(drift&&drift.IsDrifting);
        void Begin(float dv,float kick,int kind){
            if(InRecovery)Aborted++;
            Contacts++;InRecovery=true;
            referenceSlip=SlipDeg;referenceYaw=YawDeg;
            referenceSteer=driver.CarControl!=null?driver.CarControl.Horizontal:0;
            LastKick=kick;LastLever=proposedLever;LastDeltaV=dv;
            age=settled=loss=assist=counter=0;
            RecoverySeconds=-1;
            float severity=Mathf.Clamp01(.56f*dv+.38f*Mathf.Abs(kick)/.139f);
            peak=kind==0?.038f+severity*.09f:kind==1?.081f+.30f*severity:.049f+.24f*severity;
            release=tune.settle*Mathf.Lerp(.48f,1.13f,severity);
            RecoverySteer=-Mathf.Sign(kick);
            if(Mathf.Abs(kick)<.004f)RecoverySteer=0;
            CounterInput=RecoverySteer*Mathf.Min(.11f,Mathf.Abs(kick)*.66f);
        }
        void WheelResponse(float dt){
            age+=dt;
            float slip=SlipDeg-referenceSlip;
            float yaw=YawDeg-referenceYaw;
            PeakSlipDeg=Mathf.Max(PeakSlipDeg,Mathf.Abs(slip));
            PeakYawDeg=Mathf.Max(PeakYawDeg,Mathf.Abs(yaw));
            float steer=driver.CarControl!=null?driver.CarControl.Horizontal:0f;
            // Steering towards the actual direction of travel reduces tyre
            // scrub. The early term responds to yaw before visible sideslip.
            float target=slip-.16f*yaw;
            if(age<.065f)target-=LastKick*4;
            RecoverySteer=Mathf.Abs(target)>.078f?Mathf.Sign(target):0;
            CounterInput=Mathf.Clamp(target*.058f,-.125f,.125f);
            float match=steer*RecoverySteer;
            // A held cornering input, coasting back to zero and resuming the
            // original line are not countersteer. Require a new correction
            // beyond the pre-contact input and actual steering into the skid.
            float correction=match-Mathf.Max(0,referenceSteer*RecoverySteer);
            bool opposes=age>=.04f&&loss>=.014f&&correction>.017f&&Mathf.Abs(target)>.18f;
            if(opposes){counter+=dt;CounterSeconds+=dt;}
            float catchTyre=opposes?Mathf.InverseLerp(.015f,.075f,correction):0;
            assist+=dt*(catchTyre*1.5f+((1-driver.CurrentAcceleration)*.25f));
            float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.078f,release,age+assist));
            loss=peak*Mathf.SmoothStep(0,1,age/.078f)*fade;
            PeakRearLoss=Mathf.Max(PeakRearLoss,loss);
            if(age>.20f&&loss<.014f&&Mathf.Abs(slip)<1.1f&&Mathf.Abs(yaw)<4)settled+=dt;
            else settled=0;
            if(settled>.07f){
                Completed++;RecoverySeconds=age;
                if(counter>=.04f)Saves++;
                InRecovery=false;loss=RecoverySteer=CounterInput=0;
            }else if(age>2.5f)Cancel();
        }
        void FixedUpdate(){
            var flight=R161Flight.Current;
            if(!driver||!body||body.isKinematic||driver.FlightHold||R164Course.Relocated||
               (flight&&flight.LockVehicle)||Drifting()){Cancel();return;}
            float dt=Time.fixedDeltaTime;
            var vel=body.velocity;
            float forward=Vector3.Dot(vel,transform.forward);
            if(forward<6f){Cancel();return;}
            int contact=0,grounded=0;
            for(int i=0;i<4;i++){
                var w=patches[i].wheel;
                if(w&&w.isActiveAndEnabled&&w.IsGrounded){grounded|=1<<i;contact++;}
            }
            if(contact<3){Cancel();return;}
            SlipDeg=Mathf.Atan2(Vector3.Dot(vel,transform.right),forward)*Mathf.Rad2Deg;
            YawDeg=Vector3.Dot(body.angularVelocity,transform.up)*Mathf.Rad2Deg;
            if(InRecovery){if(Blocked())Cancel();else WheelResponse(dt);}
            blend=Mathf.MoveTowards(blend,1,dt*4.5f);
            float load=0;
            for(int i=0;i<4;i++){
                ref var c=ref patches[i];
                var w=c.wheel;var wc=c.hub;
                if((grounded&(1<<i))==0||!wc||!wc.enabled){
                    c.filteredLoad=c.factor=c.speedFactor=1;continue;
                }
                float nominal=Mathf.Max(1,wc.sprungMass*9.81f);
                float measured=Mathf.Clamp(w.GetHit.force/nominal,.18f,2.75f);
                c.filteredLoad=Mathf.Lerp(c.filteredLoad,measured,Mathf.Min(1,dt*13));
                PeakTyreLoad=Mathf.Max(PeakTyreLoad,c.filteredLoad);load+=c.filteredLoad;
                float lat=Mathf.InverseLerp(.18f,1.10f,w.SidewaysSlipNormalized);
                float longitudinal=Mathf.InverseLerp(.25f,1.10f,w.ForwardSlipNormalized);
                float utilisation=Mathf.Max(lat,longitudinal);
                float pressure=1-tune.load*(c.filteredLoad-1);
                float side=(i<2?tune.front:tune.rear)*pressure*(1-tune.combined*longitudinal*longitudinal);
                float drive=pressure*(1-tune.combined*.58f*lat*lat);
                float response=dt*26;
                c.factor=Mathf.Lerp(c.factor,Mathf.Lerp(1,side,utilisation*blend),response);
                c.speedFactor=Mathf.Lerp(c.speedFactor,Mathf.Lerp(1,drive,lat*longitudinal*blend),response);
                // Base curves have been refreshed for this step by Wheel and,
                // on the player car, ArcadeDriftController. Never compound.
                float multiplier=c.factor*(1-loss*(i<2?.14f:1));
                if(Mathf.Abs(1-multiplier)>.001f){
                    var sf=wc.sidewaysFriction;
                    sf.stiffness*=multiplier;wc.sidewaysFriction=sf;
                }
                if(Mathf.Abs(1-c.speedFactor)>.001f){
                    var ff=wc.forwardFriction;
                    ff.stiffness*=c.speedFactor;wc.forwardFriction=ff;
                }
            }
            GripFront=(patches[0].factor+patches[1].factor)*.5f*(1-loss*.14f);
            GripRear=(patches[2].factor+patches[3].factor)*.5f*(1-loss);
            LastLoad=load/contact;
        }
    }
}
