using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Display-only CAB3 reader. R12Coach owns the dynamic controls and lighting
    // in the race scene. Gallery trim uses the booth lights and baked vertex AO.
    public sealed class R150Cabins : MonoBehaviour
    {
        // Contiguous spans from the authored door card and lower kick guard.
        // Exclude the scuff plate and carpet which must stay on the chassis.
        sealed class Fit
        {
            public readonly int id,count,lo,hi,lower,end,accent;
            public readonly float drop,upperShift,lowerShift;
            public Fit(int id,int count,int lo,int hi,int lower,int end,int accent,int drop,int upperShift,int lowerShift){
                this.id=id;this.count=count;this.lo=lo;this.hi=hi;this.lower=lower;this.end=end;
                this.accent=accent;this.drop=drop*.001f;
                this.upperShift=upperShift*.001f;this.lowerShift=lowerShift*.001f;
            }
        }
        static readonly Fit[] fits={
            new Fit(0,37413,8765,9797,0,0,0xd33426,0,76,0),
            new Fit(1,38160,8469,10700,25304,25584,0xc4834b,40,181,93),
            new Fit(3,37252,7363,9594,24198,24478,0x62c6d0,6,208,119),
            new Fit(4,36912,7829,10060,24664,24944,0x9574cd,16,186,88),
            new Fit(6,38020,8495,10726,25330,25610,0xeeb438,54,151,69),
            new Fit(7,37486,7211,9546,24254,24534,0xd54830,19,187,102),
            new Fit(9,37816,8125,10356,24960,25240,0x5eb0a7,44,156,61),
            new Fit(10,36624,7333,9668,24376,24656,0x4e99be,9,188,90),
            new Fit(12,37686,7041,9376,24084,24364,0xd54872,35,157,62),
            null, // PG86 uses its own seat padding and steering kit.
            new Fit(15,45246,2274,4548,34607,35193,0xd5c641,0,-75,-43),
            new Fit(17,47450,0,2424,32552,33138,0xe89541,0,84,82)
        };

        sealed class Display
        {
            public int slot;
            public Fit fit;
            public Transform body,pivot;
            public readonly List<Renderer> retire=new List<Renderer>();
            public readonly MeshRenderer[] parts=new MeshRenderer[3];
            public MeshFilter shell,dash;
            public readonly List<(MeshFilter filter,Mesh stock,Mesh trimmed)> edits=new List<(MeshFilter,Mesh,Mesh)>();
            public Material finish;
            public bool close,started;
            public void Show(bool visible){
                if(close==visible)return;
                close=visible;
                if(fit.id==0&&pivot)R150Sport.SportGrip(pivot,visible);
                foreach(var r in retire)if(r)r.forceRenderingOff=visible;
                foreach(var part in parts)if(part)part.enabled=visible;
                foreach(var p in edits)if(p.filter)p.filter.sharedMesh=visible?p.trimmed:p.stock;
            }
        }
        sealed class Geometry
        {
            public readonly Vector3[] pos,norm;
            public readonly Vector2[] uv;
            public readonly List<ushort> indices;
            public Geometry(int n){
                pos=new Vector3[n];norm=new Vector3[n];uv=new Vector2[n];
                indices=new List<ushort>(6*n);
            }
            public Mesh Upload(string name){
                var mesh=new Mesh{name=name,vertices=pos,normals=norm,uv=uv};
                mesh.SetTriangles(indices,0,true);
                mesh.UploadMeshData(true);
                return mesh;
            }
        }

        Transform eye;
        Shader finish;
        byte[] source;
        readonly long[] offsets=new long[20];
        readonly List<Display> items=new List<Display>(11);
        Task<Geometry[]> pending;
        Display building;
        int remaining;

        static MeshRenderer NewPart(Transform parent,string label){
            var go=new GameObject(label){layer=parent.gameObject.layer};
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>();
            var r=go.AddComponent<MeshRenderer>();
            r.enabled=false;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return r;
        }
        public void Setup(R147Catalogue book,Transform eye){
            this.eye=eye;
            finish=Resources.Load<Shader>("R147Finish");
            var asset=Resources.Load<TextAsset>("R12Cabins");
            if(!asset||!finish){enabled=false;return;}
            source=asset.bytes;
            Resources.UnloadAsset(asset);
            using(var b=new BinaryReader(new MemoryStream(source,false))){
                if(b.ReadInt32()!=0x33424143||b.ReadInt32()!=20)throw new InvalidDataException("R150 CAB3 header");
                for(int j=0;j<20;j++){
                    b.BaseStream.Position+=180;
                    offsets[j]=b.BaseStream.Position;
                    for(int k=0;k<2;k++){
                        int n=b.ReadInt32(),c=b.ReadInt32();
                        if(n<0||n>65535||c<0||c>400000||c%3!=0)throw new InvalidDataException("R150 CAB3 counts");
                        b.BaseStream.Position+=18L*n+2L*c;
                    }
                }
                if(b.BaseStream.Position!=source.Length)throw new InvalidDataException("R150 CAB3 length");
            }
            for(int i=0;i<book.cars.Length&&i<fits.Length;i++){
                var fit=fits[i];if(fit==null)continue;
                var body=book.cars[i].root.GetChild(0);
                var car=new Display{body=body,fit=fit,slot=i};
                string wheel=i==0?"Fer_SteerWheel":i==10?"G34_SteerWheel":i==11?"GMS_4x4_Steering_Wheel":"Steering_Wheel";
                foreach(var r in body.GetComponentsInChildren<MeshRenderer>()){
                    string name=r.name;
                    if(name==wheel)car.pivot=r.transform;
                    if(i!=0&&!r.forceRenderingOff&&(name==wheel||name.StartsWith("ThumbKeys")||name.StartsWith("CenterMark")))
                        car.retire.Add(r);
                    if(name.EndsWith("_Cabin"))car.dash=r.GetComponent<MeshFilter>();
                    if(name=="Body")
                        car.shell=r.GetComponent<MeshFilter>();
                }
                if(!car.pivot){Debug.LogWarning("R150 missing "+wheel+" on "+book.cars[i].prefab);continue;}
                car.parts[0]=NewPart(body,"R150 cabin");
                // R148Door can find and reparent this renderer even before upload.
                car.parts[1]=NewPart(body,"R150 door trim");
                bool rigid=i>0&&i<9;
                var rim=NewPart(rigid?body:car.pivot,"R150 steering");
                if(rigid)rim.transform.SetPositionAndRotation(car.pivot.position-body.up*fit.drop,car.pivot.rotation);
                car.parts[2]=rim;
                items.Add(car);remaining++;
            }
        }
        // Worker thread handles plain arrays only. The split is by vertex span,
        // so a switch, seam or pull never straddles the hinge.
        static Geometry[] Decode(byte[] data,long offset,Fit fit){
            var pieces=new Geometry[3];
            using(var b=new BinaryReader(new MemoryStream(data,false))){
                b.BaseStream.Position=offset;
                for(int part=0;part<2;part++){
                    bool rim=part==1;
                    int n=b.ReadInt32(),c=b.ReadInt32();
                    if(n<1||c<3||(!rim&&n!=fit.count))throw new InvalidDataException("R150 incompatible CAB3");
                    int upper=fit.hi-fit.lo,doors=upper+fit.end-fit.lower;
                    var main=pieces[rim?2:0]=new Geometry(rim?n:n-doors);
                    var moving=rim?null:(pieces[1]=new Geometry(doors));
                    var remap=new ushort[n];
                    int f=0,d=0;
                    for(int j=0;j<n;j++){
                        bool card=!rim&&j>=fit.lo&&j<fit.hi;
                        bool guard=!rim&&j>=fit.lower&&j<fit.end;
                        bool hinge=card||guard;
                        var dst=hinge?moving:main;
                        int k=hinge?d++:f++;
                        remap[j]=(ushort)k;
                        var p=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                        // Seat the inner face on the padded return built by R148Door.
                        if(hinge)p.x+=card?fit.upperShift:fit.lowerShift;
                        dst.pos[k]=p;
                        dst.norm[k]=new Vector3(b.ReadSByte(),b.ReadSByte(),b.ReadSByte())*(1f/127f);
                        // CAB3 moving contacts use dedicated race slots. Reuse the
                        // gallery thread, bright metal, rubber, perforated hide,
                        // satin alloy, recessed black and white-metal finishes.
                        int m=b.ReadByte();
                        int gallery=m==20?7:m==21?3:m==22?13:m==23?15:m==24?4:m==25?5:m==26?14:m;
                        dst.uv[k]=new Vector2(gallery+(rim&&m==1?R12Coach.RimOffset(fit.id,j):0),b.ReadByte()/256f);
                        b.ReadByte();
                    }
                    for(int j=0;j<c;j+=3){
                        int a=b.ReadUInt16(),x=b.ReadUInt16(),y=b.ReadUInt16();
                        bool hinge=!rim&&((a>=fit.lo&&a<fit.hi)||(a>=fit.lower&&a<fit.end));
                        var indices=(hinge?moving:main).indices;
                        indices.Add(remap[a]);indices.Add(remap[x]);indices.Add(remap[y]);
                    }
                }
            }
            return pieces;
        }
        // Half-open ranges of whole triangles in the measured donor submeshes.
        // Check the layout before editing. A different import keeps its originals.
        static void Retire(Display car,MeshFilter filter,int count,params int[][] cuts){
            if(!filter)return;
            var src=filter.sharedMesh;
            if(!src||!src.isReadable||src.vertexCount!=count)return;
            foreach(var cut in cuts)
                if(cut[0]>=src.subMeshCount||src.GetIndexCount(cut[0])!=cut[1]*3)return;
            var copy=Instantiate(src);
            foreach(var cut in cuts){
                int slot=cut[0];
                var indices=new List<int>(cut[1]*3);
                src.GetTriangles(indices,slot,false);
                for(int k=cut.Length-2;k>=2;k-=2)indices.RemoveRange(3*cut[k],3*(cut[k+1]-cut[k]));
                copy.SetTriangles(indices,slot,false,src.GetSubMesh(slot).baseVertex);
            }
            copy.UploadMeshData(true);
            car.edits.Add((filter,src,copy));
        }
        static void RetireControls(Display car){
            if(!car.dash||!car.dash.sharedMesh)return;
            // Door switch islands (880 triangles) plus the original selector
            // and tunnel switches. The rear windows and fascia vents remain.
            switch(car.dash.sharedMesh.vertexCount){
                case 55332:
                    Retire(car,car.dash,55332,new[]{0,3080,1680,1944,1988,2816},new[]{1,7856,1968,2124,2872,5504},
                        new[]{2,5148,1440,1808,1900,3804},new[]{3,1920,928,1548},new[]{4,348,0,348},new[]{5,92,0,92});break;
                case 34596:
                    Retire(car,car.dash,34596,new[]{0,2032,264,528,748,1504},new[]{1,5004,156,312,1060,2496},
                        new[]{2,3092,368,736,828,1380},new[]{3,1104,92,184,272,640},new[]{4,300,0,300});break;
                case 48000:
                    Retire(car,car.dash,48000,new[]{0,2168,184,656,840,1104,1148,1904},new[]{1,6612,256,1664,1920,2076,2824,4260},
                        new[]{2,5368,1088,1924,3012,3380,3472,4024},new[]{3,832,0,460},new[]{4,652,0,652});break;
                case 47556:
                    Retire(car,car.dash,47556,new[]{0,1768,368,632,676,1504},new[]{1,6400,512,668,1416,4048},
                        new[]{2,5884,2176,2544,2636,4540},new[]{3,992,0,620},new[]{4,348,0,348},new[]{5,460,368,460});break;
            }
            // Only five chassis contain the old rising lever. Its shaft is
            // split over two runs of 20 faces. The boot and grip share 416.
            switch(car.fit.id){
                case 1: Retire(car,car.shell,85362,new[]{0,46141,30049,30069,40421,40441},new[]{10,1682,706,1122});break;
                case 6: Retire(car,car.shell,69309,new[]{1,39757,24169,24189,35621,35641},new[]{11,1682,706,1122});break;
                case 7:
                    // Shell 06 has 448 lamp triangles before the lever and 896 before its second run.
                    var ranges=car.shell&&car.shell.sharedMesh&&car.shell.sharedMesh.subMeshCount>1&&
                        car.shell.sharedMesh.GetIndexCount(1)==45400*3?
                        new[]{1,45400,31580,31600,41384,41404}:new[]{1,46296,32028,32048,42280,42300};
                    Retire(car,car.shell,90848,ranges,new[]{12,2538,1538,1954});break;
                case 9: Retire(car,car.shell,76588,new[]{2,42963,27115,27135,39095,39115},new[]{12,1858,882,1298});break;
                case 12:Retire(car,car.shell,77377,new[]{0,43042,27198,27218,39174,39194},new[]{11,1858,882,1298});break;
            }
        }
        void Install(Display car,Geometry[] pieces){
            int rgb=car.fit.accent;
            var tint=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            car.finish=new Material(finish){name="R150 display upholstery"};
            car.finish.SetVector("_Pack",new Vector4(.14f,.03f,0,7));
            car.finish.SetVector("_Tint",((Color)tint).linear);
            // Match warm vintage hide, technical blue-gray and dark sport interiors.
            Vector4 leather;
            switch(car.fit.id){
                case 1: leather=new Vector4(.085f,.038f,.019f,1);break;
                case 9: leather=new Vector4(.069f,.036f,.024f,1);break;
                case 3: leather=new Vector4(.042f,.056f,.072f,1);break;
                case 6: case 17: leather=new Vector4(.058f,.047f,.036f,1);break;
                case 15: leather=new Vector4(.029f,.038f,.049f,1);break;
                default: leather=new Vector4(.024f,.026f,.033f,1);break;
            }
            car.finish.SetVector("_Upholstery",leather);
            for(int j=0;j<3;j++){
                var part=car.parts[j];
                part.GetComponent<MeshFilter>().sharedMesh=pieces[j].Upload(part.name);
                part.sharedMaterial=car.finish;
            }
            RetireControls(car);
            Debug.Log("R150 display ready CAB3 "+car.fit.id);
        }
        void LateUpdate(){
            if(!eye)return;
            if(pending!=null&&pending.IsCompleted){
                var done=pending;pending=null;
                if(done.IsFaulted)Debug.LogException(done.Exception);
                else Install(building,done.Result);
                building=null;
                if(--remaining==0)source=null;
            }
            float best=8.5f*8.5f;
            Display next=null;
            foreach(var car in items){
                float d=(eye.position-car.body.position).sqrMagnitude;
                float range=R174Detail.GalleryXR?(car.close?4.9f:4.1f):(car.close?6.5f:5.5f);
                if(car.finish)car.Show(R174Detail.ExhibitLevel(car.slot)==0||d<range*range);
                else if(!car.started&&d<best){next=car;best=d;}
            }
            if(pending==null&&next!=null){
                building=next;next.started=true;
                var bytes=source;var fit=next.fit;long pos=offsets[fit.id];
                pending=Task.Run(()=>Decode(bytes,pos,fit));
            }
        }
        void OnDisable(){foreach(var car in items)car.Show(false);}
        void OnDestroy(){
            foreach(var car in items){
                foreach(var r in car.parts)if(r){
                    var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                    if(mesh)Destroy(mesh);
                    Destroy(r.gameObject);
                }
                if(car.finish)Destroy(car.finish);
                foreach(var edit in car.edits)if(edit.trimmed)Destroy(edit.trimmed);
            }
            source=null;
        }
    }
}
