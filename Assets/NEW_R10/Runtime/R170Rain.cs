// NEW R14.30. One world-space spray batch for the whole field. Reuse the
// incremental ring uploader so a contact transition never spawns an object.
using UnityEngine;
using V=VRRacing.Desktop.R169Effects.V;

namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(2033),DisallowMultipleComponent]
    public sealed class R170Rain : MonoBehaviour
    {
        public static R170Rain Current {get;private set;}
        public int Drops=>R11Weather.ActiveDrops;
        public int Sprays {get;private set;}
        public int AiSprays {get;private set;}
        public int LiveSpray=>spray==null?0:spray.count;
        public int DrawCalls {get;private set;}
        public float Discharge {get;private set;}
        public float Sound=>hiss?hiss.volume:0;
        static readonly int Water=Shader.PropertyToID("_R170Water");
        R169Effects.Batch spray;
        R169Thermal car;Rigidbody vehicle;
        R09Soundscape mix;
        XrViewDirector view;
        AudioSource hiss;
        int epoch=-1;
        uint seed=193481;
        bool reduced;
        readonly float[] budget=new float[32];
        readonly R163Models[] bodies=new R163Models[7];
        // Half-track is independent of body width, especially on the rally car.
        static readonly int Front=Shader.PropertyToID("_FrontHub"),Rear=Shader.PropertyToID("_RearHub");
        readonly Vector2[] axles=new Vector2[7];

        void OnEnable(){Current=this;epoch=-1;}
        void Start(){
            car=GetComponent<R169Thermal>();vehicle=GetComponent<Rigidbody>();
            mix=FindObjectOfType<R09Soundscape>();
            view=FindObjectOfType<XrViewDirector>();
            Shader shader=Resources.Load<Shader>("R170Mist");
            if(shader&&shader.isSupported)spray=new R169Effects.Batch(shader,240,.59f,gameObject.scene);
            var obj=new GameObject("R170 water under tyres");
            obj.transform.SetParent(transform,false);
            hiss=obj.AddComponent<AudioSource>();
            hiss.playOnAwake=false;hiss.loop=true;hiss.volume=0;
            hiss.spatialBlend=.69f;hiss.spread=96;hiss.dopplerLevel=0;
            hiss.minDistance=2.9f;hiss.maxDistance=27;hiss.priority=101;
            hiss.clip=Resources.Load<AudioClip>("R11Drizzle");
        }
        void Silence(){
            if(hiss){hiss.volume=0;if(hiss.isPlaying)hiss.Stop();}
            if(LiveSpray>0)spray.Reset();
            DrawCalls=0;Discharge=0;
            System.Array.Clear(budget,0,budget.Length);
        }
        void OnDisable(){
            if(Current==this){R173Wake.Clear();Current=null;Shader.SetGlobalVector(Water,Vector4.zero);}
            Silence();
        }
        void OnDestroy(){spray?.Dispose();}
        float Rand(){
            seed=unchecked(seed*1664525u+1013904223u);
            return (seed>>8)*(1f/16777216f);
        }
        void Cast(int index,Vector3 p,Vector3 n,Vector3 right,Vector3 velocity,
                  float q,float slip,float dt,float now){
            if(spray==null||q<.012f)return;
            bool own=index<4;
            // Budget in particles/s. The nearest axles get the densest cloud.
            float amount=(own?38:17)*(reduced?.62f:1)*(q*.70f+.30f);
            float acc=budget[index]+dt*amount;
            int count=Mathf.Min((int)acc,2);
            budget[index]=acc-Mathf.Floor(acc);
            float sign=(index&1)==0?-1:1;
            for(int i=0;i<count;i++){
                float phase=Rand();
                Vector3 origin=p+n*.105f+right*sign*(.089f+phase*.084f)
                    -velocity*((i+Rand())*(dt/count));
                // The outboard sheet falls first, the inner fine spray is
                // entrained in the wake. Velocity follows slides, not the nose.
                Vector3 move=n*(1.59f+1.87f*phase+.48f*slip)
                    +right*(sign*(1.07f+1.39f*q+phase*.89f))
                    -velocity*(.042f+.084f*phase);
                var v=new Vector4(move.x,move.y,move.z,phase);
                // Encode local brake energy in the integral part of the noise seed.
                if(!own&&R171Event.City>0){
                    var source=bodies[(index-4)>>2];
                    if(source&&index%4>=2)v.w+=1+Mathf.Floor(3.999f*source.Brake);
                }
                float a=q*(reduced?.195f:.224f)*(.79f+.36f*Rand());
                spray.Append(now,new V(origin,-1,-1,a,now,v),new V(origin,1,-1,a,now,v),
                    new V(origin,1,1,a,now,v),new V(origin,-1,1,a,now,v));
                if(own)Sprays++;else AiSprays++;
            }
        }
        void Field(float dt,float now,float wet){
            var race=R162Rivals.Current;
            if(!race)return;
            for(int i=0;i<race.Count&&i<bodies.Length;i++){
                Transform root=race.DriverRoot(i);
                if(!root||!root.gameObject.activeInHierarchy||race.Airborne(i))continue;
                float sq=(root.position-transform.position).sqrMagnitude;
                float speed=race.Speed(i);
                if(sq>(reduced?1225:2916)||speed<3)continue;
                R163Models body=bodies[i];
                if(!body||body.transform!=root){
                    body=bodies[i]=root.GetComponent<R163Models>();
                    if(!body||!body.Finish)continue;
                    axles[i]=new Vector2(body.Finish.GetVector(Front).x,body.Finish.GetVector(Rear).x);
                }
                Vector3 n=root.up,right=root.right,v=root.forward*speed;
                float fall=1-Mathf.InverseLerp(576,reduced?1225:2916,sq);
                float rate=Mathf.InverseLerp(3,32,speed)*fall;
                // Rear jets survive at medium range; the body hides the front pair.
                for(int k=sq>(reduced?100:400)?2:0;k<4;k++){
                    Vector3 p=root.position+root.forward*(k<2?body.FrontZ:body.RearZ)
                        +right*((k%2==0?-1:1)*(k<2?axles[i].x:axles[i].y));
                    float q=Mathf.Clamp01(wet*.71f+.51f*R170Weather.WaterAt(p))*rate;
                    int index=4+4*i+k;
                    if(sq<(reduced?225:625))R173Wake.Track(index,p,R169Thermal.profiles[body.Slot].width,speed,q,0,now);
                    Cast(index,p,n,right,v,q,0,dt,now);
                }
            }
        }
        void LateUpdate(){
            if(Current!=this)return;
            reduced=R160Quality.Tier==0||(view&&view.XrActive);
            float wet=R170Weather.Wet;
            var velocity=vehicle&&R170Weather.Rain>.002f?vehicle.velocity:Vector3.zero;
            Shader.SetGlobalVector(Water,new Vector4(R170Weather.Puddle,reduced?1:0,velocity.x,velocity.z));
            if(!car||!car.isActiveAndEnabled||R164Course.Relocated||wet<.002f){
                if(epoch>=0){Silence();R173Wake.Clear();epoch=-1;}
                DrawCalls=Drops>0?2:0;
                return;
            }
            if(epoch!=car.Epoch){Silence();R173Wake.Clear();epoch=car.Epoch;}
            float dt=Mathf.Min(.066f,Time.deltaTime),now=Time.time;
            if(dt<=0)return;
            R173Wake.Begin(transform,reduced);
            float outflow=0,fast=0,skid=0;
            Vector3 centre=Vector3.zero;
            for(int k=0;k<4;k++){
                ref var w=ref car.Wheels[k];
                if(!w.Grounded)continue;
                float speed=w.Velocity.magnitude;
                float film=wet*.56f+.42f*R170Weather.WaterAt(w.Point);
                float q=Mathf.Clamp01((film+.33f*R170Weather.DrainAt(k)+.14f*w.Slip*wet)
                    *Mathf.InverseLerp(2,28,speed));
                R173Wake.Track(k,w.Point,w.Width,speed,q,w.Slip,now);
                Cast(k,w.Point,w.Normal,transform.right,w.Velocity,q,w.Slip,dt,now);
                fast=Mathf.Max(fast,speed);
                skid=Mathf.Max(skid,w.Slip);
                centre+=w.Point*q;outflow+=q;
            }
            Field(dt,now,wet);
            Discharge=Mathf.MoveTowards(Discharge,outflow*.25f,dt*5);
            if(hiss&&hiss.clip){
                if(outflow>.004f)hiss.transform.position=centre/outflow;
                hiss.volume=Discharge*(mix?mix.FXLevel:.55f)*(reduced?.32f:.40f)*(1+.29f*skid);
                hiss.pitch=.71f+.65f*Mathf.InverseLerp(2,52,fast);
                if(hiss.volume>.002f){
                    if(!hiss.isPlaying&&!AudioListener.pause){hiss.time=hiss.clip.length*.41f;hiss.Play();}
                }else if(hiss.isPlaying)hiss.Stop();
            }
            DrawCalls=(Drops>0?2:0)+(spray==null?0:spray.Submit(now,transform.position));
        }
    }
}
