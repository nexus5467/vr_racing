// NEW R14.29. Tyre contact effects. One fixed pair of world-space batches per driven car.
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(2032),DisallowMultipleComponent]
    public sealed class R169Effects:MonoBehaviour
    {
        public static R169Effects Current {get;private set;}
        public int Segments {get;private set;}
        public int Puffs {get;private set;}
        public int Breaks {get;private set;}
        public int Voices {get;private set;}
        public int DrawCalls {get;private set;}
        public int LiveMarks=>marks==null?0:marks.count;
        public int LivePuffs=>clouds==null?0:clouds.count;
        public float Squeal {get;private set;}
        public float Scrub {get;private set;}
        public float PeakSlip {get;private set;}
        public float PeakSqueal {get;private set;}
        public float LongestSegment {get;private set;}

        public static bool OwnsEffects(PG.VehicleController v) => Current && v && v.gameObject==Current.gameObject &&
            Current.thermal && Current.thermal.isActiveAndEnabled && Current.marks!=null && Current.clouds!=null;
        public static bool OwnsSound(PG.VehicleController v) => Current && v && v.gameObject==Current.gameObject &&
            Current.thermal && Current.thermal.isActiveAndEnabled && Current.shear && Current.grit;
        public static void Install(R169Thermal t){
            if(!t||t.GetComponent<R169Effects>())return;
            t.gameObject.AddComponent<R169Effects>().thermal=t;
            if(!t.GetComponent<R170Rain>())t.gameObject.AddComponent<R170Rain>();
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct V {
            public Vector3 p;public Vector4 uv,extra;
            public V(Vector3 position,float s,float t,float weight,float birth,Vector4 aux){
                p=position;uv=new Vector4(s,t,weight,birth);extra=aux;
            }
        }
        // The geometry data never runs through a particle-system pool. Only the
        // contiguous ranges written since the last submission are uploaded.
        internal sealed class Batch {
            readonly V[] v;readonly float[] expiry;
            readonly GameObject root;readonly Mesh mesh;readonly Material mat;
            readonly MeshRenderer render;readonly int limit;
            readonly float lifetime;
            const MeshUpdateFlags Flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
            int head,changed; public int count;
            public Batch(Shader sh,int capacity,float ttl,Scene scene){
                limit=capacity;lifetime=ttl;
                root=new GameObject("R169 "+sh.name);
                if(scene.isLoaded && scene!=root.scene)SceneManager.MoveGameObjectToScene(root,scene);
                mesh=new Mesh{name=sh.name};mesh.MarkDynamic();
                v=new V[4*limit];expiry=new float[limit];
                mesh.SetVertexBufferParams(v.Length,
                    new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,4),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,4));
                var indices=new int[6*limit];
                for(int i=0;i<limit;i++){
                    int k=4*i,t=6*i;indices[t]=k;indices[t+1]=indices[t+3]=k+1;
                    indices[t+2]=indices[t+5]=k+3;indices[t+4]=k+2;
                }
                mesh.SetVertexBufferData(v,0,0,v.Length,0,Flags);
                mesh.SetTriangles(indices,0,false);
                root.AddComponent<MeshFilter>().sharedMesh=mesh;
                mat=new Material(sh);mat.SetFloat("_R169Life",ttl);
                render=root.AddComponent<MeshRenderer>();render.enabled=false;render.sharedMaterial=mat;
                render.shadowCastingMode=ShadowCastingMode.Off;render.receiveShadows=false;
                render.lightProbeUsage=LightProbeUsage.Off;render.reflectionProbeUsage=ReflectionProbeUsage.Off;
                render.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            }
            public void Append(float now,V a,V b,V c,V d){
                int k=4*head;v[k]=a;v[k+1]=b;v[k+2]=c;v[k+3]=d;
                expiry[head]=now+lifetime;
                head=(head+1)%limit;if(count<limit)count++;if(changed<limit)changed++;
            }
            public int Submit(float now,Vector3 centre){
                while(count>0 && expiry[(head-count+limit)%limit]<=now)count--;
                if(count==0){if(render.enabled)render.enabled=false;return 0;}
                if(changed>0){
                    int start=(head-changed+limit)%limit;
                    int n=Mathf.Min(changed,limit-start);
                    mesh.SetVertexBufferData(v,start*4,start*4,n*4,0,Flags);
                    if(n<changed)mesh.SetVertexBufferData(v,0,0,(changed-n)*4,0,Flags);
                    changed=0;
                }
                mesh.bounds=new Bounds(centre,Vector3.one*292);
                if(!render.enabled)render.enabled=true;
                return 1;
            }
            public void Reset(){
                head=changed=count=0;
                if(!render)return;
                render.enabled=false;
                System.Array.Clear(v,0,v.Length);
                mesh.SetVertexBufferData(v,0,0,v.Length,0,Flags);
            }
            public void Dispose(){Object.Destroy(root);Object.Destroy(mesh);Object.Destroy(mat);}
        }
        struct WheelTrace {
            public Vector3 at,axis,normal;
            public float opacity,length,cloudBudget,stamp,half;
            public bool touching;
        }
        readonly WheelTrace[] history=new WheelTrace[4];
        R169Thermal thermal;
        Batch marks,clouds;
        int epoch=-1;
        R09Soundscape mix;XrViewDirector view;
        AudioSource shear,grit;
        uint random=92739;
        static float Next(ref uint state){
            state=unchecked(1664525u*state+1013904223u);
            return (state>>8)*(1f/8388608f)-1;
        }
        float Rand()=>Next(ref random);
        void OnEnable(){Current=this;epoch=-1;}
        void Start(){
            mix=FindObjectOfType<R09Soundscape>();view=FindObjectOfType<XrViewDirector>();
            var sm=Resources.Load<Shader>("R169Smoke");var mk=Resources.Load<Shader>("R169Rubber");
            if(sm&&sm.isSupported&&mk&&mk.isSupported){
                marks=new Batch(mk,512,10.5f,gameObject.scene);
                clouds=new Batch(sm,128,1.22f,gameObject.scene);
            }else Debug.LogWarning("R169 tyre shaders unavailable. Keeping original wheel emitters.");
            shear=Source(true);grit=Source(false);
        }
        AudioSource Source(bool rubber){
            var a=new GameObject(rubber?"R169 tyre shear":"R169 tread scrub");
            a.transform.SetParent(transform,false);
            var s=a.AddComponent<AudioSource>();
            s.playOnAwake=false;s.loop=true;s.dopplerLevel=0;s.volume=0;
            s.spatialBlend=.77f;s.spread=54f;s.minDistance=2.7f;s.maxDistance=43;
            s.priority=93;s.rolloffMode=AudioRolloffMode.Logarithmic;
            var pcm=Friction(rubber);var clip=AudioClip.Create(a.name,pcm.Length,1,24000,false);
            clip.SetData(pcm,0);s.clip=clip;return s;
        }
        // Excite a damped tyre carcass and softer road-texture band with
        // decorrelated stochastic forcing. A short overlap closes each loop.
        internal static float[] Friction(bool rubber){
            const int n=48000,tail=960;
            var samples=new float[n];var end=new float[tail];
            uint state=rubber?93777u:20135u;
            float low=0,high=0,band=0,z=0,c=0,h=0,flutter=0,peak=.0001f;
            for(int i=0;i<n+tail;i++){
                float x=Next(ref state);
                flutter+=.003f*(Next(ref state)-flutter);
                low+=.042f*(x-low);
                high+=.44f*(x-high);
                float freq=(rubber?.226f:.091f)*(1+flutter*.92f);
                z+=freq*band;band+=freq*(x-z-(rubber?.098f:.38f)*band);
                c+=.334f*h;h+=.334f*(x-c-.146f*h);
                float pcm=rubber?.47f*band+.19f*h+.22f*(high-low):.26f*band+.68f*(high-low)+.15f*low;
                pcm=pcm/(.72f+Mathf.Abs(pcm));
                peak=Mathf.Max(peak,Mathf.Abs(pcm));
                if(i<n)samples[i]=pcm;else end[i-n]=pcm;
            }
            for(int i=0;i<tail;i++)samples[i]=Mathf.Lerp(end[i],samples[i],(float)i/tail);
            for(int i=0;i<n;i++)samples[i]*=.82f/peak;
            return samples;
        }
        void Sound(AudioSource s,float level,float pitch,Vector3 p){
            if(!s)return;
            s.transform.position=p;
            if(level<.001f){s.volume=0;if(s.isPlaying&&!AudioListener.pause)s.Stop();return;}
            s.volume=level;s.pitch=pitch;
            if(!s.isPlaying&&!AudioListener.pause)s.Play();
            if(s.isPlaying)Voices++;
        }
        static V Strip(Vector3 p,float x,float run,float weight,float now)=>new V(p,x,run,weight,now,Vector4.zero);
        static V Puff(Vector3 p,float x,float y,float opacity,float now,Vector4 v)=>new V(p,x,y,opacity,now,v);
        void Cut(ref WheelTrace w){
            if(w.touching)Breaks++;
            w=default;
        }
        internal static bool Connected(float metres,float age,float speed,float dot){
            return age>=0 && age<.145f && metres<=Mathf.Min(4.6f,.52f+speed*age*1.42f) && dot>.79f;
        }
        void Deposit(ref WheelTrace w,R169Thermal.Patch p,float slip,float speed,float time,bool low,bool vr){
            if(marks==null)return;
            Vector3 n=p.Normal;
            if(n.sqrMagnitude<.5f){Cut(ref w);return;}
            n.Normalize();
            var q=p.Point+n*.012f;
            float travel=(q-w.at).magnitude;
            if(w.touching&&!Connected(travel,time-w.stamp,speed,Vector3.Dot(w.normal,n)))Cut(ref w);
            float hot=Mathf.InverseLerp(34,112,p.TyreC);
            float opacity=(1-.86f*R170Weather.Wet)*Mathf.InverseLerp(.12f,.83f,slip)*Mathf.Lerp(.53f,.86f,hot);
            float half=Mathf.Clamp(p.Width*.46f,.072f,.176f);
            Vector3 across=Vector3.Cross(n,p.Forward).normalized;
            if(!w.touching){
                if(opacity<.02f || across.sqrMagnitude<.6f)return;
                w.touching=true;w.at=q;w.normal=n;w.stamp=time;w.axis=across;w.half=half;
                return;
            }
            if(travel<(low?.235f:.135f)){if(opacity<=0)Cut(ref w);return;}
            Vector3 axis=Vector3.Cross(n,q-w.at).normalized;
            if(axis.sqrMagnitude<.65f || Mathf.Abs(Vector3.Dot(q-w.at,n))>.15f+.13f*travel){Cut(ref w);return;}
            if(Vector3.Dot(axis,w.axis)<0)axis=-axis;
            if(Vector3.Dot(w.axis,axis)<.50f)w.axis=axis;
            float next=w.length+travel;
            marks.Append(time,
                Strip(w.at-w.axis*w.half,-1,w.length,w.opacity,time),
                Strip(w.at+w.axis*w.half, 1,w.length,w.opacity,time),
                Strip(q+axis*half,1,next,opacity,time),
                Strip(q-axis*half,-1,next,opacity,time));
            Segments++;LongestSegment=Mathf.Max(LongestSegment,travel);
            float smoke=(1-R170Weather.Wet)*Mathf.InverseLerp(.245f,.87f,slip);
            float density=smoke*(low?.67f:vr?1.02f:1.68f)*Mathf.Lerp(.76f,1.3f,hot);
            w.cloudBudget=Mathf.Min(w.cloudBudget+travel*density,low?1.75f:3.75f);
            int spawn=(int)w.cloudBudget;w.cloudBudget-=spawn;
            for(int j=0;j<spawn;j++){
                float t=(j+.5f+.18f*Rand())/spawn;
                Vector3 origin=Vector3.Lerp(w.at,q,t)+n*.165f+axis*Rand()*.055f;
                Vector3 v=p.Velocity*.13f+n*(.31f+.18f*hot)+axis*(Rand()*.37f+p.Side*.45f);
                var aux=new Vector4(v.x,v.y,v.z,Rand());
                float alpha=smoke*(vr?.126f:.202f)*(.87f+.13f*Rand());
                clouds.Append(time,Puff(origin,-1,-1,alpha,time,aux),Puff(origin,1,-1,alpha,time,aux),
                    Puff(origin,1,1,alpha,time,aux),Puff(origin,-1,1,alpha,time,aux));
                Puffs++;
            }
            w.at=q;w.axis=axis;w.normal=n;w.half=half;w.stamp=time;
            w.opacity=opacity;w.length=next;
            if(opacity<=0)Cut(ref w);
        }
        void ResetEffects(){
            for(int k=0;k<history.Length;k++)Cut(ref history[k]);
            marks?.Reset();clouds?.Reset();Scrub=Squeal=0;Voices=DrawCalls=0;
            if(shear){shear.Stop();shear.volume=0;}
            if(grit){grit.Stop();grit.volume=0;}
        }
        void LateUpdate(){
            if(!thermal||Current!=this||!thermal.isActiveAndEnabled){if(epoch>=0){ResetEffects();epoch=-1;}return;}
            if(epoch!=thermal.Epoch){ResetEffects();epoch=thermal.Epoch;}
            float time=Time.time,dt=Time.deltaTime;
            if(dt<=0)return;
            bool low=R160Quality.Tier==0,vr=view&&view.XrActive;
            float squeal=0,scrub=0,weight=0,velocity=0;
            int down=0;
            Vector3 centre=Vector3.zero;
            for(int i=0;i<4;i++){
                var p=thermal.Wheels[i];ref WheelTrace w=ref history[i];
                if(!p.Grounded||p.Velocity.sqrMagnitude<4f||R164Course.Relocated){Cut(ref w);continue;}
                down++;
                float speed=p.Velocity.magnitude;
                float slip=Mathf.Clamp01(p.Slip*Mathf.InverseLerp(2,7,speed));
                PeakSlip=Mathf.Max(PeakSlip,slip);
                if(slip<.022f&&!w.touching)continue;
                float lat=Mathf.Abs(p.Side);
                float texture=Mathf.InverseLerp(.026f,.80f,slip);
                squeal=Mathf.Max(squeal,texture*(.23f+.77f*lat));
                scrub=Mathf.Max(scrub,texture*(.54f+.46f*Mathf.Abs(p.Longitudinal)));
                centre+=p.Point*texture;weight+=texture;velocity+=speed*texture;
                Deposit(ref w,p,slip,speed,time,low,vr);
            }
            Scrub=down>0?Mathf.MoveTowards(Scrub,scrub,dt*(scrub>Scrub?13:6)):0;
            Squeal=down>0?Mathf.MoveTowards(Squeal,squeal,dt*(squeal>Squeal?10:5)):0;
            PeakSqueal=Mathf.Max(PeakSqueal,Squeal);
            centre=weight>.001f?centre/weight:transform.position;
            float pitch=Mathf.InverseLerp(5,58,velocity/Mathf.Max(weight,.001f));
            float level=(mix?mix.FXLevel:.55f)*(vr?.80f:1f);
            Voices=0;
            Sound(grit,level*(.28f-.13f*R170Weather.Wet)*Scrub,.81f+.40f*pitch,centre);
            Sound(shear,level*(.235f-.182f*R170Weather.Wet)*Squeal,.84f-.124f*R170Weather.Wet+.23f*pitch+.105f*Squeal,centre);
            DrawCalls=marks==null?0:marks.Submit(time,transform.position)+clouds.Submit(time,transform.position);
        }
        void OnDisable(){if(Current==this)Current=null;ResetEffects();}
        void OnDestroy(){marks?.Dispose();clouds?.Dispose();if(grit)Destroy(grit.clip);if(shear)Destroy(shear.clip);}
    }
}
