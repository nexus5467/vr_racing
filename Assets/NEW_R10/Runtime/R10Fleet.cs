using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(1880)]
    public sealed class R10Fleet:MonoBehaviour
    {
        public static R10Fleet Instance {get;private set;}
        public int MirrorFrames {get;private set;}
        public bool Equipped => body!=null;
        public int Mode {get;private set;}
        public int ActiveProbe {get;private set;}

        public Texture RearTexture => rear;
        Mesh skin,optics,alloy,caliper,trim,piping,tyreSkin,pane,wells,units,grille;
        Material colour,hardware,mirror,shade,leather,rubber,lens,seatLeather,seatSuede,satin,polymer;
        XrViewDirector view;
        PG.CarController car;

        Transform body;
        RenderTexture rear;
        Camera rearCamera;
        bool capturing,ready,live;
        float next,titleUntil;
        readonly Vector3[] sites=new Vector3[17];
        Texture2DArray environmentMap;
        static readonly int Capture=Shader.PropertyToID("_R10Capture");
        static readonly int Frame=Shader.PropertyToID("_BodyLocal");
        static readonly int Brake=Shader.PropertyToID("_Brake");
        static readonly int Atlas=Shader.PropertyToID("_R10Panorama");
        class Corner{
            public Transform pivot,rotor;

            public WheelCollider wheel;
            public float spin;

        }
        readonly List<Corner> corners=new List<Corner>(4);
        readonly List<Renderer> exterior=new List<Renderer>();
        bool lastCabin;
        R10Exhaust exhaust;
        R13Cockpit cockpitEffects;
        R09Soundscape mix;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register(){
            SceneManager.sceneLoaded-=Load;
            SceneManager.sceneLoaded+=Load;
        }
        static void Load(Scene s,LoadSceneMode mode){
            if(s.name!="RaceTest_NewTrack_2500"||Instance)return;
            var g=new GameObject("NEW_R10_Desktop");
            SceneManager.MoveGameObjectToScene(g,s);
            Instance=g.AddComponent<R10Fleet>();g.AddComponent<R10Route>();g.AddComponent<R11Companion>();g.AddComponent<R11Weather>();
        }
        void OnEnable(){
            PlayerVehicleSwitcher.PlayerVehicleChanged+=Select;
            RenderPipelineManager.beginCameraRendering+=Reflect;
        }
        void OnDisable(){
            PlayerVehicleSwitcher.PlayerVehicleChanged-=Select;
            RenderPipelineManager.beginCameraRendering-=Reflect;
        }
        internal static Mesh Decode(BinaryReader b,string label){
            int size=b.ReadInt32(),count=b.ReadInt32();
            if(size<3||size>65535||count<3||count>400000||count%3!=0)throw new InvalidDataException(label);
            Vector3 V()=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            var v=new Vector3[size];var n=new Vector3[size];var uv=new Vector2[size];var t=new int[count];
            for(int i=0;i<size;i++){v[i]=V();n[i]=V();uv[i]=new Vector2(b.ReadSingle(),0);}
            Buffer.BlockCopy(b.ReadBytes(4*count),0,t,0,4*count);
            var m=new Mesh{name=label,vertices=v,normals=n,uv=uv,triangles=t};m.UploadMeshData(true);return m;
        }
        static Material Make(string label){
            var shader=Resources.Load<Shader>(label);
            if(!shader||!shader.isSupported)throw new InvalidDataException(label);
            return new Material(shader){name=label};
        }
        void Start(){
            view=FindObjectOfType<XrViewDirector>();
            Mode=Mathf.Clamp(PlayerPrefs.GetInt("VRRacing.R10.Quality",1),0,2);
            var models=Resources.Load<TextAsset>("R10Kit");
            using(var b=new BinaryReader(new MemoryStream(models.bytes))){
                skin=Decode(b,"812 body");optics=Decode(b,"Lamp and exhaust");
                alloy=Decode(b,"R10 forged wheel");caliper=Decode(b,"Caliper");piping=Decode(b,"CoachTrim");tyreSkin=Decode(b,"Tyre");pane=Decode(b,"RearPane");wells=Decode(b,"Arch lining");
                units=Decode(b,"R11 lamp cassette");grille=Decode(b,"R11 radiator grille");
                if(b.BaseStream.Position!=b.BaseStream.Length)throw new InvalidDataException("R11 geometry length");
            }
            Resources.UnloadAsset(models);
            var maps=Resources.Load<TextAsset>("R10Reflections");
            environmentMap=new Texture2DArray(160,160,sites.Length*6,TextureFormat.RGBA32,true,false){
                name="R10 circuit",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
            var payload=maps.bytes;
            using(var b=new BinaryReader(new MemoryStream(payload))){
                for(int i=0;i<sites.Length;i++){
                    sites[i]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                    for(int k=0;k<6;k++){
                        environmentMap.SetPixelData(payload,0,6*i+k,(int)b.BaseStream.Position);
                        b.BaseStream.Position+=160*160*4;
                    }
                }
            }
            environmentMap.Apply(true,true);Resources.UnloadAsset(maps);
            Shader.SetGlobalTexture(Atlas,environmentMap);
            colour=Make("R10Enamel");hardware=Make("R10Hardware");mirror=Make("R10Mirror");
            lens=Make("R11Lens");
            shade=Make("R10Trim");leather=Make("R10Trim");rubber=Make("R10Trim");
            seatLeather=Make("R10Trim");seatLeather.SetFloat("_MaterialKind",3);
            seatSuede=Make("R10Trim");seatSuede.SetFloat("_MaterialKind",4);
            satin=Make("R10Trim");satin.SetFloat("_MaterialKind",5);
            polymer=Make("R10Trim");polymer.SetFloat("_MaterialKind",6);
            leather.SetFloat("_MaterialKind",1);rubber.SetFloat("_MaterialKind",2);
            mix=FindObjectOfType<R09Soundscape>();exhaust=gameObject.AddComponent<R10Exhaust>();
            ready=true;
            if(!car){var sw=FindObjectOfType<PlayerVehicleSwitcher>();if(sw)car=sw.CurrentCar;}
            Select(car);
            Debug.Log("R11 active, 17 reflections, loaded 812="+Equipped);
        }
        Transform Part(Transform parent,string label,Mesh geo,Material mat,bool outside){
            var obj=new GameObject(label);var t=obj.transform;t.SetParent(parent,false);
            obj.AddComponent<MeshFilter>().sharedMesh=geo;
            var r=obj.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            if(outside)exterior.Add(r);
            return t;
        }
        void Select(PG.CarController nextCar){
            if(body&&nextCar==car)return;
            car=nextCar;if(!ready)return;
            exhaust.Attach(car,mix);
            corners.Clear();exterior.Clear();body=null;lastCabin=false;live=false;
            mirror.SetFloat("_Live",0);next=0;
            if(!car)return;
            if(car.GetComponent<R08WheelRig>()){
                R11Cabins.Install(car,view);
                return;
            }
            MeshRenderer shell=null,cockpit=null;
            var list=car.GetComponentsInChildren<MeshRenderer>();
            foreach(var r in list){
                if(!r.enabled)continue;
                if(r.name=="body_car")shell=r;
                if(r.name=="interior_car")cockpit=r;
            }
            if(!shell||!cockpit||shell.sharedMaterials.Length!=22||cockpit.sharedMaterials.Length<7){
                R11Heritage.Install(car,view);
                return;
            }
            body=car.transform;
            R12Coach.Fit(car,view,0);
            var panel=new GameObject("812 live cluster");panel.transform.SetParent(body,false);
            panel.AddComponent<R10Cluster>().Fit(car,view);
            var filter=shell.GetComponent<MeshFilter>();
            if(!trim){
                trim=Instantiate(filter.sharedMesh);trim.name="812 apertures";
                // The original front splash guards overlap the new return by up
                // to 5 mm. Drop only those two islands, retaining the undertray.
                // Check the source layout before editing this private render copy.
                if(trim.isReadable && trim.vertexCount==45471 && trim.GetIndexCount(1)==4986){
                    var sub=trim.GetTriangles(1);
                    if(sub[167*3]==3837 && sub[278*3+2]==12220 &&
                       sub[907*3]==12747 && sub[1018*3+2]==12821){
                        const int count=112*3;
                        var kept=new List<int>(sub);
                        kept.RemoveRange(907*3,count);
                        kept.RemoveRange(167*3,count);
                        trim.SetTriangles(kept,1,false);
                        Debug.Log("R14 fitted front liners");
                    }
                }
                trim.SetTriangles(Array.Empty<int>(),0,false);
                trim.UploadMeshData(true);
            }
            filter.sharedMesh=trim;
            var mats=shell.sharedMaterials;mats[2]=shade;mats[5]=shade;mats[10]=mirror;mats[15]=lens;shell.sharedMaterials=mats;
            var glass=cockpit.sharedMaterials;glass[0]=leather;glass[6]=shade;cockpit.sharedMaterials=glass;
            foreach(var r in list){
                if(r.name=="Driver_Cushions" || r.name=="Passenger_Cushions"){
                    var seats=r.sharedMaterials;
                    if(seats.Length==3){
                        seats[0]=satin;seats[1]=seatSuede;seats[2]=seatLeather;
                        r.sharedMaterials=seats;
                    }
                }
                if(r.name=="Wheel_Switches" || r.name=="Door_Controls" || r.name=="Turbine_Trim" || r.name=="Transmission_Buttons"){
                    var cluster=r.sharedMaterials;
                    if(cluster.Length==5 || cluster.Length==6){
                        cluster[1]=satin;cluster[2]=seatLeather;cluster[3]=polymer;
                        r.sharedMaterials=cluster;
                    }
                }
                if((r.name=="View"&&r.GetComponent<MeshFilter>()?.sharedMesh?.name.StartsWith("Wheel_")==true)||r.name.StartsWith("front_discs")||r.name.StartsWith("rear_brakes"))r.enabled=false;
            }
            Part(body,"R10_Enamel",skin,colour,false);
            Part(body,"R10_CoachTrim",piping,hardware,false);
            Part(body,"R10_Glass",pane,mirror,false);
            Part(body,"R10_Headlamps",optics,hardware,true);
            Part(body,"R11_Projectors",units,hardware,true);
            Part(body,"R11_Fins",grille,hardware,true);
            Part(body,"R10_Lining",wells,rubber,true);
            foreach(var wheel in car.GetComponentsInChildren<WheelCollider>()){
                var hub=body.InverseTransformPoint(wheel.transform.position);
                var pivot=new GameObject("R10 hub").transform;pivot.SetParent(body,false);pivot.localPosition=hub;
                var w=Part(pivot,"Forged",alloy,hardware,true);
                var pad=Part(pivot,"Pads",caliper,hardware,true);
                w.localScale=new Vector3(Mathf.Sign(hub.x),1,1);
                pad.localScale=new Vector3(Mathf.Sign(hub.x),1,hub.z>0?-1:1);
                var boot=Part(w,"Casing",tyreSkin,rubber,true);
                float ratio=wheel.radius/.360f;
                boot.localScale=new Vector3(hub.z<0?1.03f:1,ratio,ratio);
                corners.Add(new Corner{pivot=pivot,rotor=w,wheel=wheel});
            }
        }
        void Update(){
            var k=Keyboard.current;
            if(k!=null&&k.f7Key.wasPressedThisFrame&&view&&!view.XrActive){
                Mode=(Mode+1)%3;PlayerPrefs.SetInt("VRRacing.R10.Quality",Mode);
                titleUntil=Time.unscaledTime+2.8f;next=0;
            }
        }
        void OnGUI(){
            if(titleUntil<=Time.unscaledTime)return;
            GUI.Box(new Rect(18,16,320,35),"F7   /   Detail + mirrors     "+(Mode==0?"ECO   12 Hz":Mode==1?"NORMAL   24 Hz":"HIGH   36 Hz"));
        }
        void LateUpdate(){
            if(!ready||!car)return;
            var p=car.transform.position;
            int index=0,secondary=0;float best=float.MaxValue,other=float.MaxValue;
            for(int i=0;i<sites.Length;i++){
                float r=(p-sites[i]).sqrMagnitude;
                if(r<best){other=best;secondary=index;best=r;index=i;}
                else if(r<other){secondary=i;other=r;}
            }
            float w=best/Mathf.Max(1,best+other);
            w=Mathf.SmoothStep(0,.5f,Mathf.InverseLerp(.085f,.5f,w));
            ActiveProbe=index;
            Shader.SetGlobalVector(Capture,new Vector4(6*index,6*secondary,w,Mode==0?.32f:0));
            if(!body||!view)return;
            var inv=body.worldToLocalMatrix;
            lens.SetMatrix(Frame,inv);
            mirror.SetMatrix(Frame,inv);shade.SetMatrix(Frame,inv);leather.SetMatrix(Frame,inv);
            bool cabin=view.DesktopCockpit||view.XrActive;
            if(lastCabin!=cabin){
                lastCabin=cabin;
                foreach(var r in exterior)if(r)r.forceRenderingOff=cabin;
                next=0;
            }
            if(!cabin&&live){mirror.SetFloat("_Live",0);live=false;}

            hardware.SetFloat(Brake,car.CarControl!=null?Mathf.Clamp01(car.CarControl.BrakeReverse):0);
            foreach(var c in corners){
                c.wheel.GetWorldPose(out var pos,out _);

                c.pivot.position=pos;c.pivot.localRotation=Quaternion.Euler(0,c.wheel.steerAngle,0);
                c.spin=Mathf.Repeat(c.spin+c.wheel.rpm*6*Time.deltaTime,360);
                c.rotor.localRotation=Quaternion.Euler(c.spin,0,0);
            }
        }
        void Reflect(ScriptableRenderContext context,Camera camera){
            if(!ready||capturing||!car||!view||(!view.XrActive&&!view.DesktopCockpit)||camera!=view.ActiveCamera)return;
            if(!cockpitEffects)cockpitEffects=GetComponent<R13Cockpit>();
            if(!body&&!cockpitEffects)return;
            if(Time.unscaledTime<next)return;
            next=Time.unscaledTime+1f/(Mode==0?12:Mode==1?24:36);
            int width=Mode==0?320:Mode==1?576:864;
            if(!rearCamera){
                var g=new GameObject("R10 rear camera");g.transform.SetParent(transform,false);
                rearCamera=g.AddComponent<Camera>();rearCamera.enabled=false;
                rearCamera.stereoTargetEye=StereoTargetEyeMask.None;
                var d=rearCamera.GetUniversalAdditionalCameraData();d.renderPostProcessing=false;d.renderShadows=false;
                d.requiresColorTexture=false;d.requiresDepthTexture=false;
            }
            if(!rear||rear.width!=width){
                if(rear){rearCamera.targetTexture=null;rear.Release();Destroy(rear);}
                rear=new RenderTexture(width,width/3,16,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){
                    name="R10 Glass",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                rear.Create();rearCamera.targetTexture=rear;mirror.SetTexture("_View",rear);
            }
            rearCamera.clearFlags=camera.clearFlags;rearCamera.backgroundColor=camera.backgroundColor;
            rearCamera.cullingMask=camera.cullingMask&~(1<<5);
            rearCamera.allowMSAA=false;rearCamera.allowHDR=false;rearCamera.fieldOfView=42;rearCamera.aspect=3;
            rearCamera.nearClipPlane=.115f;rearCamera.farClipPlane=Mode==0?100:Mode==1?210:360;
            int id=GetComponent<R12Coach>().Index;
            var anchor=car.transform;
            var point=id==19?new Vector3(0,2.62f,-4.28f):
                id==18?new Vector3(0,1.18f,-1.19f):
                id==17?new Vector3(0,1.64f,-2.41f):
                new Vector3(0,1.24f,id==1||id==2?-2.55f:-2.38f);
            rearCamera.transform.SetPositionAndRotation(anchor.TransformPoint(point),anchor.rotation*Quaternion.Euler(id==19?10:6,180,0));
            capturing=true;
            try{
                UniversalRenderPipeline.RenderSingleCamera(context,rearCamera);
                if(body){mirror.SetFloat("_Live",1);live=true;}
                if(cockpitEffects && !body){
                    cockpitEffects.Rear.SetTexture("_View",rear);
                    cockpitEffects.Rear.SetFloat("_Live",1);
                }
                MirrorFrames++;
            }finally{capturing=false;}
        }
        void OnDestroy(){
            if(Instance==this)Instance=null;
            if(rearCamera)rearCamera.targetTexture=null;
            if(rear){rear.Release();Destroy(rear);}
            Shader.SetGlobalTexture(Atlas,null);
            Shader.SetGlobalVector(Capture,Vector4.zero);
            foreach(var item in new UnityEngine.Object[]{environmentMap,seatLeather,seatSuede,satin,polymer,units,grille,lens,pane,wells,tyreSkin,mirror,colour,hardware,shade,rubber,leather,piping,skin,trim,optics,alloy,caliper})if(item)Destroy(item);
        }
    }
}
