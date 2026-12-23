using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Per-encounter optics. The streamer continues to own the scene fog and lighting.
    internal sealed class R145Abyss
    {
        static readonly int Water = Shader.PropertyToID("_Water145");
        static readonly int Body = Shader.PropertyToID("_Body145");
        static readonly int Axis = Shader.PropertyToID("_Forward145");
        static readonly int Fog = Shader.PropertyToID("_Fog145");
        static readonly int Flow = Shader.PropertyToID("_Flow145");

        sealed class Binding
        {
            public SkinnedMeshRenderer skin;
            public Material[] old;
        }

        sealed class Animal
        {
            public Transform root;
            public readonly List<Binding> bound=new List<Binding>();
            public readonly Dictionary<Material,Material> films=new Dictionary<Material,Material>();
            public float distance;

            public void Attach(Transform target,Shader shader)
            {
                root=target;
                if(!target||!shader||!shader.isSupported)return;
                foreach(var skin in target.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                    var original=skin.sharedMaterials;
                    Material[] next=null;
                    for(int k=0;k<original.Length;k++){
                        var source=original[k];
                        if(!source||!source.HasProperty("_BaseMap")||!source.HasProperty("_EmissionMap")||
                           !source.GetTexture("_BaseMap")||!source.GetTexture("_EmissionMap"))continue;
                        if(!films.TryGetValue(source,out var film)){
                            film=new Material(shader){name="R145 "+source.name,hideFlags=HideFlags.DontSave};
                            film.CopyPropertiesFromMaterial(source);
                            films.Add(source,film);
                        }
                        if(next==null)next=(Material[])original.Clone();
                        next[k]=film;
                    }
                    if(next==null)continue;
                    bound.Add(new Binding{skin=skin,old=original});
                    skin.sharedMaterials=next;
                }
            }

            public float Update(Vector3 driver,float time,float depth,float near,float companion,bool eco,Vector4 fog)
            {
                distance=float.PositiveInfinity;
                if(!root||!root.gameObject.activeInHierarchy||bound.Count==0)return 0;
                var p=root.position;
                var forward=root.forward;
                distance=Vector3.Distance(driver,p);
                float maps=eco?0:1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(141,244,distance));
                var water=new Vector4(time,depth,Mathf.Clamp01(near),eco?1:0);
                var body=new Vector4(p.x,p.y,p.z,companion);
                var axis=new Vector4(forward.x,forward.y,forward.z,maps);
                foreach(var film in films.Values){
                    film.SetVector(Water,water);film.SetVector(Body,body);
                    film.SetVector(Axis,axis);film.SetVector(Fog,fog);
                }
                return Mathf.Clamp01(near)*Mathf.SmoothStep(1,0,Mathf.InverseLerp(91,194,distance));
            }

            public void Release()
            {
                foreach(var b in bound)if(b.skin)b.skin.sharedMaterials=b.old;
                foreach(var film in films.Values)if(film)Object.Destroy(film);
                films.Clear();bound.Clear();root=null;
            }
        }

        readonly Animal escort=new Animal(),hero=new Animal();
        Mesh motes;
        Material light;
        GameObject school;

        public void Bind(Transform companion,Transform primary)
        {
            Clear();
            var shader=Resources.Load<Shader>("R145Abyss");
            escort.Attach(companion,shader);
            hero.Attach(primary,shader);
            Debug.Log($"R145 abyss skins escort={escort.bound.Count} hero={hero.bound.Count}");
            var plume=Resources.Load<Shader>("R145Motes");
            if(!plume||!plume.isSupported||(!companion&&!primary))return;
            // A single small patch of drifting spores. No geometry around the camera or dashboard.
            const int count=40;
            var rng=new System.Random(145);
            var p=new Vector3[count*4];var uv=new Vector2[count*4];var t=new int[count*6];
            for(int k=0;k<count;k++){
                int j=4*k,q=6*k;
                float side=k%2==0?1:-1;
                var seed=new Vector3(side*(6+19*(float)rng.NextDouble()),
                    -11+20*(float)rng.NextDouble(),48*((float)rng.NextDouble()-.5f));
                for(int m=0;m<4;m++){p[j+m]=seed;uv[j+m]=new Vector2(m%2,m/2);}
                t[q]=j;t[q+1]=j+1;t[q+2]=j+2;t[q+3]=j+1;t[q+4]=j+3;t[q+5]=j+2;
            }
            motes=new Mesh{name="R145 side currents",vertices=p,uv=uv,triangles=t,
                           bounds=new Bounds(Vector3.zero,new Vector3(68,39,69))};
            motes.UploadMeshData(true);
            light=new Material(plume){name="R145 side currents",hideFlags=HideFlags.DontSave};
            school=new GameObject("R145 side currents"){layer=(companion?companion:primary).gameObject.layer};
            school.SetActive(false);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(school,(companion?companion:primary).gameObject.scene);
            school.AddComponent<MeshFilter>().sharedMesh=motes;
            var r=school.AddComponent<MeshRenderer>();
            r.sharedMaterial=light;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;r.lightProbeUsage=LightProbeUsage.Off;
        }

        public void Tick(Vector3 driver,float time,float depth,float nearA,float nearB)
        {
            depth=Mathf.Clamp01(depth);
            bool eco=R10Fleet.Instance&&R10Fleet.Instance.Mode==0;
            Color c=RenderSettings.fogColor;
            float d=Mathf.Clamp(RenderSettings.fogDensity,.0052f,.012f);
            var fog=new Vector4(c.r,c.g,c.b,d);
            float a=escort.Update(driver,time,depth,nearA,1,eco,fog);
            float b=hero.Update(driver,time,depth,nearB,0,eco,fog);
            if(!school)return;
            float visibility=Mathf.Max(a,b)*Mathf.SmoothStep(0,1,depth*2);
            bool show=!eco&&visibility>.012f;
            if(school.activeSelf!=show)school.SetActive(show);
            if(!show)return;
            var animal=a>b?escort:hero;
            var p=animal.root.position;
            // Keep the lowest particles clear of the glazed roadway.
            p.y=Mathf.Max(p.y,driver.y+29);
            school.transform.position=p;
            light.SetVector(Flow,new Vector4(time,visibility,a>b?1:0,driver.y));
        }

        public void Clear()
        {
            escort.Release();hero.Release();
            if(school){school.SetActive(false);Object.Destroy(school);}
            if(motes)Object.Destroy(motes);
            if(light)Object.Destroy(light);
            school=null;motes=null;light=null;
        }
    }
}
