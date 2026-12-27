using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // NEW R14.37. Light, closed-door exhibit silhouettes in stand coordinates.
    // They exist only in the desktop environment capture, never on the main view.
    internal sealed class R177Parked
    {
        static readonly int Observer=Shader.PropertyToID("_R176Observer");
        static readonly int Face=Shader.PropertyToID("_R176Face");
        static readonly int Pigment=Shader.PropertyToID("_R177Colour");
        readonly Mesh[] kit=new Mesh[12];
        MaterialPropertyBlock block;
        Material surface;
        R147Hall room;
        R147Showroom hall;
        public int Revision=>room?room.DyeRevisions:0;
        public int Draws{get;private set;}
        public int Seen{get;private set;}
        public int LastMask{get;private set;}
        int mask;
        public bool Prepare(R147Showroom h,R147Hall r){
            hall=h;room=r;
            var shader=Resources.Load<Shader>("R177Parked");
            if(!shader||!shader.isSupported)return false;
            var data=Resources.Load<TextAsset>("R177ParkedData");
            if(!data)return false;
            try{
                using(var b=new BinaryReader(new MemoryStream(data.bytes,false))){
                    if(b.ReadInt32()!=0x37373152)throw new InvalidDataException();
                    int faces=0;
                    for(int i=0;i<kit.Length;i++){
                        int nv=b.ReadInt32(),ni=b.ReadInt32();
                        if(nv<128||nv>4096||ni<=0||ni>15000||ni%3!=0)throw new InvalidDataException();
                        var p=new Vector3[nv];var n=new Vector3[nv];var uv=new Vector2[nv];
                        for(int j=0;j<nv;j++){
                            p[j]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                            n[j]=new Vector3(b.ReadSByte(),b.ReadSByte(),b.ReadSByte())*(1f/127);
                            uv[j]=new Vector2(b.ReadByte(),i);
                        }
                        var t=new int[ni];
                        for(int j=0;j<ni;j++){t[j]=b.ReadUInt16();if(t[j]>=nv)throw new InvalidDataException();}
                        var m=kit[i]=new Mesh{name="R177 survey "+i};
                        m.vertices=p;m.normals=n;m.uv=uv;m.triangles=t;
                        m.UploadMeshData(true);faces+=ni/3;
                    }
                    if(b.BaseStream.Position!=b.BaseStream.Length)throw new InvalidDataException();
                    Debug.Log("R177 parked ready=12 faces="+faces+" bytes="+b.BaseStream.Length);
                }
                // Create the native block only on the main thread when desktop capture is active.
                block=new MaterialPropertyBlock();
                surface=new Material(shader){hideFlags=HideFlags.DontSave};
                return true;
            }catch(Exception e){
                Debug.LogWarning("R177 survey geometry fallback "+e.Message);
                Release();return false;
            }finally{Resources.UnloadAsset(data);}
        }
        // Conservative padded cone for the six overlapping faces. Keep side seam
        // coverage, including the overhangs of the saloon and pickup.
        public void Submit(CommandBuffer cmd,int station,Vector3 eye,int face){
            if(!surface)return;
            if(face==0)mask=0;
            int axis=face>>1;
            float direction=(face&1)==0?1:-1;
            for(int i=0;i<12;i++){
                if(i==station)continue;
                var root=hall.Book.cars[i].root;
                if(!root||!root.gameObject.activeInHierarchy)continue;
                Vector3 d=root.position+Vector3.up*.72f-eye;
                float axial=direction*d[axis];
                float width=Mathf.Max(Mathf.Abs(d[(axis+1)%3]),Mathf.Abs(d[(axis+2)%3]));
                if(axial<-.16f||width>1.15f*axial+4.35f)continue;
                Vector4 paint=room.DisplayTint(i);
                paint.w=hall.Arrival.Brightness(i);
                block.SetVector(Observer,new Vector4(eye.x,eye.y,eye.z,station));
                block.SetFloat(Face,face);block.SetVector(Pigment,paint);
                cmd.DrawMesh(kit[i],root.localToWorldMatrix,surface,0,0,block);
                mask|=1<<i;Draws++;
            }
            if(face==5){LastMask=mask;Seen|=mask;}
        }
        public void Release(){
            for(int i=0;i<kit.Length;i++)if(kit[i])UnityEngine.Object.Destroy(kit[i]);
            if(surface)UnityEngine.Object.Destroy(surface);
            surface=null;block=null;hall=null;room=null;
        }
    }
}
