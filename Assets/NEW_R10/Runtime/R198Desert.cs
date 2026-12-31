using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // NEW R14.58. A runtime additive, standalone route. Use an isolated
    // station interval in this race only. The seven-stage resource never changes.
    public sealed class R198Desert:MonoBehaviour
    {
        public const float StartAt=1240,Length=5200,FinishAt=StartAt+Length;
        public static bool Active;
        public static string Sector(float m)=>m<1400?"落日沙丘":m<2900?"丹霞峡谷":m<3800?"风蚀遗迹":"暮光盐湖";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState(){Active=false;}
        public static void Select(int cars=1,int kind=0,int laps=3){
            R195Session.BeginPractice(1);Active=true;
            R200Event.Select(kind,laps);R199SandRace.Select(cars);
        }
        static float Heading(float s){
            float a=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1200,1520,s));
            float b=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2650,3070,s));
            float c=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3530,3890,s));
            return Mathf.Lerp(Mathf.Lerp(.56f*Mathf.Sin(s*.0052f),1.12f*Mathf.Sin((s-1400)*.0096f),a),
                Mathf.Lerp(.51f*Mathf.Sin((s-3000)*.006f),.064f*Mathf.Sin((s-3800)*.004f),c),b);
        }
        static float Elevation(float s)=>137+Mathf.Lerp(5.1f*Mathf.Sin(s*.007f)+2.9f*Mathf.Cos(s*.011f),
            .33f*Mathf.Sin(s*.006f),Mathf.SmoothStep(0,1,Mathf.InverseLerp(3430,3900,s)));
        static float Speed(float x)=>x<1180?44:x<1500?30:x<3040?20:x<3750?31:55;
        static Vector3[] Path(){
            var result=new Vector3[2833];
            var p=new Vector3(6200,137,-3150);
            for(int i=0;i<result.Length;i++){
                float s=i*2-16,h=Heading(s-1);
                if(i>0)p+=new Vector3(Mathf.Sin(h)*2,0,Mathf.Cos(h)*2);
                p.y=Elevation(s);result[i]=p;
            }
            return result;
        }
        internal static Vector2 Preview(float f){
            if(outline==null)outline=Path();
            var p=outline[8+Mathf.RoundToInt(Mathf.Clamp01(f)*2600)];
            return new Vector2(p.x,-p.z);
        }
        static Vector3[] outline;
        internal static void Build(Vector3[] points,float[] limits,float[] slopes){
            if(!Active)return;
            bool circuit=R200Event.Circuit;
            var path=circuit?R200Circuit.Populate(points,limits,slopes):Path();
            if(!circuit)for(int i=0;i<path.Length;i++){
                int k=612+i;
                points[k]=path[i];slopes[k]=0;limits[k]=Speed(i*2-16);
            }
            var go=new GameObject(circuit?"Red Bay • 1.70 km":"Crimson Dunes • 5.2 km");
            var scene=SceneManager.CreateScene("Desert_Crimson_Track");
            SceneManager.MoveGameObjectToScene(go,scene);
            var track=go.AddComponent<R198Desert>();
            track.Make(path,circuit);
            R199SandRace.Create(go);
            Physics.SyncTransforms();
            if(circuit)Debug.Log($"R200 CIRCUIT laps={R200Event.Laps} length={R200Circuit.Lap} chunks={track.meshes.Count/2}");
            else Debug.Log("R198 DESERT ready length=5200 sectors=4 chunks="+track.meshes.Count);
        }

        Material road;
        readonly List<Mesh> meshes=new List<Mesh>();
        readonly List<Vector3> verts=new List<Vector3>(18000);
        readonly List<Color32> colours=new List<Color32>(18000);
        readonly List<int> tris=new List<int>(26000);
        int collision;
        static Color32 C(uint rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,uint rgb){
            int n=verts.Count;
            verts.Add(a);verts.Add(b);verts.Add(c);verts.Add(d);
            var col=C(rgb);for(int k=0;k<4;k++)colours.Add(col);
            tris.Add(n);tris.Add(n+1);tris.Add(n+2);tris.Add(n);tris.Add(n+2);tris.Add(n+3);
        }
        void Strip(int i,float l,float r,float h1,float h2,uint col){
            Face(At(i,l,h1),At(i+1,l,h1),At(i+1,r,h2),At(i,r,h2),col);
        }
        Vector3[] path,rights;
        Vector3 At(int i,float side,float high)=>path[i]+rights[i]*side+Vector3.up*high;
        void Post(int i,float x,float w,float depth,float low,float high,uint color,uint top){
            var f=Vector3.Cross(rights[i],Vector3.up)*depth;
            var l=At(i,x-w,low);var r=At(i,x+w,low);var u=Vector3.up*(high-low);
            Face(l-f,r-f,r-f+u,l-f+u,color);Face(l+f,l+f+u,r+f+u,r+f,color);
            Face(l-f,l-f+u,l+f+u,l+f,top);Face(r-f,r+f,r+f+u,r-f+u,top);
            Face(l-f+u,r-f+u,r+f+u,l+f+u,top);
        }
        // NEW R14.60. Paint the same crossing plane used for timing, even
        // when the event spacing is not an integer number of road samples.
        // Markers share the chunk mesh. No colliders or per-frame draw setup.
        void EventLine(int i){
            bool timed=R200Event.Timed;
            if(!timed&&R200Event.Kind!=2)return;
            int count=timed?4:R199SandRace.Cars-2;
            for(int k=0;k<count;k++){
                float offset=timed?R200Event.Station(k)-StartAt:Length*(k+1)/(count+1);
                float key=(offset+16)*.5f;
                if(Mathf.FloorToInt(key)!=i)continue;
                float u=key-i;
                Vector3 Along(float x,float h)=>Vector3.Lerp(At(i,x,h),At(i+1,x,h),u);
                Vector3 f=(path[i+1]-path[i]).normalized;
                uint tint=timed?0x6affdau:0xff5937u;
                var l=Along(-9.22f,.036f);var r=Along(9.22f,.036f);
                Face(l-f*.15f,l+f*.15f,r+f*.15f,r-f*.15f,tint);
                for(int side=-1;side<=1;side+=2){
                    Post(i,side*10.46f,.38f,.46f,1.06f,6.7f,0x1c2c40,tint);
                    Post(i,side*10.46f,.4f,.49f,3.86f,6.32f,tint,0xfffbdb);
                    Post(i,side*9.31f,1.56f,.45f,6.24f,6.66f,tint,0xfffbdb);
                    for(int n=0;n<=k;n++)Post(i,side*10.46f,.4f,.49f,1.32f+n*.37f,1.49f+n*.37f,tint,tint);
                }
            }
        }
        void Ridge(int i,int side,int row){
            var s=i*2-16;
            float x=row==0?12:row==1?28:row==2?62:130;
            float end=row==0?28:row==1?62:row==2?130:290;
            float H(int j,int b){
                if(b==0)return -.12f;
                float v=j*2-16;
                if(v>3800&&b<=2)return -1.8f;
                float noise=Mathf.PerlinNoise(v*.006f+b*1.2f,side*3.2f+12);
                return (noise+.08f)*(b==1?4:b==2?17:b==3?42:100)-1.3f;
            }
            int next=i+4;
            uint col=s>=3800&&row<2?0x8eb3b8u:s>=1400&&s<2900?
                (row==0?0xb9643bu:0x94422du):row==0?0xd29255u:row==1?0xe1a568u:row==2?0xca804du:0x9f5545u;
            Face(At(i,x*side,H(i,row)),At(next,x*side,H(next,row)),
                At(next,end*side,H(next,row+1)),At(i,end*side,H(i,row+1)),col);
        }
        // Sample the infield lake and outer berms once per eight metres.
        // Radial expansion keeps the distant rock rim off the opposite straight.
        void Bay(int i){
            int j=Mathf.Min(i+4,R200Circuit.Count);
            Vector3 centre=(path[0]+path[R200Circuit.Count/2])*.5f;
            centre.y=129;
            Vector3 Inner(int k){
                Vector3 edge=Vector3.Lerp(At(k,12,-.12f),centre,.18f);
                edge.y=centre.y;
                return edge;
            }
            Vector3 Dune(int k,int band){
                float t=2*Mathf.PI*(k%R200Circuit.Count)/R200Circuit.Count;
                float n=Mathf.PerlinNoise(4*band+5+3.2f*Mathf.Cos(t),5+3.2f*Mathf.Sin(t));
                var v=At(k,-12,-.12f);
                if(band==1)return v-rights[k]*22+Vector3.up*(1+12*n);
                float distance=band==2?79:band==3?175:360;
                v+=Vector3.ProjectOnPlane(v-centre,Vector3.up).normalized*distance;
                v.y+=n*(band==2?33:band==3?62:120);
                return v;
            }
            var a=Inner(i);var b=Inner(j);
            Face(At(i,12,-.12f),At(j,12,-.12f),b,a,0xdca476);
            int n=verts.Count;
            verts.Add(a);verts.Add(b);verts.Add(centre);
            for(int p=0;p<3;p++)colours.Add(C(0x4da8a7));
            tris.Add(n);tris.Add(n+1);tris.Add(n+2);
            var lo=At(i,-12,-.12f);var hi=At(j,-12,-.12f);
            for(int k=1;k<=4;k++){
                a=Dune(i,k);b=Dune(j,k);
                Face(lo,hi,b,a,k==1?0xd58959u:k==2?0xc26844u:k==3?0xb15132u:0x883c2cu);
                lo=a;hi=b;
            }
        }
        void CircuitLandmarks(int i,System.Random rng){
            if(i%4==0)Bay(i);
            if((i>=126&&i<264||i>=500&&i<574)&&i%9==0){
                float h=rng.Next(15,42),x=-rng.Next(23,33);
                Post(i,x,6,7,-2,h*.7f,0x8c4133,0xd48e53);
                Post(i,x,5,6,h*.7f,h*.76f,0xeeae69,0xcd7048);
                Post(i,x,4,5,h*.76f,h,0xb5563d,0xea9953);
            }
            if(i>=330&&i<470&&i%18==0){
                Post(i,-15,1.4f,2,-1,10,0x7f4834,0xe3a46f);
                Post(i,-15,2,2.2f,9,10,0xd57d55,0xffd17e);
            }
            if(i==0||i==290||i==565){
                for(int side=-1;side<=1;side+=2)Post(i,11*side,.8f,1,0,10,0x692c24,0xeab16e);
                Post(i,0,12,1,9,10.6f,0x792e27,0xe3a868);
                Post(i,0,10,1.04f,9.45f,9.82f,i==0?0x6dffdfu:0xffcf7cu,0xffffff);
            }
            if(i<2)for(int x=-10;x<10;x++)Strip(i,x,x+1,.025f,.025f,((x+i)&1)==0?0xfcf7e9u:0x15151du);
        }
        void Make(Vector3[] p,bool circuit){
            path=p;rights=new Vector3[p.Length];road=new Material(Resources.Load<Shader>("R198Dunes"));
            for(int i=0;i<p.Length;i++)rights[i]=Vector3.Cross(Vector3.up,p[Mathf.Min(i+1,p.Length-1)]-p[Mathf.Max(i-1,0)]).normalized;
            if(circuit)rights[0]=rights[R200Circuit.Count]=Vector3.Cross(Vector3.up,p[1]-p[R200Circuit.Count-1]).normalized;
            var rng=new System.Random(198);
            int segments=circuit?R200Circuit.Count:2700;
            for(int start=0;start<segments;start+=120){
                int stop=Mathf.Min(start+120,segments);
                verts.Clear();tris.Clear();colours.Clear();
                for(int i=start;i<stop;i++){
                    Strip(i,-10,10,0,0,0x393842);
                    Strip(i,-10,-10,1.15f,-.08f,0x944128);
                    Strip(i,10,10,-.08f,1.15f,0x944128);
                }
                collision=tris.Count;
                for(int i=start;i<stop;i++){
                    if(i%6<3)Strip(i,-.085f,.085f,.018f,.018f,0xffd075);
                    for(int side=-1;side<2;side+=2){
                        Strip(i,side*9.2f,side*9.38f,.02f,.02f,0xfff3d3);
                        Strip(i,side*9.98f,side*12,1.15f,1.15f,(i/4)%2==0?0xffd896u:0xb65334u);
                        Strip(i,side*12,side*12,1.15f,-.14f,0xac613d);
                        if(!circuit&&i%4==0)for(int k=0;k<4;k++)Ridge(i,side,k);
                        if(i%10==0)Post(i,side*10.65f,.12f,.12f,1.15f,1.78f,0xffc26c,0xffeeac);
                        if(circuit)continue;
                        float m=i*2-16;
                        if(m>1400&&m<=2900&&i%8==0){
                            float h=6+rng.Next(9,34);
                            float x=side*(21+rng.Next(0,6));
                            Post(i,x,6,7,-2,h*.66f,0x903f30,0xb05b37);
                            Post(i,x,5,6,h*.66f,h*.71f,0xe2995c,0xd6864e);
                            Post(i,x,4,5,h*.71f,h,0x9e4431,0xc26740);
                        }
                        if(m>=2900&&m<3800&&i%23==0){
                            Post(i,side*15,1.9f,2,-1,11,0x8f4930,0xb7613c);
                            Post(i,side*15,2.5f,2.5f,10,12,0xe2a46e,0xf5b480);
                        }
                        if(m>3800&&i%18==0)Post(i,side*13,.23f,.35f,0,3,0x73eaff,0xffdf99);
                    }
                    if(circuit){CircuitLandmarks(i,rng);continue;}
                    EventLine(i);
                    if(i==8||i==708||i==1458||i==1908||i==2608||(i>1458&&i<1908&&i%69==0)){
                        Post(i,-11,.8f,1,0,10,0x783c2d,0xd78248);
                        Post(i,11,.8f,1,0,10,0x783c2d,0xd78248);
                        Post(i,0,12,1,9,10.6f,0x90452d,0xe8ac62);
                        Post(i,0,10,1.03f,9.45f,9.82f,i==2608?0x6dffdfu:0xffcf7cu,0xffffc1);
                    }
                    if(i==8||i==2608)for(int j=-10;j<10;j++)Strip(i,j,j+1,.025f,.025f,(j&1)==0?0xfcf7e9u:0x15151du);
                }
                var chunk=new GameObject("Dunes "+start);
                chunk.transform.SetParent(transform,false);
                var mesh=new Mesh{name="Dunes road and scenery"};
                mesh.SetVertices(verts);mesh.SetColors(colours);mesh.SetTriangles(tris,0);mesh.RecalculateBounds();
                chunk.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=chunk.AddComponent<MeshRenderer>();renderer.sharedMaterial=road;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                var body=new Mesh{name="Desert asphalt and continuous barriers"};
                body.SetVertices(verts,0,collision/6*4);
                body.SetTriangles(tris,0,collision,0);
                chunk.AddComponent<MeshCollider>().sharedMesh=body;
                meshes.Add(body);meshes.Add(mesh);
            }
            verts.Clear();colours.Clear();tris.Clear();
        }
        void OnDestroy(){
            foreach(var m in meshes)if(m)Destroy(m);
            if(road)Destroy(road);
        }
    }
}
