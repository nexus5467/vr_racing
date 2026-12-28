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

        // NEW R14.46. Small post-animation hinge offsets on the supplied
        // skeleton. Only undo the previous offset if the animator did not
        // replace it. Never accumulate rotations on stationary or culled rigs.
        struct Hinge
        {
            public Transform bone;
            public Vector3 axis;
            Quaternion rest,written;
            bool applied;
            public void Set(float degrees)
            {
                if(!bone)return;
                Quaternion current=bone.localRotation;
                if(applied&&Mathf.Abs(Quaternion.Dot(current,written))>.9999998f)
                    current=rest;
                else if(degrees==0){applied=false;return;}
                rest=current;
                written=degrees==0?rest:rest*Quaternion.AngleAxis(degrees,axis);
                bone.localRotation=written;
                applied=degrees!=0;
            }
        }

        sealed class Animal
        {
            public Transform root;
            public readonly List<Binding> bound=new List<Binding>();
            public readonly Dictionary<Material,Material> films=new Dictionary<Material,Material>();
            public float distance;
            public float fin;
            public int eyes,heads;
            public float jaw;
            public int JawBones=>hinges[6].bone?1:0;
            public int BodyBones=>(hinges[7].bone?1:0)+(hinges[8].bone?1:0);
            static readonly string[] nodes={
                "shld_tent_L","shld_tent_R","joint2_L","joint2_R","tail3","tail5","jaw_top","chest","hips"
            };
            readonly Hinge[] hinges=new Hinge[nodes.Length];
            int hingeCount;
            bool waved;
            void BindFins(Transform owner)
            {
                foreach(var child in owner.GetComponentsInChildren<Transform>(true)){
                    int index=System.Array.IndexOf(nodes,child.name);
                    if(index<0||hinges[index].bone)continue;
                    // NEW R14.47. jaw_top is terminal. Use the actor basis
                    // from the original patrol, transformed into each local rest frame.
                    if(index>=6){
                        Vector3 direction=index==6?-owner.right:owner.up;
                        hinges[index]=new Hinge{bone=child,axis=child.InverseTransformDirection(direction).normalized};
                        continue;
                    }
                    if(child.childCount==0)continue;
                    // Reconstruct the hinge from the authored child segment.
                    // Shoulder lobes flex up/down; the tail sweeps laterally.
                    Vector3 ray=child.GetChild(0).localPosition.normalized;
                    Vector3 axis=Vector3.Cross(ray,child.InverseTransformDirection(index<4?owner.up:owner.right));
                    if(axis.sqrMagnitude<.001f)continue;
                    hinges[index]=new Hinge{bone=child,axis=axis.normalized};
                    hingeCount++;
                }
            }
            void Rest()
            {
                if(!waved)return;
                for(int i=0;i<hinges.Length;i++)hinges[i].Set(0);
                waved=false;fin=jaw=0;
            }
            void Stroke(float time,float companion,float proximity,bool eco)
            {
                if(proximity<=.0001f){Rest();return;}
                waved=true;
                float beat=time*(companion>.5f?1.43f:1.07f)+companion*1.25f;
                float pull=proximity*(eco?.74f:1);
                float swing=pull*(.83f*Mathf.Sin(beat)+.22f*Mathf.Sin(2*beat-.56f));
                fin=hinges[0].bone?swing:0;
                hinges[0].Set(swing);
                hinges[1].Set(swing+.09f*pull*Mathf.Sin(beat-.38f));
                hinges[2].Set(eco?0:.72f*pull*Mathf.Sin(beat-.57f));
                hinges[3].Set(eco?0:.72f*pull*Mathf.Sin(beat-.68f));
                hinges[4].Set(.26f*pull*Mathf.Sin(beat-1.07f));
                hinges[5].Set(.43f*pull*Mathf.Sin(beat-1.63f));
                // The existing animation owns the broad motion. A smaller
                // phase offset travels through the chest, pelvis and tail.
                float breathe=.5f+.5f*Mathf.Sin(beat*.78f+.35f);
                jaw=hinges[6].bone?pull*(.16f+1.62f*breathe*breathe):0;
                hinges[6].Set(jaw);
                hinges[7].Set(eco?0:.23f*pull*Mathf.Sin(beat+.29f));
                hinges[8].Set(eco?0:.34f*pull*Mathf.Sin(beat-.48f));
            }
            // Eyes and plates share their original texture atlas but need
            // distinct optical responses. Reuse one film per original and type.
            readonly Dictionary<Material,Material> lenses=new Dictionary<Material,Material>();
            readonly Dictionary<Material,Material> masks=new Dictionary<Material,Material>();
            public int Hinges=>hingeCount;

            public void Attach(Transform target,Shader shader)
            {
                root=target;
                if(!target||!shader||!shader.isSupported)return;
                BindFins(target);
                foreach(var skin in target.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                    bool eye=skin.sharedMesh&&skin.sharedMesh.name.StartsWith("Eyes_");
                    bool head=skin.sharedMesh&&skin.sharedMesh.name.StartsWith("Head_");
                    var library=eye?lenses:head?masks:films;
                    var original=skin.sharedMaterials;
                    Material[] next=null;
                    for(int k=0;k<original.Length;k++){
                        var source=original[k];
                        if(!source||!source.HasProperty("_BaseMap")||!source.HasProperty("_EmissionMap")||
                           !source.GetTexture("_BaseMap")||!source.GetTexture("_EmissionMap"))continue;
                        if(!library.TryGetValue(source,out var film)){
                            film=new Material(shader){name="R145 "+source.name,hideFlags=HideFlags.DontSave};
                            film.CopyPropertiesFromMaterial(source);
                            film.SetFloat("_Lens186",eye?1f:0f);
                            film.SetFloat("_Head187",head?1f:0f);
                            library.Add(source,film);
                        }
                        if(next==null)next=(Material[])original.Clone();
                        next[k]=film;
                    }
                    if(next==null)continue;
                    if(eye)eyes++;
                    if(head)heads++;
                    bound.Add(new Binding{skin=skin,old=original});
                    skin.sharedMaterials=next;
                }
            }

            public float Update(Vector3 driver,float time,float depth,float near,float companion,bool eco,Vector4 fog)
            {
                distance=float.PositiveInfinity;
                if(!root||!root.gameObject.activeInHierarchy||bound.Count==0){Rest();return 0;}
                var p=root.position;
                var forward=root.forward;
                distance=Vector3.Distance(driver,p);
                float maps=eco?0:1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(141,244,distance));
                var water=new Vector4(time,depth,Mathf.Clamp01(near),eco?1:0);
                var body=new Vector4(p.x,p.y,p.z,companion);
                var axis=new Vector4(forward.x,forward.y,forward.z,maps);
                Stroke(time,companion,water.z*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(170,280,distance))),eco);
                foreach(var film in masks.Values){
                    film.SetVector(Water,water);film.SetVector(Body,body);
                    film.SetVector(Axis,axis);film.SetVector(Fog,fog);
                }
                foreach(var film in lenses.Values){
                    film.SetVector(Water,water);film.SetVector(Body,body);
                    film.SetVector(Axis,axis);film.SetVector(Fog,fog);
                }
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
                Rest();
                foreach(var film in lenses.Values)if(film)Object.Destroy(film);
                foreach(var film in masks.Values)if(film)Object.Destroy(film);
                masks.Clear();lenses.Clear();heads=eyes=hingeCount=0;
                System.Array.Clear(hinges,0,hinges.Length);
                films.Clear();bound.Clear();root=null;
            }
        }

        readonly Animal escort=new Animal(),hero=new Animal();
        public float EscortJawDegrees=>escort.jaw;
        public float PrimaryJawDegrees=>hero.jaw;
        public float EscortFinDegrees=>escort.fin;
        public float PrimaryFinDegrees=>hero.fin;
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
            Debug.Log($"R186 anatomy hinges={escort.Hinges}/{hero.Hinges} eyes={escort.eyes}/{hero.eyes}");
            Debug.Log($"R187 anatomy jaw={escort.JawBones}/{hero.JawBones} body={escort.BodyBones}/{hero.BodyBones} head={escort.heads}/{hero.heads}");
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
