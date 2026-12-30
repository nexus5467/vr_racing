using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(1940)]
    public sealed class R11Weather : MonoBehaviour
    {
        static readonly int Weather = Shader.PropertyToID("_R11Wet");
        R09Soundscape mix;
        XrViewDirector director;
        AudioSource rain;
        Material cloud, streak;
        Transform dome, drops;
        Mesh particles;
        float water,road,wipe;
        public bool Requested=>R170Weather.Mode!=0;
        public static int ActiveDrops {get;private set;}
        public void Toggle()
        {
            var race=R164Race.Current;
            if(R195Session.Blocked||race&&(race.CountingDown||race.Finished||race.ConfiguredRace&&!R195Event.Free))return;
            R170Weather.SetMode((R170Weather.Mode+1)%R171Event.WeatherCount,true);
        }
        void Start()
        {
            R170Weather.Begin();
            gameObject.AddComponent<R171Night>();
            director=FindObjectOfType<XrViewDirector>();
            mix=FindObjectOfType<R09Soundscape>();
        }
        void Update()
        {
            var keys=Keyboard.current;
            if(keys!=null&&keys.f4Key.wasPressedThisFrame&&!keys.leftAltKey.isPressed&&!keys.rightAltKey.isPressed&&Time.timeScale>0&&!AudioListener.pause)Toggle();
            var thermal=R169Thermal.Current;
            var point=thermal?thermal.transform.position:R164Course.Point(R164Course.PlayerMetres);
            R170Weather.Tick(point);
        }
        Transform Layer(string label,Mesh mesh,Material material)
        {
            var g=new GameObject(label);
            g.transform.SetParent(transform,false);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=g.AddComponent<MeshRenderer>();
            mr.sharedMaterial=material;mr.shadowCastingMode=ShadowCastingMode.Off;
            mr.receiveShadows=false;mr.lightProbeUsage=LightProbeUsage.Off;
            mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return g.transform;
        }
        void CreateLayers()
        {
            cloud=new Material(Resources.Load<Shader>("R11Cloud"));
            streak=new Material(Resources.Load<Shader>("R11Rain"));
            dome=Layer("Storm front",Resources.GetBuiltinResource<Mesh>("Cube.fbx"),cloud);
            dome.localScale=Vector3.one*16;
            const int n=1680;
            var v=new Vector3[n*4];var uv=new Vector2[v.Length];var t=new int[n*6];
            var rng=new System.Random(113);
            for(int i=0;i<n;i++){
                var seed=new Vector3((float)rng.NextDouble(),(float)rng.NextDouble(),(float)rng.NextDouble());
                int j=i*4;
                for(int k=0;k<4;k++){v[j+k]=seed;uv[j+k]=new Vector2(k%2,k/2);}
                int q=i*6;
                t[q]=j;t[q+1]=j+1;t[q+2]=j+2;t[q+3]=j+1;t[q+4]=j+3;t[q+5]=j+2;
            }
            particles=new Mesh{name="Rain shafts",vertices=v,uv=uv,triangles=t,bounds=new Bounds(Vector3.zero,Vector3.one*57)};
            drops=Layer("Shower",particles,streak);
            rain=drops.gameObject.AddComponent<AudioSource>();
            rain.playOnAwake=false;rain.loop=true;rain.volume=0;rain.clip=Resources.Load<AudioClip>("R11Drizzle");
        }
        void LateUpdate()
        {
            ActiveDrops=0;
            if(!mix||!director||!director.ActiveCamera){
                if(dome){dome.gameObject.SetActive(false);drops.gameObject.SetActive(false);}
                Shader.SetGlobalVector(Weather,Vector4.zero);
                return;
            }
            water=R170Weather.Rain;road=R170Weather.Wet;
            bool eco=R160Quality.Tier==0||director.XrActive;
            if(water<=0){
                if(dome&&dome.gameObject.activeSelf){rain.Stop();dome.gameObject.SetActive(false);drops.gameObject.SetActive(false);}
                Shader.SetGlobalVector(Weather,new Vector4(0,road,0,eco?1:0));wipe=0;return;
            }
            if(!dome)CreateLayers();
            if(!dome.gameObject.activeSelf){dome.gameObject.SetActive(true);drops.gameObject.SetActive(true);}
            var at=director.ActiveCamera.transform.position;
            dome.position=drops.position=at;
            if(!rain.isPlaying&&!AudioListener.pause)rain.Play();
            ActiveDrops=1680;
            rain.volume=water*mix.AmbientLevel*(mix.Cabin?.41f:.67f);
            wipe=Mathf.Repeat(wipe+Time.deltaTime*Mathf.Lerp(.54f,.93f,Mathf.Clamp01(mix.Speed/53)),1);
            Shader.SetGlobalVector(Weather,new Vector4(water,road,wipe,eco?1:0));
        }
        void OnDisable()
        {
            ActiveDrops=0;
            if(dome){dome.gameObject.SetActive(false);drops.gameObject.SetActive(false);}
            Shader.SetGlobalVector(Weather,Vector4.zero);
        }
        void OnDestroy()
        {
            if(cloud)Destroy(cloud);
            if(streak)Destroy(streak);
            if(particles)Destroy(particles);
        }
    }
}
