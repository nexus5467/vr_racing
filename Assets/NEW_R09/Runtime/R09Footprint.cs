using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Only the visual contact patch follows the solved suspension. No extra physics contacts.
    [DefaultExecutionOrder(1820)]
    public sealed class R09Footprint : MonoBehaviour
    {
        WheelCollider[] wheels;
        PG.CarController controller;
        Transform patch;
        MeshRenderer shadow;
        Material tail;
        bool combinedLens;
        readonly List<Renderer> runningGear=new List<Renderer>();
        bool reduced;
        Transform driver;
        float length,width,axle;
        static readonly int Glow=Shader.PropertyToID("_Lamp");
        public void Setup(R09AudioBank bank,bool rival,int index)
        {
            controller=GetComponent<PG.CarController>();if(rival){var car=GameObject.Find("Player Car");if(car)driver=car.transform;}
            wheels=GetComponentsInChildren<WheelCollider>(true);
            if(!controller||wheels.Length<2){enabled=false;return;}
            float l=0,min=100,max=-100;
            foreach(var w in wheels){
                Vector3 c=transform.InverseTransformPoint(w.transform.position);
                min=Mathf.Min(min,c.z);max=Mathf.Max(max,c.z);l=Mathf.Max(l,Mathf.Abs(c.x));
            }
            axle=.5f*(min+max);
            width=Mathf.Clamp(l*2.78f+.45f,.82f,4.4f);
            length=Mathf.Clamp((max-min)*1.57f+.47f,2.2f,9.1f);
            var obj=new GameObject("R09_TyreContact");patch=obj.transform;patch.SetParent(transform,false);
            var m=new Mesh{name="R09 contact"};
            m.vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)};
            m.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            m.triangles=new[]{0,1,2,2,3,0};m.UploadMeshData(true);
            obj.AddComponent<MeshFilter>().sharedMesh=m;
            shadow=obj.AddComponent<MeshRenderer>();shadow.sharedMaterial=bank.contact;
            shadow.receiveShadows=false;shadow.shadowCastingMode=ShadowCastingMode.Off;
            shadow.lightProbeUsage=LightProbeUsage.Off;shadow.reflectionProbeUsage=ReflectionProbeUsage.Off;
            patch.localScale=new Vector3(width,1,length);
            foreach(var r in GetComponentsInChildren<MeshRenderer>(true)){
                if(!r.enabled||r==shadow)continue;
                if(rival&&(r.name.StartsWith("rear_brakes")||r.name.StartsWith("front_discs"))){
                    runningGear.Add(r);continue;
                }
                if(r.name!="body_car"&&r.name!="Body"&&r.name!="logo_car")continue;
                var mats=r.sharedMaterials;bool changed=false;
                for(int s=0;s<mats.Length;s++){
                    if(!mats[s])continue;
                    if(rival&&mats[s].name=="M_Paint"){mats[s]=bank.liveries[index];changed=true;}
                    if((mats[s].name=="M_Light"||mats[s].name=="Tail")&&bank.brakes){
                        if(mats[s].name=="M_Light")combinedLens=true;
                        if(!tail)tail=new Material(bank.brakes){name="R09_BrakeLens"};
                        mats[s]=tail;changed=true;
                    }
                }
                if(changed)r.sharedMaterials=mats;
            }
        }
        void OnEnable()=>PlayerVehicleSwitcher.PlayerVehicleChanged+=Track;
        void OnDisable()=>PlayerVehicleSwitcher.PlayerVehicleChanged-=Track;
        void Track(PG.CarController player){if(player&&runningGear.Count>0)driver=player.transform;}
        void LateUpdate()
        {
            if(!shadow)return;
            if(driver&&runningGear.Count>0){
                float d=(driver.position-transform.position).sqrMagnitude;
                if(reduced?d<62*62:d>78*78){
                    reduced=!reduced;
                    foreach(var r in runningGear)if(r)r.forceRenderingOff=reduced;
                }
            }
            if(tail){
                if(combinedLens){
                    var center=transform.position;
                    tail.SetVector("_R09LensCenter",new Vector4(center.x,center.y,center.z,1));
                    tail.SetVector("_R09LensAxis",transform.forward);
                    tail.SetVector("_R09LensSide",transform.right);
                }
                float brake=controller.CarControl!=null?Mathf.Clamp01(controller.CarControl.BrakeReverse):0;
                tail.SetVector(Glow,new Vector4(.51f+2.1f*brake,.007f+.115f*brake,.009f+.023f*brake,1));
            }
            Vector3 normal=Vector3.zero;float height=0;int n=0;
            foreach(var w in wheels){
                if(!w||!w.enabled||!w.GetGroundHit(out var hit))continue;
                normal+=hit.normal;height+=transform.InverseTransformPoint(hit.point).y;n++;
            }
            shadow.enabled=n>=2&&normal.sqrMagnitude>.4f;
            if(!shadow.enabled)return;
            var f=Vector3.ProjectOnPlane(transform.forward,normal.normalized);
            if(f.sqrMagnitude>.02f)patch.rotation=Quaternion.LookRotation(f,normal);
            patch.localPosition=new Vector3(0,height/n+.039f,axle);
        }
        void OnDestroy(){
            if(tail)Destroy(tail);
            if(patch)Destroy(patch.GetComponent<MeshFilter>().sharedMesh);
        }
    }
}
