using UnityEngine;
using UnityEngine.Rendering;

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
        public R172City(){Blades=Upper=Shops=DetailTriangles=RidgeTriangles=0;RidgeVisible=false;}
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
        static void Fit(Mesh m,Vector3[] v,Vector3[] n,Vector2[] u,bool high){
            int count=0,step=high?24:4;
            for(int j=0;j<u.Length;j++)if((int)u[j].x==26)count++;
            if(count==0||count%step!=0)return;
            int windows=count/step,profiles=windows*(high?3:7);
            int countBlades=0;
            if(!high)for(int j=0;j+3<v.Length;j++){
                if((int)u[j].x!=26)continue;
                if(Mathf.Abs(v[j].y-v[j+2].y)<1.86f)countBlades++;
                j+=3;
            }
            profiles+=countBlades*9;
            int nv=v.Length,limit=nv+profiles*8;
            if(limit>65535)return;
            int[] index=m.triangles;
            int nt=index.Length;
            System.Array.Resize(ref index,nt+profiles*faces.Length);
            System.Array.Resize(ref v,limit);
            System.Array.Resize(ref n,limit);
            System.Array.Resize(ref u,limit);
            int at=nv;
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
                            Rail(flag+side*(sign*.042f),face*.385f,up*.645f,side*sign,.015f,43+style);
                            u[start].y=1;u[start+1].y=2;u[start+2].y=4;u[start+3].y=3;
                            for(int k=0;k<4;k++)u[start+4+k].y=u[start+k].y;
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
            DetailTriangles+=profiles*faces.Length/3;
        }
        // World-space folds. Two non-repeating ridge lines above the
        // city. The near skirt stays outside the driveable course.
        public void Build(Transform root){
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
            if(ridge)Object.Destroy(ridge);
            if(material)Object.Destroy(material);
            RidgeVisible=false;Shader.SetGlobalFloat(CityLevel,0);
        }
    }
}
