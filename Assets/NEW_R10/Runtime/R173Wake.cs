using UnityEngine;
using UnityEngine.Rendering;
using System.Runtime.InteropServices;

namespace VRRacing.Desktop
{
    // NEW R14.33. One transient XZ field for all 32 contacts, cameras and eyes.
    // Only the changed parts of the ribbon ring are uploaded. No scene renderer.
    internal static class R173Wake
    {
        const int Limit=768;
        const float Reach=.56f,Life=.72f;
        static readonly int Frame=Shader.PropertyToID("_R173Wake");
        static readonly int Image=Shader.PropertyToID("_R173WakeAtlas");
        const MeshUpdateFlags Flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 p;
            public Vector4 edge,flow;
            public Vertex(Contact c,float side){
                p=c.p+c.axis*(side*Reach);
                edge=new Vector4(side*Reach,c.stamp,c.half,c.energy);
                flow=new Vector4(c.axis.x,c.axis.z,0,0);
            }
        }
        struct Contact
        {
            public Vector3 p,axis;
            public float half,stamp,energy;
            public int seen;
        }
        static readonly Contact[] patch=new Contact[32];
        static readonly Vertex[] data=new Vertex[4*Limit];
        static readonly float[] expiry=new float[Limit];
        static RenderTexture target;
        static Mesh strips;
        static Material mat;
        static CommandBuffer command;
        static int count,head,changed,step,last=-1;
        static bool reduced;
        static Vector3 centre, previousOrigin;
        static float fieldTime=-1;
        static int sampleFrame=-1;
        internal static int Reuses {get;private set;}
        internal static int Frames{get;private set;}
        internal static int Writers{get;private set;}
        internal static int Live=>count;
        internal static Texture Field=>count>0?target:null;

