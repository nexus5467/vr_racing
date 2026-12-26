using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace VRRacing.Desktop
{
    // One R8 atlas for the 12 display interiors. No dependency on a depth
    // prepass, screen-space history, eye index or the racing camera.
    public sealed class R151Contact : MonoBehaviour
    {
        static readonly int Cavities=Shader.PropertyToID("_R151Cavities");
        static readonly int Strength=Shader.PropertyToID("_R151Strength");
        static readonly int Segment=Shader.PropertyToID("_R151DoorSegment");
        static readonly int Swing=Shader.PropertyToID("_R151Swing");
        static readonly int Wheels=Shader.PropertyToID("_R151Wheels");
        Texture3D atlas;
        public void Setup(R147Catalogue book)
        {
            Shader.SetGlobalFloat(Strength,0);
            Shader.SetGlobalVector(Swing,Vector4.zero);
            // Wheel nodes are not at identical lateral and longitudinal offsets
            // between models. Encode positive distances for each axle.
            var track=new Vector4[12];
            for(int i=0;i<track.Length;i++){
                var root=book.cars[i].root;
                float gap=0;int count=0;
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    if(!f.sharedMesh || !(i==0?f.name=="Exhibit 5":f.name.StartsWith("Wheel_")))continue;
                    var bounds=f.sharedMesh.bounds;
                    var p=root.InverseTransformPoint(f.transform.TransformPoint(bounds.center));
                    if(Mathf.Abs(p.x)<.5f||Mathf.Abs(p.z)<.9f)continue;
                    var scale=root.worldToLocalMatrix*f.transform.localToWorldMatrix;
                    var half=bounds.extents;
                    float r=Mathf.Abs(scale.m10)*half.x+Mathf.Abs(scale.m11)*half.y+Mathf.Abs(scale.m12)*half.z;
                    // Rotated front wheels on the two coupes have a large AABB.
                    // For a round tyre project the radial axes as an ellipse
                    // instead of using the corner of the rotated bounds.
                    if(i==9||i==10){
                        var axes=new Vector3(scale.m10*half.x,scale.m11*half.y,scale.m12*half.z);
                        r=axes.magnitude;
                    }
                    gap+=p.y-r;count++;
                    bool front=p.z>0;
                    track[i][front?0:2]+=Mathf.Abs(p.x)*.5f;
                    track[i][front?1:3]+=Mathf.Abs(p.z)*.5f;
                }
                if(count==4){
                    // The room floor is at Y=0. Allow a small tread compression.
                    float offset=Mathf.Clamp(gap*.25f+(i==0?.005f:.002f),0,.115f);
                    root.position-=Vector3.up*offset;
                    Debug.Log($"R151 footprint {i} {track[i]:F3} drop={offset:F4}m");
                }else{
                    track[i]=new Vector4(.8f,1.35f,.8f,1.35f);
                    Debug.LogWarning($"R151 wheel fallback {i} count={count}");
                }
            }
            Shader.SetGlobalVectorArray(Wheels,track);
            if(!SystemInfo.supports3DTextures||!SystemInfo.SupportsTextureFormat(TextureFormat.R8)
                ||SystemInfo.maxTexture3DSize<288)return;
            var asset=Resources.Load<TextAsset>("R151Contact");
            if(!asset)return;
            try{
                const int w=288,h=160,d=224;
                var pixels=new byte[w*h*d];
                using(var packed=new MemoryStream(asset.bytes,false))
                using(var source=new DeflateStream(packed,CompressionMode.Decompress)){
                    int at=0;
                    while(at<pixels.Length){
                        int n=source.Read(pixels,at,pixels.Length-at);
                        if(n<=0)throw new InvalidDataException("short volume");
                        at+=n;
                    }
                    if(source.ReadByte()!=-1)throw new InvalidDataException("unexpected volume size");
                }
                atlas=new Texture3D(w,h,d,TextureFormat.R8,false){
                    name="Gallery cabin contact",wrapMode=TextureWrapMode.Clamp,
                    filterMode=FilterMode.Bilinear,anisoLevel=0};
                atlas.SetPixelData(pixels,0);atlas.Apply(false,true);
                Shader.SetGlobalTexture(Cavities,atlas);
                Shader.SetGlobalFloat(Strength,1);
                Debug.Log("R151 contact atlas 12 cabins R8 "+pixels.Length);
            }catch(IOException ex){
                Debug.LogWarning("Contact volume disabled "+ex.Message);
            }finally{Resources.UnloadAsset(asset);}
        }
        // The exhibition permits only one open door. Send the actual segment
        // rather than a second per-eye projector or a fixed shadow decal.
        public static void Door(int id,Transform hinge,float length,float angle)
        {
            var a=hinge.position;
            var b=a-hinge.forward*length;
            Shader.SetGlobalVector(Segment,new Vector4(a.x,a.z,b.x,b.z));
            Shader.SetGlobalVector(Swing,new Vector4(id,Mathf.SmoothStep(0,1,angle/54),id==9||id==10?1:-1,0));
        }
        void OnDestroy()
        {
            Shader.SetGlobalFloat(Strength,0);
            Shader.SetGlobalVector(Swing,Vector4.zero);
            Shader.SetGlobalTexture(Cavities,null);
            if(atlas)Destroy(atlas);
        }
    }
}
