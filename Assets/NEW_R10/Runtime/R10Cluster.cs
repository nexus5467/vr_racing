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
            void Quad(Vector3 bottomLeft,Vector3 bottomRight,Vector3 topRight,Vector3 topLeft,int kind){
                int i=points.Count;
                points.AddRange(new[]{bottomLeft,bottomRight,topRight,topLeft});
                var offset=Vector2.right*(kind*2);
                uvs.AddRange(new[]{offset,offset+Vector2.right,offset+Vector2.one,offset+Vector2.up});
                faces.AddRange(new[]{i,i+2,i+1,i,i+3,i+2});
            }
            void Instrument(Vector3 center,float width,float height,float slope,int face,bool housing){
                var right=Vector3.right*(width*.5f);
                var up=new Vector3(0,1,slope)*(height*.5f);
                var a=center-right-up;
                var b=center+right-up;
                var c=center+right+up;
                var d=center-right+up;
                Quad(a,b,c,d,face);
                if(!housing)return;

                var foot=new Vector3(0,-.009f,.077f);
                var shoulder=new Vector3(0,-.016f,.051f);
                Quad(d,c,c+shoulder,d+shoulder,2);
                Quad(b,b+foot,c+shoulder,c,2);
                Quad(a+foot,a,d,d+shoulder,2);
                Quad(a+foot,b+foot,b,a,2);
                Quad(b+foot,a+foot,d+shoulder,c+shoulder,2);
            }
            Instrument(new Vector3(-.382f,.8746f,.147f),.084f,.084f,-.16f,0,false);
            Instrument(new Vector3(-.126f,.895f,.116f),.108f,.047f,.44f,1,true);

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
            var value=new Vector4(body.velocity.magnitude*3.6f,rpm,car.CurrentGear,0);
            dial.SetVector("_Data",value);
            if(shift)shift.SetVector("_Data",value);
        }
        void OnDestroy(){if(mesh)Destroy(mesh);if(dial)Destroy(dial);if(shift)Destroy(shift);}
    }

    [DefaultExecutionOrder(1910)]
    public sealed class R10Exhaust:MonoBehaviour
    {
        AudioSource pulse,lift;
        AudioEchoFilter echo,pipe;
        AudioClip crack;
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
                pipe=pulse.gameObject.AddComponent<AudioEchoFilter>();pipe.delay=89;pipe.decayRatio=.26f;
                pipe.wetMix=0;pipe.dryMix=1;
                crack=Resources.Load<AudioClip>("R11Cough");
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
            pipe.wetMix=echo.wetMix*(mix.Cabin?.48f:.68f);
            float target=rev<450?0:gain*(mode=="Hammer8"?.42f:.185f)*(.59f+gas*.41f);
            pulse.pitch=Mathf.Lerp(pulse.pitch,Mathf.Clamp(.59f+rev/3850,.65f,2.3f),Time.deltaTime*11);
            pulse.volume=Mathf.MoveTowards(pulse.volume,target,Time.deltaTime*.8f);
            if(!pulse.isPlaying&&target>.002f)pulse.Play();
            if(target==0&&pulse.volume==0&&pulse.isPlaying)pulse.Stop();
            if(throttle>.55f&&gas<.21f&&rpm>.43f&&Time.time>next&&mix.Speed>8&&gain>.02f){
                lift.pitch=.81f+.38f*rpm;lift.volume=.32f*gain;
                lift.Play();
                if(crack&&rpm>.62f&&gas<.09f)lift.PlayOneShot(crack,.49f);
                next=Time.time+2.7f;Overruns++;
            }
            throttle=Mathf.Lerp(throttle,gas,Time.deltaTime*10);
        }
    }
}
