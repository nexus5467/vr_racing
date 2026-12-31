// NEW R14.27. Rebalanced PG86 and GMS by speed range after twelve-car trials. Only installed player cars receive these trims. Preserve
// original gear ratios, RPM curve, TCS, turbo, engine health and flight logic.
using UnityEngine;
using VRRacing.Desktop;
namespace PG
{
    public partial class CarController
    {
        // Relative wheel torque at 0-35, 90 and 155+ km/h. Per-car
        // envelopes rather than target speed corrections or catch-up.
        static readonly Vector3[] gridTune={
            new Vector3(1.03f,1.035f,1.05f), // 812
            new Vector3(1.06f,.974f,.94f),    // V8
            new Vector3(1.13f,1.012f,.924f),  // EV
            new Vector3(1.018f,1.055f,1.076f),// Hyper
            new Vector3(.988f,.92f,.902f),    // Pocket
            new Vector3(1.045f,.967f,.888f),  // Rally
            new Vector3(.956f,.96f,.991f),    // Targa
            new Vector3(.991f,1.023f,1.011f), // Track
            new Vector3(.945f,.982f,.955f),   // Widebody
            new Vector3(1.046f,1.23f,1.406f),// PG86
            new Vector3(.967f,1.003f,.992f),  // S34
            new Vector3(1.048f,1.246f,1.432f) // GMS
        };
        internal void SetGridTorque(int slot){
            if((uint)slot>=gridTune.Length||DriveWheels==null||DriveWheels.Length==0||Engine==null)return;
            var tune=gridTune[slot];
            float kmh=CurrentSpeed*3.6f;
            float factor=CurrentGear<0?1f:kmh<90f?
                Mathf.Lerp(tune.x,tune.y,Mathf.InverseLerp(35,90,kmh)):
                Mathf.Lerp(tune.y,tune.z,Mathf.InverseLerp(90,155,kmh));
            // NEW R14.61. Keep launch, reverse and transmission safety logic
            // in PG. Only augment forward torque on the selected player car.
            if(CurrentGear>0&&!FlightHold){
                var kit=R201Tune.Resolve(slot);
                if(kit.Power>1f)factor*=kit.Drive(kmh,R168Drift.ProtectedView(R164Race.Current));
            }
            MaxMotorTorque=Engine.MaxMotorTorque*factor/DriveWheels.Length;
        }
    }
}
