using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    // Dimensions in metres in NEW_R06_Finale space. +Z is the direction
    // of travel, +X the right lane. Original through carriageway stays intact.
    [DefaultExecutionOrder(1741)]
    public sealed class R161Isles : MonoBehaviour
    {
        public const float StartZ=2855f, SplitZ=3050f, LipZ=3082f, LandZ=3096f,
            MergeZ=3130f, EndZ=3320f, Offset=23f, CentreX=529.53394f,
            LipY=128.408f, LandY=127.958f, TakeGrade=.086f, CatchGrade=-.055f;
        const float Open=2901.35f, Fork=2977.3757f, Join=3201.3757f, Close=3277.3757f;
        static readonly float[] Approach={
            491.8850f,494.7551f,497.4845f,500.0782f,502.5410f,504.8737f,
            507.0826f,509.1720f,511.1440f,512.9987f,514.7429f,516.3770f,
            517.9014f,519.3222f,520.6361f,521.8487f,522.9598f,523.9701f,524.8831f
        };
        static R161Isles live;
        public static bool Ready => live && live.built;
        public const float BypassStart=3025.3757f,BypassEnd=3137.3757f;
        public static bool BypassEnabled => Ready && live.flat;
        public static bool SupportEnabled => Ready && (live.flat || live.support.enabled);
        public static Vector3 DrivePath(int lane,float z){
            Vector3 p=Path(lane,z);
            if(lane==1&&BypassEnabled)p.y=126;
            return p;
        }
        public static void SetBypass(bool enabled){
            if(!Ready||live.flat==enabled)return;
            live.flat=enabled;
            // Both are baked before use. Switch the new deck on first and
            // never mutate a collider underneath a travelling vehicle.
            if(enabled){live.bridge.SetActive(true);live.jump.SetActive(false);}
            else{live.jump.SetActive(true);live.bridge.SetActive(false);}
            Shader.SetGlobalFloat("_R161Flat",enabled?1f:0f);
        }
        public static R161Isles Install(Transform finaleRoot){
            if(!finaleRoot)return null;
            if(live&&live.transform==finaleRoot)return live;
            var item=finaleRoot.GetComponent<R161Isles>();
            if(!item)item=finaleRoot.gameObject.AddComponent<R161Isles>();
            if(!item.built) item.Build();
            if(!item.built)return null;
            live=item;
            return item;
        }
        // Visual-only override for a non-colliding rival on a separate lane.
        // The support collider remains exclusively under R161Flight control.
        bool rivalGap;
        public static void SetRivalGap(bool request){
            if(!Ready||live.rivalGap==request)return;
            live.rivalGap=request;
            live.gapDisplay.enabled=live.support.enabled&&!request;
        }
        public static void SetSupport(bool enabled){
            if(!Ready||!live.support)return;
            if(live.support.enabled!=enabled)live.support.enabled=enabled;
            live.gapDisplay.enabled=enabled&&!live.rivalGap;
        }
        static float Centre(float z){
            // Fit to the unchanged two-metre approach curve, exact on the straight.
            if(z<StartZ){
                float f=Mathf.Clamp((z-2765)*.2f,0,18);
                int i=Mathf.Min((int)f,17);
                return Mathf.Lerp(Approach[i],Approach[i+1],f-i);
            }
            float a=Mathf.Clamp01((2945-z)/90);
            return CentreX-a*a*a*(.212759f+a*(7.298288f-2.861115f*a));
        }
        static float Ease(float a,float b,float z){
            float t=Mathf.Clamp01((z-a)/(b-a));
            return t*t*(3-2*t);
        }
        static float Rise(float z){
            if(z<=3026||z>=3137.2f)return 0;
            if(z<=LipZ){float s=z-3026;return s*s*(TakeGrade/112);}
            if(z<LandZ){
                float d=LandZ-LipZ,t=(z-LipZ)/d;
                return LipY-126+(LandY-LipY)*t*t*(3-2*t)
                    +d*t*(1-t)*(TakeGrade*(1-t)-CatchGrade*t);
            }
            if(z<3126)return LandY-126+(z-LandZ)*CatchGrade;
            float q=3137.2f-z;return q*q*(-CatchGrade/22.4f);
        }
        // The support span is virtual when open. The navigation curve stays
        // position and slope continuous independently of the physics switch.
        public static Vector3 Path(int lane,float z){
            float f=Ease(StartZ,SplitZ,z)-Ease(MergeZ,EndZ,z);
            float y=lane<0?6*(Ease(Fork,SplitZ,z)-Ease(MergeZ,Join,z)):lane>0?Rise(z):0;
            return new Vector3(Centre(z)+Mathf.Clamp(lane,-1,1)*Offset*f,126+y,z);
        }

        sealed class Surface
        {
            public readonly List<Vector3> pts=new List<Vector3>();
            public readonly List<int> ids=new List<int>();
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool reverse=false){
                int i=pts.Count;
                pts.Add(a);pts.Add(b);pts.Add(c);pts.Add(d);
                if((a-b).sqrMagnitude>1e-8f&&(b-c).sqrMagnitude>1e-8f){
                    ids.Add(i);ids.Add(i+(reverse?2:1));ids.Add(i+(reverse?1:2));
                }
                if((a-d).sqrMagnitude>1e-8f&&(d-c).sqrMagnitude>1e-8f){
                    ids.Add(i);ids.Add(i+(reverse?3:2));ids.Add(i+(reverse?2:3));
                }
            }
            public void Strip(Vector3 a,Vector3 b,float width){
                var h=Vector3.right*(width*.5f);
                Quad(a-h,b-h,b+h,a+h);
            }
            public Mesh Make(string label){
                var m=new Mesh{name=label};
                if(pts.Count>65534)m.indexFormat=IndexFormat.UInt32;
                m.SetVertices(pts);m.SetTriangles(ids,0);
                m.RecalculateNormals();m.RecalculateBounds();
                return m;
            }
        }
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        readonly List<(MeshFilter filter,MeshCollider collider,Mesh original,Mesh clone)> edits=
            new List<(MeshFilter,MeshCollider,Mesh,Mesh)>();
        GameObject root,jump,bridge,owner;
        bool flat;
        bool built;
        R08Passage entry;
        MeshCollider support;
        MeshRenderer gapDisplay;
        int roadLayer,railLayer;
        Surface deck,metal,rails,white,sky,gold,gap;
        static bool InGate(float z)=>(z>Open&&z<Fork)||(z>Join&&z<Close);
        static bool Clear(int kind,Vector3 a,Vector3 b,Vector3 c){
            float z=(a.z+b.z+c.z)/3f;
            if(z<2899||z>3279)return false;
            if(kind==1){
                // The two centre dashes still identify the through road.
                float lateral=Mathf.Abs((a.x+b.x+c.x)/3f-Centre(z));
                return lateral>8&&InGate(z);
            }
            if(kind==2)return (z>2960&&z<3005)||(z>3175&&z<3278);
            if(kind==3)return InGate(z);
            return InGate(z);
        }
        bool Prepare(MeshFilter filter,int kind){
            var original=filter.sharedMesh;
            var vertices=original.vertices;
            int removed=0;
            Mesh copy=Instantiate(original);owned.Add(copy);copy.name=original.name+" R161";
            for(int j=0;j<original.subMeshCount;j++){
                int[] src=original.GetTriangles(j);
                var dst=new List<int>(src.Length);
                for(int k=0;k<src.Length;k+=3){
                    int a=src[k],b=src[k+1],c=src[k+2];
                    if((kind!=3||j==2)&&Clear(kind,vertices[a],vertices[b],vertices[c])){removed++;continue;}
                    dst.Add(a);dst.Add(b);dst.Add(c);
                }
                copy.SetTriangles(dst,j,false);
            }
            if(removed==0)return false;
            edits.Add((filter,kind==0?filter.GetComponent<MeshCollider>():null,original,copy));
            Debug.Log("R161 aperture "+filter.name+" removed="+removed);
            return true;
        }

        MeshRenderer Add(Surface s,string label,Material material,int layer,bool solid){
            var mesh=s.Make(label);owned.Add(mesh);
            var obj=new GameObject(label){layer=layer};
            obj.transform.SetParent(owner.transform,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            if(solid){
                // Bake our own non-convex meshes before the first portal crossing.
                var surface=obj.AddComponent<MeshCollider>();
                Physics.BakeMesh(mesh.GetInstanceID(),false,surface.cookingOptions);
                surface.sharedMesh=mesh;
            }
            return renderer;
        }
        Material Glow(Material original,Color c,string label){
            var m=new Material(original){name=label};
            m.SetColor("_Lamp",c);m.SetColor("_Tint",c*.55f);
            owned.Add(m);return m;
        }
        void Build(){
            string[] names={"Road_0001","Barriers_0002","Markings_0003","FinishFins_0006","Ribs_Pylons_0005"};
            int[] counts={13508,81056,37692,3528,41328};
            var sources=new MeshFilter[names.Length];
            foreach(var f in GetComponentsInChildren<MeshFilter>(true)){
                int i=Array.IndexOf(names,f.name);if(i>=0)sources[i]=f;
            }
            for(int i=0;i<names.Length;i++){
                var f=sources[i];
                if(!f||!f.sharedMesh||!f.sharedMesh.isReadable||f.sharedMesh.vertexCount!=counts[i]
                    ||!f.TryGetComponent<MeshRenderer>(out var renderer)||renderer.sharedMaterials.Length<(i==0?1:3)
                    ||(i<2&&(!f.TryGetComponent<MeshCollider>(out var col)||col.sharedMesh!=f.sharedMesh))){
                    Debug.LogWarning("R161 unchanged source "+names[i]);return;
                }
            }
            var asphalt=sources[0].GetComponent<MeshRenderer>().sharedMaterial;
            var steel=sources[1].GetComponent<MeshRenderer>().sharedMaterials;
            var ice=sources[2].GetComponent<MeshRenderer>().sharedMaterials;
            var bulbs=sources[3].GetComponent<MeshRenderer>().sharedMaterials;
            if(bulbs.Length<4)return;
            roadLayer=sources[0].gameObject.layer;railLayer=sources[1].gameObject.layer;
            for(int i=0;i<4;i++)if(!Prepare(sources[i+1],i))return;
            root=new GameObject("R161 island roads");
            root.transform.SetParent(transform,false);root.SetActive(false);
            deck=new Surface();metal=new Surface();rails=new Surface();
            white=new Surface();sky=new Surface();gold=new Surface();gap=new Surface();
            owner=root;
            var raw=sources[0].sharedMesh.vertices;
            Branch(-1,raw);Branch(1,raw);
            Guide(0,white);
            InstallSigns();
            var cool=Glow(bulbs[3],new Color(.065f,.72f,1.05f),"R161 overlook");
            var amber=Glow(bulbs[3],new Color(1.19f,.50f,.083f),"R161 leap");
            Add(deck,"Road_R161_Isles",asphalt,roadLayer,true);
            Add(metal,"R161 deck returns",steel[1],0,false);
            Add(rails,"Barriers_R161",steel[0],railLayer,true);
            Add(white,"R161 through",ice[2],0,false);
            Add(sky,"R161 overlook",cool,0,false);
            Add(gold,"R161 leap",amber,0,false);
            // Fixed tracks end at the same two coplanar cross sections. Only
            // the right lane between them changes when the early fork is set.
            for(int k=1;k<=2;k++){
                bool continuous=k==2;
                owner=new GameObject(continuous?"R161 bridge":"R161 launch");
                owner.transform.SetParent(root.transform,false);
                deck=new Surface();rails=new Surface();metal=new Surface();gold=new Surface();
                Branch(1,raw,k);
                Add(deck,continuous?"Road_R161_Bridge":"Road_R161_Ramp",asphalt,roadLayer,true);
                Add(rails,"Barriers_R161_Ramp",steel[0],railLayer,true);
                Add(metal,"R161 return",steel[1],0,false);
                Add(gold,"R161 right route",amber,0,false);
                if(continuous){bridge=owner;owner.SetActive(false);}
                else{
                    jump=owner;
                    gapDisplay=Add(gap,"Road_R161_Support",asphalt,roadLayer,true);
                    support=gapDisplay.GetComponent<MeshCollider>();
                }
            }
            owner=root;
            Shader.SetGlobalFloat("_R161Flat",0);
            foreach(var part in edits){
                part.filter.sharedMesh=part.clone;
                if(part.collider)part.collider.sharedMesh=part.clone;
            }
            entry=GetComponentInChildren<R08Passage>(true);
            built=true;root.SetActive(!entry||entry.Inside);
            Debug.Log($"R161 fork ready plate={deck.ids.Count/3} rail={rails.ids.Count/3} support={gap.ids.Count/3}");
            deck=metal=rails=white=sky=gold=gap=null;
        }
        struct Ring {
            public Vector3 inner,outer;
            public Ring(int side,float z,float roadEdge,float first){
                var p=Path(side,z);
                // Extend from the measured shoulder in the opening. The
                // untouched middle barrier divides the roads after the fork.
                float w=Ease(first,first+47,z)-Ease(Close-48,Close,z);
                float bridge=roadEdge;
                float separate=Ease(Fork,Fork+35,z)-Ease(Join-36,Join,z);
                inner=new Vector3(Mathf.Lerp(bridge,p.x-side*6,separate),p.y,z);
                float target=Mathf.Max(.0f,(p.x-roadEdge)*side+6);
                outer=new Vector3(roadEdge+side*target*w,p.y,z);
            }
        }

        void Branch(int side,Vector3[] source,int part=0){
            var sites=new SortedDictionary<float,float>();
            foreach(var p in source){
                if(p.z<2901||p.z>Close+.01f||side*(p.x-CentreX)<7)continue;
                sites[p.z]=p.x;
            }
            // The gate curves follow the exact two-metre donor stations.
            // Add closely spaced chords only to the elevated plates.
            for(int j=0;j<=448;j++){
                float z=Fork+j*.5f;
                if(z<Join)sites[z]=CentreX+side*11;
            }
            if(side>0){
                for(int j=0;j<=236;j++){
                    float z=3072+j*.25f;sites[z]=CentreX+11;
                }
            }
            float first=0;
            var last=new Ring();
            Surface colour=side<0?sky:gold;
            foreach(var pair in sites){
                float z=pair.Key;
                if(first==0f){
                    first=z;last=new Ring(side,z,pair.Value,first);continue;
                }
                var cur=new Ring(side,z,pair.Value,first);
                float mid=.5f*(last.outer.z+z);
                bool alternate=side>0&&mid>BypassStart&&mid<BypassEnd;
                if(alternate!=(part!=0)){last=cur;continue;}
                if(part==2){cur.outer.y=cur.inner.y=last.outer.y=last.inner.y=126;}
                bool span=part==1&&mid>LipZ&&mid<LandZ;
                var surface=span?gap:deck;
                surface.Quad(last.inner,cur.inner,cur.outer,last.outer,side<0);
                if(!span){
                    var drop=Vector3.down*1.5f;
                    metal.Quad(last.inner+drop,last.outer+drop,cur.outer+drop,cur.inner+drop,side<0);
                    metal.Quad(last.outer,cur.outer,cur.outer+drop,last.outer+drop,side<0);
                    Wall(last.outer,cur.outer,side,colour,mid);
                    if(mid>Fork&&mid<Join){
                        metal.Quad(last.inner,cur.inner,cur.inner+drop,last.inner+drop,side>0);
                        Wall(last.inner,cur.inner,-side,colour,mid);
                    }
                    if(part==1&&(z==LipZ||last.outer.z==LandZ)){
                        var edge=z==LipZ?cur:last;
                        metal.Quad(edge.inner,edge.outer,edge.outer+drop,edge.inner+drop,z==LipZ);
                    }
                }
                last=cur;
            }
            if(part==0)Guide(side,colour);
            if(part==1)LaunchMarks(colour);
            if(part==2)for(float z=3030;z<3130;z+=12){
                var a=Path(1,z);a.y=126.035f;
                colour.Strip(a,a+Vector3.forward*4,.15f);
            }
        }

        void Wall(Vector3 a,Vector3 b,int side,Surface colour,float mid){
            var h=Vector3.up*1.12f;
            var toe=Vector3.down*.18f;
            var post=Vector3.right*(side*.315f);
            // Inward face is the actual collision surface. The folded top,
            // weather strip and outside skin have no physical seams.
            rails.Quad(a+toe,b+toe,b+h,a+h,side<0);
            metal.Quad(a+h,b+h,b+h+post,a+h+post,side<0);
            metal.Quad(a+h+post,b+h+post,b+toe+post,a+toe+post,side>0);
            Vector3 d=Vector3.right*(side*.64f),bias=Vector3.up*.025f;
            colour.Strip(a-d+bias,b-d+bias,.13f);
            var lip=Vector3.up*.846f-post*.04f;
            colour.Quad(a+lip,b+lip,b+lip+Vector3.up*.072f,a+lip+Vector3.up*.072f,side<0);
            if(mid>Fork+3&&mid<Join-3&&Mathf.Repeat(mid,14)<1.4f){
                colour.Quad(a+h+post*.18f+Vector3.up*.008f,b+h+post*.18f+Vector3.up*.008f,
                    b+h+post*.83f+Vector3.up*.008f,a+h+post*.83f+Vector3.up*.008f,side<0);
            }
        }
        static Vector3 OnRoad(int side,float z,float off=0){
            var p=Path(side,z);
            p.x+=off;p.y+=.037f;
            return p;
        }
        static void Dash(Surface s,Vector3 a,Vector3 b,float width){
            var half=Vector3.Cross(Vector3.up,b-a).normalized*(width*.5f);
            s.Quad(a-half,b-half,b+half,a+half);
        }
        static void Arrow(int side,float z,Surface s,float wing,float bias){
            var tip=OnRoad(side,z,bias);
            Dash(s,OnRoad(side,z-3.08f,bias-wing),tip,.36f);
            Dash(s,OnRoad(side,z-3.08f,bias+wing),tip,.36f);
        }
        static void Guide(int side,Surface s){
            if(side==0){
                for(float z=2917;z<2974;z+=24){
                    Arrow(0,z,s,1.12f,0);
                    Dash(s,OnRoad(0,z-6.3f),OnRoad(0,z-.45f),.44f);
                }
                return;
            }
            // Read the decision before the rail opens. On the approach the
            // sight arrows sit in the two existing outer traffic lanes.
            foreach(float z in new[]{2841f,2868f,2895f}){
                float goal=6.64f*side;
                Vector3 head=OnRoad(0,z,goal+side*1.01f);
                Dash(s,OnRoad(0,z-7,goal-side*1.08f),head,.40f);
                Dash(s,OnRoad(0,z-2.61f,goal-side*1.07f),head,.39f);
                Dash(s,OnRoad(0,z-3.12f,goal+side*1.38f),head,.39f);
            }
            foreach(float z in new[]{2932f,2951f,2970f,3001f,3184f,3204f,3224f,3242f}){
                Arrow(side,z,s,1.1f,0);
            }
            if(side<0)for(float z=3022;z<3165;z+=19)
                s.Strip(OnRoad(-1,z),OnRoad(-1,z+4.8f),.135f);
        }
        static void LaunchMarks(Surface s){
                for(float z=LipZ-28;z<LipZ-3;z+=7)Arrow(1,z,s,1.45f,0);
                for(int k=-2;k<=2;k++){
                    float x=k*1.96f;
                    s.Strip(OnRoad(1,LipZ-.71f,x),OnRoad(1,LipZ-.22f,x),1.52f);
                    s.Strip(OnRoad(1,LandZ+.22f,x),OnRoad(1,LandZ+.71f,x),1.52f);
                }
        }
        Material sign;
        bool flatCaption;
        static readonly int BypassID=Shader.PropertyToID("_Bypass");
        static void Beam(Surface mesh,Vector3 a,Vector3 b,Vector3 x,Vector3 y){
            for(int side=-1;side<=1;side+=2){
                mesh.Quad(a+x*side-y,b+x*side-y,b+x*side+y,a+x*side+y);
                mesh.Quad(a+y*side-x,b+y*side-x,b+y*side+x,a+y*side+x);
                var p=side>0?b:a;
                mesh.Quad(p-x-y,p-x+y,p+x+y,p+x-y);
            }
        }
        void InstallSigns(){
            var shader=Resources.Load<Shader>("R161Waymark");
            var data=Resources.Load<TextAsset>("R161Waymark");
            if(!shader||!data||!shader.isSupported){if(data)Resources.UnloadAsset(data);return;}
            var pixels=new byte[768*1024];
            try{
                using(var stream=new MemoryStream(data.bytes,false))
                using(var packed=new DeflateStream(stream,CompressionMode.Decompress)){
                    for(int offset=0;offset<pixels.Length;){
                        int read=packed.Read(pixels,offset,pixels.Length-offset);
                        if(read<=0)return;
                        offset+=read;
                    }
                }
            }finally{Resources.UnloadAsset(data);}
            if(!SystemInfo.SupportsTextureFormat(TextureFormat.R8))return;
            var m=new Texture2D(768,1024,TextureFormat.R8,true,true){
                name="R161 waymarks",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=2};
            m.SetPixelData(pixels,0);m.Apply(true,true);owned.Add(m);
            sign=new Material(shader){name="R161 waymark atlas"};sign.SetTexture("_Sheet",m);owned.Add(sign);
            var glyph=new Surface();var uv=new List<Vector3>();
            Vector3 y=Vector3.up;
            foreach(float z in new[]{2798f,2893f}){
                Vector3 p=Path(0,z);
                Vector3 f=(Path(0,z+3)-Path(0,z-3)).normalized;
                Vector3 x=Vector3.Cross(y,f).normalized;
                // The first portal spans the approach; the second stands
                // before the concrete rail opens. Their feet sit outside play.
                var head=p+8.55f*y;
                for(int k=-1;k<=1;k+=2){
                    var basePoint=p+x*(k*11.45f);
                    Beam(metal,basePoint-1.28f*y,basePoint+8.74f*y,x*.192f,f*.201f);
                    Beam(metal,basePoint+5.81f*y,head+x*(9.09f*k),(x*k+y).normalized*.142f,f*.146f);
                    var colour=k<0?sky:gold;
                    Beam(colour,basePoint+1.46f*y,basePoint+5.50f*y,x*.052f,f*.211f);
                }
                Beam(metal,head-x*11.57f,head+x*11.57f,f*.215f,y*.17f);
                Beam(metal,head-x*11.57f-y*1.72f,head+x*11.57f-y*1.72f,f*.11f,y*.108f);
                for(int lane=-1;lane<=1;lane++){
                    var centre=head+x*(lane*7.18f)-y*.84f-f*.42f;
                    Beam(metal,centre-x*3.49f,centre+x*3.49f,y*1.20f,f*.154f);
                    var o=centre-f*.172f;
                    glyph.Quad(o-x*3.43f-y*1.144f,o-x*3.43f+y*1.144f,
                               o+x*3.43f+y*1.144f,o+x*3.43f-y*1.144f);
                    uv.Add(new Vector3(0,0,lane+1));uv.Add(new Vector3(0,1,lane+1));
                    uv.Add(new Vector3(1,1,lane+1));uv.Add(new Vector3(1,0,lane+1));
                }
            }
            var r=Add(glyph,"R161 waymarks",sign,0,false);
            r.GetComponent<MeshFilter>().sharedMesh.SetUVs(0,uv);
        }
        void LateUpdate(){
            if(!built||!root||!entry)return;
            if(root.activeSelf!=entry.Inside){
                double begin=R161Trace.Now;
                root.SetActive(entry.Inside);
                R161Trace.End("finale.fork",begin);
            }
            if(entry.Inside&&sign){
                var ride=R161Flight.Current;
                bool deck=flat||(ride&&ride.Mode==2);
                if(flatCaption!=deck){flatCaption=deck;sign.SetFloat(BypassID,deck?1:0);}
            }
        }
        void OnDestroy(){
            if(live==this){live=null;Shader.SetGlobalFloat("_R161Flat",0);}
            foreach(var edit in edits){
                if(edit.filter&&edit.filter.sharedMesh==edit.clone)edit.filter.sharedMesh=edit.original;
                if(edit.collider&&edit.collider.sharedMesh==edit.clone)edit.collider.sharedMesh=edit.original;
            }
            if(root)Destroy(root);
            foreach(var a in owned)if(a)Destroy(a);
        }
    }
}
