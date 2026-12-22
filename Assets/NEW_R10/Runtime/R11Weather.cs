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
        float water, road, wipe, message;
        public bool Requested {get; private set;}
        public void Toggle()
        {
            Requested=!Requested;
            message=Time.unscaledTime+2.4f;
        }
        void Start()
        {
            director=FindObjectOfType<XrViewDirector>();
            mix=FindObjectOfType<R09Soundscape>();
        }
        void Update()
        {
            var keys=Keyboard.current;
            if(keys!=null&&keys.f4Key.wasPressedThisFrame&&!keys.leftAltKey.isPressed&&!keys.rightAltKey.isPressed&&director&&!director.XrActive)Toggle();
        }
        void OnGUI()
        {
            if(message>Time.unscaledTime)GUI.Box(new Rect(18,59,320,35),Requested?"F4    /    Rain in daylight sectors":"F4    /    Clear");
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
            const int n=1080;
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
            if(!mix||!director||!director.ActiveCamera)return;
            bool outside=!director.XrActive&&(mix.Zone==R09Zone.City||mix.Zone==R09Zone.Ridge||mix.Zone==R09Zone.Karst);
            if(!outside){road=water=wipe=0;}
            else{
                water=Mathf.MoveTowards(water,Requested?1:0,Time.deltaTime*.79f);
                road=Mathf.MoveTowards(road,water,Time.deltaTime*(water>road?.51f:.25f));
            }
            if(water==0&&road==0){
                if(dome&&dome.gameObject.activeSelf){rain.Stop();dome.gameObject.SetActive(false);drops.gameObject.SetActive(false);}
                Shader.SetGlobalVector(Weather,Vector4.zero);wipe=0;return;
            }
            if(!dome)CreateLayers();
            if(!dome.gameObject.activeSelf){dome.gameObject.SetActive(true);drops.gameObject.SetActive(true);}
            var at=director.ActiveCamera.transform.position;
            dome.position=drops.position=at;
            if(!rain.isPlaying)rain.Play();
            rain.volume=water*mix.AmbientLevel*(mix.Cabin?.41f:.67f);
            if(water>0)wipe=Mathf.Repeat(wipe+Time.deltaTime*Mathf.Lerp(.54f,.93f,Mathf.Clamp01(mix.Speed/53)),1);
            bool eco=R10Fleet.Instance&&R10Fleet.Instance.Mode==0;
            Shader.SetGlobalVector(Weather,new Vector4(water,road,wipe,eco?1:0));
        }
        void OnDisable()
        {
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