        internal static void Bind(){
            if(mat)return;
            fieldTime=-1;sampleFrame=-1;Reuses=0;
            var shader=Resources.Load<Shader>("R173Wake");
            if(!shader||!shader.isSupported)return;
            mat=new Material(shader){name="R173 displaced surface film"};
            strips=new Mesh{name="R173 tyre history"};
            strips.MarkDynamic();
            strips.SetVertexBufferParams(data.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,4));
            int[] indices=new int[6*Limit];
            for(int j=0;j<Limit;j++){
                int k=j*4,b=j*6;
                indices[b]=k;indices[b+1]=indices[b+3]=k+1;
                indices[b+2]=indices[b+5]=k+3;indices[b+4]=k+2;
            }
            strips.SetVertexBufferData(data,0,0,data.Length,0,Flags);
            strips.SetTriangles(indices,0,false);
            command=new CommandBuffer{name="R173 tyre displacement"};
        }
        internal static void Clear(){
            Shader.SetGlobalVector(Frame,Vector4.zero);
            if(count+changed!=0){
                System.Array.Clear(data,0,data.Length);
                if(strips)strips.SetVertexBufferData(data,0,0,data.Length,0,Flags);
            }
            count=changed=head=step=Writers=0;
            System.Array.Clear(patch,0,patch.Length);
            last=-1;
        }
        internal static void Dispose(){
            Clear();Frames=0;
            Shader.SetGlobalTexture(Image,null);
            if(command!=null){command.Release();command=null;}
            if(target){target.Release();Object.Destroy(target);target=null;}
            if(strips){Object.Destroy(strips);strips=null;}
            if(mat){Object.Destroy(mat);mat=null;}
        }
        internal static void Begin(Transform car,bool eco){
            ++step;reduced=eco;
            centre=car.position+car.forward*(eco?3:6);
        }
        internal static void Track(int index,Vector3 pos,float width,float speed,float flow,float slip,float now){
            if(!mat||flow<.014f||speed<1.5f||Mathf.Abs(pos.y-centre.y)>3.8f)return;
            float dx=pos.x-centre.x,dz=pos.z-centre.z;
            float limit=reduced?11:18;
            if(Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dz))>limit)return;
            ref Contact a=ref patch[index];
            float energy=Mathf.Clamp01(flow*1.14f+.15f*slip);
            float half=Mathf.Clamp(width*.52f,.095f,.158f);
            Vector3 move=pos-a.p;
            float sq=move.x*move.x+move.z*move.z,dt=now-a.stamp;
            float jump=.68f+speed*dt*1.75f;
            // Resets, skipped frames, dropped or airborne wheels must not
            // connect two unrelated contact patches across the road.
            if(a.seen==0||a.seen!=step-1||dt>.22f||dt<0||sq>36||
                Mathf.Abs(move.y)>.35f+.03f*sq||sq>jump*jump){
                a=new Contact{p=pos,stamp=now,energy=energy,seen=step,half=half};
                return;
            }
            a.seen=step;
            if(sq<(reduced?.64f:index<4?.1225f:.3025f))return;
            Vector3 axis=new Vector3(move.z,0,-move.x)/Mathf.Sqrt(sq);
            float dot=Vector3.Dot(axis,a.axis);
            if(dot<0)axis=-axis;
            if(Mathf.Abs(dot)<.56f)a.axis=axis;
            var b=new Contact{p=pos,stamp=now,energy=energy,seen=step,axis=axis,half=half};
            int k=head*4;
            data[k]=new Vertex(a,-1);
            data[k+1]=new Vertex(a,1);
            data[k+2]=new Vertex(b,1);
            data[k+3]=new Vertex(b,-1);
            expiry[head]=now+Life;
            head=(head+1)%Limit;
            if(count<Limit)++count;
            if(changed<Limit)++changed;
            Writers|=1<<index;
            a=b;
        }
        internal static void Draw(ScriptableRenderContext context,bool eco,bool ultra){
            if(last==Time.frameCount)return;
            last=Time.frameCount;
            float now=Time.time;
            while(count>0&&expiry[(head-count+Limit)%Limit]<=now)--count;
            if(!mat||count==0){fieldTime=-1;Shader.SetGlobalVector(Frame,Vector4.zero);return;}
            int res=eco?192:ultra?512:384;
            // A world-space wake can survive a single refresh at low speed.
            // Leave the original transform and timestamp bound together.
            if(!eco&&fieldTime>=0 && sampleFrame==Time.frameCount-1 &&
               now>=fieldTime && now-fieldTime<.016f &&
               R171Event.City>.5f && R164Course.PlayerStage==0 && !R164Course.Relocated &&
               target&&target.width==res&&target.IsCreated()&&changed<Limit/8 &&
               (centre-previousOrigin).sqrMagnitude<.0361f){
                Reuses++;
                return;
            }
            if(!target||target.width!=res){
                if(target){target.Release();Object.Destroy(target);}
                target=new RenderTexture(res,res,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){
                    name="R173 drainage and wakes",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
                };
            }
            if(!target.IsCreated()&&!target.Create()){Shader.SetGlobalVector(Frame,Vector4.zero);return;}
            if(changed>0){
                int start=(head-changed+Limit)%Limit,n=Mathf.Min(changed,Limit-start);
                strips.SetVertexBufferData(data,start*4,start*4,n*4,0,Flags);
                if(n<changed)strips.SetVertexBufferData(data,0,0,(changed-n)*4,0,Flags);
                changed=0;
            }
            // Snap to the world texel grid to avoid swimming at speed.
            float size=eco?20:32,scale=res/size;
            var origin=new Vector4(Mathf.Round(centre.x*scale)/scale,Mathf.Round(centre.z*scale)/scale,1/size,now);
            command.Clear();
            command.SetRenderTarget(target);
            command.ClearRenderTarget(false,true,Color.clear);
            command.SetGlobalVector(Frame,origin);
            command.DrawMesh(strips,Matrix4x4.identity,mat,0,0);
            command.SetGlobalTexture(Image,target);
            context.ExecuteCommandBuffer(command);
            previousOrigin=centre;fieldTime=now;sampleFrame=Time.frameCount;
            ++Frames;
        }
    }
}
