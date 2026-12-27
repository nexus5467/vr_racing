// NEW R14.28. R08 panel normals live in their own assets. For three FBX
// imports only, smooth selected duplicated corners on private render meshes.
// Never write a shared prefab, a collider, an index, a UV or a tangent.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VRRacing.Desktop
{
    [DisallowMultipleComponent]
    public sealed class R168Polish : MonoBehaviour
    {
        static readonly bool Probe=Array.IndexOf(Environment.GetCommandLineArgs(),"-r160probe")>=0;
        readonly List<(MeshFilter filter,Mesh source,Mesh copy)> copies =
            new List<(MeshFilter,Mesh,Mesh)>(9);
        internal static void Fit(Transform car,int slot){
            if(!car||slot<1||slot>11||(!Probe&&slot<=8)||car.TryGetComponent<R168Polish>(out _))return;
            var src=Resources.Load<TextAsset>("R168Polish");
            if(!src)return;
            car.gameObject.AddComponent<R168Polish>().Apply(slot,src.bytes);
        }
        static Vector3 Position(BinaryReader b)=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
        void Apply(int slot,byte[] bytes){
            int fitted=0,changed=0;
            var filters=GetComponentsInChildren<MeshFilter>();
            using(var b=new BinaryReader(new MemoryStream(bytes,false))){
                if(b.ReadInt32()!=168)return;
                int count=b.ReadInt32();
                for(int j=0;j<count;j++){
                    int s=b.ReadInt32(),size=b.ReadInt32(),n=b.ReadInt32();
                    string label=b.ReadString();
                    var first=Position(b);var middle=Position(b);var last=Position(b);
                    long end=b.BaseStream.Position+10L*n;
                    if(n<0||n>size||end>b.BaseStream.Length)return;
                    if(s==slot)foreach(var f in filters){
                        if(f.name!=label)continue;
                        var mesh=f.sharedMesh;
                        if(!mesh||!mesh.isReadable||mesh.vertexCount!=size)continue;
                        // R08's one embedded sample is only checked in QA.
                        if(s>8){
                            var p=mesh.vertices;
                            if((p[0]-first).sqrMagnitude>1e-8f||(p[size/2]-middle).sqrMagnitude>1e-8f||
                               (p[size-1]-last).sqrMagnitude>1e-8f)continue;
                        }
                        var normals=mesh.normals;
                        if(normals.Length!=size)continue;
                        int edits=0;
                        for(int i=0;i<n;i++){
                            int k=b.ReadInt32();
                            var normal=new Vector3(b.ReadInt16(),b.ReadInt16(),b.ReadInt16()).normalized;
                            if((uint)k>=(uint)size)continue;
                            if(s<=8){
                                if((normals[k]-normal).sqrMagnitude<1e-6f)edits++;
                                continue;
                            }
                            if(Vector3.Dot(normal,normals[k])<.90f)continue;
                            var blend=Vector3.Lerp(normals[k],normal,.82f).normalized;
                            if((blend-normals[k]).sqrMagnitude<1e-8f)continue;
                            normals[k]=blend;edits++;
                        }
                        if(edits!=0){
                            fitted++;changed+=edits;
                            if(s>8){
                                var copy=Instantiate(mesh);
                                copy.name=mesh.name;
                                copy.normals=normals;
                                // R150Shell still needs the original topology for its near LOD.
                                copies.Add((f,mesh,copy));f.sharedMesh=copy;
                            }
                        }
                        break;
                    }
                    b.BaseStream.Position=end;
                }
            }
            if(Probe)Debug.Log($"R168 SURFACE slot={slot} panels={fitted} verifiedOrAdjusted={changed} clones={copies.Count}");
        }
        void OnDestroy(){
            foreach(var p in copies){
                if(p.filter&&p.filter.sharedMesh==p.copy)p.filter.sharedMesh=p.source;
                if(p.copy)Destroy(p.copy);
            }
        }
    }
}
