#if UNITY_EDITOR
using UnityEngine;
using UnityEditor.SceneManagement;
using Unity.Collections;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;

// NEW R14.6 Static sunlight. The depth coordinate is world height along the solar ray.
// Rebuild after changing the sun, route, static geometry or street tiles.
public static class R146Bake {
    const int W=2048,H=3584;
    static readonly ushort[] depth=new ushort[W*H];
    static Vector2 slope;
    static Vector3 Project(Vector3 v,bool city){
        float x=v.x-v.y*slope.x,z=v.z-v.y*slope.y;
        if(city)return new Vector3((x-1080)*W/768-.5f,(z-96)*1536/576-.5f,v.y);
        return new Vector3((x+1640)*W/2440-.5f,(z+450)*2048/1900+1535.5f,v.y);
    }

    static void Raster(Vector3 a,Vector3 b,Vector3 c,bool city){
        float ax=a.x,ay=a.y;
        float bx=b.x-ax,by=b.y-ay,cx=c.x-ax,cy=c.y-ay;
        float det=bx*cy-by*cx;
        if(Mathf.Abs(det)<.000001f)return;
        int x0=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(ax,Mathf.Min(b.x,c.x))));
        int x1=Mathf.Min(W-1,Mathf.FloorToInt(Mathf.Max(ax,Mathf.Max(b.x,c.x))));
        int y0=Mathf.Max(city?0:1536,Mathf.CeilToInt(Mathf.Min(ay,Mathf.Min(b.y,c.y))));
        int y1=Mathf.Min(city?1535:H-1,Mathf.FloorToInt(Mathf.Max(ay,Mathf.Max(b.y,c.y))));
        float inv=1/det;
        for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
            float u=((x-ax)*cy-(y-ay)*cx)*inv;
            float v=((y-ay)*bx-(x-ax)*by)*inv;
            if(u<0||v<0||u+v>1)continue;
            int h=Mathf.Clamp(Mathf.RoundToInt((a.z+(b.z-a.z)*u+(c.z-a.z)*v+100)*54),0,65535);
            int index=y*W+x;
            if(h>depth[index])depth[index]=(ushort)h;
        }
    }

    public static void Export(){
        System.Array.Clear(depth,0,depth.Length);
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/RaceTest_NewTrack_2500.unity");
        var sun=RenderSettings.sun;
        if(!sun)foreach(var l in Object.FindObjectsOfType<Light>())if(l.type==LightType.Directional){sun=l;break;}
        var L=-sun.transform.forward;
        slope=new Vector2(L.x,L.z)/L.y;
        var roots=new HashSet<string>{"CitySite_Buildings_Random","Sixpercentstreet","MountainWhitebox","StoneForest_Pillars","Track_2500_Greybox","NEW_R05_City","ExitApproach_1300m","EntryApproach_550m","StoneForest_Track","NEW_R06_Forest","ExitPiers"};
        foreach(var root in scene.GetRootGameObjects()){
            if(!roots.Contains(root.name)&&!root.name.StartsWith("CitySite"))continue;
            int faces=0;
            var materials=new HashSet<string>();
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)){
                if(!r.enabled||!r.gameObject.activeInHierarchy||!r.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)continue;
                foreach(var m in r.sharedMaterials)if(m)materials.Add(m.shader.name+" "+m.name);
                if(r.bounds.size.y<.25f||r.name=="Far"||r.name.Contains("Shaft")||r.name.Contains("Mist")||r.name.Contains("Cloud")||r.name.Contains("Beam"))continue;
                var mesh=filter.sharedMesh;
                bool city=r.bounds.center.x>950;
                using(var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh)){
                    var m=data[0];
                    using(var verts=new NativeArray<Vector3>(m.vertexCount,Allocator.TempJob)){
                        m.GetVertices(verts);
                        var matrix=r.localToWorldMatrix;
                        var p=new Vector3[m.vertexCount];
                        for(int j=0;j<p.Length;j++)p[j]=Project(matrix.MultiplyPoint3x4(verts[j]),city);
                        for(int j=0;j<m.subMeshCount;j++){
                            var sub=m.GetSubMesh(j);
                            if(sub.topology!=MeshTopology.Triangles)continue;
                            using(var ids=new NativeArray<int>(sub.indexCount,Allocator.TempJob)){
                                m.GetIndices(ids,j,true);
                                for(int k=0;k<ids.Length;k+=3)
                                    Raster(p[ids[k]],p[ids[k+1]],p[ids[k+2]],city);
                                faces+=ids.Length/3;
                            }
                        }
                    }
                }
            }
            Debug.Log("R146 bake "+root.name+" "+faces+" "+string.Join("|",materials));
        }
        const string folder="Assets/NEW_R10/Resources/";
        using(var r=new BinaryReader(File.OpenRead(folder+"R10Places.bytes"))){
            while(r.BaseStream.Position<r.BaseStream.Length){
                int kind=r.ReadInt32(),n=r.ReadInt32(),count=r.ReadInt32();
                if(kind==2||kind==3){r.BaseStream.Seek(28*n+4*count,SeekOrigin.Current);continue;}
                var p=new Vector3[n];
                bool city=kind==0||kind==5;
                for(int i=0;i<n;i++){
                    p[i]=Project(new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()),city);
                    r.ReadSingle();r.ReadSingle();r.ReadSingle();r.ReadSingle();
                }
                for(int i=0;i<count;i+=3)Raster(p[r.ReadInt32()],p[r.ReadInt32()],p[r.ReadInt32()],city);
            }
        }
        using(var b=new BinaryWriter(File.Create(folder+"R146Sun.bytes"))){
            b.Write(slope.x);b.Write(slope.y);b.Write(W);b.Write(H);
            using(var deflate=new DeflateStream(b.BaseStream,System.IO.Compression.CompressionLevel.Optimal)){
                var bytes=new byte[depth.Length*2];
                System.Buffer.BlockCopy(depth,0,bytes,0,bytes.Length);
                deflate.Write(bytes,0,bytes.Length);
            }
        }
        Debug.Log("R146 sunlight baked "+slope.ToString("F6"));
    }
}
#endif
