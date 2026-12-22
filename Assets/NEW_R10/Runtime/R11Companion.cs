using UnityEngine;
using UnityEngine.SceneManagement;
using VRRacing.OceanTunnel;

namespace VRRacing.Desktop
{
    // One existing mesh and animation, two possible courses. Never clone the original encounter.
    [DefaultExecutionOrder(1840)]
    public sealed class R11Companion : MonoBehaviour
    {
        public OceanCreaturePatrol Companion {get;private set;}
        public OceanLeviathanEncounter Primary {get;private set;}
        public int Calls {get;private set;}
        public float Channel {get;private set;}
        public bool InWater => Companion&&Companion.gameObject.activeInHierarchy;
        Vector4[] route;
        float[] triggers={5070,5880,6700,8340};
        PG.CarController driver;
        AudioSource voice;
        R09Soundscape mix;
        int fired;
        float travel,previous,decision,clock,rest;
        bool moving;
        Vector3 last;
        void OnEnable(){
            SceneManager.sceneLoaded+=Ocean;
            PlayerVehicleSwitcher.PlayerVehicleChanged+=Bind;
        }
        void OnDisable(){
            SceneManager.sceneLoaded-=Ocean;
            PlayerVehicleSwitcher.PlayerVehicleChanged-=Bind;
            if(voice)voice.Stop();
            if(Companion)Companion.gameObject.SetActive(false);
        }
        void Bind(PG.CarController c)=>driver=c;
        void Start(){
            mix=FindObjectOfType<R09Soundscape>();
            if(!driver){var sw=FindObjectOfType<PlayerVehicleSwitcher>();if(sw)Bind(sw.CurrentCar);}
            var scene=SceneManager.GetSceneByName("Ocean_Tunnel_Track");
            if(scene.isLoaded)Ocean(scene,LoadSceneMode.Additive);
        }
        void Ocean(Scene s,LoadSceneMode m){
            if(s.name!="Ocean_Tunnel_Track"||Companion)return;
            foreach(var root in s.GetRootGameObjects()){
                foreach(var obj in root.GetComponentsInChildren<OceanCreaturePatrol>(true)){
                    if(obj.name=="Hero_MoonHarvest_Leviathan_CrossMid")Companion=obj;
                    if(obj.name=="Hero_MoonHarvest_Leviathan_Main")Primary=obj.GetComponent<OceanLeviathanEncounter>();
                }
            }
            if(!Companion||!Primary){Debug.LogError("R11 ocean pair not found");return;}
            var src=Resources.Load<TextAsset>("R11OceanPath");
            var data=src.bytes;route=new Vector4[data.Length/16];
            for(int i=0;i<route.Length;i++)for(int j=0;j<4;j++)route[i][j]=System.BitConverter.ToSingle(data,16*i+4*j);
            Resources.UnloadAsset(src);
            Companion.enabled=false;Companion.transform.localScale=Vector3.one*1130;
            foreach(var c in Companion.GetComponentsInChildren<Collider>(true))c.enabled=false;
            // The distant swimmer picks up more cold scattered light than the foreground encounter.
            var tint=new MaterialPropertyBlock();
            foreach(var r in Companion.GetComponentsInChildren<Renderer>(true)){
                r.GetPropertyBlock(tint);
                tint.SetColor("_BaseColor",new Color(.59f,.85f,.98f));
                tint.SetColor("_EmissionColor",new Color(.42f,.86f,1.32f));
                r.SetPropertyBlock(tint);
            }
            var animator=Companion.GetComponentInChildren<Animator>(true);
            if(animator)animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            voice=Companion.gameObject.AddComponent<AudioSource>();
            voice.playOnAwake=false;voice.loop=false;voice.clip=Resources.Load<AudioClip>("R11Whale");
            voice.spatialBlend=.93f;voice.spread=21;voice.rolloffMode=AudioRolloffMode.Linear;
            voice.maxDistance=625;voice.minDistance=98;voice.dopplerLevel=.08f;voice.priority=47;
            ResetSwim();
            Debug.Log("R11 CrossMid ready, primary trigger unchanged");
        }
        void ResetSwim(){
            moving=false;previous=0;Channel=decision=.5f;fired=0;rest=0;clock=0;
            if(voice)voice.Stop();
            if(Companion)Companion.gameObject.SetActive(false);
        }
        Vector4 Road(float x){
            float u=Mathf.Clamp((x-4100)/25,0,route.Length-1.001f);
            int ix=(int)u;
            return Vector4.Lerp(route[ix],route[ix+1],u-ix);
        }
        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        Vector3 Where(float x){
            var r=Road(x);
            float z=Mathf.Lerp(r.y,r.w,Channel);
            float height=Mathf.Lerp(r.x,r.z,Channel);
            // The escort sweeps across in open water. Give the rock tunnel and the hero their own space.
            float bend=126*Mathf.Sin((x-5680)*.00721f)+27*Mathf.Sin((x-5500)*.0121f);
            float shelf=Ease(7540,7870,x)*(1-Ease(8150,8460,x));
            float glide=Ease(6880,7190,x)*(1-Ease(7620,8000,x));
            bend=Mathf.Lerp(bend,46*Mathf.Sin((x-7330)*.009f),glide);
            bend=Mathf.Lerp(bend,72*Mathf.Sin((x-8440)*.011f),Ease(8240,8460,x));
            float offset=Mathf.Lerp(bend,234,shelf)+Mathf.Max(0,x-8530)*.34f;
            float y=Mathf.Min(-18.6f,height+37+Mathf.Sin((x-5400)*.0082f)*3.1f);
            return new Vector3(-x,y+Mathf.Sin(clock*.53f)*1.54f,z+offset);
        }
        void LateUpdate(){
            if(!Companion||!driver||route==null)return;
            var p=driver.transform.position;
            float x=-p.x;
            if(x<4360||x>8690||Mathf.Abs(p.z+553)>710){
                if(moving)ResetSwim();
                return;
            }
            if(moving&&(Mathf.Abs(previous-x)>395||travel-Mathf.Max(5445,x+220)>620))ResetSwim();
            if(!moving){
                moving=true;previous=x;travel=Mathf.Max(5445,x+211);rest=0;
                for(int i=0;i<triggers.Length;i++)if(x-triggers[i]>40)fired|=1<<i;
                var lane=Road(x);
                if(Mathf.Abs(lane.y-lane.w)>5)Channel=decision=Mathf.Abs(p.z-lane.y)<Mathf.Abs(p.z-lane.w)?0:1;
                var q=Where(travel);
                Companion.transform.SetPositionAndRotation(q,Quaternion.LookRotation(Where(travel+1)-q));last=q;
                Companion.gameObject.SetActive(true);
            }
            float dt=Mathf.Min(Time.deltaTime,.125f);
            if(dt<=0)return;
            var lanes=Road(x);
            if(x>5465&&x<6740&&Mathf.Abs(lanes.y-lanes.w)>5){
                decision=Mathf.Abs(p.z-lanes.y)<Mathf.Abs(p.z-lanes.w)?0:1;
            }
            Channel=Mathf.MoveTowards(Channel,decision,dt*.38f);
            clock+=dt;
            float advance=Mathf.Clamp((x-previous)/dt,-70,100);
            rest=Mathf.Lerp(rest,advance,1-Mathf.Exp(-dt*4));
            // Smooth both channel selection and surge. The animal keeps gliding if the driver brakes.
            float ahead=Mathf.Lerp(220+43*Mathf.Sin((x-4700)*.0057f),154+13*Mathf.Sin(x*.011f),Ease(6740,7110,x));
            float aim=Mathf.Max(5445,x+ahead);
            float rate=Mathf.Clamp(rest+(aim-travel)*.77f,0,88);
            if(aim<=5446)rate=0;
            travel+=rate*dt;
            var at=Where(travel);
            var delta=at-last;
            if(delta.sqrMagnitude>.0004f&&rate<2)delta=Where(travel+.8f)-at;
            var forward=delta.sqrMagnitude>.0004f?delta:Where(travel+.8f)-at;
            var turn=Quaternion.LookRotation(forward,Vector3.up)*Quaternion.Euler(0,0,5*Mathf.Sin(travel*.009f));
            Companion.transform.SetPositionAndRotation(at,Quaternion.Slerp(Companion.transform.rotation,turn,1-Mathf.Exp(-dt*3.3f)));
            last=at;
            if(Primary&&Primary.encounterAudio&&Primary.encounterAudio.isPlaying&&voice.isPlaying)voice.Stop();
            for(int i=0;i<triggers.Length;i++){
                if((fired&(1<<i))!=0||x<triggers[i])continue;
                fired|=1<<i;
                if(voice.isPlaying||(Primary&&Primary.encounterAudio&&Primary.encounterAudio.isPlaying))continue;
                voice.pitch=i==1?.84f:i==2?.93f:1.018f;voice.Play();Calls++;
            }
            voice.volume=(mix?mix.FXLevel:.53f)*.64f*(1-Ease(8550,8665,x));
            previous=x;
        }
    }
}
