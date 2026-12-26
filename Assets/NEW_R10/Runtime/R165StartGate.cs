using UnityEngine;
namespace VRRacing.Desktop
{
    // The driver adapter and scripted drivers retain their own live pedals.
    // Only UVCP's physics step sees the grid interlock. No transform write,
    // kinematic toggle, engine stop, or adjustment of the headset pose.
    [DefaultExecutionOrder(-31900),DisallowMultipleComponent]
    public sealed class R165StartGate : MonoBehaviour,PG.ICarControl
    {
        PG.CarController car;
        PG.ICarControl original;
        Rigidbody body;
        Vector3 origin;
        RigidbodyConstraints owned;
        public bool Holding=>body&&enabled;
        public float Acceleration=>0;
        public float BrakeReverse=>0;
        public float Horizontal=>original==null?0:original.Horizontal;
        public float Pitch=>0;
        public bool HandBrake=>true;
        public bool Boost=>false;

        public void Arm(PG.CarController driver){
            if(car==driver&&Holding)return;
            Release();
            if(!driver||!driver.RB||driver.RB.isKinematic)return;
            car=driver;body=driver.RB;
            origin=body.position;
            enabled=true;
        }
        public void Lock(){
            if(!body||owned!=0)return;
            owned=(RigidbodyConstraints.FreezePositionX|RigidbodyConstraints.FreezePositionZ)&~body.constraints;
            body.constraints|=owned;
        }
        void FixedUpdate(){
            if(!car||!body||body.isKinematic||(body.position-origin).sqrMagnitude>32*32){
                Release();return;
            }
            if(ReferenceEquals(car.CarControl,this))return;
            original=car.CarControl;
            car.CarControl=this;
        }
        public void Unmask(){
            if(car&&ReferenceEquals(car.CarControl,this))car.CarControl=original;
            original=null;
        }
        void Restore(){
            Unmask();
            if(body)body.constraints&=~owned;
            car=null;body=null;owned=0;
        }
        public void Release(){
            if(enabled)enabled=false;
            else Restore();
        }
        void OnDisable(){Restore();}
    }
}
