using UnityEngine;
using UnityEngine.SceneManagement;
using VRRacing.OceanTunnel;

namespace VRRacing.Desktop
{
    // NEW R14.5. Both actors are the animated meshes supplied by Ocean_Tunnel_Track.
    // Progress regulates a continuous swim. Neither the camera nor the eye rig is driven here.
    [DefaultExecutionOrder(1840)]
    public sealed class R11Companion : MonoBehaviour
    {
        public OceanCreaturePatrol Companion {get;private set;}
        public OceanLeviathanEncounter Primary {get;private set;}
        public int Calls=>voices.Count;
        // NEW R14.45. Listener-relative diagnostics. Bearing is a signed
        // projection on the right axis, not a second stereo pan control.
        // x attention, y projected eye motion, z inhale, w tail5 response in degrees.
        public Vector4 EscortResponse=>abyss.EscortResponse;
        public Vector4 PrimaryResponse=>abyss.PrimaryResponse;
        // Independent eye angles in degrees, lid closure, contraction.
        public Vector4 EscortDetail=>abyss.EscortDetail;
        public Vector4 PrimaryDetail=>abyss.PrimaryDetail;
        // Flow controls measured on the rig, independent of camera pose.
        public Vector4 EscortFlow=>abyss.EscortFlow;
        public Vector4 PrimaryFlow=>abyss.PrimaryFlow;
        public int EscortLooks=>abyss.EscortLooks;
        public int PrimaryLooks=>abyss.PrimaryLooks;
        public float EscortJawDegrees=>abyss.EscortJawDegrees;
        public float PrimaryJawDegrees=>abyss.PrimaryJawDegrees;
        public float EscortFinDegrees=>abyss.EscortFinDegrees;
        public float PrimaryFinDegrees=>abyss.PrimaryFinDegrees;
        public float CallEnvelope=>voices.Envelope;
        public float CabinMix=>voices.CabinMix;
        public float CallBearing=>voices.CallBearing;
        public float CallLevel=>voices.CallLevel;
        public float CallDistance=>voices.CallDistance;
        XrViewDirector acousticView;
        public float Channel {get;private set;}
        public bool InWater=>moving&&Companion&&Primary;
        public float NearA {get;private set;}
        public float NearB {get;private set;}
        public Vector4 Wake {get;private set;}
        public Vector3 Scatter {get;private set;}
        readonly R145Lead lead=new R145Lead();
        readonly R145Abyss abyss=new R145Abyss();
        readonly R145Calls voices=new R145Calls();
        PG.CarController driver;
        R09Soundscape mix;
        float travel,previous,decision,clock,rest,swim179,animDefault179;
        bool moving,attached;
        Vector3 last,baseScale;
        bool originalPatrol,originalActive;
        Collider[] activeColliders;
        Animator anim;
        AnimatorCullingMode culling;
        // Driver progress (-world x), animal progress, height and world Z on
        // the two branches. At the fork the escort stays inside the median.
        struct Knot {
            public float at,x,y,north,south;
            public Knot(float s,float u,float h,float a,float b){at=s;x=u;y=h;north=a;south=b;}
            public Vector3 Point(float lane)=>new Vector3(-x,y,Mathf.Lerp(north,south,lane));
        }
        static readonly Knot[] path={
            new Knot(4360,5240,-25.7f,-146,-146),
            new Knot(4850,5190,-25.7f,-260,-260),
            new Knot(5060,5260,-25.7f,-321,-321),
            new Knot(5260,5440,-25.7f,-346,-346),
            new Knot(5420,5620,-25.7f,-335,-335),
            new Knot(5590,5770,-25.7f,-260,-260),
            new Knot(5740,5980,-25.7f,-211,-211),
            new Knot(5950,6250,-25.7f,-413,-645),
            new Knot(6110,6390,-25.7f,-452,-661),
            new Knot(6250,6540,-25.7f,-494,-564),
            new Knot(6460,6690,-25.7f,-409,-422),
            new Knot(6620,6860,-25.7f,-394,-394),
            new Knot(6760,6990,-25.7f,-442,-442),
            new Knot(6880,7090,-25.7f,-564,-564),
            new Knot(7010,7150,-25.7f,-681,-681),
            new Knot(7100,7187,-25.7f,-717,-717),
            new Knot(7210,7338,-26.4f,-721,-721),
            new Knot(7300,7440,-26.4f,-682,-682),
            new Knot(7380,7482,-26.4f,-626,-626),
            new Knot(7470,7461,-26.4f,-551,-551),
            new Knot(7570,7431,-26.4f,-416,-416),
            new Knot(7840,7700,-46,-306,-306),
            new Knot(8280,8240,-44,-334,-334),
            new Knot(8700,8790,-47,-395,-395)
        };
        int span;
        Vector3 Where(float s){
            while(span+2<path.Length && path[span+1].at<s)span++;
            while(span>0 && path[span].at>s)span--;
            var a=path[Mathf.Max(0,span-1)];var b=path[span];
            var c=path[span+1];var d=path[Mathf.Min(path.Length-1,span+2)];
            float t=Mathf.InverseLerp(b.at,c.at,s),q=t*(1-t),ds=c.at-b.at;
            var u=b.Point(Channel);var v=c.Point(Channel);
            var first=(v-a.Point(Channel))*(ds/(c.at-a.at));
            var second=(d.Point(Channel)-u)*(ds/(d.at-b.at));
            return Vector3.Lerp(u,v,t*t*(3-2*t))+q*((1-t)*first-t*second);
        }
        void Bind(PG.CarController c)=>driver=c;
        void OnEnable(){
            SceneManager.sceneLoaded+=Ocean;SceneManager.sceneUnloaded+=Leave;
            PlayerVehicleSwitcher.PlayerVehicleChanged+=Bind;
            var scene=SceneManager.GetSceneByName("Ocean_Tunnel_Track");
            if(scene.isLoaded)Ocean(scene,LoadSceneMode.Additive);
        }
        void Start(){
            mix=FindObjectOfType<R09Soundscape>();
            acousticView=FindObjectOfType<XrViewDirector>();
            if(!driver){var sw=FindObjectOfType<PlayerVehicleSwitcher>();if(sw)Bind(sw.CurrentCar);}
        }
        void OnDisable(){
            SceneManager.sceneLoaded-=Ocean;SceneManager.sceneUnloaded-=Leave;
            PlayerVehicleSwitcher.PlayerVehicleChanged-=Bind;
            Release();
        }
        void Leave(Scene s){if(s.name=="Ocean_Tunnel_Track")Release();}
        int setupStep,setupFrame,pendingFrame;
        Scene pending;
        void Release(){
            pending=default;
            setupStep=0;
            ResetSwim();
            if(attached){voices.Clear();abyss.Clear();lead.Clear();}
            if(Companion){
                Companion.transform.localScale=baseScale;
                Companion.enabled=originalPatrol;
                if(anim){anim.cullingMode=culling;anim.speed=animDefault179;}
                if(activeColliders!=null)foreach(var c in activeColliders)if(c)c.enabled=true;
                Companion.gameObject.SetActive(originalActive);
            }
            Companion=null;Primary=null;anim=null;attached=false;
        }
        void Ocean(Scene s,LoadSceneMode m){
            if(s.name!="Ocean_Tunnel_Track"||attached)return;
            // Do not traverse creature hierarchies in the additive activation frame.
            // A direct underwater start still binds the encounter immediately.
            if(driver&&driver.transform.position.x>=-3700){
                pending=s;pendingFrame=Time.frameCount;return;
            }
            AttachPair(s);
        }
        void AttachPair(Scene s){
            pending=default;
            foreach(var root in s.GetRootGameObjects()){
                foreach(var obj in root.GetComponentsInChildren<OceanCreaturePatrol>(true)){
                    if(obj.name=="Hero_MoonHarvest_Leviathan_CrossMid")Companion=obj;
                    if(obj.name=="Hero_MoonHarvest_Leviathan_Main")Primary=obj.GetComponent<OceanLeviathanEncounter>();
                }
            }
            if(!Companion||!Primary){Debug.LogError("R145 ocean pair not found");return;}
            double trace=R161Trace.Now;
            originalActive=Companion.gameObject.activeSelf;originalPatrol=Companion.enabled;
            baseScale=Companion.transform.localScale;
            activeColliders=System.Array.FindAll(Companion.GetComponentsInChildren<Collider>(true),c=>c.enabled);
            foreach(var col in activeColliders)col.enabled=false;
            Companion.enabled=false;Companion.transform.localScale=Vector3.one*2260f;
            anim=Companion.GetComponentInChildren<Animator>(true);
            if(anim){animDefault179=anim.speed;culling=anim.cullingMode;anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;}
            lead.Bind(Primary);
            attached=true;
            ResetSwim();
            setupStep=1;setupFrame=Time.frameCount;
            R161Trace.End("ocean.companion",trace);
            if(!driver||driver.transform.position.x < -3700)FinishSetup(true);
        }
        // Neither animal is visible at scene activation on the bridge.
        // Bind exactly the same voice and material resources on separate
        // subsequent frames. Direct starts and teleports bypass the delay.
        void FinishSetup(bool immediate){
            if(!immediate&&Time.frameCount<=setupFrame)return;
            if(setupStep==1){
                double trace=R161Trace.Now;
                voices.Bind(Companion.transform,Primary.transform);
                setupStep=2;setupFrame=Time.frameCount;
                R161Trace.End("ocean.voices",trace);
                if(!immediate)return;
            }
            if(setupStep==2){
                double trace=R161Trace.Now;
                abyss.Bind(Companion.transform,Primary.transform);
                setupStep=0;
                R161Trace.End("ocean.skins",trace);
                Debug.Log("R145 encounter ready, escort 2260");
            }
        }
        void ResetSwim(){
            moving=false;previous=0;Channel=decision=.5f;rest=0;clock=0;span=0;
            Wake=Vector4.zero;Scatter=Vector3.zero;NearA=NearB=0;
            if(attached)voices.ResetRun();
            if(Companion)Companion.gameObject.SetActive(false);
        }
        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        // At the surface the centre is high and forward of the driver's eyes.
        // Use two soft lobes behind the pivot so the wake tracks the tail too.
        static float Weight(Transform actor,Vector3 eye,float size,out Vector3 delta){
            delta=actor.position-eye;
            float along=Mathf.Clamp(Vector3.Dot(delta,actor.forward),0,101*size);
            delta-=actor.forward*along;
            float d=delta.sqrMagnitude;
            return 1-Ease(42*42*size,223*223*size,d);
        }
        void LateUpdate(){
            if(pending.IsValid()&&(Time.frameCount>pendingFrame||!driver||driver.transform.position.x< -3700)){
                if(pending.isLoaded)AttachPair(pending);else pending=default;
            }
            // Queue these five small clips separately at the start, before the mountain exit.
            if(!attached&&driver)voices.Prepare();
            if(!attached||!Companion||!Primary||!driver)return;
            if(setupStep!=0)FinishSetup(driver.transform.position.x < -3700);
            Vector3 p=driver.transform.position;
            float x=-p.x;
            if(x<4360||x>8690||Mathf.Abs(p.z+553)>710){
                if(moving){ResetSwim();abyss.Tick(p,Time.time,0,0,0);lead.Clear();}
                return;
            }
            float dt=Mathf.Min(Time.deltaTime,.125f);if(dt<=0)return;
            if(moving&&Mathf.Abs(previous-x)>340){ResetSwim();lead.Clear();}
            bool snap=!moving;
            float middle=-492-Mathf.Clamp01((x-5500)/1200)*117;
            if(snap){
                abyss.ResetLook();lead.Bind(Primary);moving=true;previous=travel=x;
                if(x>=5520&&x<6750)Channel=decision=p.z<middle?1:0;
                Companion.gameObject.SetActive(true);
            }
            if(x>5530&&x<6660&&Mathf.Abs(p.z-middle)>3)decision=p.z<middle?1:0;
            Channel=Mathf.MoveTowards(Channel,decision,dt*.47f);
            clock+=dt;
            float advance=Mathf.Clamp((x-previous)/dt,-75,95);
            rest=Mathf.Lerp(rest,advance,1-Mathf.Exp(-dt*5));
            // A parked driver keeps a breathing, drifting animal. No instant
            // reversal or scale change when the driver brakes.
            travel+=Mathf.Clamp(rest+(x-travel)*1.35f,-15,85)*dt;
            var at=Where(travel);
            // A small lateral stroke leads the roll. Scale the existing rig rate
            // smoothly so both animals keep moving even if the player stops.
            float pace179=Mathf.Clamp01(Mathf.Abs(rest)/46f);
            swim179=snap?.63f:Mathf.Lerp(swim179,.42f+.46f*pace179,1-Mathf.Exp(-dt*2.4f));
            if(anim)anim.speed=animDefault179*swim179;
            float stroke179=clock*.51f+travel*.0042f;
            at.y+=.62f*Mathf.Sin(stroke179)+.21f*Mathf.Sin(stroke179*1.8f);
            at.z+=1.48f*Mathf.Sin(clock*.34f)+.45f*Mathf.Sin(stroke179);
            var axis=Where(travel+3)-Where(travel-3);
            if(axis.sqrMagnitude<.0001f)axis=last.sqrMagnitude>0?last:Vector3.left;
            axis.y=Mathf.Clamp(axis.y,-.226f,.226f);
            if(axis.sqrMagnitude<.0001f)axis=Vector3.left;
            last=axis;
            var turn=Quaternion.LookRotation(axis,Vector3.up)*Quaternion.Euler(0,0,1.25f*Mathf.Sin(travel*.009f)+.54f*Mathf.Sin(stroke179-.65f));
            var a=Companion.transform;
            a.SetPositionAndRotation(at,snap?turn:Quaternion.Slerp(a.rotation,turn,1-Mathf.Exp(-dt*4.3f)));
            previous=x;
            lead.Tick(p,dt);
            var b=Primary.transform;
            float fade=Ease(4780,5090,x)*(1-Ease(7520,7720,x));
            float wA=Weight(a,p,1,out var da)*fade;
            float wB=Weight(b,p,1.28f,out var db)*Ease(7490,7720,x)*(1-Ease(8540,8680,x));
            float smooth=snap?1:1-Mathf.Exp(-dt*4.8f);
            NearA=Mathf.Lerp(NearA,wA,smooth);NearB=Mathf.Lerp(NearB,wB,smooth);
            var local=driver.transform.InverseTransformDirection((wA>wB?da:db).normalized);
            float weight=Mathf.Max(NearA,NearB);
            float shade=weight*weight*Ease(.12f,.88f,local.y);
            // Match the dominant animal's travelling light, including the slower lead.
            float pulse=Mathf.Lerp(.81f+.19f*Mathf.Sin(Time.time*1.24f+2.07f),
                .81f+.19f*Mathf.Sin(Time.time*.94f),Ease(-.14f,.14f,NearB-NearA));
            abyss.Tick(p,Time.time,Ease(0,90,-p.y),NearA,NearB,voices.Envelope);
            float inhale=Mathf.Max(EscortResponse.z,PrimaryResponse.z);
            pulse*=1+.17f*inhale;
            var glint=(new Vector3(.004f,.098f,.16f)*NearA+new Vector3(.016f,.165f,.127f)*NearB)*pulse;
            Wake=Vector4.Lerp(Wake,new Vector4(local.x,local.y,local.z,shade),smooth);
            Scatter=Vector3.Lerp(Scatter,glint,smooth);
            // Actor progression uses the car centre. Distance and spatial
            // diagnostics use the current camera, including seated head turns.
            var ear=acousticView?acousticView.ActiveCamera:null;
            bool inside=acousticView&&(acousticView.XrActive||acousticView.DesktopCockpit);
            voices.Tick(p,dt,NearA,NearB,mix?mix.FXLevel:.53f,
                ear?ear.transform:driver.transform,inside,R174Detail.PlayerSlot==0);
        }
    }
}
