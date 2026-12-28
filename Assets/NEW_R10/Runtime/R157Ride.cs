using UnityEngine;

namespace VRRacing.Desktop
{
    // Player-only suspension setup. The chassis is the rigidbody, not an animated
    // transform: tyre contact, travel, mirrors, seat mounts and VR all use one pose.
    [DefaultExecutionOrder(1515),DisallowMultipleComponent]
    public sealed partial class R157Ride : MonoBehaviour
    {
        readonly struct Tune {
            public readonly float front,rear,damping,frontBar,rearBar,rebound,relief;
            public Tune(float front,float rear,float damping,float frontBar,float rearBar,float rebound,float relief){
                this.front=front*1000;this.rear=rear*1000;this.damping=damping;
                this.frontBar=frontBar;this.rearBar=rearBar;
                this.rebound=rebound;this.relief=relief;
            }
        }
        // kN/m per corner, fraction of critical damping, UVCP anti-roll
        // coefficients, rebound gain and fast-bump relief. Gameplay tunes.
        static readonly Tune[] setups={
            new Tune(32,29,.56f,.67f,.53f,.18f,.17f), // 812
            new Tune(23,20,.53f,.42f,.33f,.23f,.22f), // V8
            new Tune(29,27,.64f,.60f,.51f,.17f,.18f), // EV
            new Tune(39,37,.58f,.93f,.85f,.18f,.15f), // Hypercar
            new Tune(22,19,.54f,.33f,.27f,.21f,.23f), // Pocket
            new Tune(21,19,.61f,.26f,.22f,.26f,.34f), // Rally
            new Tune(27,25,.54f,.55f,.42f,.20f,.22f), // Targa
            new Tune(44,40,.63f,1.06f,.94f,.15f,.13f), // Track
            new Tune(30,26,.55f,.52f,.58f,.20f,.19f), // Widebody
            new Tune(28,24,.62f,.50f,.42f,.23f,.24f), // PG86
            new Tune(34,28,.57f,.58f,.48f,.19f,.18f), // S34
            new Tune(30,27,.54f,.58f,.44f,.25f,.31f)  // GMS
        };
        struct Corner {
            public PG.Wheel wheel;
            public WheelCollider collider;
            public float damper,current,previous,baseRate,rate,stroke;
            public bool loaded;
        }
        readonly Corner[] wheels=new Corner[4];
        Tune setup;
        public int Slot {get;private set;}
        public float Rate(int corner)=>wheels[corner].collider.suspensionSpring.spring;
        public float Damping(int corner)=>wheels[corner].current;

        public static void Install(PG.CarController car,int index){
            if(!car||(uint)index>=setups.Length||car.GetComponent<R157Ride>())return;
            var contacts=car.GetComponentsInChildren<WheelCollider>();
            if(contacts.Length!=4)return;
            var rb=car.GetComponent<Rigidbody>();
            var ride=car.gameObject.AddComponent<R157Ride>();
            ride.driver=car;ride.Slot=index;ride.setup=setups[index];
            int mask=0;
            foreach(var c in contacts){
                var local=car.transform.InverseTransformPoint(c.transform.position);
                int k=(local.z<0?2:0)+(local.x>0?1:0);
                if(!c.TryGetComponent<PG.Wheel>(out var w)||c.attachedRigidbody!=rb||(mask&(1<<k))!=0){
                    ride.enabled=false;
                    Debug.LogWarning("R157 retaining donor suspension for unmatched hubs "+index);
                    return;
                }
                mask|=1<<k;
                ride.wheels[k]=new Corner{wheel=w,collider=c};
            }
            for(int i=0;i<4;i++){
                ref var corner=ref ride.wheels[i];
                var c=corner.collider;
                var spring=c.suspensionSpring;
                spring.spring=i<2?ride.setup.front:ride.setup.rear;
                float mass=c.sprungMass;
                if(mass<1)mass=c.attachedRigidbody.mass*.25f;
                corner.baseRate=corner.rate=spring.spring;
                corner.current=corner.damper=2*ride.setup.damping*Mathf.Sqrt(spring.spring*mass);
                spring.damper=corner.current;
                c.suspensionSpring=spring;
                corner.wheel.AntiRollBar=i<2?ride.setup.frontBar:ride.setup.rearBar;
            }
            R167Grip.Install(car,index,contacts);
            ride.motion=car.GetComponent<R168Drift>();
        }
        PG.CarController driver;
        R168Drift motion;
        void FixedUpdate(){
            if(driver)driver.SetGridTorque(Slot);
            // These are wheel-local travel fractions. Never difference world
            // positions across a portal or use camera motion to infer load.
            float dt=Time.fixedDeltaTime;
            float follow=1-Mathf.Exp(-dt*30);
            var jump=R161Flight.Current;
            float valve=jump?jump.LandingValve:0;
            if(Slot==1||Slot==4||Slot==5)valve*=1.34f;
            // NEW R14.43. Wheel loads already include the body's inertia.
            // Adjust only damping, not the driver's view or centre of mass.
            bool loaded=motion&&(motion.Active||motion.Settling)&&valve<.001f;
            float pitch=loaded?motion.AxleTransfer:0;
            float roll=loaded?motion.WeightShift:0;
            float gain=loaded?(motion.ComfortLimited?.13f:.225f):0;
            for(int i=0;i<4;i++){
                ref var c=ref wheels[i];
                var w=c.collider;
                bool contact=w.enabled&&w.isGrounded;
                // Share the exact current stroke with the matching road sample.
                // Re-read every physics step, including changes after a reset.
                if(contact)c.stroke=w.suspensionDistance;
                float travel=c.wheel.SuspensionPos;
                float velocity=contact&&c.loaded?(travel-c.previous)*c.stroke/dt:0;
                c.previous=travel;c.loaded=contact;
                float speed=Mathf.Abs(velocity);
                float scale=1;
                if(contact){
                    // Separate low-speed rebound and compression. Open the
                    // compression valve on sharp impacts, then slow the return.
                    if(velocity<0)scale+=setup.rebound*Mathf.SmoothStep(0,1,speed*6);
                    else{
                        scale-=setup.relief*Mathf.SmoothStep(0,1,(speed-.07f)*2.6f);
                        scale+=.24f*Mathf.SmoothStep(0,1,(travel-.80f)*6);
                    }
                    if(loaded){
                        // Resist compression of the outside shoulder. Control
                        // rebound on the unloaded side as the car changes lock.
                        float bias=(i<2?pitch:-pitch)+((i&1)==0?-roll:roll);
                        float resistance=Mathf.Clamp(velocity<0?-bias:bias,-.14f,.40f);
                        scale*=1+gain*resistance*Mathf.Clamp01(speed*7f);
                    }
                }
                // Engage a progressive bump stop over the landing and the
                // transition back to level pavement. Recover each donor tune.
                float boost=valve*(velocity<0?.39f:1.38f);
                float next=Mathf.Lerp(c.current,c.damper*(scale+boost),follow);
                float rate=c.baseRate*(1+.85f*valve);
                if(Mathf.Abs(next-c.current)<4&&Mathf.Abs(rate-c.rate)<.1f)continue;
                var spring=w.suspensionSpring;
                spring.spring=rate;spring.damper=next;w.suspensionSpring=spring;c.current=next;c.rate=rate;
            }
            RoadUpdate(dt);
        }
    }
}
