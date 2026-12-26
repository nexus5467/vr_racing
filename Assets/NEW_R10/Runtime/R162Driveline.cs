using UnityEngine;

namespace PG
{
    // NEW R14.22. Island flight is opted into by the player jump gate only.
    // Preserve original road tuning, including handbrake, differential and TCS.
    public partial class CarController
    {
        public float FlightUnload { get; private set; }
        public float ContactGrip { get; private set; } = 1;
        public float ShaftSpeed { get; private set; }
        public float ClutchDrive { get; private set; } = 1;
        public bool FlightHold { get; private set; }
        float touchdown, airRate, airDrag;
        bool singleSpeed;
        // Response in rpm/s. Per-car flywheel + reflected wheel inertia tunes.
        static readonly float[] RiseRate={5730,3860,2560,6240,4910,5150,4900,6600,4740,4950,4560,3370};

        internal void LeaveIslandRamp(int model)
        {
            if(!EngineIsOn||CurrentGear<=0||DriveWheels==null||DriveWheels.Length==0)return;
            airRate=RiseRate[Mathf.Clamp(model,0,RiseRate.Length-1)];
            singleSpeed=model==2;
            airDrag=singleSpeed?380:airRate*.29f;
            FlightHold=true;FlightUnload=1;ContactGrip=.58f;ClutchDrive=0;touchdown=-1;
            InCutOff=false;CutOffTimer=0;
            ApplyLandingGrip();
        }
        internal void ClearIslandDrive()
        {
            if(!FlightHold)return;
            FlightHold=false;FlightUnload=0;ContactGrip=ClutchDrive=1;
            touchdown=0;ShaftSpeed=0;ApplyLandingGrip();
        }
        void ApplyLandingGrip(){
            for(int j=0;j<Wheels.Length;j++)Wheels[j].LandingContact=ContactGrip;
        }
        // Run after the stock pedal/brake and measured axle update, before
        // transmission demand. WheelCollider remains the angular integrator.
        bool IslandEngine(float axleRpm)
        {
            if(!EngineIsOn||CurrentGear<=0){ClearIslandDrive();return false;}
            float dt=Time.fixedDeltaTime;
            float ratio=Mathf.Abs(AllGearsRatio[CurrentGearIndex]);
            float rolling=0,shaft=0;
            int count=0,driven=0;
            for(int i=0;i<DriveWheels.Length;i++){
                var w=DriveWheels[i];
                if(!w.enabled||!w.WheelCollider)continue;
                float peripheral=Mathf.Abs(w.RPM)*w.Radius*.10471976f;
                shaft+=peripheral;driven++;
                if(w.IsGrounded){rolling+=Mathf.Abs(w.RPM);count++;}
            }
            if(driven==0||ratio<.001f){ClearIslandDrive();return false;}
            ShaftSpeed=shaft/driven;
            float throttle=Mathf.Clamp01(CurrentAcceleration);
            if(count==0 && touchdown<0){
                float cap=Mathf.Max(MinRPM,Mathf.Min(Engine.CutOffRPM-65,MaxRPM));
                float shaftRpm=Mathf.Clamp(Mathf.Abs(axleRpm)*ratio,MinRPM,cap);
                float turn=Mathf.InverseLerp(MinRPM,cap,EngineRPM);
                float governor=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.87f,1,turn));
                float torque=throttle*airRate*(1-.15f*turn)*governor;
                float drag=airDrag*(.24f+.76f*turn)*(1-.91f*throttle);
                float slip=Mathf.Clamp((shaftRpm-EngineRPM)*1.5f,-520,520);
                float net=torque-drag+slip-CurrentBrake*2200;
                TargetRPM=throttle>.02f?cap:MinRPM;
                EngineRPM=Mathf.Clamp(EngineRPM+net*dt,MinRPM,cap);
                // Internal losses only. Opening the throttle can raise rpm
                // without providing the loaded exhaust tone of a hill climb.
                EngineLoad=throttle*(singleSpeed?.035f:.08f)*governor;
                return true;
            }
            if(touchdown<0)touchdown=0;
            float surface=count>0?rolling/count:Mathf.Abs(axleRpm);
            float delta=Mathf.Abs(surface*ratio-EngineRPM);
            if(count>0)touchdown+=dt;
            float incline=Mathf.Clamp01(touchdown/.24f);
            ContactGrip=Mathf.SmoothStep(.58f,1,incline);
            float coupled=Mathf.SmoothStep(0,1,Mathf.Clamp01((touchdown-.025f)/.27f));
            float sync=Mathf.Clamp01(1-delta/2300);
            ClutchDrive=coupled*(.3f+.7f*sync);
            FlightUnload=1-coupled;ApplyLandingGrip();
            TargetRPM=Mathf.Clamp(surface*ratio,MinRPM,MaxRPM);
            float step=Mathf.Lerp(8,18,incline);
            EngineRPM=Mathf.MoveTowards(EngineRPM,TargetRPM,Mathf.Min(10200*dt,delta*(1-Mathf.Exp(-step*dt))));
            EngineLoad=throttle*ClutchDrive;
            if((touchdown>.32f&&delta<165)||touchdown>.62f){
                ClearIslandDrive();
                return false;
            }
            return true;
        }
        void IslandTorque()
        {
            float ratio=Mathf.Abs(AllGearsRatio[CurrentGearIndex]);
            for(int i=0;i<DriveWheels.Length;i++){
                var w=DriveWheels[i];
                if(!w.enabled||!w.WheelCollider)continue;
                float nm;
                if(touchdown<0){
                    // Translational velocity is never written here. Only a
                    // limited motor torque is allowed to spin the free axle.
                    var c=w.WheelCollider;
                    float inertia=.5f*c.mass*c.radius*c.radius;
                    float gap=EngineRPM/Mathf.Max(.01f,ratio)-w.RPM;
                    nm=Mathf.Clamp(gap*.10471976f*inertia*18,-100,singleSpeed?92:185);
                    if(CurrentBrake>.01f||InHandBrake||InChangeGear)nm=0;
                }else{
                    float demanded=CurrentAcceleration*CurrentMotorTorque*MaxMotorTorque*ratio;
                    nm=w.IsGrounded&&!InChangeGear?demanded*ClutchDrive:0;
                }
                w.SetMotorTorque(nm);
            }
        }
    }
}
