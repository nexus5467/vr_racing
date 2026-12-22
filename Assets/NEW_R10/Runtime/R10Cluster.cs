using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(1900)]
    public sealed class R10Cluster:MonoBehaviour
    {
        PG.CarController car;
        Mesh mesh;
        Material dial,shift;
        Rigidbody body;
        MeshRenderer screen;
        XrViewDirector cameras;
        float rpm;
        public void Fit(PG.CarController driver,XrViewDirector view){
            car=driver;body=car.GetComponent<Rigidbody>();cameras=view;
            var points=new List<Vector3>();var uvs=new List<Vector2>();var faces=new List<int>();
            void Quad(float x,float y,float z,float w,float h,int kind){
                int i=points.Count;
                foreach(var q in new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up}){
                    points.Add(new Vector3(x+(q.x-.5f)*w,y+(q.y-.5f)*h,z-(q.y-.5f)*.16f*h));
                    uvs.Add(q+Vector2.right*(kind*2));
                }
                faces.AddRange(new[]{i,i+2,i+1,i,i+3,i+2});
            }
            Quad(-.382f,.8746f,.147f,.084f,.084f,0);
            Quad(-.292f,.873f,.117f,.038f,.021f,1);

            mesh=new Mesh{name="812 instrument faces"};
            mesh.SetVertices(points);mesh.SetUVs(0,uvs);mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();mesh.UploadMeshData(true);
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            screen=gameObject.AddComponent<MeshRenderer>();
            dial=new Material(Resources.Load<Shader>("R10Dial"));screen.sharedMaterial=dial;
            screen.shadowCastingMode=ShadowCastingMode.Off;screen.receiveShadows=false;
            foreach(var filter in driver.GetComponentsInChildren<MeshFilter>()){
                if(filter.name!="Wheel_Lacing"||filter.sharedMesh.subMeshCount<5)continue;
                var bounds=filter.sharedMesh.GetSubMesh(4).bounds;
                var r=filter.GetComponent<MeshRenderer>();
                if(!r||r.sharedMaterials.Length<5)continue;
                shift=new Material(dial){name="Progressive shift lights"};
                shift.SetVector("_Shift",new Vector4(1,bounds.min.x,1/Mathf.Max(.0001f,bounds.size.x),0));
                var materials=r.sharedMaterials;materials[4]=shift;r.sharedMaterials=materials;
            }
        }
        void LateUpdate(){
            if(!screen||!car)return;
            screen.enabled=cameras&&(cameras.DesktopCockpit||cameras.XrActive);
            if(!screen.enabled)return;
            rpm=Mathf.Lerp(rpm,Mathf.Clamp01(car.EngineRPM/8800f),1-Mathf.Exp(-Time.deltaTime*22f));
            var value=new Vector4(body.velocity.magnitude*3.6f,rpm,0,0);
            dial.SetVector("_Data",value);
            if(shift)shift.SetVector("_Data",value);
        }
        void OnDestroy(){if(mesh)Destroy(mesh);if(dial)Destroy(dial);if(shift)Destroy(shift);}
    }

    [DefaultExecutionOrder(1910)]
    public sealed class R10Exhaust:MonoBehaviour
    {
        AudioSource pulse,lift;
        AudioEchoFilter echo;
        R09Soundscape mix;
        PG.CarController car;
        float throttle,next;

        public int Overruns{get;private set;}
        public void Attach(PG.CarController driver,R09Soundscape sound){
            if(!pulse){
                AudioSource Source(string key){
                    var g=new GameObject(key);
                    g.transform.SetParent(transform,false);
                    var a=g.AddComponent<AudioSource>();a.spatialBlend=0;a.volume=0;a.priority=78;
                    a.clip=Resources.Load<AudioClip>(key);a.playOnAwake=false;return a;
                }
                pulse=Source("R10Pulse");pulse.loop=true;
                lift=Source("R10Lift");
                echo=lift.gameObject.AddComponent<AudioEchoFilter>();echo.delay=137;echo.decayRatio=.36f;
                echo.wetMix=0;echo.dryMix=1;
            }
            mix=sound;car=driver;throttle=0;next=Time.time+.6f;

            pulse.Stop();lift.Stop();pulse.volume=0;
        }
        void LateUpdate(){
            if(!car||!mix||!pulse)return;
            var mode=mix.Timbre;
            bool combustion=mode=="Hammer8"||mode=="Velvet12"||mode=="Tour6";
            if(!combustion){if(pulse.isPlaying)pulse.Stop();return;}
            float gas=car.CarControl==null?0:Mathf.Clamp01(car.CarControl.Acceleration);
            float rev=car.EngineRPM;float rpm=Mathf.InverseLerp(670,6800,rev);
            float gain=mix.FXLevel*(mix.Cabin?.6f:1f)*(1-mix.Duck*.75f);
            bool tunnel=mix.Zone==R09Zone.Karst||mix.Zone==R09Zone.Ocean;
            echo.wetMix=Mathf.MoveTowards(echo.wetMix,tunnel?.28f:0,Time.deltaTime*.8f);
            float target=rev<450?0:gain*(mode=="Hammer8"?.42f:.185f)*(.59f+gas*.41f);
            pulse.pitch=Mathf.Lerp(pulse.pitch,Mathf.Clamp(.59f+rev/3850,.65f,2.3f),Time.deltaTime*11);
            pulse.volume=Mathf.MoveTowards(pulse.volume,target,Time.deltaTime*.8f);
            if(!pulse.isPlaying&&target>.002f)pulse.Play();
            if(target==0&&pulse.volume==0&&pulse.isPlaying)pulse.Stop();
            if(throttle>.55f&&gas<.21f&&rpm>.43f&&Time.time>next&&mix.Speed>8&&gain>.02f){
                lift.pitch=.81f+.38f*rpm;lift.volume=.32f*gain;
                lift.Play();next=Time.time+2.7f;Overruns++;
            }
            throttle=Mathf.Lerp(throttle,gas,Time.deltaTime*10);
        }
    }
}
