using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.27. Two impact sites per competitor, keyed by the existing
    // shader race id (_Entry.z). Never mutate a shared mesh or a collider.
    internal sealed class R167BodyDamage
    {
        public const int Player=7;
        const int Capacity=16;
        struct Site
        {
            public Transform root;
            public Vector3 centre,outward,lamp;
            public float depth,width,height,fracture;
            public int mask;
        }
        readonly Site[] sites=new Site[Capacity];
        readonly Vector4[] centre=new Vector4[Capacity],face=new Vector4[Capacity],
            tangent=new Vector4[Capacity],lamp=new Vector4[Capacity];
        static readonly int Count=Shader.PropertyToID("_R167Enabled");
        static readonly int Centre=Shader.PropertyToID("_R167Centre");
        static readonly int Face=Shader.PropertyToID("_R167Face");
        static readonly int Tangent=Shader.PropertyToID("_R167Tangent");
        static readonly int Lamp=Shader.PropertyToID("_R167Lamp");
        public int Dents{get;private set;}
        public int Bumpers{get;private set;}
        public int Lenses{get;private set;}
        public int PlayerDents{get;private set;}
        public int Active{get;private set;}
        public int PlayerMask=>sites[14].mask|sites[15].mask;
        public float PeakMm{get;private set;}

        public static void Silence()=>Shader.SetGlobalFloat(Count,0);
        public void ResetPlayer(){sites[14]=sites[15]=default;}

        // AI optics measured in the road-relative chassis space, including
        // the 812 lift. The player's optics are obtained from the actual kit.
        static Vector3 Optic(int slot,bool front)
        {
            switch(slot){
                case 1:return front?new Vector3(.63f,.70f,2.33f):new Vector3(.43f,.83f,-2.42f);
                case 5:return front?new Vector3(.69f,.67f,1.94f):new Vector3(.73f,.87f,-1.99f);
                case 9:return front?new Vector3(.61f,.51f,2.03f):new Vector3(.47f,.74f,-2.02f);
                case 10:return front?new Vector3(.56f,.66f,2.10f):new Vector3(.60f,.86f,-2.19f);
                default:return front?new Vector3(.73f,.71f,1.89f):new Vector3(.63f,.89f,-2.16f);
            }
        }

        public void Hit(int id,Transform root,Vector3 hit,Vector3 normal,float energy,int kind,WheelCollider[] wheels)
        {
            if((uint)id>Player||!root||kind==0||energy<.14f)return;
            bool player=id==Player,bumper=kind==2;
            var local=root.InverseTransformPoint(hit);
            var dir=root.InverseTransformDirection(normal);
            float side=local.x>=0?1:-1,sign=dir.z>=0?1:-1;
            Vector3 outward=bumper?Vector3.forward*sign:Vector3.right*Mathf.Sign(dir.x);
            // Extents are expressed in chassis metres. Convert world input
            // once, keeping the displacement cap in metres at every scale.
            var scale=root.lossyScale;
            Vector3 metres=new Vector3(Mathf.Max(.001f,Mathf.Abs(scale.x)),
                Mathf.Max(.001f,Mathf.Abs(scale.y)),Mathf.Max(.001f,Mathf.Abs(scale.z)));
            local=Vector3.Scale(local,metres);
            float half=.99f,length=2.26f,floor=0;
            Vector3 lens;
            if(player){
                if(wheels!=null&&wheels.Length>0&&wheels[0]){
                    var w=wheels[0];
                    floor=root.InverseTransformPoint(w.transform.TransformPoint(w.center)).y*metres.y-w.radius-.06f;
                }
                var kit=root.GetComponent<R153Lamps>();
                var light=kit?(sign>0?kit.Front:kit.Tail):null;
                if(light){
                    var box=light.localBounds;
                    lens=Vector3.Scale(box.center,metres);
                    lens.x=.80f*box.extents.x*metres.x;
                    length=(Mathf.Abs(box.center.z)+box.extents.z)*metres.z+.08f;
                    half=kit.Model==9?.91f:kit.Model==0?1.065f:.99f;
                }else lens=Optic(0,sign>0)+Vector3.up*floor;
            }else{
                var model=root.GetComponent<R163Models>();
                if(!model)return;
                half=model.HalfWidth;length=model.HalfLength;
                lens=Optic(model.Slot,sign>0);
            }
            lens.x*=side;
            local.y=floor+Mathf.Clamp(local.y-floor,.49f,.69f);
            if(bumper){
                local.x=Mathf.Clamp(local.x,-half*.82f,half*.82f);
                local.z=sign*(length-.083f-.11f*Mathf.Abs(local.x));
            }else{
                local.x=outward.x*(half-.087f);
                local.z=Mathf.Clamp(local.z,-1.48f,1.48f);
            }
            var next=new Site{root=root,outward=outward,
                centre=new Vector3(local.x/metres.x,local.y/metres.y,local.z/metres.z),
                depth=(bumper?.016f:.009f)+energy*(bumper?.058f:.042f),
                width=(bumper?.69f:.53f)+.36f*energy,height=.32f+.19f*energy};
            // A straight hit on the grille alone should not black out both lamps.
            if(bumper&&energy>=.32f&&Mathf.Abs(local.x-lens.x)<.30f+.41f*energy){
                next.mask=(sign>0?1:4)*(side<0?1:2);
                next.lamp=new Vector3(lens.x/metres.x,lens.y/metres.y,lens.z/metres.z);
                next.fracture=.42f+.58f*energy;
                Lenses++;
            }
            int first=id*2;
            Site newest=sites[first],older=sites[first+1];
            if(newest.root!=root)newest=older=default;
            // Repeated contact deepens one crease instead of stacking offsets.
            bool combine=Close(newest,next,metres);
            Site same=combine?newest:older;
            if(combine||Close(older,next,metres)){
                next.depth=Mathf.Min(bumper?.078f:.055f,Mathf.Max(next.depth,same.depth)+.003f);
                if(same.fracture>next.fracture){
                    next.fracture=same.fracture;next.lamp=same.lamp;next.mask=same.mask;
                }
            }
            sites[first+1]=combine?older:newest;
            sites[first]=next;
            PeakMm=Mathf.Max(PeakMm,next.depth*1000);
            Dents++;if(bumper)Bumpers++;if(player)PlayerDents++;
        }

        static bool Close(Site a,Site b,Vector3 scale)=>a.root==b.root&&a.outward==b.outward&&
            Vector3.Scale(a.centre-b.centre,scale).sqrMagnitude<.32f;

        public bool TryDent(Transform root,out Vector3 at,out Vector3 outer,out float mm)
        {
            if(root)for(int i=0;i<Capacity;i+=2)if(sites[i].root==root){
                at=root.TransformPoint(sites[i].centre);
                outer=root.TransformDirection(sites[i].outward);
                mm=sites[i].depth*1000;
                return true;
            }
            at=outer=Vector3.zero;mm=0;return false;
        }

        public void Draw(Transform viewer)
        {
            if(Dents==0)return;
            Active=0;
            Vector3 eye=viewer?viewer.position:Vector3.zero;
            for(int i=0;i<Capacity;i++){
                centre[i]=lamp[i]=Vector4.zero;
                Site s=sites[i];
                if(!viewer||!s.root||!s.root.gameObject.activeInHierarchy)continue;
                Vector3 p=s.root.TransformPoint(s.centre);
                // No per-eye distance test. Preserve damage while culled.
                float fade=Mathf.Clamp01((3025f-(p-eye).sqrMagnitude)/1425f);
                if(fade<=0)continue;
                var n=s.root.TransformDirection(s.outward);
                var t=Vector3.Cross(s.root.up,n);
                centre[i]=new Vector4(p.x,p.y,p.z,s.depth*fade);
                face[i]=new Vector4(n.x,n.y,n.z,1/s.width);
                tangent[i]=new Vector4(t.x,t.y,t.z,1/s.height);
                if(s.mask!=0){
                    Vector3 q=s.root.TransformPoint(s.lamp);
                    lamp[i]=new Vector4(q.x,q.y,q.z,s.fracture*fade);
                }
                Active++;
            }
            Shader.SetGlobalFloat(Count,Active);
            if(Active==0)return;
            Shader.SetGlobalVectorArray(Centre,centre);
            Shader.SetGlobalVectorArray(Face,face);
            Shader.SetGlobalVectorArray(Tangent,tangent);
            Shader.SetGlobalVectorArray(Lamp,lamp);
        }
    }
}
