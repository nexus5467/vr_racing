using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace VRRacing.Desktop
{
    // NEW R14.32. Window trims share each original world-space street tile.
    // The second original UV coordinate is unused by the R10 decoder.
    public sealed class R172City
    {
        public static int Upper {get;private set;}
        public static int Shops {get;private set;}
        public static int Blades {get;private set;}
        public static int DetailTriangles {get;private set;}
        public static int RidgeTriangles {get;private set;}
        public static bool RidgeVisible {get;private set;}
        Mesh ridge;
        MeshRenderer draw;
        Material material;
        int kerbs,drains;
        static readonly int[] counters=new int[8];
        static readonly int AtlasID=Shader.PropertyToID("_R181ShopAtlas");
        // Quantized door key, shared by the awning, wall board, blade and case.
        // Store selection is independent of tile order and camera position.
        static int Category(Vector3 c){
            uint key=(uint)(Mathf.RoundToInt(c.x*10)*10000+Mathf.RoundToInt(c.z*10));
            return (int)(((key*13)^(key>>4)^(key>>10))&7);
        }
        static int boxes,seats;
        public R172City(){System.Array.Clear(counters,0,8);boxes=seats=Blades=Upper=Shops=DetailTriangles=RidgeTriangles=0;RidgeVisible=false;}
        public void UpperWindows(Mesh m,Vector3[] v,Vector3[] n,Vector2[] u){
            // R179. Source quads run around the curved kerb in pairs. Fit a
            // whole number of coping stones between the two ends. Encode
            // the transverse edge in the high bit of a negative coordinate.
            // Leave all non-matching profiles alone, including upper fascias.
            int changed=0;
            for(int j=0;j+3<u.Length;j++){
                float id=u[j].x;
                bool drain=Mathf.Abs(id-18)<.001f&&n[j].y>.98f&&Mathf.Abs(v[j].y-2.816f)<.003f;
                bool toe=Mathf.Abs(id-18.08f)<.001f;
                bool path=Mathf.Abs(id-15.42f)<.001f;
                bool coping=Mathf.Abs(id-18.45f)<.001f;
                if(!drain&&!toe&&!path&&!coping)continue;
                if(u[j+1].x!=id||u[j+2].x!=id||u[j+3].x!=id)continue;
                float span=Vector3.Distance(v[j],v[j+3]);
                int count=Mathf.Clamp(Mathf.RoundToInt(span*1.07f),1,48);
                if(drain){
                    // Local X follows the long side of the iron cover.
                    u[j].y=-1;u[j+1].y=-2;u[j+2].y=-130;u[j+3].y=-129;
                    drains++;
                }else{
                    u[j].y=-1;u[j+1].y=-129;u[j+2].y=-129-count;u[j+3].y=-1-count;
                    if(toe)kerbs++;
                }
                changed++;j+=3;
            }
            if(changed>0)m.uv=u;
            Fit(m,v,n,u,true);
        }
        public void Stores(Mesh m,Vector3[] v,Vector3[] n,Vector2[] u)=>Fit(m,v,n,u,false);
        // Each frame is an extruded open-backed profile. Inward faces are
        // culled by the building. All dimensions are in metres.
        static readonly int[] faces={0,1,2,0,2,3, 1,5,6,1,6,2, 3,2,6,3,6,7,
                                      0,3,7,0,7,4, 0,4,5,0,5,1};
        // R180. Occupancy survey baked by verify180.py. Only known clear
        // entries get street furniture. Door locations in 10 cm units.
        static bool ClearFrontage(Vector3 c){
            switch(Mathf.RoundToInt(c.x*10)*10000+Mathf.RoundToInt(c.z*10)){
                case 12329*10000+3800:
                case 12369*10000+3462:
                case 12393*10000+3733:
                case 12499*10000+3222:
                case 12524*10000+5014:
                case 12558*10000+3077:
                case 13002*10000+4381:
                case 13281*10000+4272:
                case 13359*10000+3012:
                case 13656*10000+2842:
                case 13664*10000+3550:
                case 13747*10000+4700:
                case 13749*10000+4558:
                case 13818*10000+4461:
                case 13860*10000+4917:
                case 13891*10000+4254:
                case 14242*10000+3656:
                case 14283*10000+4424:
                case 14316*10000+3631:
                case 14424*10000+3166:
                case 14667*10000+5016:
                case 14987*10000+4759:
                case 15004*10000+2737:
                case 15255*10000+3204:
                case 15313*10000+3254:
                case 15645*10000+2681:
                    return true;
                default:return false;
            }
        }
        static void Fit(Mesh m,Vector3[] v,Vector3[] n,Vector2[] u,bool high){
            int count=0,step=high?24:4;
            for(int j=0;j<u.Length;j++)if((int)u[j].x==26)count++;
            if(count==0||count%step!=0)return;
            int windows=count/step,profiles=windows*(high?3:7);
            // R180. The importer groups each doorway with its own display panes.
            // Only furnish the fixed outer panes. Never occupy the door clearance.
            int countBlades=0,boxesHere=0,seatsHere=0;
            const int leaves=14;
            byte[] furnishing=null;
            if(!high){
                furnishing=new byte[windows];
                Vector3 entry=Vector3.zero;
                int slot=0;
                for(int j=0;j+3<v.Length;j++){
                    if((int)u[j].x!=26)continue;
                    var centre=(v[j]+v[j+2])*.5f;
                    if(Mathf.Abs(v[j].y-v[j+2].y)<1.86f){
                        countBlades++;entry=centre;
                    }else{
                        float offset=(centre-entry).sqrMagnitude;
                        if(!ClearFrontage(entry)){slot++;j+=3;continue;}
                        if(offset>8.27f&&offset<8.77f){
                            furnishing[slot]=1;boxesHere++;
                        }else if(offset>3.7f&&offset<4.1f){
                            furnishing[slot]=2;seatsHere++;
                        }
                    }
                    slot++;j+=3;
                }
            }
            profiles+=countBlades*9+seatsHere*7+boxesHere*2;
            int panels=countBlades*2;
            int nv=v.Length,limit=nv+profiles*8+boxesHere*leaves*4+panels*4;
            if(limit>65535)return;
            int[] index=m.triangles;
            int nt=index.Length;
            System.Array.Resize(ref index,nt+profiles*faces.Length+boxesHere*leaves*6+panels*6);
            System.Array.Resize(ref v,limit);
            System.Array.Resize(ref n,limit);
            System.Array.Resize(ref u,limit);
            int at=nv,pane=0;
            void Rail(Vector3 mid,Vector3 side,Vector3 axis,Vector3 normal,float depth,float id){
                int start=at;
                for(int k=0;k<8;k++){
                    Vector3 r=(k&3)==1||(k&3)==2?side:-side;
                    v[at]=mid+r+((k&2)==0?-axis:axis)+normal*(k<4?depth:.003f);
                    n[at]=normal;
                    u[at++]=new Vector2(id,0);
                }
                foreach(int q in faces)index[nt++]=start+q;
            }
            void Panel(Vector3 mid,Vector3 across,Vector3 nrm,float halfHeight,float id){
                int start=at;
                var up=Vector3.up*halfHeight;
                v[at]=mid-across-up;v[at+1]=mid+across-up;
                v[at+2]=mid+across+up;v[at+3]=mid-across+up;
                for(int k=0;k<4;k++){
                    n[at]=nrm;u[at++]=new Vector2(id,k<2?k+1:6-k);
                }
                for(int k=0;k<6;k++)index[nt++]=start+faces[k];
            }
            int kind=0,display=0;
            float trade=.0625f;
            for(int j=0;j<nv;j++){
                if((int)u[j].x!=26)continue;
                if(j+step>nv||(int)u[j+step-1].x!=26)return;
                var face=n[j];
                var side=new Vector3(-face.z,0,face.x);
                var middle=(v[j]+v[j+2])*.5f;
                float width=Mathf.Abs(Vector3.Dot(v[j]-v[j+2],side));
                float height=Mathf.Abs(v[j].y-v[j+2].y);
                if(width<.3f||width>2||height<.6f||Mathf.Abs(face.y)>.05f)return;
                for(int k=0;k<4;k++){
                    Vector3 delta=v[j+k]-middle;
                    u[j+k].y=1+(Vector3.Dot(delta,side)>0?1:0)+(delta.y>0?2:0);
                }
                float tint=u[j].x-26;
                float block=Mathf.Floor(middle.x*.123f)+Mathf.Floor(middle.z*.114f)*11;
                float style=Mathf.Repeat(block*.618034f+.192f,.94f);
                if(high){
                    // Standing jamb breaks up broad ribbons of identical glass.
                    Rail(middle-side*(width*.5f-.016f),side*.021f,Vector3.up*(height*.5f),face,.062f,38+style);
                }else{
                    // R181. All opening types have a single doorway first.
                    // Store tint in three high fractional bits, bay in the remainder.
                    if(height<1.86f){
                        kind=Category(middle);counters[kind]++;display=0;
                        trade=(kind+.5f)*.125f;
                    }
                    style=trade;
                    float merch=(kind+(display==0?.125f:display==2?.875f:.375f))*.125f;
                    display++;
                    for(int k=0;k<4;k++)u[j+k].x=26+merch;
                    // One mounting bracket, folded fabric or anodised metal return,
                    // diffuser, sill board and recessed door upright per shop pane.
                    // Keep the sill and projections on the existing facade tile.
                    Vector3 top=middle+Vector3.up*(height*.5f+.064f);
                    float reach=.276f+.168f*style;
                    float rise=.052f+.10f*style;
                    if(height<1.86f){
                        // R179. Pair of stand-offs, brushed metal grip and a low kick plate.
                        Vector3 grip=middle+side*(width*.35f)-Vector3.up*.177f;
                        Rail(grip+Vector3.up*.212f,side*.032f,Vector3.up*.024f,face,.085f,38+style);
                        Rail(grip-Vector3.up*.212f,side*.032f,Vector3.up*.024f,face,.085f,38+style);
                        Rail(grip+face*.072f,side*.019f,Vector3.up*.243f,face,.039f,44+style);
                        Rail(middle-Vector3.up*(height*.5f+.197f),side*(width*.49f),Vector3.up*.174f,face,.039f,44+style);
                        // Single or triple display on either side. Position the new
                        // enamel faces just outside the original lettering and trim.
                        bool compact=true;
                        float handed=1;
                        int next=j+4;
                        while(next+3<nv&&(int)u[next].x!=26)next++;
                        if(next+3<nv&&Mathf.Abs(v[next].y-v[next+2].y)>1.86f){
                            Vector3 first=(v[next]+v[next+2])*.5f-middle;
                            compact=first.sqrMagnitude<2;handed=Mathf.Sign(Vector3.Dot(first,side));
                        }
                        var board=middle+face*.17f+side*((compact?.446f:1.433f)*handed);
                        board.y=5.662f;
                        Panel(board,side*(compact?1.026f:2.011f),face,.224f,(compact?46:45)+trade);
                        Panel(middle+face*.027f+Vector3.up*.29f,side*.246f,face,.048f,47+trade);
                        // Door panes are shorter than the adjacent shop glass.
                        // Fix a double-sided race pennant above the canopy.
                        Vector3 mount=top+side*(.36f*width)+Vector3.up*1.37f;
                        var up=Vector3.up;
                        Vector3 flag=mount+face*.814f;
                        Rail(mount+up*.693f,side*.035f,up*.032f,face,1.249f,38+style);
                        Rail(mount-up*.693f,side*.035f,up*.032f,face,1.249f,38+style);
                        Rail(flag-side*.035f,face*.404f,up*.663f,side,.072f,38+style);
                        for(int sign=-1;sign<=1;sign+=2){
                            int start=at;
                            Rail(flag+side*(sign*.042f),face*(-sign*.385f),up*.645f,side*sign,.015f,43+trade);
                            u[start].y=1;u[start+1].y=2;u[start+2].y=4;u[start+3].y=3;
                            for(int k=0;k<4;k++)u[start+4+k].y=u[start+k].y;
                        }
                    }
                    byte fixture=furnishing[pane++];
                    if(fixture!=0){
                        // Measured pavement datum is shared by these street tiles.
                        Vector3 ground=middle+face*.032f;ground.y=2.789f;
                        Vector3 up=Vector3.up;
                        if(fixture==2){
                            Rail(ground+up*.426f,side*.399f,up*.042f,face,.36f,20.68f);
                            for(int sign=-1;sign<=1;sign+=2)
                                Rail(ground+up*.194f+side*(sign*.286f)+face*.048f,side*.033f,up*.194f,face,.27f,38+style);
                            // A parcel or stack of field guides on one end only.
                            var parcel=ground+face*.099f+side*(style>.48f?.218f:-.218f);
                            if(kind==3||kind==5||kind==7){
                                for(int p=0;p<4;p++){
                                    var offset=side*((p%2)*.014f)+face*(p*.005f);
                                    Rail(parcel+up*(.486f+.036f*p)+offset,side*.123f,up*.018f,face,.167f,(p%2==0?23:38)+style);
                                }
                            }else{
                                Rail(parcel+up*.585f,side*.107f,up*.117f,face,.12f,23+style);
                                var handle=parcel+face*.054f+up*.732f;
                                Rail(handle+side*.054f,side*.007f,up*.032f,face,.013f,38+style);
                                Rail(handle-side*.054f,side*.007f,up*.032f,face,.013f,38+style);
                                Rail(handle+up*.034f,side*.061f,up*.006f,face,.013f,38+style);
                            }
                        }else{
                            Rail(ground+up*.183f,side*.318f,up*.183f,face,.328f,20.26f);
                            Rail(ground+up*.363f,side*.336f,up*.028f,face,.344f,38+style);
                            // Two-sided folded lanceolate leaves with an opaque silhouette.
                            // Root, left shoulder, crown and right shoulder form each blade.
                            for(int l=0;l<leaves;l++){
                                float azimuth=l*2.4f+style*6;
                                float x=Mathf.Cos(azimuth),z=Mathf.Sin(azimuth);
                                float growth=Mathf.Repeat(style*3+l*.391f,1);
                                var root=ground+up*.386f+face*.176f+side*((l%3-1)*.171f);
                                var span=(side*z-face*x)*(.037f+.026f*growth);
                                var lean=(side*x+face*z)*(.139f-.079f*growth);
                                var riseLeaf=up*(.165f+.228f*growth);
                                var shoulder=root+riseLeaf*.56f+lean*.30f;
                                int start=at;
                                v[at]=root;v[at+1]=shoulder-span;
                                v[at+2]=root+riseLeaf+lean;v[at+3]=shoulder+span;
                                var normal=(up*.59f-side*x-face*z).normalized;
                                float leaf=(style<.43f?9:7)+.15f+.32f*growth;
                                for(int r=0;r<4;r++){
                                    n[at]=normal;
                                    u[at++]=new Vector2(leaf+(r==2?.47f:r==0?0:.21f),0);
                                }
                                index[nt++]=start;index[nt++]=start+1;index[nt++]=start+2;
                                index[nt++]=start;index[nt++]=start+2;index[nt++]=start+3;
                            }
                        }
                    }
                    Rail(top,side*(width*.5f+.004f),Vector3.up*.039f,face,reach,40+style);
                    Rail(top+face*(reach-.016f)-Vector3.up*rise,side*(width*.5f+.004f),Vector3.up*(rise-.003f),face,.034f,41+style);
                    Rail(top-Vector3.up*(2*rise+.012f)+face*(reach-.013f),side*(width*.5f-.025f),Vector3.up*.012f,face,.031f,42+style);
                    Rail(middle+side*(width*.5f-.014f),side*.018f,Vector3.up*(height*.5f),face,.076f,38+style);
                    Rail(middle+Vector3.up*(height*.26f),side*(width*.5f-.015f),Vector3.up*.0175f,face,.037f,38+style);
                }
                Rail(middle-Vector3.up*(height*.5f-.004f),side*(width*.5f+.01f),Vector3.up*(high?.029f:.04f),face,high?.137f:.083f,37+tint);
                if(high){
                    Rail(middle+side*(width*(tint>.5f?.18f:-.14f)),side*.014f,Vector3.up*height*.5f,face,.047f,38+tint);
                }else{
                    Rail(middle+Vector3.up*(height*.5f-.03f),side*(width*.5f-.028f),Vector3.up*.017f,face,.062f,39+tint);
                }
                j+=step-1;
            }
            if(at!=limit||nt!=index.Length)return;
            m.vertices=v;m.normals=n;m.uv=u;m.triangles=index;
            if(high)Upper+=windows;else {Shops+=windows;Blades+=countBlades;}
            boxes+=boxesHere;seats+=seatsHere;
            DetailTriangles+=profiles*faces.Length/3+boxesHere*leaves*2+panels*2;
        }
        // World-space folds. Two non-repeating ridge lines above the
        // city. The near skirt stays outside the driveable course.
        // R181. Match only the independent legacy shop overlays whose mesh
        // intersects the new bays. Building shells and the road use other roots.
        static readonly string[] obsoleteFascias={
            "Shop0_0247",
            "Shop10_0293",
            "Shop11_0258",
            "Shop11_0270",
            "Shop11_0306",
            "Shop1_0260",
            "Shop1_0284",
            "Shop1_0296",
            "Shop1_0308",
            "Shop2_0273",
            "Shop2_0321",
            "Shop3_0250",
            "Shop3_0262",
            "Shop4_0251",
            "Shop5_0288",
            "Shop5_0300",
            "Shop5_0324",
            "Shop6_0265",
            "Shop6_0301",
            "Shop6_0325",
            "Shop7_0254",
            "Shop7_0266",
            "Shop7_0290",
            "Shop7_0302",
            "Shop7_0326",
            "Shop8_0279",
            "Shop8_0315",
            "Shop9_0256",
            "Shop9_0292",
            "Shop9_0304",
            "Shop9_0328",
        };
        readonly System.Collections.Generic.List<MeshRenderer> oldShops=new System.Collections.Generic.List<MeshRenderer>(31);
        void Reconcile(Scene scene,LoadSceneMode mode){
            if(!scene.isLoaded||scene.name!="RaceTest_NewTrack_2500")return;
            foreach(var root in scene.GetRootGameObjects()){
                if(root.name!="NEW_R05_City")continue;
                int matched=0;
                foreach(string key in obsoleteFascias){
                    var shop=root.transform.Find(key);
                    if(!shop)continue;
                    var front=shop.Find("Near");
                    if(!front||!front.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh||
                       !key.StartsWith(filter.sharedMesh.name+"_",System.StringComparison.Ordinal)||
                       !front.TryGetComponent<MeshRenderer>(out var renderer))continue;
                    matched++;
                    if(!renderer.enabled)continue;
                    oldShops.Add(renderer);
                    renderer.enabled=false;
                }
                Debug.Log($"R181 overlap matched={matched} inactive={oldShops.Count} checked={Shops}");
            }
        }
        public void Build(Transform root){
            if(Shops==216 && Blades==68){
                for(int i=0;i<SceneManager.sceneCount;i++)Reconcile(SceneManager.GetSceneAt(i),LoadSceneMode.Single);
                SceneManager.sceneLoaded+=Reconcile;
            }
            var atlas=Resources.Load<Texture2D>("R181Shops");
            Shader.SetGlobalTexture(AtlasID,atlas?atlas:Texture2D.grayTexture);
            Debug.Log($"R181 shops atlas={(atlas?atlas.width:0)} rows={string.Join(",",counters)} signs={Blades} parcels={seats} addedTriangles={40*seats+4*Blades}");
            var shader=Shader.Find("VRRacing/R172Ridge");
            if(!shader)shader=Resources.Load<Shader>("R172Ridge");
            if(!shader||!shader.isSupported)return;
            const int segments=448,levels=6;
            int stride=segments+1,rows=levels+1;
            var positions=new Vector3[2*stride*rows];
            var uv=new Vector2[positions.Length];
            var tri=new int[2*segments*levels*6];
            int cursor=0;
            for(int band=0;band<2;band++){
                // Far band first for alpha compositing.
                for(int j=0;j<=segments;j++){
                    float angle=(j%segments)*(Mathf.PI*2/segments);
                    float x=Mathf.Cos(angle),z=Mathf.Sin(angle),s=band*67+5;
                    float Noise(float rate)=>Mathf.PerlinNoise(31+x*rate+s,48+z*rate);
                    float loft=Noise(5.2f)*.51f+Noise(13.7f)*.29f+Noise(38.3f)*.147f+Noise(67)*.053f;
                    float top=(band==0?99:49)+loft*(band==0?209:115);
                    float reach=(band==0?676:475)+64*Noise(3.7f);
                    for(int l=0;l<rows;l++){
                        float t=l/(float)levels;
                        float fold=(1-t)*(11*Noise(23)+19*Noise(5));
                        float r=reach-(1-t)*(87+55*loft)+fold;
                        int idx=(band*rows+l)*stride+j;
                        positions[idx]=new Vector3(1400+x*r+z*fold,Mathf.Lerp(-16,top,t),372+z*r-x*fold);
                        uv[idx]=new Vector2(t,band);
                        if(j==segments||l==levels)continue;
                        tri[cursor++]=idx;tri[cursor++]=idx+stride;tri[cursor++]=idx+1;
                        tri[cursor++]=idx+1;tri[cursor++]=idx+stride;tri[cursor++]=idx+stride+1;
                    }
                }
            }
            RidgeTriangles=tri.Length/3;
            ridge=new Mesh{name="R172 rain divide",vertices=positions,uv=uv,triangles=tri};
            ridge.RecalculateNormals();ridge.UploadMeshData(true);
            var g=new GameObject("R172 distant ridge profiles");
            g.transform.SetParent(root,false);
            g.AddComponent<MeshFilter>().sharedMesh=ridge;
            draw=g.AddComponent<MeshRenderer>();draw.enabled=false;
            material=new Material(shader);draw.sharedMaterial=material;
            draw.shadowCastingMode=ShadowCastingMode.Off;draw.receiveShadows=false;
            draw.lightProbeUsage=LightProbeUsage.Off;draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
            Debug.Log($"R180 planters={boxes} benches={seats} leafBlades={boxes*14} furnishingTriangles={48*boxes+30*seats}");
            Debug.Log($"R179 kerbs={kerbs} drains={drains} grips={Blades} addedTriangles={40*Blades}");
            Debug.Log($"R177 City canopy={Shops} blades={Blades} uprights={Upper+Shops} faces={DetailTriangles}");
            Debug.Log($"R172 city upper={Upper} shops={Shops} trim={DetailTriangles} ridges={RidgeTriangles}");
        }
        public void Update(bool xr){
            if(!draw)return;
            bool on=R171Event.City>.001f;
            if(on!=draw.enabled)draw.enabled=on;
            RidgeVisible=on;
            int quality=xr||R160Quality.Tier==0?0:R172Quality.Ultra?2:1;
            if(quality!=last){
                last=quality;Shader.SetGlobalFloat(CityLevel,quality);
            }
        }
        static readonly int CityLevel=Shader.PropertyToID("_R172CityLevel");
        int last=-1;
        public void Release(){
            SceneManager.sceneLoaded-=Reconcile;
            foreach(var renderer in oldShops)if(renderer)renderer.enabled=true;
            oldShops.Clear();
            if(ridge)Object.Destroy(ridge);
            if(material)Object.Destroy(material);
            RidgeVisible=false;Shader.SetGlobalFloat(CityLevel,0);Shader.SetGlobalTexture(AtlasID,null);
        }
    }
}
