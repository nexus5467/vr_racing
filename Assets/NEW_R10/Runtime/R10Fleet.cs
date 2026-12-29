using System;
using System.IO;
using Unity.Collections;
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
        public int Mode => R160Quality.Tier;
        public int ActiveProbe {get;private set;}

        public Texture RearTexture => rear;
        Mesh fitted;
        Mesh skin,optics,alloy,caliper,trim,piping,tyreSkin,pane,wells,units,grille;
        Material colour,hardware,mirror,shade,leather,rubber,lens,seatLeather,seatSuede,satin,polymer;
        XrViewDirector view;
        PG.CarController car;

        Transform body;
        RenderTexture rear;
        Camera rearCamera;
        bool capturing,ready,live;
        float next;
        int lastRearFrame=-1, delayedFrame191=-3;
        internal int DelayedMirrors {get;private set;}
        internal int Cruise192 {get;private set;}
        float lastLensTime;
        // NEW R14.53. The lens is mounted six degrees down. Compare
        // car axes in world space, never the pitched camera to the car.
        Vector3 previousForward193;
        bool cruising193;
        float previousCost193;
        internal int Gaps193 {get;private set;}
        internal static bool Stable193(Vector3 last,Vector3 now,bool close,bool sliding){
            return !close&&!sliding&&Vector3.Dot(last,now)>.998f;
        }
        internal bool RearUpdated=>lastRearFrame==Time.frameCount;
        // Rain-night secondary camera. Prioritise a car about to pass, including
        // alongside the driver. A distant illuminated street needs fewer surveys.
        bool Overtaking178(Transform anchor){
            var race=R162Rivals.Current;
            if(!race)return false;
            var position=anchor.position;var ahead=anchor.forward;
            for(int i=0;i<race.Count;i++){
                var root=race.DriverRoot(i);
                if(!root||!root.gameObject.activeInHierarchy)continue;
                Vector3 delta=root.position-position;
                if(delta.sqrMagnitude<144 && Vector3.Dot(delta,ahead)<1.5f)return true;
            }
            return false;
        }
        R12Coach rearCoach;
        Material boundGlass,outerGlass;
        static readonly int ReferenceEye=Shader.PropertyToID("_R156Eye");
        static readonly int InsideId=Shader.PropertyToID("_Inside");
        bool calibrated;
        public int Windows {get;private set;}
        public bool MirrorReady=>live&&rear&&rear.IsCreated();
        void Glaze(PG.CarController current,int slot){
            Windows=0;
            calibrated=false;
            if(slot==0){Windows=1;return;} // 812 retains its authored double shell and blades.
            if(slot<1||slot>=12||!outerGlass)return;
            outerGlass.SetFloat(InsideId,0);
            foreach(var r in current.GetComponentsInChildren<MeshRenderer>()){
                if(!r.enabled)continue;
                bool native=slot>=9;
                string part=r.name;
                if(native?(!part.Contains("Glass")||part.Contains("Light")||part.Contains("Headlight")):part!="Body")continue;
                var mats=r.sharedMaterials;
                bool replace=false;
                for(int j=0;j<mats.Length;j++){
                    var mat=mats[j];
                    if(!mat)continue;
                    if(native?mat.name.Contains("OpacityMtl"):mat.name.StartsWith("CanopyGlass",StringComparison.Ordinal)){
                        mats[j]=outerGlass;replace=true;Windows++;
                    }
                }
                if(replace)r.sharedMaterials=mats;
            }
            if(Windows==0)Debug.LogWarning("R156 glazing unavailable "+slot);
        }
        readonly Plane[] rearPlanes=new Plane[6];
        readonly Vector4[] rearBounds=new Vector4[4];
        int rearCount;
        static readonly int RearLive=Shader.PropertyToID("_Live");
        static readonly int RearView=Shader.PropertyToID("_View");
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
        PlayerVehicleSwitcher roster;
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
            g.AddComponent<R146World>();g.AddComponent<R146Motor>();g.AddComponent<R147Panel>();g.AddComponent<R148Drive>();
            g.AddComponent<R161Flight>();
            g.AddComponent<R164Navigator>();
            g.AddComponent<R162Rivals>();g.AddComponent<R162Sprint>();
            g.AddComponent<R164Race>();g.AddComponent<R164Finish>();g.AddComponent<R166Impact>();
        }
        void OnEnable(){
            PlayerVehicleSwitcher.PlayerVehicleChanged+=Select;
            RenderPipelineManager.beginCameraRendering+=Reflect;
        }
        void OnDisable(){
            PlayerVehicleSwitcher.PlayerVehicleChanged-=Select;
            RenderPipelineManager.beginCameraRendering-=Reflect;
        }
        internal static void FitSplitter(Mesh trim){
            // R14.33. Both the exhibition shell and race shell call this on private clones.
            // The original front splash guards overlap the new return by up
            // to 5 mm. Drop only those two islands, retaining the undertray.
            // Check the source layout before editing this private render copy.
            if(trim.isReadable && trim.vertexCount==45471 && trim.subMeshCount>1 && trim.GetIndexCount(1)==4986){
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
            R155Aero.StripStockPipes(trim);
            // The upper return of the stock splitter intersects the fitted
            // 812 nose. Adjust its eight vertices on the private render clone only.
            if(trim.isReadable&&trim.vertexCount==45471){
                var lip=trim.vertices;int hits=0;
                for(int v=0;v<lip.Length;v++){
                    var p=lip[v];float x=Mathf.Abs(p.x-.027f);
                    if(p.y>.195f&&p.y<.202f&&p.z>2.208f&&p.z<2.262f&&x>.21f&&x<.49f){
                        lip[v].y-=.0045f;hits++;
                    }
                }
                // The donor's upward-facing interior floor sits above both
                // R12 heel pads. Recess its inner web, leaving the sill, outer
                // shell, pedals, colliders and car height unchanged. Reject
                // unknown revisions before touching the private render copy.
                bool floors=(lip[40321]-new Vector3(-.396f,.215f,.258f)).sqrMagnitude<.000006f
                    && (lip[40935]-new Vector3(-.492f,.219f,-.032f)).sqrMagnitude<.000006f;
                if(floors){
                    int count=0;
                    for(int j=40308;j<=40941;j++){
                        var p=lip[j];
                        if(Mathf.Abs(p.x)<.70f&&p.y>.195f&&p.y<.258f&&p.z>-.46f&&p.z<.62f)count++;
                    }
                    if(count==111){
                        for(int j=40308;j<=40941;j++){
                            var p=lip[j];
                            if(Mathf.Abs(p.x)<.70f&&p.y>.195f&&p.y<.258f&&p.z>-.46f&&p.z<.62f)
                                lip[j].y=.184f+(p.y-.195f)*.21f;
                        }
                        Debug.Log("R159 fitted inner floor");
                    }
                }
                if(hits==8)trim.vertices=lip;
                Debug.Log("R152 nose overlap vertices="+hits);
            }
            R174Seam.Align(trim);
        }
        internal static Mesh Decode(BinaryReader b,string label,bool alignWinding=false,System.Action<Mesh,Vector3[],Vector3[],Vector2[]> finish=null){
            int size=b.ReadInt32(),count=b.ReadInt32();
            if(size<3||size>65535||count<3||count>400000||count%3!=0)throw new InvalidDataException(label);
            Vector3 V()=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            var v=new Vector3[size];var n=new Vector3[size];var uv=new Vector2[size];var t=new int[count];
            for(int i=0;i<size;i++){v[i]=V();n[i]=V();uv[i]=new Vector2(b.ReadSingle(),0);}
            Buffer.BlockCopy(b.ReadBytes(4*count),0,t,0,4*count);
            // R10 hardware was authored for a two-sided racing shader. In
            // the one-sided exhibition pass its inward triangles expose the
            // back of the rim through the tyre. Keep the racing path intact.
            if(alignWinding){
                for(int j=0;j<t.Length;j+=3){
                    int a=t[j],x=t[j+1],y=t[j+2];
                    var area=Vector3.Cross(v[x]-v[a],v[y]-v[a]);
                    if(Vector3.Dot(area,n[a]+n[x]+n[y])<0){
                        t[j+1]=y;t[j+2]=x;
                    }
                }
            }
            var m=new Mesh{name=label,vertices=v,normals=n,uv=uv,triangles=t};
            finish?.Invoke(m,v,n,uv);
            m.UploadMeshData(true);return m;
        }
        static Material Make(string label){
            var shader=Resources.Load<Shader>(label);
            if(!shader||!shader.isSupported)throw new InvalidDataException(label);
            return new Material(shader){name=label};
        }
        // NEW R14.35. Use actual rear camera submissions during grid setup.
        // The asynchronous ocean primer may otherwise submit between two
        // mirror updates. Never schedule an extra camera render for this.
        readonly List<Material> rearVariants=new List<Material>(32);
        Mesh rearPrimer;
        int submitted;
        R11Companion pair;
        readonly float[] rearDistances=new float[32];
        float lastRearRange;
        bool rearUnder;
        int underwaterViews,reefCuts,guardedViews;
        void ReadRearMaterials(){
            pair=GetComponent<R11Companion>();
            var pages=FindObjectOfType<R163ReefPages>();
            if(!pages||pages.palette==null||!view||view.XrActive||!view.DesktopCockpit)return;
            var unique=new HashSet<string>();
            foreach(var m in pages.palette){
                if(!m||!m.shader||!m.shader.isSupported||m.renderQueue>3000)continue;
                if(unique.Add(m.shader.name+"|"+string.Join(";",m.shaderKeywords)))rearVariants.Add(m);
                if(rearVariants.Count>=32)break;
            }
            if(rearVariants.Count==0)return;
            rearPrimer=new Mesh{name="R175 mirror material primer"};
            rearPrimer.vertices=new[]{Vector3.zero,Vector3.zero,Vector3.zero};
            rearPrimer.normals=new[]{Vector3.up,Vector3.up,Vector3.up};
            var tan=new Vector4(1,0,0,1);
            rearPrimer.tangents=new[]{tan,tan,tan};
            rearPrimer.uv=new[]{Vector2.zero,Vector2.zero,Vector2.zero};
            rearPrimer.triangles=new[]{0,1,2};
            rearPrimer.bounds=new Bounds(Vector3.zero,Vector3.one*.08f);
            rearPrimer.UploadMeshData(true);
        }
        void PrimeRear(){
            if(!rearPrimer)return;
            var race=R164Race.Current;
            if(!race||race.Started||view.XrActive||submitted>=rearVariants.Count){
                R161Trace.End("ocean.mirrorGrid",R161Trace.Now,submitted);
                rearVariants.Clear();Destroy(rearPrimer);rearPrimer=null;
                return;
            }
            var eye=rearCamera.transform;
            var pose=Matrix4x4.TRS(eye.position+eye.forward*2,eye.rotation,Vector3.one);
            int end=Mathf.Min(rearVariants.Count,submitted+6);
            while(submitted<end){
                var m=rearVariants[submitted++];
                if(m)Graphics.DrawMesh(rearPrimer,pose,m,0,rearCamera,0,null,ShadowCastingMode.Off,true,null,LightProbeUsage.Off);
            }
        }

        // Keep full coverage of both encounters. Their animated skins can
        // extend far from the root. The large guard is deliberately conservative.
        static bool WhaleBehind(Transform actor,Vector3 eye,Vector3 aim,float far){
            if(!actor||!actor.gameObject.activeInHierarchy)return false;
            var d=actor.position-eye;
            float z=Vector3.Dot(d,aim);
            return z>=-180f && z<far+220f && d.sqrMagnitude<(far+320f)*(far+320f);
        }
        void RearRange(){
            float far=rearCamera.farClipPlane;
            var eye=rearCamera.transform;
            var pos=eye.position;
            bool ocean=R164Course.PlayerStage==5 && pos.y<1.9f &&
                RenderSettings.fog && RenderSettings.fogMode==FogMode.ExponentialSquared;
            float target=0;
            if(ocean){
                underwaterViews++;
                // Restrict only the layer-zero detail cull. The roadway,
                // camera projection and all other layers keep the full range.
                // Fade the budget in with actual depth and local fog.
                float fog=Mathf.Max(.001f,RenderSettings.fogDensity);
                float depth=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.9f,-8.5f,pos.y));
                float budget=Mode==0?92:Mode==1?Mathf.Clamp(1.03f/fog,120,184):
                    Mode==2?Mathf.Clamp(1.31f/fog,162,255):Mathf.Clamp(1.58f/fog,214,315);
                float cap=Mathf.Lerp(far,Mathf.Min(far,budget),depth);
                var aim=eye.forward;
                var race=R162Rivals.Current;
                if(race)for(int i=0;i<race.Count;i++){
                    var other=race.DriverRoot(i);
                    if(!other||!other.gameObject.activeInHierarchy)continue;
                    var delta=other.position-pos;
                    float along=Vector3.Dot(delta,aim);
                    if(along>0 && along<far+6f)
                        cap=Mathf.Max(cap,Mathf.Min(far,along+12f));
                }
                if(!pair || !pair.Primary || !pair.Companion ||
                   WhaleBehind(pair.Primary.transform,pos,aim,far) ||
                   WhaleBehind(pair.Companion.transform,pos,aim,far)){
                    cap=far;guardedViews++;
                }
                if(cap<far-.5f){target=cap;reefCuts++;}
            }
            // NEW R14.40. Street props beyond the next block contribute only
            // a few texels to the mirror. Keep the projection, skyline layers
            // and every actual following opponent, including over a rise.
            if(!ocean && !view.XrActive && R164Course.Ready && R164Course.PlayerStage==0 &&
                pos.y<80 && pos.x>1070 && !R164Course.Relocated){
                // The view is at most 1152 x 384, not a second full-width eye.
                // Preserve remote cars below, including cars approaching on a bend.
                float cap=Mode==0?80:Mode==1?96:Mode==2?124:154;
                // NEW R14.43. The first two blocks are enclosed. Trim only
                // small layer-zero objects while the road bends away behind us.
                // Keep the full view on a drift and extend for every following car.
                var slide=R168Drift.Current;
                if(R164Course.PlayerMetres<310f&&(!slide||(!slide.Active&&!slide.Settling)))
                    cap-=Mode==0?6:Mode==1?12:14;
                var race=R162Rivals.Current;
                if(race)for(int i=0;i<race.Count;i++){
                    var rival=race.DriverRoot(i);
                    if(!rival||!rival.gameObject.activeInHierarchy)continue;
                    float along=Vector3.Dot(rival.position-pos,eye.forward);
                    if(along>cap-14 && along<=far+6)cap=Mathf.Ceil((along+14)/32)*32;
                }
                if(cap<far)target=cap;
            }
            // Zero restores the camera's normal far plane. Reuse the array
            // and avoid native setter calls when the limits haven't changed.
            if(target!=lastRearRange){
                lastRearRange=target;rearDistances[0]=target;
                rearCamera.layerCullDistances=rearDistances;
            }
            if(rearUnder && !ocean){
                R161Trace.End("ocean.mirrorViews",R161Trace.Now,underwaterViews);
                R161Trace.End("ocean.mirrorCulled",R161Trace.Now,reefCuts);
                R161Trace.End("ocean.mirrorGuard",R161Trace.Now,guardedViews);
                underwaterViews=reefCuts=guardedViews=0;
            }
            rearUnder=ocean;
        }
        int initialUploadBuffer;
        void Start(){
            // NEW R14.23. Reserve enough space for a 21.33 MiB reef mip chain
            // before the player drives. Keep the per-frame upload slice intact.
            if(Application.platform==RuntimePlatform.WindowsPlayer && QualitySettings.asyncUploadBufferSize<32){
                initialUploadBuffer=QualitySettings.asyncUploadBufferSize;
                QualitySettings.asyncUploadBufferSize=32;
            }
            view=FindObjectOfType<XrViewDirector>();
            gameObject.AddComponent<R160Quality>().Bind(view);
            ReadRearMaterials();
            var models=R170Transit.Kit(true);
            using(var b=new BinaryReader(new MemoryStream(models,false))){
                skin=Decode(b,"812 body");optics=Decode(b,"Lamp and exhaust");
                alloy=Decode(b,"R10 forged wheel");caliper=Decode(b,"Caliper");piping=Decode(b,"CoachTrim");tyreSkin=Decode(b,"Tyre");pane=Decode(b,"RearPane");wells=Decode(b,"Arch lining");
                units=Decode(b,"R11 lamp cassette");grille=Decode(b,"R11 radiator grille");
                if(b.BaseStream.Position!=b.BaseStream.Length)throw new InvalidDataException("R11 geometry length");
            }
            var maps=R170Transit.TakeReflections();
            environmentMap=new Texture2DArray(160,160,sites.Length*6,TextureFormat.RGBA32,true,false){
                name="R10 circuit",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
            // A slice starts after one packed float3 per site. Retain no
            // alias after Apply, and avoid copying the 10 MB atlas to the GC heap.
            var payload=maps.GetData<byte>();
            const int faceBytes=160*160*4;
            if(payload.Length!=sites.Length*(12+6*faceBytes))throw new InvalidDataException("reflection atlas length");
            var floats=payload.Reinterpret<float>(1);
            int offset=0;
            for(int i=0;i<sites.Length;i++){
                int p=offset/4;
                sites[i]=new Vector3(floats[p],floats[p+1],floats[p+2]);
                offset+=12;
                for(int k=0;k<6;k++){
                    environmentMap.SetPixelData(payload,0,6*i+k,offset);
                    offset+=faceBytes;
                }
            }
            environmentMap.Apply(true,true);Resources.UnloadAsset(maps);
            Shader.SetGlobalTexture(Atlas,environmentMap);
            colour=Make("R10Enamel");hardware=Make("R10Hardware");mirror=Make("R10Mirror");
            outerGlass=Make("R156Glass");
            lens=Make("R11Lens");
            shade=Make("R10Trim");leather=Make("R10Trim");rubber=Make("R10Trim");
            seatLeather=Make("R10Trim");seatLeather.SetFloat("_MaterialKind",3);
            seatSuede=Make("R10Trim");seatSuede.SetFloat("_MaterialKind",4);
            satin=Make("R10Trim");satin.SetFloat("_MaterialKind",5);
            polymer=Make("R10Trim");polymer.SetFloat("_MaterialKind",6);
            leather.SetFloat("_MaterialKind",1);rubber.SetFloat("_MaterialKind",2);
            // Opaque dashboard, pillars and mirror lenses write the real depth
            // before paint, AI and wet pavement. No depth-only mesh or extra pass.
            satin.renderQueue=1962;polymer.renderQueue=1962;
            seatLeather.renderQueue=1963;seatSuede.renderQueue=1963;
            leather.renderQueue=1964;shade.renderQueue=1966;mirror.renderQueue=1968;
            mix=FindObjectOfType<R09Soundscape>();exhaust=gameObject.AddComponent<R10Exhaust>();
            ready=true;
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            if(!car&&roster)car=roster.CurrentCar;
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
        PG.CarController installed;
        void Select(PG.CarController nextCar){
            if(ready&&car&&nextCar==car&&installed==car)return;
            car=nextCar;if(!ready)return;
            installed=car;
            exhaust.Attach(car,mix);
            corners.Clear();exterior.Clear();body=null;lastCabin=false;live=false;
            if(boundGlass)boundGlass.SetFloat(RearLive,0);
            boundGlass=null;rearCount=0;next=0;cruising193=false;
            previousForward193=Vector3.zero;previousCost193=0;
            int slot=car&&roster&&roster.CurrentCar==car?roster.CurrentIndex:-1;
            if(car)InstallVehicle(slot);
            R174Detail.Driver(car,slot);
        }
        void InstallVehicle(int slot){
            R168Polish.Fit(car.transform,slot);
            R153Paint.Fit(car,colour);
            Glaze(car,slot);
            R153Footprint.Attach(car,slot,exterior);
            if(slot>=9&&slot<=11)R176Coach.Install(car.transform,slot,exterior);
            if(car.GetComponent<R08WheelRig>()){
                // R11Cabins snapshots the material array on installation.
                R153Lamps.Install(car,slot,exterior,hardware);
                if(slot==R154Rally.Slot&&car.TryGetComponent<R153Lamps>(out var lamp))
                    R154Rally.Fit(car.transform,lamp.Front,exterior);
                R155Garage.Install(car.transform,slot,exterior);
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
                R155Garage.Install(car.transform,slot,exterior);
                R11Heritage.Install(car,view);
                R153Lamps.Install(car,slot,exterior,hardware);
                return;
            }
            body=car.transform;
            rearCount=3;
            rearBounds[0]=new Vector4(-.96f,.959f,0,.16f);
            rearBounds[1]=new Vector4(.974f,.959f,0,.16f);
            rearBounds[2]=new Vector4(.003f,1.095f,-.113f,.115f);
            R12Coach.Fit(car,view,0);
            var panel=new GameObject("812 live cluster");panel.transform.SetParent(body,false);
            panel.AddComponent<R10Cluster>().Fit(car,view);
            var filter=shell.GetComponent<MeshFilter>();
            if(!trim){
                trim=Instantiate(filter.sharedMesh);trim.name="812 apertures";
                FitSplitter(trim);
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
            if(!fitted)fitted=R174Body.Load(false,"812 body");
            Part(body,"R10_Enamel",fitted?fitted:skin,colour,false);
            Part(body,"R10_CoachTrim",piping,hardware,false);
            Part(body,"R10_Glass",pane,mirror,false);
            Part(body,"R10_Headlamps",optics,hardware,true);
            Part(body,"R11_Projectors",units,hardware,true);
            Part(body,"R11_Fins",grille,hardware,true);
            Part(body,"R10_Lining",wells,rubber,true);
            R153Lamps.Install(car,slot,exterior,hardware);
            R155Aero.Fit(car.transform,exterior);
            bool garageFitted=R155Garage.Install(car.transform,slot,exterior);
            R174Seam.Attach(body.Find("R10_Enamel"));
            if(garageFitted)return;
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
        void OnGUI(){
            if(view&&!view.XrActive&&R154Rally.Current)R154Rally.Current.Hint();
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
            if(!view)return;
            bool cabin=(view.DesktopCockpit||view.XrActive)&&!(R164Finish.Current&&R164Finish.Current.Showing);
            R174Detail.Drive(view,cabin,skin,fitted);
            if(lastCabin!=cabin){
                lastCabin=cabin;
                outerGlass.SetFloat(InsideId,cabin?1:0);
                calibrated=false;
                foreach(var r in exterior)if(r)r.forceRenderingOff=cabin;
                next=0;
            }
            if(!cabin&&live){
                if(boundGlass)boundGlass.SetFloat(RearLive,0);
                live=false;
            }
            if(!body)return;
            var inv=body.worldToLocalMatrix;
            lens.SetMatrix(Frame,inv);
            mirror.SetMatrix(Frame,inv);shade.SetMatrix(Frame,inv);leather.SetMatrix(Frame,inv);

            hardware.SetFloat(Brake,car.CarControl!=null?Mathf.Clamp01(car.CarControl.BrakeReverse):0);
            foreach(var c in corners){
                c.wheel.GetWorldPose(out var pos,out _);

                c.pivot.position=pos;c.pivot.localRotation=Quaternion.Euler(0,c.wheel.steerAngle,0);
                c.spin=Mathf.Repeat(c.spin+c.wheel.rpm*6*Time.deltaTime,360);
                c.rotor.localRotation=Quaternion.Euler(c.spin,0,0);
            }
        }
        // Each R13 lens has 24 points on the perimeter and one fan centre.
        // Derive the crop in metres, including the tall 4x4 mirrors. UV2.x is
        // one at the fan centre and zero on the actual rounded trim.
        internal void FitMirrors(Mesh mesh,Vector3[] p,Vector2[] uv){
            if(p.Length%25!=0 || p.Length>25*rearBounds.Length)return;
            var edge=new Vector2[p.Length];
            rearCount=p.Length/25;
            for(int j=0;j<rearCount;j++){
                int a=j*25;
                Vector3 center=p[a+24];
                float w=Vector3.Distance(p[a],p[a+11]);
                float h=Vector3.Distance(p[a+5],p[a+18]);
                float radius=.5f*Mathf.Sqrt(w*w+h*h)+.012f;
                rearBounds[j]=new Vector4(center.x,center.y,center.z,radius);
                Vector2 middle=uv[a+24];
                bool side=Mathf.Abs(middle.x-.5f)>.15f;
                bool lower=middle.y<.4f;
                float ratio=Mathf.Max(.28f,w/Mathf.Max(.001f,h))*(side?.91f:.94f);
                float span=Mathf.Min(side?.346f:.564f,ratio*.295f);
                float offset=side?Mathf.Sign(middle.x-.5f)*Mathf.Lerp(.20f,.273f,Mathf.InverseLerp(.5f,1.50f,ratio)):0;
                float y=lower?.287f:side?.541f:.57f;
                float height=lower?.467f:3*span/ratio;
                for(int k=a;k<a+25;k++){
                    Vector2 t=uv[k]-middle;
                    t.x/=side?.32f:.61f;
                    t.y/=lower?.43f:side?.67f:.58f;
                    uv[k]=new Vector2(.5f+offset+t.x*span,y+t.y*height);
                    edge[k]=new Vector2(k==a+24?1:0,side?1:0);
                }
            }
            mesh.uv=uv;
            mesh.uv2=edge;
        }
        bool RearVisible(Camera camera,Transform anchor){
            // A single desktop frustum is not a safe test for stereo.
            if(view.XrActive||rearCount==0)return true;
            GeometryUtility.CalculateFrustumPlanes(camera,rearPlanes);
            for(int j=0;j<rearCount;j++){
                Vector4 lens=rearBounds[j];
                Vector3 p=anchor.TransformPoint(new Vector3(lens.x,lens.y,lens.z));
                int k=0;
                while(k<6 && rearPlanes[k].GetDistanceToPoint(p)>=-lens.w)k++;
                if(k==6)return true;
            }
            return false;
        }
        void Reflect(ScriptableRenderContext context,Camera camera){
            if(!ready||capturing||!car||!view||(R164Finish.Current&&R164Finish.Current.Showing)||(!view.XrActive&&!view.DesktopCockpit)||camera!=view.ActiveCamera)return;
            if(lastRearFrame==Time.frameCount)return;
            bool ultra=R172Quality.Ultra&&!view.XrActive;
            int width=ultra?1152:Mode==0?320:Mode==1?576:864;
            bool resize=!rear||rear.width!=width;
            if(!resize&&Time.unscaledTime<next){
                if(!cruising193)return;
                var root193=car.transform;
                var d193=R168Drift.Current;
                if(!view.XrActive && !R164Course.Relocated &&
                   Stable193(previousForward193,root193.forward,Overtaking178(root193),d193&&(d193.Active||d193.Settling)))return;
            }
            if(!cockpitEffects)cockpitEffects=GetComponent<R13Cockpit>();
            if(!rearCoach)rearCoach=GetComponent<R12Coach>();
            if(!rearCoach||(!body&&(!cockpitEffects||cockpitEffects.Surfaces==0)))return;
            Material glass=body?mirror:cockpitEffects.Rear;
            if(!glass)return;
            var anchor=car.transform;
            if(!resize&&live&&rear.IsCreated()&&!RearVisible(camera,anchor))return;
            if(!calibrated){
                // This is the centre eye. Both eyes then track independently in the shader.
                Vector3 home=anchor.InverseTransformPoint(camera.transform.position);
                glass.SetVector(ReferenceEye,new Vector4(home.x,home.y,home.z,1));
                calibrated=true;
            }
            bool straight193=Vector3.Dot(previousForward193,anchor.forward)>.998f;
            var slip193=R168Drift.Current;
            bool sliding193=slip193&&(slip193.Active||slip193.Settling);
            // One frame of slack after a costly submit. No second deferral,
            // no stale mirror during a cut, a slide or a passing manoeuvre.
            if(!resize && live && !view.XrActive && straight193 && !sliding193 &&
               R164Course.Ready && !R164Course.Relocated && delayedFrame191+1<Time.frameCount &&
               Time.unscaledTime-lastLensTime<.039f &&
               (Time.unscaledDeltaTime>.015f || previousCost193>2.2f) &&
               !Overtaking178(anchor)){
                previousCost193=0;delayedFrame191=Time.frameCount;Gaps193++;return;
            }
            // Skip at most one due refresh. A close race, large camera
            // motion, a changed view, or an old sample overrides the budget.
            if(!resize && live && !view.XrActive && rearCamera && R164Course.Ready &&
               !R164Course.Relocated && R164Course.PlayerStage==5 &&
               (OceanTunnel.OceanProximityCuller.ChangeFrame==Time.frameCount ||
                Time.unscaledDeltaTime>.01667f) &&
               delayedFrame191+1<Time.frameCount && Time.unscaledTime-lastLensTime<.045f &&
               !sliding193 && Vector3.Dot(previousForward193,anchor.forward)>.994f &&
               (anchor.position-rearCamera.transform.position).sqrMagnitude<25 &&
               !Overtaking178(anchor)){
                delayedFrame191=Time.frameCount;DelayedMirrors++;return;
            }
            lastLensTime=Time.unscaledTime;
            lastRearFrame=Time.frameCount;
            // A following car gets priority. A distant empty road retains its old cadence.
            bool near=!view.XrActive&&Mode>0&&R172Reflections.Following(anchor);
            bool grid=!view.XrActive&&R164Course.Ready&&R164Course.PlayerStage==0&&R164Course.PlayerMetres<310;
            float hz=ultra?(near?60:40):near?(Mode==1?30:44):(Mode==0?12:Mode==1?24:36);
            if(ultra && R171Event.City>.5f && R170Weather.Wet>.1f){
                // NEW R14.41. Prioritise close passes and rapid rotation. On a
                // straight, follow projected motion rather than a fixed rate.
                bool pass=Overtaking178(anchor);
                float turn=rearCamera?Vector3.Dot(-rearCamera.transform.forward,anchor.forward):0f;
                hz=pass||turn<.973f?60:near?36:26;
                if(!pass&&!near&&turn>.991f&&rearCamera&&
                   (anchor.position-rearCamera.transform.position).sqrMagnitude<10)hz=22;
            }
            if(grid&&!ultra&&Mode>0&&!Overtaking178(anchor)){
                var drift=R168Drift.Current;
                bool slipping=drift&&(drift.Active||drift.Settling);
                if(!slipping&&rearCamera&&Vector3.Dot(-rearCamera.transform.forward,anchor.forward)>.982f)
                    hz=Mathf.Min(hz,near?25:19);
            }
            // NEW R14.52. In mist, a distant car rarely moves by a pixel
            // between surveys. Never lower the cadence during a close pass,
            // a large turn, a relocation or stereo play.
            cruising193=false;
            if(!view.XrActive && Mode>0 && R164Course.Ready &&
               !R164Course.Relocated && live && rearCamera && straight193 && !sliding193 &&
               R164Course.PlayerStage<6 && !Overtaking178(anchor)){
                bool sea193=R164Course.PlayerStage==5;
                float cap=sea193 ? (near?34f:Mode==1?22f:28f) : (near?42f:ultra?35f:32f);
                if(hz>cap){hz=cap;Cruise192++;cruising193=true;}
            }
            next=Time.unscaledTime+1f/hz;
            if(!rearCamera){
                var g=new GameObject("R10 rear camera");g.transform.SetParent(transform,false);
                rearCamera=g.AddComponent<Camera>();rearCamera.enabled=false;
                rearCamera.stereoTargetEye=StereoTargetEyeMask.None;
                var d=rearCamera.GetUniversalAdditionalCameraData();d.allowDeepLearningSuperSampling=false;d.renderPostProcessing=false;d.renderShadows=false;
                d.requiresColorTexture=false;d.requiresDepthTexture=false;d.allowXRRendering=false;
                rearCamera.allowMSAA=false;rearCamera.allowHDR=false;rearCamera.allowDynamicResolution=false;
                d.volumeLayerMask=0;rearCamera.depthTextureMode=DepthTextureMode.None;
                rearCamera.nearClipPlane=.095f;rearCamera.fieldOfView=46;
            }
            if(resize){
                if(rear){rearCamera.targetTexture=null;rear.Release();Destroy(rear);}
                rear=new RenderTexture(width,width/3,16,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){
                    name="R10 Glass",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                rear.Create();rearCamera.targetTexture=rear;
                rearCamera.aspect=(float)rear.width/rear.height;
                rearCamera.farClipPlane=Mode==0?100:Mode==1?210:360;
                boundGlass=null;
            }else if(!rear.IsCreated()){
                rear.Create();
            }
            rearCamera.clearFlags=camera.clearFlags;rearCamera.backgroundColor=camera.backgroundColor;
            rearCamera.cullingMask=camera.cullingMask&~(1<<5);
            int id=rearCoach.Index;
            var point=id==19?new Vector3(0,2.62f,-4.28f):
                id==18?new Vector3(0,1.18f,-1.19f):
                id==17?new Vector3(0,1.64f,-2.41f):
                new Vector3(0,1.24f,id==1||id==2?-2.55f:-2.38f);
            rearCamera.transform.SetPositionAndRotation(anchor.TransformPoint(point),anchor.rotation*Quaternion.Euler(id==19?10:6,180,0));
            capturing=true;
            try{
                RearRange();
                PrimeRear();
                // Re-evaluate light direction from the lens origin before the nested URP draw.
                R172Reflections.RearBegin(rearCamera);
                var now193=Time.realtimeSinceStartupAsDouble;
                UniversalRenderPipeline.RenderSingleCamera(context,rearCamera);
                previousCost193=(float)((Time.realtimeSinceStartupAsDouble-now193)*1000);
                previousForward193=anchor.forward;
                if(boundGlass!=glass){
                    boundGlass=glass;
                    glass.SetTexture(RearView,rear);
                    live=false;
                }
                if(!live){glass.SetFloat(RearLive,1);live=true;}
                MirrorFrames++;
            }finally{R171Night.Current?.ReturnEye();capturing=false;}
        }
        void OnDestroy(){
            if(initialUploadBuffer>0&&QualitySettings.asyncUploadBufferSize==32)
                QualitySettings.asyncUploadBufferSize=initialUploadBuffer;
            if(Instance==this){Instance=null;R174Detail.EndRace();}
            if(fitted)Destroy(fitted);
            if(rearPrimer)Destroy(rearPrimer);
            if(rearCamera)rearCamera.targetTexture=null;
            if(rear){rear.Release();Destroy(rear);}
            Shader.SetGlobalTexture(Atlas,null);
            Shader.SetGlobalVector(Capture,Vector4.zero);
            foreach(var item in new UnityEngine.Object[]{outerGlass,environmentMap,seatLeather,seatSuede,satin,polymer,units,grille,lens,pane,wells,tyreSkin,mirror,colour,hardware,shade,rubber,leather,piping,skin,trim,optics,alloy,caliper})if(item)Destroy(item);
        }
    }
}
