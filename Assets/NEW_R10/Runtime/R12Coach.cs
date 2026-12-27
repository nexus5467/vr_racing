using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    // A common material and packed source, with just the current vehicle expanded.
    [DefaultExecutionOrder(1936)]
    public sealed class R12Coach : MonoBehaviour
    {
        static readonly int Grain = Shader.PropertyToID("_R12Grain");
        // R11Cabins order, followed by the seven heritage variants.
        static readonly int[] Accent = {
            0xd33426,0xc4834b,0xe55326,0x62c6d0,0x9574cd,0xdf9d46,0xeeb438,
            0xd54830,0x995450,0x5eb0a7,0x4e99be,0xc09063,0xd54872,0xe0602b,
            0xb3624e,0xd5c641,0x8297a4,0xe89541,0xf6be46,0xc67b4d};
        static readonly int[] Trim = {
            0x393336,0x673b25,0x393338,0x465662,0x373046,0x4b392d,0x4e4133,
            0x313d36,0x572e33,0x253836,0x28313b,0x68402c,0x42374d,0x382c2a,
            0x522b35,0x272c30,0x303a47,0x474437,0x3d3834,0x493730};
        byte[] raw;
        readonly long[] offsets = new long[20];
        readonly Mesh[] meshes = new Mesh[2];
        readonly MeshRenderer[] parts = new MeshRenderer[2];
        Material finish;
        Texture2D surface;
        bool hideReady;
        Transform rigidSource;
        XrViewDirector cameras;
        int channels;
        public int Index {get;private set;}=-1;
        public int Count => (parts[0]?1:0)+(parts[1]?1:0);
        public bool Visible => parts[0] && parts[0].enabled;

        // Called by the same vehicle identification code that selects the active instruments.
        public static bool Fit(PG.CarController car,XrViewDirector view,int index,Transform steering=null)
        {
            var fleet=R10Fleet.Instance;
            if(!fleet||!car||!view||index<0||index>=20)return false;
            var kit=fleet.GetComponent<R12Coach>();
            if(!kit)kit=fleet.gameObject.AddComponent<R12Coach>();
            if(!kit.finish&&!kit.Prepare())return false;
            kit.cameras=view;
            if(index==0)
                steering=Array.Find(car.GetComponentsInChildren<Transform>(true),p=>p.name=="Fer_SteerWheel");
            kit.Select(car.transform,steering,index);
            var motion=fleet.GetComponent<R13Cockpit>();
            if(!motion)motion=fleet.gameObject.AddComponent<R13Cockpit>();
            motion.Install(car,view,index,kit.finish,kit.channels,steering);
            var rear=fleet.GetComponent<R14Rear>();
            if(!rear)rear=fleet.gameObject.AddComponent<R14Rear>();
            rear.Fit(car.transform,view,index,kit.finish);
            var daylight=fleet.GetComponent<R144CabinLight>();
            if(!daylight)daylight=fleet.gameObject.AddComponent<R144CabinLight>();
            daylight.Attach(car.transform,view,index);
            return kit.Visible||kit.Count>0;
        }

        bool Prepare()
        {
            var geometry=Resources.Load<TextAsset>("R12Cabins");
            var grain=Resources.Load<TextAsset>("R12Grain");
            var shader=Resources.Load<Shader>("R12Finish");
            if(!geometry||!grain||!shader||!shader.isSupported)return false;
            raw=geometry.bytes;
            Resources.UnloadAsset(geometry);
            using(var r=new BinaryReader(new MemoryStream(raw,false))){
                if(r.ReadInt32()!=0x33424143||r.ReadInt32()!=20)throw new InvalidDataException("R12 header");
                for(int i=0;i<20;i++){
                    offsets[i]=r.BaseStream.Position;
                    r.BaseStream.Seek(15*12,SeekOrigin.Current);
                    for(int j=0;j<2;j++){
                        var n=r.ReadInt32();var count=r.ReadInt32();
                        if(n<0||n>65535||count<0||count>400000||count%3!=0||(n==0)!=(count==0))
                            throw new InvalidDataException("R12 part");
                        r.BaseStream.Seek(n*18+count*2,SeekOrigin.Current);
                    }
                }
                if(r.BaseStream.Position!=raw.Length)throw new InvalidDataException("R12 length");
            }
            surface=new Texture2D(512,512,TextureFormat.RGBA32,true,true){
                name="R12 leather, brushed, veneer, weave",filterMode=FilterMode.Trilinear,
                wrapMode=TextureWrapMode.Repeat,anisoLevel=2
            };
            surface.SetPixelData(grain.bytes,0);
            surface.Apply(true,true);
            Resources.UnloadAsset(grain);
            Shader.SetGlobalTexture(Grain,surface);
            R14CabinSurface.Bind();
            if(!hideReady)hideReady=R14CabinSurface.AcquireHide();
            finish=new Material(shader){name="R12 Interior"};
            Debug.Log("R12 ready 20 cockpit sets");
            return true;
        }
        static Color Tint(int hex) => new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);

        // CAB3 grip consists of 256 closed rings with 32 cross-section
        // samples. Pack a continuous distance from the inner seam in the
        // unused fraction of the material code. R13 channel and AO stay intact.
        static readonly int[] RimStart={0,1678,-1,1312,1416,-1,1312,1416,-1,1678,1416,-1,1416,0,-1,0,-1,0};
        internal static float RimOffset(int id,int vertex){
            if((uint)id>=(uint)RimStart.Length||RimStart[id]<0)return 0;
            int row=vertex-RimStart[id];
            if((uint)row>=8192u)return 0;
            int gap=Math.Abs((row&31)-22);
            return (.40625f-.03125f*Math.Min(12,Math.Min(gap,32-gap)));
        }

        void Select(Transform body,Transform steering,int id)
        {
            Clear();
            Index=id;channels=0;
            finish.SetColor("_Accent",Tint(Accent[id]));
            finish.SetColor("_Trim",Tint(Trim[id]));
            using(var r=new BinaryReader(new MemoryStream(raw,false))){
                r.BaseStream.Position=offsets[id];
                var pivots=new Vector4[15];
                for(int j=0;j<15;j++)pivots[j]=new Vector4(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),0);
                if(id==4||id==10){
                    pivots[6]=new Vector4(-.068f,.007f,.052f,0);
                    pivots[7]=new Vector4(.068f,.007f,.052f,0);
                }
                finish.SetVectorArray("_R13Pivots",pivots);
                for(int k=0;k<2;k++){
                    int n=r.ReadInt32();int count=r.ReadInt32();
                    if(n==0)continue;
                    Transform parent=k==0?body:steering;
                    if(!parent){Debug.LogWarning("R12 moving part has no steering pivot");continue;}
                    var p=new Vector3[n];var normals=new Vector3[n];var uv=new Vector2[n];
                    for(int j=0;j<n;j++){
                        p[j]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                        normals[j]=new Vector3(r.ReadSByte(),r.ReadSByte(),r.ReadSByte())*(1f/127f);
                        int slot=r.ReadByte();float ao=r.ReadByte()/256f;int channel=r.ReadByte();
                        if(channel>0&&channel<15)channels|=1<<channel;
                        uv[j]=new Vector2(slot+(k==1?32:0)+(k==1&&slot==1?RimOffset(id,j):0),channel+ao);
                    }
                    var triangles=new int[count];
                    for(int j=0;j<count;j++)triangles[j]=r.ReadUInt16();
                    if(k==0&&(id==0||id==13||id==15))
                        TunnelReturn(id,ref p,ref normals,ref uv,ref triangles);
                    if(k==1&&(id==4||id==10)&&(channels&192)==192)
                        PaddleArms(ref p,ref normals,ref uv,ref triangles);
                    var mesh=new Mesh{name=k==0?"R12 cabin":"R12 steering",vertices=p,normals=normals,uv=uv,triangles=triangles};
                    meshes[k]=mesh;
                    var box=mesh.bounds;box.Expand(.19f);mesh.bounds=box;mesh.UploadMeshData(true);
                    var part=new GameObject(mesh.name){layer=body.gameObject.layer};
                    // The sports car donor hierarchy contains non-uniform scale.
                    // Inherit only the steering shaft pose, never its shear.
                    if(k==1 && id>0 && id<=12){
                        rigidSource=parent;
                        part.transform.SetParent(body,false);
                    }else{
                        part.transform.SetParent(parent,false);
                    }
                    part.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var mr=part.AddComponent<MeshRenderer>();parts[k]=mr;
                    mr.sharedMaterial=finish;mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;
                    mr.lightProbeUsage=LightProbeUsage.Off;mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
                }
            }
            Debug.Log($"R178 cabin id={id} controls={channels} wheel={(meshes[1]?meshes[1].vertexCount:0)}");
            BindWheel(steering,id);
            LateUpdate();
        }
        // A rolled textile return for the exposed sides of the transmission
        // tunnel. Chassis space, existing static batch, no input channel.
        static void TunnelReturn(int id,ref Vector3[] p,ref Vector3[] normals,ref Vector2[] uv,ref int[] tris){
            bool left=id==0;
            float sign=left?-1f:1f, rail=left?.164f:id==13?.193f:.271f;
            float baseY=left?.194f:.235f;
            float back=left?-.121f:.167f,front=left?.543f:.817f;
            const int cols=8, rows=7;
            int first=p.Length,k=tris.Length;
            Array.Resize(ref p,first+cols*rows);
            Array.Resize(ref normals,p.Length);
            Array.Resize(ref uv,p.Length);
            Array.Resize(ref tris,k+6*(cols-1)*(rows-1));
            for(int col=0;col<cols;col++){
                float u=col/(cols-1f);
                float depth=Mathf.Lerp(back,front,u);
                float top=baseY+.171f+.139f*u*u+.048f*u;
                float x=rail-.016f*(1-u)*(1-u);
                for(int row=0;row<rows;row++){
                    int j=first+col*rows+row;
                    float y=row==0?baseY:row==1?baseY+.015f:row==2?baseY+.033f:
                            row==3?top-.035f:row==4?top-.012f:row==5?top:top+.006f;
                    float shift=row==0?.019f:row==1?.005f:row==2?0:
                                row==3?-.006f:row==4?-.012f:row==5?-.024f:-.103f;
                    float slope=row==0?1.4f:row==1?.46f:row==2?.075f:
                                row==3?.14f:row==4?.59f:row==5?1.8f:12f;
                    p[j]=new Vector3(sign*(x+shift),y,depth);
                    normals[j]=new Vector3(sign,slope,-(.04f+.38f*u)*slope).normalized;
                    uv[j]=new Vector2(19,row==0?.81f:row==1?.66f:row==6?.63f:.27f);
                    if(row==0||col==0)continue;
                    int a=j-rows-1,b=left?j-1:j-rows,c=left?j-rows:j-1;
                    tris[k++]=a;tris[k++]=b;tris[k++]=c;
                    tris[k++]=b;tris[k++]=j;tris[k++]=c;
                }
            }
        }
        // The two rotating paddles used to pivot through the middle of their
        // faces. Pivot the new short arms behind the spoke instead, keeping
        // both tips and their hinge bosses in the existing steering draw call.
        static void PaddleArms(ref Vector3[] p,ref Vector3[] n,ref Vector2[] uv,ref int[] tris){
            int start=p.Length,next=tris.Length;
            const int sides=8;
            Array.Resize(ref p,start+6*2*sides);Array.Resize(ref n,p.Length);
            Array.Resize(ref uv,p.Length);Array.Resize(ref tris,next+6*sides*6);
            var positions=p;var normals=n;var coords=uv;var indices=tris;
            void Rod(Vector3 a,Vector3 b,float radius,int finishId,int channel){
                Vector3 axis=(b-a).normalized;
                var x=Vector3.Cross(axis,Mathf.Abs(axis.y)>.8f?Vector3.forward:Vector3.up).normalized;
                var y=Vector3.Cross(axis,x);
                for(int j=0;j<sides;j++){
                    float t=j*(Mathf.PI*2/sides);
                    var normal=x*Mathf.Cos(t)+y*Mathf.Sin(t);
                    int m=start+j,k=start+(j+1)%sides;
                    positions[m]=a+radius*normal;positions[m+sides]=b+radius*normal;
                    normals[m]=normals[m+sides]=normal;
                    coords[m]=coords[m+sides]=new Vector2(finishId+32,channel+.83f);
                    indices[next++]=m;indices[next++]=k;indices[next++]=m+sides;
                    indices[next++]=m+sides;indices[next++]=k;indices[next++]=k+sides;
                }
                start+=2*sides;
            }
            for(int side=-1;side<=1;side+=2){
                var pin=new Vector3(side*.068f,.007f,.052f);
                Rod(new Vector3(side*.068f,.007f,-.006f),pin,.009f,4,0);
                Rod(pin-Vector3.up*.013f,pin+Vector3.up*.013f,.008f,3,0);
                Rod(pin,new Vector3(side*.107f,.007f,.049f),.006f,4,side<0?6:7);
            }
        }
        // The original 812 switch pods, centre cap and progressive LEDs stay on
        // their moving column. Only its grip and the supplementary sleeve retire.
        Renderer stockGrip;
        bool previous;
        MeshFilter column;
        Mesh stock,hub;
        MeshFilter laceFilter;
        Mesh oldLace,lightBar;
        void PreserveLegends(Transform steering){
            var mf=Array.Find(steering.GetComponentsInChildren<MeshFilter>(true),part=>part.name=="Wheel_Lacing");
            if(!mf||!mf.sharedMesh||!mf.sharedMesh.isReadable||mf.sharedMesh.subMeshCount!=6)return;
            laceFilter=mf;oldLace=mf.sharedMesh;lightBar=KeepLegends(oldLace);
        }
        internal static Mesh KeepLegends(Mesh oldLace){
            var lightBar=Instantiate(oldLace);
            var v=oldLace.vertices;int trimmed=0;
            // The R06 detail mesh is in mm. Keep the hub, letters and tachometer strip.
            foreach(int slot in new[]{0,1,5}){
                var original=oldLace.GetTriangles(slot);
                var kept=new System.Collections.Generic.List<int>(original.Length);
                for(int j=0;j<original.Length;j+=3){
                    Vector3 p=(v[original[j]]+v[original[j+1]]+v[original[j+2]])/3;
                    if(Mathf.Abs(p.x)>85f && p.x*p.x+p.y*p.y>139f*139f){trimmed++;continue;}
                    kept.Add(original[j]);kept.Add(original[j+1]);kept.Add(original[j+2]);
                }
                lightBar.SetTriangles(kept,slot,false);
            }
            lightBar.UploadMeshData(true);
            Debug.Log("R14 retained labels and LEDs, retired stitching triangles="+trimmed);
            return lightBar;
        }
        void BindWheel(Transform pivot,int id)
        {
            if(!pivot || !parts[1] || id==18)return;
            stockGrip=id==0?Array.Find(pivot.GetComponentsInChildren<Renderer>(true),r=>r.name=="Wheel_Rim"):pivot.GetComponent<Renderer>();
            if(stockGrip)previous=stockGrip.forceRenderingOff;
            if(id==0 && pivot.TryGetComponent(out MeshFilter f)){
                var m=f.sharedMesh;
                if(m && m.isReadable && m.subMeshCount>1 && m.GetIndexCount(1)==2304){
                    PreserveLegends(pivot);
                    column=f;stock=m;hub=Instantiate(stock);
                    hub.SetTriangles(Array.Empty<int>(),1,false);
                    hub.UploadMeshData(true);
                }
            }
            Debug.Log($"R14 steering {id} pivot={pivot.name} oldGrip={(bool)stockGrip} splitHub={(bool)hub}");
        }
        void LateUpdate()
        {
            bool inside=cameras&&(cameras.DesktopCockpit||cameras.XrActive);
            if(rigidSource && parts[1] && inside)
                parts[1].transform.SetPositionAndRotation(rigidSource.position,rigidSource.rotation);
            if(stockGrip)stockGrip.forceRenderingOff=inside||previous;
            if(laceFilter && lightBar && laceFilter.sharedMesh!=(inside?lightBar:oldLace))laceFilter.sharedMesh=inside?lightBar:oldLace;
            if(column && hub && column.sharedMesh!=(inside?hub:stock))column.sharedMesh=inside?hub:stock;
            foreach(var r in parts)if(r&&r.enabled!=inside)r.enabled=inside;
        }
        void Clear()
        {
            if(stockGrip)stockGrip.forceRenderingOff=previous;
            if(column && stock)column.sharedMesh=stock;
            if(laceFilter && oldLace)laceFilter.sharedMesh=oldLace;
            if(lightBar)Destroy(lightBar);
            laceFilter=null;oldLace=lightBar=null;
            if(hub)Destroy(hub);
            rigidSource=null;stockGrip=null;column=null;stock=hub=null;
            for(int i=0;i<parts.Length;i++){
                if(parts[i]){parts[i].enabled=false;Destroy(parts[i].gameObject);}
                if(meshes[i])Destroy(meshes[i]);
                parts[i]=null;meshes[i]=null;
            }
        }
        void OnDestroy()
        {
            Clear();
            if(hideReady)R14CabinSurface.ReleaseHide();
            if(surface){Shader.SetGlobalTexture(Grain,null);Destroy(surface);}
            if(finish)Destroy(finish);
        }
    }
}
