using UnityEngine;
using UnityEngine.Rendering;
using VRRacing.Finale;
namespace VRRacing.Desktop
{
    // NEW R14.26. Single transient batch, six persistent body-local marks,
    // six short mono voices. All are owned by the running race scene.
    [DefaultExecutionOrder(1998)]
    public sealed class R166Impact : MonoBehaviour
    {
        public static R166Impact Current {get;private set;}
        public static void Emit(int driver,Vector3 point,Vector3 normal,float intensity,int kind,bool player,int other=-1){
            if(Current)Current.Hit(driver,point,normal,Mathf.Clamp01(intensity),Mathf.Clamp(kind,0,2),player,other);
        }
        readonly R167BodyDamage damage=new R167BodyDamage();
        public int DentCount=>damage.Dents;
        public int BumperCount=>damage.Bumpers;
        public int LensCount=>damage.Lenses;
        public int PlayerDents=>damage.PlayerDents;
        public int PlayerLampMask=>damage.PlayerMask;
        public int ActiveDents=>damage.Active;
        public float PeakDentMm=>damage.PeakMm;
        public bool TryDent(Transform vehicle,out Vector3 at,out Vector3 outer,out float mm)
            =>damage.TryDent(vehicle,out at,out outer,out mm);

        public int Sparks {get;private set;}
        public int Smoke {get;private set;}
        public int Heard {get;private set;}
        public int Scuffs {get;private set;}
        public int PlayerScuffs {get;private set;}
        public int ScarsVisible {get;private set;}
        public int Events {get;private set;}
        public int Draws {get;private set;}
        public int PeakLive {get;private set;}
        public int LastLive {get;private set;}
        public float LastStrike {get;private set;}=-10;
        public int LastDriver {get;private set;}
        public Vector3 LastPoint {get;private set;}
        public Transform LastCar {get;private set;}
        public int LastKind {get;private set;}
        const int Max=112,Marks=6;
        static readonly int Origin=Shader.PropertyToID("_R166Origin"),Rail=Shader.PropertyToID("_R166Rail"),
            Face=Shader.PropertyToID("_R166Face"),Painted=Shader.PropertyToID("_R166Count");
        struct Spot {
            public Transform owner;
            public Vector3 at,normal,tangent;
            public float width,depth,crease;
            public int tag;
        }
        readonly Spot[] patches=new Spot[Marks];
        readonly Vector4[] pos=new Vector4[Marks],dir=new Vector4[Marks],tangent=new Vector4[Marks];
        readonly AudioSource[] voices=new AudioSource[6];
        readonly AudioClip[] sounds=new AudioClip[6];
        // Static positions, velocities and times. Only update when spawning.
        readonly Vector3[] points=new Vector3[Max*4];
        readonly Vector4[] velocity=new Vector4[Max*4],times=new Vector4[Max*4];
        readonly Vector3[] launch=new Vector3[Max];
        readonly float[] death=new float[Max];
        MeshRenderer rendererFX;
        Mesh debris;
        Material finish;
        int cursor,voice,playerMark,otherMark;
        R09Soundscape mix;
        PlayerVehicleSwitcher sw;
        PG.CarController car;
        Rigidbody body;
        WheelCollider[] wheels;
        float nextWheel,until;
        bool dirty;
        uint state=927465;
        float Random01(){
            state=unchecked(1664525u*state+1013904223u);
            return (state>>8)*(1f/16777216f);
        }
        float Noise()=>2*Random01()-1;
        void Start(){
            Current=this;Shader.SetGlobalFloat(Painted,0);R167BodyDamage.Silence();
            sw=FindObjectOfType<PlayerVehicleSwitcher>();
            mix=FindObjectOfType<R09Soundscape>();
            Bind();
            var sh=Resources.Load<Shader>("R166Impact");
            if(sh&&sh.isSupported){
                var g=new GameObject("R166 · impact spray");
                g.transform.SetParent(transform,false);
                debris=new Mesh{name="R166 · ballistic quads"};debris.MarkDynamic();
                var uv=new Vector2[Max*4];var indices=new int[Max*6];
                for(int i=0;i<Max;i++){
                    int k=i*4,z=i*6;
                    uv[k]=new Vector2(-1,-1);uv[k+1]=new Vector2(1,-1);
                    uv[k+2]=new Vector2(1,1);uv[k+3]=new Vector2(-1,1);
                    indices[z]=k;indices[z+1]=indices[z+3]=k+1;
                    indices[z+2]=indices[z+5]=k+3;indices[z+4]=k+2;
                }
                debris.vertices=points;debris.uv=uv;debris.SetUVs(1,velocity);debris.SetUVs(2,times);
                debris.triangles=indices;g.AddComponent<MeshFilter>().sharedMesh=debris;
                rendererFX=g.AddComponent<MeshRenderer>();rendererFX.enabled=false;
                finish=new Material(sh){name="R166 impact"};rendererFX.sharedMaterial=finish;
                rendererFX.shadowCastingMode=ShadowCastingMode.Off;rendererFX.receiveShadows=false;
                rendererFX.lightProbeUsage=LightProbeUsage.Off;rendererFX.reflectionProbeUsage=ReflectionProbeUsage.Off;
                rendererFX.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            }else Debug.LogError("R166 effect shader missing");
            for(int i=0;i<voices.Length;i++){
                sounds[i]=Synthesize(i%3,i>=3);
                var t=new GameObject("R166 contact "+i);t.transform.SetParent(transform,false);
                var s=voices[i]=t.AddComponent<AudioSource>();s.playOnAwake=false;s.dopplerLevel=0;
                s.minDistance=1.65f;s.maxDistance=44;s.spatialBlend=1;
                s.rolloffMode=AudioRolloffMode.Logarithmic;s.spread=14;s.priority=88;
            }
        }
        void Bind(){
            var next=sw?sw.CurrentCar:null;
            if(car==next)return;
            damage.ResetPlayer();
            car=next;body=car?car.RB:null;
            wheels=car?car.GetComponentsInChildren<WheelCollider>():null;
            for(int i=0;i<2;i++)patches[i]=default;
        }
        // Rubber, sheet metal and a sprung bumper have different impulses.
        // A short noise-fed resonator bank keeps pitch unrelated to RPM.
        AudioClip Synthesize(int kind,bool alternate){
            const int hz=24000;
            float length=kind==0?.40f:kind==1?.51f:.58f;
            var pcm=new float[(int)(hz*length)];
            float low=0,mid=0,metal=0,crest=0;
            float baseHz=(kind==0?295:kind==1?157:84)*(alternate?.88f:1.04f);
            for(int k=0;k<pcm.Length;k++){
                float t=(float)k/hz,edge=Mathf.Min(t*1250,1);
                float z=Noise();low+=.059f*(z-low);mid+=.49f*(z-mid);
                metal+=.19f*((mid-low)-metal);
                float grain=metal*(.67f+.23f*Mathf.Sin(t*104)+.1f*Mathf.Sin(t*443));
                float ring=Mathf.Sin(6.283185f*baseHz*t*(1-.22f*t));
                float plate=.39f*Mathf.Sin(t*baseHz*17.6f)+.14f*Mathf.Sin(t*baseHz*31.85f);
                float rasp=(grain+.16f*ring+.25f*low)*Mathf.Exp(-t*(kind==0?6:11));
                float hit=(low+.4f*(mid-low)+.76f*ring+plate)*Mathf.Exp(-t*(kind==0?45:26));
                float second=t-(alternate?.065f:.047f);
                float rattle=second<=0?0:(mid+.4f*plate)*Mathf.Exp(-second*33);
                float v=edge*Mathf.Min(1,(length-t)*68)*(rasp+(kind==0?.18f:1)*hit+.37f*rattle);
                pcm[k]=v;crest=Mathf.Max(crest,Mathf.Abs(v));
            }
            for(int k=0;k<pcm.Length;k++)pcm[k]*=.83f/Mathf.Max(.01f,crest);
            var clip=AudioClip.Create("R166 contact texture "+kind,pcm.Length,1,hz,false);
            clip.SetData(pcm,0);return clip;
        }
        void Mark(Transform tr,Vector3 at,Vector3 normal,float energy,int tag,int kind){
            if(!tr)return;
            bool player=tag<0;
            Vector3 local=tr.InverseTransformPoint(at);
            Vector3 n=tr.InverseTransformDirection(normal);
            bool rear=kind==2||Mathf.Abs(n.z)>Mathf.Abs(n.x)*1.1f;
            if(rear){
                n=Vector3.forward*(local.z>=0?1:-1);
                local.x=Mathf.Clamp(local.x,-.64f,.64f);
                local.z=n.z*(player?2.19f:2.17f);
            }else{
                n=Vector3.right*(local.x>=0?1:-1);
                local.z=Mathf.Clamp(local.z,-1.15f,1.15f);
                local.x=n.x*.914f;
            }
            if(!player)local.y=Mathf.Clamp(local.y,.51f,.82f);
            // Anchor the player's mark at panel height above the road, not
            // at the physics centre of mass.
            if(player&&wheels!=null&&wheels.Length>0){
                var w=wheels[0];
                float floor=tr.InverseTransformPoint(w.transform.TransformPoint(w.center)).y-w.radius-.06f;
                local.y=Mathf.Clamp(local.y,floor+.48f,floor+.75f);
            }
            float crease=0;
            if(kind!=0&&energy>=.14f&&damage.TryDent(tr,out var struck,out var outward,out var mm)){
                crease=mm*.001f;
                local=tr.InverseTransformPoint(struck);
                n=tr.InverseTransformDirection(outward);
            }
            int pick=player?(playerMark++%2):2+otherMark++%(Marks-2);
            patches[pick]=new Spot{owner=tr,at=local,normal=n,
                tangent=(Vector3.Cross(n,Vector3.up)+Vector3.up*Noise()*.074f).normalized,
                width=(rear?.29f:.37f)+.37f*energy,depth=.65f+.35f*energy,tag=tag,crease=crease};
            Scuffs++;if(player)PlayerScuffs++;
        }
        void Spray(Vector3 at,Vector3 speed,float life,float size,float opacity){
            if(!rendererFX)return;
            int id=cursor++%Max;launch[id]=at;death[id]=Time.time+Mathf.Abs(life);
            Vector4 v=new Vector4(speed.x,speed.y,speed.z,Random01()),b=new Vector4(Time.time,life,size,opacity);
            for(int k=id*4;k<id*4+4;k++){points[k]=at;velocity[k]=v;times[k]=b;}
            dirty=true;until=Mathf.Max(until,death[id]);
            if(life<0)Sparks++;else Smoke++;
        }
        Transform skidCar;
        float skidStop,skidStart,skidStrength,skidSpeed;
        Vector3 lastSkid;
        void TyreTrail(){
            if(!skidCar||Time.time>=skidStop||!skidCar.gameObject.activeInHierarchy)return;
            var tr=skidCar;
            var p=tr.position-tr.forward*1.27f+tr.up*.21f;
            var d=p-lastSkid;
            if(d.sqrMagnitude>100){skidCar=null;return;}
            if(d.sqrMagnitude<.09f)return;
            float weight=skidStrength*Mathf.InverseLerp(skidStop,skidStart,Time.time);
            int count=Mathf.Min(R160Quality.Tier==0?2:5,Mathf.CeilToInt(d.magnitude*1.42f));
            for(int j=0;j<count;j++){
                Vector3 at=lastSkid+d*((j+.5f)/count);
                for(int s=-1;s<=1;s+=2){
                    float mix=.78f+Noise()*.14f;
                    var vel=tr.forward*(.21f*skidSpeed)+tr.right*(.43f*s+Noise()*.51f)+tr.up*.31f;
                    Spray(at+tr.right*(s*mix),vel,.55f+.37f*Random01(),.31f+.31f*Random01(),weight*.60f);
                }
            }
            lastSkid=p;
        }
        void Hit(int i,Vector3 point,Vector3 n,float e,int kind,bool player,int other){
            // NEW R14.61. Short courses don't spawn the seven-stage grid.
            var rivals=R162Rivals.Current;
            bool sand=R199SandRace.Racing;
            if((!sand&&!rivals)||!car||!body)return;
            Transform a=sand?R199SandRace.Root201(i):rivals.DriverRoot(i);
            Transform b=player?car.transform:sand?R199SandRace.Root201(other):rivals.DriverRoot(other);
            if(sand&&(!b||!b.gameObject.activeInHierarchy))return;
            if(!a||!a.gameObject.activeInHierarchy||n.sqrMagnitude<.01f)return;
            n.Normalize();Events++;
            damage.Hit(i,a,point,n,e,kind,null);
            damage.Hit(player?R167BodyDamage.Player:other,b,point,-n,e,kind,wheels);
            if((point-car.transform.position).sqrMagnitude>72*72)return;
            LastPoint=point;LastDriver=i;LastCar=a;LastStrike=Time.time;LastKind=kind;
            float distance=(point-car.transform.position).magnitude;
            if(distance<42){
                Mark(a,point,n,e,i,kind);Mark(b,point,-n,e,player?-1:other,kind);
                var s=voices[voice++%voices.Length];
                s.Stop();s.transform.position=point;
                s.clip=sounds[kind+(Random01()>.5f?3:0)];
                s.pitch=.94f+.12f*Random01();s.volume=(mix?mix.FXLevel:.55f)*Mathf.Lerp(.29f,.91f,e)*(player?1:.72f);
                if(s.volume>0&&!AudioListener.pause){s.Play();Heard++;}
            }
            if(distance>47||!rendererFX)return;
            bool low=R160Quality.Tier==0;
            float speed=Mathf.Clamp(sand?R199SandRace.Speed201(i):rivals.Speed(i),2,70);
            var forward=a.forward;var up=a.up;
            float height=Mathf.Clamp(Vector3.Dot(point-a.position,up),.35f,.87f);
            var origin=point+up*(height-Vector3.Dot(point-a.position,up));
            int count=Mathf.RoundToInt((low?6:13)+(low?9:23)*e);
            for(int k=0;k<count;k++){
                float strength=Random01();
                var v=forward*(speed*(.32f+.51f*strength))+up*(.28f+2.5f*Random01())+n*(Noise()*3.1f)+a.right*(1.62f*Noise());
                Spray(origin+a.forward*(.21f*Noise()),v,-(.125f+.31f*strength),.008f+.010f*strength,height);
            }
            if(kind!=0||e>.26f){
                skidCar=a;skidStart=Time.time;skidStop=skidStart+.23f+e*.36f;
                skidStrength=e;skidSpeed=speed;
                lastSkid=a.position-a.forward*1.25f+a.up*.21f;
                int m=low?2:4;
                for(int k=0;k<m;k++){
                    var tyre=a.position-forward*1.25f+up*.175f+a.right*(.78f*(k%2==0?-1:1));
                    Spray(tyre,forward*(speed*.15f)+a.right*Noise()*.86f,.58f+Random01()*.31f,.16f+Random01()*.13f,.36f*e);
                }
            }
        }
        void Skid(){
            if(!body||!car||wheels==null||Time.time<nextWheel||body.velocity.sqrMagnitude<72)return;
            bool low=R160Quality.Tier==0;
            nextWheel=Time.time+(low?.115f:.056f);
            var ride=R161Flight.Current;
            if(ride&&ride.LockVehicle||R164Course.Relocated)return;
            bool braking=car.InHandBrake||car.CurrentBrake>.36f;
            if(!braking&&Time.time-LastStrike>1.1f&&Mathf.Abs(Vector3.Dot(body.velocity,car.transform.right))<3.1f)return;
            for(int j=0;j<wheels.Length;j++){
                var w=wheels[j];if(!w||!w.enabled||!w.GetGroundHit(out WheelHit hit))continue;
                float slip=Mathf.Max(Mathf.Abs(hit.sidewaysSlip)*1.15f,Mathf.Abs(hit.forwardSlip)*.87f);
                float strength=Mathf.InverseLerp(.30f,.96f,slip);
                if(strength<=.045f)continue;
                var speed=body.velocity*.11f+hit.sidewaysDir*Noise()*.52f;
                Spray(hit.point+hit.normal*.17f,speed,.48f+strength*.41f,.13f+strength*.11f,strength*.29f);
            }
        }
        void LateUpdate(){
            Bind();
            damage.Draw(car?car.transform:null);
            if(!R169Effects.OwnsEffects(car))Skid();
            TyreTrail();
            if(rendererFX){
                if(dirty){
                    var b=new Bounds();
                    bool first=true;int alive=0;
                    for(int i=0;i<Max;i++)if(death[i]>Time.time){
                        if(first)b=new Bounds(launch[i],Vector3.one);
                        else b.Encapsulate(launch[i]);
                        first=false;alive++;
                    }
                    LastLive=alive;PeakLive=Mathf.Max(PeakLive,alive);
                    b.Expand(40);
                    debris.vertices=points;debris.SetUVs(1,velocity);debris.SetUVs(2,times);
                    debris.bounds=b;dirty=false;
                }
                bool on=Time.time<until;
                if(on)Draws++;
                if(on!=rendererFX.enabled)rendererFX.enabled=on;
            }
            int count=0;
            for(int i=0;i<Marks;i++){
                var mark=patches[i];var owner=mark.owner;
                if(!owner||!owner.gameObject.activeInHierarchy||!car||
                    (owner.position-car.transform.position).sqrMagnitude>36*36)continue;
                Vector3 at=owner.TransformPoint(mark.at);
                Vector3 t=owner.TransformDirection(mark.tangent),n=owner.TransformDirection(mark.normal);
                pos[count]=new Vector4(at.x,at.y,at.z,mark.tag);
                dir[count]=new Vector4(n.x,n.y,n.z,mark.depth);
                tangent[count]=new Vector4(t.x,t.y,t.z,mark.crease>0?-mark.width:mark.width);
                count++;
            }
            if(count>0){
                Shader.SetGlobalVectorArray(Origin,pos);
                Shader.SetGlobalVectorArray(Face,dir);
                Shader.SetGlobalVectorArray(Rail,tangent);
            }
            if(ScarsVisible!=count){ScarsVisible=count;Shader.SetGlobalFloat(Painted,count);}
        }
        void OnDisable(){
            if(Current==this){
                R167BodyDamage.Silence();
                Shader.SetGlobalFloat(Painted,0);
                ScarsVisible=0;
            }
        }
        void OnDestroy(){
            if(Current==this){R167BodyDamage.Silence();Shader.SetGlobalFloat(Painted,0);Current=null;}
            if(debris)Destroy(debris);
            if(finish)Destroy(finish);
            foreach(var c in sounds)if(c)Destroy(c);
        }
    }
}
