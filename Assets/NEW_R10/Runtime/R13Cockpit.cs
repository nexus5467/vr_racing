using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Static occlusion, windows and responses are co-registered in each vehicle's local frame.
    [DefaultExecutionOrder(1895)]
    public sealed class R13Cockpit : MonoBehaviour
    {
        static readonly int Field = Shader.PropertyToID("_R13Field");
        static readonly int Volume = Shader.PropertyToID("_R13Volume");
        static readonly int Local = Shader.PropertyToID("_R13Local");
        static readonly int Unlit = Shader.PropertyToID("_R148Unlit");
        static readonly int Testing = Shader.PropertyToID("_R148Testing");
        static readonly int Glow = Shader.PropertyToID("_R13Glow");
        static readonly int Inputs = Shader.PropertyToID("_R13Inputs");
        static readonly int Motion = Shader.PropertyToID("_R13Motion");
        static readonly int Selector = Shader.PropertyToID("_R13Selector");
        readonly long[] fields=new long[20],lenses=new long[20];
        readonly byte[] voxels=new byte[120*72*88];
        byte[] packed,glass;
        Texture3D field;
        Material mirrors,film,finish;
        PG.CarController car;
        XrViewDirector director;
        MeshRenderer glassPart,mirrorPart;
        Mesh glassMesh,mirrorMesh;
        Renderer[] oldControls;
        bool[] hidden;
        Vector3 origin;
        int id,lastGear;
        float pulse,sign,throttle,brake,hand,rotary;
        Vector2 gate;
        public int Changes {get;private set;}
        public int Surfaces => mirrorMesh?mirrorMesh.vertexCount/25:0;
        public int FilmTriangles => glassMesh?(int)glassMesh.GetIndexCount(0)/3:0;
        public Material Rear => mirrors;
        public Vector4 Travel {get;private set;}
        public Vector4 Linkage {get;private set;}

        static byte[] Bytes(string name)
        {
            var asset=Resources.Load<TextAsset>(name);
            var bytes=asset.bytes;
            Resources.UnloadAsset(asset);
            return bytes;
        }
        MeshFilter bladeFilter;
        R171Wipers wipers;
        Mesh original,opened;
        byte[] positions;
        public int Removed {get;private set;}
        public bool[] Parked {get;private set;}
        public int Slot {get;private set;}
        public Material Screen => film;
        // Each legacy donor bakes a second, stationary gear lever into its body.
        // Validate both disjoint pieces in the unfiltered index buffer before cutting.
        public int RetiredSelectorTriangles {get;private set;}
        static int IndexSignature(int[] indices,int offset,int first,int count)
        {
            int sum=0;
            for(int i=0;i<count*3;i++)sum+=(i+1)*(indices[first*3+i]+offset);
            return sum;
        }
        bool FactoryLever(int[] indices,int offset,out int stem,out int cap)
        {
            stem=cap=-1;
            if(Slot!=1 || !HasChannel(3))return false;
            int bodyKey,capKey;
            switch(id){
                case 13:case 14: // PG86
                    if(indices.Length!=1091*3)return false;
                    stem=730;cap=1042;bodyKey=33293898;capKey=1612296;break;
                case 15:case 16: // G34
                    if(indices.Length!=3172*3)return false;
                    stem=854;cap=3107;bodyKey=21303150;capKey=2232594;break;
                case 17: // GMS
                    if(indices.Length!=4799*3)return false;
                    stem=4340;cap=4738;bodyKey=65070258;capKey=3021105;break;
                default:return false;
            }
            // 8 shaft faces, 36 grip faces and the separate 9-face cap.
            return IndexSignature(indices,offset,stem,44)==bodyKey &&
                   IndexSignature(indices,offset,cap,9)==capKey;
        }
        void Park()
        {
            Removed=0;RetiredSelectorTriangles=0;Parked=null;
            if(id==0||id==18)return;
            if(positions==null)positions=Bytes("R13Park");
            using(var b=new BinaryReader(new MemoryStream(positions,false))){
                int count=0,n=0;
                for(int k=0;k<=id;k++){
                    count=b.ReadInt32();Slot=b.ReadInt32();n=b.ReadInt32();
                    if(k!=id)b.BaseStream.Seek(n*4,SeekOrigin.Current);
                }
                if(count<=0 || n<=0 || n>count)throw new InvalidDataException("R14 wiper and seat mask");
                Parked=new bool[count];
                for(int j=0;j<n;j++)Parked[b.ReadInt32()]=true;
            }
            if(id<13)return;
            string label=id<15?"PG86_Body":id<17?"G34_Body":id==17?"GMS_4x4_Body":"Body_Front";
            foreach(var item in car.GetComponentsInChildren<MeshFilter>(true)){
                if(item.name!=label || !item.sharedMesh || item.sharedMesh.vertexCount!=Parked.Length || !item.sharedMesh.isReadable)continue;
                bladeFilter=item;original=item.sharedMesh;
                var sub=original.GetSubMesh(Slot);
                var tris=original.GetTriangles(Slot,false);
                bool retire=FactoryLever(tris,sub.baseVertex,out int stem,out int cap);
                var cut=new System.Collections.Generic.List<int>(tris.Length);
                for(int j=0;j<tris.Length;j+=3){
                    int st=sub.baseVertex;
                    if(HideBlade(Slot,tris[j]+st,tris[j+1]+st,tris[j+2]+st))continue;
                    if(retire && ((j>=stem*3 && j<(stem+44)*3) || (j>=cap*3 && j<(cap+9)*3))){
                        RetiredSelectorTriangles++;continue;
                    }
                    cut.Add(tris[j]);cut.Add(tris[j+1]);cut.Add(tris[j+2]);
                }
                opened=Instantiate(original);opened.SetTriangles(cut,Slot,false,sub.baseVertex);
                opened.UploadMeshData(true);
                break;
            }
        }
        public bool HideBlade(int subset,int a,int b,int c)
        {
            if(subset!=Slot || Parked==null || !Parked[a] || !Parked[b] || !Parked[c])return false;
            Removed++;return true;
        }
        void Awake()
        {
            packed=Bytes("R13Field");glass=Bytes("R13Windows");
            using(var a=new BinaryReader(new MemoryStream(packed,false)))
            using(var b=new BinaryReader(new MemoryStream(glass,false))){
                for(int i=0;i<20;i++){
                    fields[i]=a.BaseStream.Position;
                    a.BaseStream.Seek(12,SeekOrigin.Current);
                    int size=a.ReadInt32();
                    a.BaseStream.Seek(size,SeekOrigin.Current);
                    lenses[i]=b.BaseStream.Position;
                    int n=b.ReadInt32(),ti=b.ReadInt32(),w=b.ReadInt32();
                    b.BaseStream.Seek(8+(n+w)*20+ti*2,SeekOrigin.Current);
                }
                if(a.BaseStream.Position!=packed.Length||b.BaseStream.Position!=glass.Length)
                    throw new InvalidDataException("R13 calibration");
            }
            if(SystemInfo.supports3DTextures&&SystemInfo.SupportsTextureFormat(TextureFormat.R8)){
                field=new Texture3D(120,72,88,TextureFormat.R8,false){
                    name="R13 contact volume",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                Shader.SetGlobalTexture(Field,field);
            }
            mirrors=new Material(Resources.Load<Shader>("R13Mirror"));
            film=new Material(Resources.Load<Shader>("R13Screen"));
            Debug.Log("R13 cabin ready. Volume="+(bool)field);
        }

        static Mesh ReadMesh(BinaryReader b,int count,int indices)
        {
            var vertices=new Vector3[count];var uv=new Vector2[count];
            for(int k=0;k<count;k++){
                vertices[k]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                uv[k]=new Vector2(b.ReadSingle(),b.ReadSingle());
            }
            int[] tri=new int[indices==0?count:indices];
            for(int k=0;k<tri.Length;k++)tri[k]=indices==0?k:b.ReadUInt16();
            var mesh=new Mesh{name=indices==0?"R13 rain film":"R13 mirror glass",vertices=vertices,uv=uv,triangles=tri};
            if(indices>0 && R10Fleet.Instance)R10Fleet.Instance.FitMirrors(mesh,vertices,uv);
            mesh.RecalculateNormals();mesh.UploadMeshData(true);
            return mesh;
        }
        // NEW R14.4. One indexed mesh shares the windscreen and two door films.
        // The source has no side panes for the open 812. It retains its dedicated windshield.
        byte[] paneData;
        Mesh ReadFilm(BinaryReader source,int count)
        {
            if(paneData==null)paneData=Bytes("R144Sides");
            using(var b=new BinaryReader(new MemoryStream(paneData,false))){
                for(int i=0;i<=id;i++){
                    int n=b.ReadInt32(),length=b.ReadInt32();
                    if(n<0||n>65535||length<0||length>400000||length%3!=0)
                        throw new InvalidDataException("R14.4 pane counts");
                    if(i!=id){b.BaseStream.Seek(28L*n+2L*length,SeekOrigin.Current);continue;}
                    if(n==0)break;
                    var p=new Vector3[n];var uv=new Vector2[n];var trim=new Vector2[n];
                    for(int j=0;j<n;j++){
                        p[j]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                        uv[j]=new Vector2(b.ReadSingle(),b.ReadSingle());
                        trim[j]=new Vector2(b.ReadSingle(),b.ReadSingle());
                    }
                    var tri=new int[length];
                    for(int j=0;j<length;j++)tri[j]=b.ReadUInt16();
                    var mesh=new Mesh{name="R13 rain film",vertices=p,uv=uv,uv2=trim,triangles=tri};
                    mesh.RecalculateNormals();mesh.UploadMeshData(true);
                    return mesh;
                }
            }
            return ReadMesh(source,count,0);
        }
        MeshRenderer Part(Mesh mesh, Material material)
        {
            var o=new GameObject(mesh.name){ layer=car.gameObject.layer };
            o.transform.SetParent(car.transform,false);
            o.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=o.AddComponent<MeshRenderer>();r.sharedMaterial=material;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            return r;
        }
        public void Install(PG.CarController driver,XrViewDirector view,int variant,Material trim,int channels=0,Transform shaft=null)
        {
            Clear();
            car=driver;director=view;id=variant;finish=trim;lastGear=car.CurrentGear;Changes=0;
            wheelVisual=shaft;RoadPulse=0;
            InitialiseDrive(channels);
            mirrors.SetFloat("_Live",0);
            Park();
            if(field){
                using(var r=new BinaryReader(new MemoryStream(packed,false))){
                    r.BaseStream.Position=fields[id];
                    origin=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    int size=r.ReadInt32();
                    using(var z=new DeflateStream(new MemoryStream(packed,(int)r.BaseStream.Position,size,false),CompressionMode.Decompress)){
                        int pos=0;
                        while(pos<voxels.Length){
                            int n=z.Read(voxels,pos,voxels.Length-pos);
                            if(n==0)throw new InvalidDataException("R13 volume");
                            pos+=n;
                        }
                    }
                }
                field.SetPixelData(voxels,0);field.Apply(false,false);
            }
            if(id!=0){
                using(var b=new BinaryReader(new MemoryStream(glass,false))){
                    b.BaseStream.Position=lenses[id];
                    int n=b.ReadInt32(),ti=b.ReadInt32(),w=b.ReadInt32();
                    float width=b.ReadSingle(),height=b.ReadSingle();
                    mirrorMesh=ReadMesh(b,n,ti);mirrorPart=Part(mirrorMesh,mirrors);
                    glassMesh=ReadFilm(b,w);glassPart=Part(glassMesh,film);
                    wipers=new R171Wipers(car.transform,director,id,width,height);
                    film.SetVector("_Layout",new Vector4(width,height,id,id>=13&&id<=16?-1:1));
                }
            }else{
                wipers=new R171Wipers(car.transform,director,id,1.608f,.86f);
                oldControls=Array.FindAll(car.GetComponentsInChildren<Renderer>(true),
                    p=>p.name=="Shift_Blades"||p.name=="Pedals_Buckles"||p.name=="wipers_car");
                hidden=Array.ConvertAll(oldControls,p=>p.forceRenderingOff);
            }
            LateUpdate();
        }
        void LateUpdate()
        {
            if(!car||!director||!finish)return;
            bool inside=director.DesktopCockpit||director.XrActive;
            if(bladeFilter&&opened){
                var use=inside?opened:original;
                if(bladeFilter.sharedMesh!=use)bladeFilter.sharedMesh=use;
            }
            if(glassPart)glassPart.enabled=inside;
            // The same lenses switch to the circuit probe in exterior views.
            if(mirrorPart&&!mirrorPart.enabled)mirrorPart.enabled=true;
            if(oldControls!=null)for(int k=0;k<oldControls.Length;k++)
                if(oldControls[k])oldControls[k].forceRenderingOff=inside||hidden[k];
            Shader.SetGlobalVector(Volume,new Vector4(origin.x,origin.y,origin.z,inside&&field?1:0));
            Shader.SetGlobalMatrix(Local,car.transform.worldToLocalMatrix);
            AnimateControls();
            R170Glass.Tick(SpeedKph,inside);
            wipers?.Step(inside);
        }
        // Calibrated from the packed CAB3 channels, not the order in the gallery.
        Transform wheelVisual;
        public float RoadPulse {get;set;}
        public float WheelOffsetDegrees {get;private set;}
        public float CounterDegrees {get;private set;}
        float rackSpeed;
        // NEW R14.45. Visual column compliance, never sent to a device.
        public float RackDegrees {get;private set;}
        float loadSpeed;
        G923DriverInput device;
        DriverInputRouter router;
        public int Variant=>id;
        public int Gear {get;private set;}
        public int ChannelMask {get;private set;}
        public float SteeringDegrees {get;private set;}
        public float SpeedKph {get;private set;}
        public float RevFraction {get;private set;}
        public float SpeedNeedle {get;private set;}
        public float Tachometer {get;private set;}
        public bool Electric=>id==3;
        public bool RightHandDrive=>id>=13&&id<=16;
        bool Sequential=>id==2||id==7||id==12||id==15;
        bool HasChannel(int k)=>(ChannelMask&(1<<k))!=0;
        public string ShiftStyle=>Electric?"Rotary":HasChannel(6)?"Paddle":Sequential?"Sequential":HasChannel(3)?"H-gate":"Range";
        Rigidbody chassis;
        UvcpDriverAdapter adapter;
        Vector2 startGate;
        float duration,needleSpeed,needleRev;
        internal bool BoundTo(PG.CarController driver)=>car&&car==driver;
        // Stable critically damped response in seconds, independent of frame rate.
        static float Follow(float x,float target,ref float velocity,float frequency,float dt){
            float dx=x-target;
            float t=(velocity+frequency*dx)*dt;
            float decay=Mathf.Exp(-frequency*dt);
            velocity=(velocity-frequency*t)*decay;
            return target+(dx+t)*decay;
        }
        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        Vector2 PositionFor(int gear){
            if(gear==0||!HasChannel(3)||Sequential)return Vector2.zero;
            // Keep reverse distinct from sixth. The exposed three-rail gates
            // on the V8 and Targa have a 23 mm pitch and a 98 mm travel slot.
            if(gear<0)return new Vector2(1.26f,-.86f);
            return new Vector2(Mathf.Clamp((gear-1)/2-1,-1,1.27f),(gear&1)==1?1:-1);
        }
        void InitialiseDrive(int channels){
            ChannelMask=channels;
            chassis=car.GetComponent<Rigidbody>();
            adapter=car.GetComponent<UvcpDriverAdapter>();
            device=car.GetComponent<G923DriverInput>();
            router=car.GetComponent<DriverInputRouter>();
            CounterDegrees=rackSpeed=0;
            RackDegrees=loadSpeed=0;
            Gear=lastGear=car.CurrentGear;
            throttle=brake=hand=sign=0;rotary=Mathf.Clamp(Gear,-1,1);
            startGate=gate=PositionFor(Gear);pulse=1;duration=.2f;
            needleSpeed=needleRev=0;
            SpeedNeedle=SpeedKph=car.CurrentSpeed*3.6f;
            Tachometer=RevFraction=Electric?0:Mathf.Clamp01(car.EngineRPM/Mathf.Max(1,car.MaxRPM));
        }
        void AnimateControls(){
            float dt=Mathf.Min(.1f,Time.deltaTime);
            var input=car.CarControl;
            bool live=input!=null&&!R148Drive.Starting;
            // UVCP swaps its power and brake channels in automatic reverse.
            // The physical feet and drift lever still follow the driver's request.
            float gas=live?Mathf.Clamp01(input.Acceleration):0;
            float stop=live?Mathf.Clamp01(input.BrakeReverse):0;
            stop*=1-R171ABS.Kick*.048f; // Visual pedal rebound only.
            bool pulled=live&&(input is UvcpDriverAdapter uvcp?uvcp.LastInput.Handbrake:input.HandBrake);
            throttle=Mathf.MoveTowards(throttle,gas,dt*(gas>throttle?10.8f:15f));
            brake=Mathf.MoveTowards(brake,stop,dt*(stop>brake?15.5f:11.5f));
            hand=Mathf.MoveTowards(hand,pulled?1:0,dt*(pulled?8.7f:11.2f));
            // The adapter and R08WheelRig already own the visible steering pose.
            // Read the actual shaft twist, unwrapping against the calibrated lock.
            float limit=adapter&&adapter.Settings?adapter.Settings.VisualSteerWheelAngle:car.SteerWheelMaxAngle;
            float expected=(live?Mathf.Clamp(input.Horizontal,-1,1):0)*limit;
            SteeringDegrees=expected;
            if(car.SteerWheel){
                var q=car.SteerWheel.localRotation;
                float observed=Mathf.Atan2((q*Vector3.up).x,(q*Vector3.right).x)*Mathf.Rad2Deg;
                SteeringDegrees=expected+Mathf.DeltaAngle(expected,observed);
            }
            // NEW R14.43. A keyboard steering rack can unload through the
            // hands. Blend a small trail response on the visual shaft only.
            // Keep the wheel peripheral one-to-one and leave driving inputs alone.
            WheelOffsetDegrees=0;
            if(wheelVisual&&adapter&&adapter.isActiveAndEnabled&&
               (director.DesktopCockpit||director.XrActive)&&!R148Drive.Starting){
                bool physical=router&&router.Mode==DriverInputRouter.SourceMode.Wheel ||
                    device&&device.IsAvailable&&device.IsActive;
                bool vr=director.XrActive || (R164Race.Current&&R164Race.Current.ContactProtected);
                var cue=R168Drift.Current;
                bool loaded=live&&cue&&cue.gameObject==car.gameObject&&
                    (cue.Active||cue.Settling)&&!R164Course.Relocated;
                if(physical||R164Course.Relocated){
                    CounterDegrees=rackSpeed=0;
                }else if(loaded||Mathf.Abs(CounterDegrees)>.003f||Mathf.Abs(rackSpeed)>.05f){
                    float slip=loaded?cue.SlipDeg:0;
                    float assist=Ease(2,19,Mathf.Abs(slip));
                    // Give the grip back immediately as the driver takes up lock.
                    float inputFade=1-Ease(.07f,.91f,Mathf.Abs(expected)/Mathf.Max(1,limit));
                    float span=vr?1.4f:Mathf.Min(12,limit*.065f);
                    float goal=span*assist*inputFade*Mathf.Sign(slip);
                    CounterDegrees=Follow(CounterDegrees,goal,ref rackSpeed,vr?16:26,dt);
                    CounterDegrees=Mathf.Clamp(CounterDegrees,-span,span);
                }else CounterDegrees=rackSpeed=0;
                // The front contact patches unload progressively under slip.
                // As front grip recovers, trail pulls the rim toward centre.
                // Leave XR and physical wheels on their existing presentation.
                if(!live||vr||physical||R164Course.Relocated||!chassis||chassis.isKinematic||
                    (R161Flight.Current&&R161Flight.Current.LockVehicle)){
                    RackDegrees=loadSpeed=0;
                }else{
                    float turn=Mathf.Clamp(input.Horizontal,-1,1);
                    float weight=R169Effects.SteeringLoad(car);
                    float load=Ease(.86f,1f,weight);
                    float rolling=Ease(5f,42f,SpeedKph);
                    float compliance=Mathf.Min(3.4f,limit*.021f);
                    float force=-turn*rolling*compliance*(.24f+.76f*load);
                    RackDegrees=Follow(RackDegrees,force,ref loadSpeed,25f,dt);
                    RackDegrees=Mathf.Clamp(RackDegrees,-compliance,compliance);
                }
                float road=physical?0:(vr?.072f:.35f)*Mathf.Clamp(RoadPulse,-1,1);
                float offset=Mathf.Clamp(CounterDegrees+RackDegrees+road,-limit-expected,limit-expected);
                WheelOffsetDegrees=road;
                if(Mathf.Abs(offset)>.0001f){
                    wheelVisual.localRotation*=Quaternion.AngleAxis(offset,Vector3.back);
                    SteeringDegrees+=offset;
                }
            }else CounterDegrees=rackSpeed=RackDegrees=loadSpeed=0;
            SpeedKph=chassis?chassis.velocity.magnitude*3.6f:car.CurrentSpeed*3.6f;
            RevFraction=Electric?0:Mathf.Clamp01(car.EngineRPM/Mathf.Max(1,car.MaxRPM));
            SpeedNeedle=Follow(SpeedNeedle,SpeedKph,ref needleSpeed,25,dt);
            Tachometer=Follow(Tachometer,RevFraction,ref needleRev,34,dt);
            Gear=car.CurrentGear;
            if(Gear!=lastGear){
                bool up=Gear>lastGear;
                // No paddle pulls when the automatic controller selects R/N/D.
                sign=!Electric&&lastGear>0&&Gear>0?(up?1:-1):0;
                float delay=up?car.Gearbox.ChangeUpGearTime:car.Gearbox.ChangeDownGearTime;
                duration=Mathf.Clamp(delay,.16f,HasChannel(6)?.23f:.35f);
                startGate=gate;pulse=0;Changes++;lastGear=Gear;
            }
            pulse=Mathf.Min(1,pulse+dt/duration);
            float stroke=sign*Ease(0,.26f,pulse)*(1-Ease(.42f,1,pulse));
            float range=Mathf.Clamp(Gear,-1,1);
            rotary=Mathf.MoveTowards(rotary,range,dt*6);
            if(HasChannel(3)){
                if(Sequential){
                    gate=new Vector2(0,-stroke+startGate.y*(1-Ease(0,.23f,pulse)));
                }else{
                    // Clear the current slot, traverse the neutral rail and
                    // seat the lever. A second shift starts at its true position.
                    Vector2 target=PositionFor(Gear);
                    gate.x=Mathf.Lerp(startGate.x,target.x,Ease(.27f,.64f,pulse));
                    gate.y=startGate.y*(1-Ease(0,.30f,pulse))+target.y*Ease(.61f,.96f,pulse);
                }
            }
            Travel=new Vector4(throttle,brake,hand,stroke);
            Linkage=new Vector4(gate.x,gate.y,rotary,range);
            finish.SetVector(Inputs,Travel);finish.SetVector(Motion,Linkage);
            // Legacy cars have a donor shaft inside the boot. Keep its lower
            // ring seated. Long rally sticks get a short spring-return stroke.
            bool donor=id>=13&&id<=17;
            float across=donor?.011f:.023f;
            float reach=donor?.016f:Sequential?.038f:.033f;
            finish.SetVector(Selector,new Vector4(id,across,reach,Gear));
            Shader.SetGlobalFloat(Unlit,1-R148Instruments.Level);
            Shader.SetGlobalFloat(Testing,R148Instruments.Testing?1:0);
            float light=R148Instruments.Testing?R148Instruments.Needle:Electric?throttle:Tachometer;
            Shader.SetGlobalVector(Glow,new Vector4(light,brake,hand,Mathf.Abs(stroke)));
        }
        void Clear()
        {
            wipers?.Dispose();wipers=null;
            R170Glass.Reset();
            if(oldControls!=null)for(int k=0;k<oldControls.Length;k++)
                if(oldControls[k])oldControls[k].forceRenderingOff=hidden[k];
            oldControls=null;
            if(bladeFilter&&original)bladeFilter.sharedMesh=original;
            if(opened)Destroy(opened);
            bladeFilter=null;opened=original=null;
            if(glassPart){glassPart.enabled=false;Destroy(glassPart.gameObject);}
            if(mirrorPart){mirrorPart.enabled=false;Destroy(mirrorPart.gameObject);}
            if(mirrorMesh)Destroy(mirrorMesh);
            if(glassMesh)Destroy(glassMesh);
            glassMesh=mirrorMesh=null;glassPart=mirrorPart=null;
        }
        void OnDestroy()
        {
            Clear();
            Shader.SetGlobalFloat(Unlit,0);Shader.SetGlobalFloat(Testing,0);
            Shader.SetGlobalVector(Volume,Vector4.zero);Shader.SetGlobalVector(Glow,Vector4.zero);
            Shader.SetGlobalTexture(Field,null);
            if(field)Destroy(field);
            if(film)Destroy(film);
            if(mirrors)Destroy(mirrors);
        }
    }
}
