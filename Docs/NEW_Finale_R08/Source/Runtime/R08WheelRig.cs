using UnityEngine;

namespace VRRacing.Finale
{
    // One instance per selected car. The player chassis and tyre forces remain on the original vehicle.
    [DefaultExecutionOrder(1550)]
    public sealed class R08WheelRig : MonoBehaviour
    {
        public Transform steering, originalSteering;
        public WheelCollider[] contacts;
        public Transform[] tyres;
        readonly Quaternion[] rest = new Quaternion[4];
        readonly Vector3[] centres = new Vector3[4];
        readonly float[] spin = new float[4];
        Quaternion atRest, sourceRest;

        void Awake()
        {
            atRest=steering.localRotation;
            sourceRest=originalSteering.localRotation;
            for(int i=0;i<4;i++)
            {
                rest[i]=tyres[i].localRotation;
                centres[i]=tyres[i].localPosition;
            }
        }

        void LateUpdate()
        {
            var turn=Quaternion.Inverse(sourceRest)*originalSteering.localRotation;
            steering.localRotation=atRest*turn;
            for(int i=0;i<4;i++)
            {
                var tyre=tyres[i];
                var wheel=contacts[i];
                wheel.GetWorldPose(out Vector3 p,out _);
                var hub=tyre.parent.InverseTransformPoint(p);
                var c=centres[i];
                c.y+=Mathf.Clamp(hub.y-wheel.radius/tyre.parent.lossyScale.y,-.135f,.15f);
                tyre.localPosition=c;
                spin[i]=Mathf.Repeat(spin[i]+wheel.rpm*6*Time.deltaTime,360);
                tyre.localRotation=Quaternion.Euler(0,wheel.steerAngle,0)*Quaternion.Euler(spin[i],0,0)*rest[i];
            }
        }
    }
}
