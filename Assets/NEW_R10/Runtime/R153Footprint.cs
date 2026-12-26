using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Fit the occlusion plane to the same contact points used by WheelCollider.
    // One small mesh on the player, no additional light, camera or physics query.
    [DefaultExecutionOrder(1890)]
    public sealed class R153Footprint : MonoBehaviour
    {
        WheelCollider[] wheels;
        MeshRenderer draw;
        Mesh patch;
        Material mat;
        static readonly int Contacts=Shader.PropertyToID("_Contacts");
        static readonly int Shell=Shader.PropertyToID("_Shell");
        readonly Vector4[] hits=new Vector4[4];
        readonly Vector3[] points=new Vector3[4];
        public static void Attach(PG.CarController car,int slot,List<Renderer> exterior)
        {
            if(slot<0||slot>=12||car.GetComponent<R153Footprint>())return;
            var wheels=car.GetComponentsInChildren<WheelCollider>();
            if(wheels.Length!=4)return;
            var shader=Resources.Load<Shader>("R153Footprint");
            if(!shader||!shader.isSupported)return;
            var item=car.gameObject.AddComponent<R153Footprint>();
            item.wheels=wheels;
            var node=new GameObject("R153 contact plane"){layer=car.gameObject.layer};
            node.transform.SetParent(car.transform,false);
            item.patch=new Mesh{name="R153 chassis footprint"};
            item.patch.vertices=new[]{new Vector3(-1.56f,0,-2.82f),new Vector3(1.56f,0,-2.82f),
                                      new Vector3(1.56f,0,2.82f),new Vector3(-1.56f,0,2.82f)};
            item.patch.triangles=new[]{0,2,1,0,3,2};item.patch.UploadMeshData(true);
            node.AddComponent<MeshFilter>().sharedMesh=item.patch;
            var mr=item.draw=node.AddComponent<MeshRenderer>();
            mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;
            mr.lightProbeUsage=LightProbeUsage.Off;mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            item.mat=new Material(shader){name="R153 contact shadow"};
            mr.sharedMaterial=item.mat;mr.enabled=false;exterior.Add(mr);
        }
        void LateUpdate()
        {
            if(draw.forceRenderingOff){draw.enabled=false;return;}
            var up=transform.up;
            int total=0;
            Vector3 center=Vector3.zero,normal=Vector3.zero;
            foreach(var w in wheels){
                if(!w||!w.GetGroundHit(out var contact)||Vector3.Dot(up,contact.normal)<.65f)continue;
                if((contact.point-transform.position).sqrMagnitude>9)continue;
                center+=contact.point;normal+=contact.normal;points[total++]=contact.point;
            }
            if(total<3){draw.enabled=false;return;}
            center/=total;normal.Normalize();
            var along=Vector3.ProjectOnPlane(transform.forward,normal).normalized;
            var basis=Quaternion.LookRotation(along,normal);
            var inv=Quaternion.Inverse(basis);
            float width=0,length=0,tilt=0;
            for(int i=0;i<4;i++){
                if(i>=total){hits[i]=Vector4.zero;continue;}
                var p=inv*(points[i]-center);
                width+=Mathf.Abs(p.x);length+=Mathf.Abs(p.z);tilt=Mathf.Max(tilt,Mathf.Abs(p.y));
                hits[i]=new Vector4(p.x,p.z,1,0);
            }
            if(tilt>.095f){draw.enabled=false;return;}
            float coverage=total*.25f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.095f,tilt)));
            draw.transform.SetPositionAndRotation(center+normal*.019f,basis);
            mat.SetVectorArray(Contacts,hits);
            mat.SetVector(Shell,new Vector4(width/total+.09f,length/total+.53f,coverage,0));
            draw.enabled=true;
        }
        void OnDestroy(){if(mat)Destroy(mat);if(patch)Destroy(patch);}
    }
}
