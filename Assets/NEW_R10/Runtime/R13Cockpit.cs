using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Static occlusion, windows and responses are co-registered in each vehicle's local frame.
    [DefaultExecutionOrder(1938)]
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
        Mesh original,opened;
        byte[] positions;
        public int Removed {get;private set;}
        public bool[] Parked {get;private set;}
        public int Slot {get;private set;}
        public Material Screen => film;
        void Park()
        {
            Removed=0;Parked=null;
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
                var cut=new System.Collections.Generic.List<int>(tris.Length);
                for(int j=0;j<tris.Length;j+=3){
                    int st=sub.baseVertex;
                    if(HideBlade(Slot,tris[j]+st,tris[j+1]+st,tris[j+2]+st))continue;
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
        public void Install(PG.CarController driver,XrViewDirector view,int variant,Material trim)
        {
            Clear();
            car=driver;director=view;id=variant;finish=trim;lastGear=car.CurrentGear;Changes=0;
            sign=throttle=brake=hand=rotary=0;gate=Vector2.zero;pulse=1;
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
                    film.SetVector("_Layout",new Vector4(width,height,id,id>=13&&id<=16?-1:1));
                }
            }else{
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
            int gear=Mathf.Clamp(car.CurrentGear,-1,9);
            float dt=Mathf.Min(.1f,Time.deltaTime);
            if(gear!=lastGear){
                sign=gear>lastGear?1:-1;pulse=0;Changes++;
                lastGear=gear;
            }
            float stroke=Mathf.Sin(Mathf.PI*pulse)*sign;
            pulse=Mathf.Min(1,pulse+dt*4.62f);
            float rate=1-Mathf.Exp(-dt*24);
            throttle=Mathf.Lerp(throttle,Mathf.Clamp01(car.CurrentAcceleration),rate);
            brake=Mathf.Lerp(brake,Mathf.Clamp01(car.CurrentBrake),rate);
            // Arcade drift can consume the handbrake before it reaches the tyre model.
            // Use the driver's raw request for the visible lever only.
            bool pulled=car.CarControl is UvcpDriverAdapter controls
                ? controls.LastInput.Handbrake : car.InHandBrake;
            hand=Mathf.MoveTowards(hand,pulled?1:0,dt*7);
            float range=gear<0?-1:gear>0?1:0;
            rotary=Mathf.MoveTowards(rotary,range,dt*6);
            // Leave neutral through the gate before moving into the next slot.
            Vector2 target=gear==0?Vector2.zero:gear<0?new Vector2(1,-1):
                new Vector2(Mathf.Clamp((gear-1)/2-1,-1,1),(gear&1)==1?1:-1);
            if(id==2||id==7||id==12||id==15)target=new Vector2(0,-stroke);
            else if(pulse<.34f)target=new Vector2(gate.x,0);
            else if(pulse<.61f)target.y=0;
            gate=Vector2.Lerp(gate,target,1-Mathf.Exp(-dt*35));
            Travel=new Vector4(throttle,brake,hand,stroke);
            Linkage=new Vector4(gate.x,gate.y,rotary,range);
            finish.SetVector(Inputs,Travel);finish.SetVector(Motion,Linkage);
            finish.SetVector(Selector,new Vector4(id,id>=13&&id<=17?.008f:.023f,id>=13&&id<=17?.011f:.033f,gear));
            Shader.SetGlobalFloat(Unlit,1-R148Instruments.Level);
            Shader.SetGlobalFloat(Testing,R148Instruments.Testing?1:0);
            float light=R148Instruments.Testing?R148Instruments.Needle:Mathf.Clamp01(car.EngineRPM/Mathf.Max(1,car.MaxRPM));
            Shader.SetGlobalVector(Glow,new Vector4(light,brake,hand,Mathf.Abs(stroke)));
        }
        void Clear()
        {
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
