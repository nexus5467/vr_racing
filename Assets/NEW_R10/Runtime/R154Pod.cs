using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Fit once, before R150Cabins/R11Cabins derive their private cockpit meshes.
    // Only the current Rally gets a new shell. Its vertex numbers, material slots
    // and coordinate systems remain intact for the doors, wipers and seat edits.
    [DisallowMultipleComponent]
    public sealed class R154Pod : MonoBehaviour
    {
        public MeshRenderer Hardware {get; private set;}
        public MeshRenderer Emitters {get; private set;}
        public bool Mounted {get; private set;}
        public int BodyTriangles {get; private set;}
        public int OpticTriangles {get; private set;}
        public int MudTriangles {get; private set;}

        MeshFilter body,frontFilter;
        Mesh original,fullFront,shell,main,bar,projectors;

        public static R154Pod Fit(Transform root,MeshRenderer optics)
        {
            if(!root)return null;
            if(root.TryGetComponent<R154Pod>(out var installed))return installed;
            MeshFilter target=null;
            foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                if(f.name!="Body"||!f.sharedMesh||f.sharedMesh.vertexCount!=90848)continue;
                target=f;
                break;
            }
            if(!target||!target.TryGetComponent<MeshRenderer>(out var paint))return null;
            var source=target.sharedMesh;
            var slots=paint.sharedMaterials;
            if(!source.isReadable||source.subMeshCount!=18||slots.Length<5||
               source.GetIndexCount(1)!=46296*3||source.GetIndexCount(2)!=1214*3||
               source.GetIndexCount(4)!=1090*3)return null;

            // An installation without the optional R152 optics can still remove
            // the original lenses. Never leave floating projectors on a mismatch.
            if(!optics){
                var child=root.Find("R152 front optics 5")??root.Find("R153 Front 5");
                if(child)optics=child.GetComponent<MeshRenderer>();
            }
            MeshFilter lamps=optics?optics.GetComponent<MeshFilter>():null;
            Mesh lens=lamps?lamps.sharedMesh:null;
            if(optics&&(!optics.transform.IsChildOf(root)||!lens||!lens.isReadable||
                         lens.vertexCount!=5452||lens.subMeshCount!=1||lens.GetIndexCount(0)!=7530*3))return null;

            var pod=root.gameObject.AddComponent<R154Pod>();
            pod.body=target;
            pod.original=source;
            pod.frontFilter=lamps;
            pod.fullFront=lens;
            pod.shell=Instantiate(source);
            pod.shell.name=source.name; // Keep the model identifier used by R154Livery.
            if(lens){
                pod.main=Instantiate(lens);
                pod.main.name="R154 permanent headlamps";
            }
            if(!pod.Split(source,pod.shell,false,out pod.bar)||
                (lens&&!pod.Split(lens,pod.main,true,out pod.projectors))){
                Debug.LogWarning("R154 unexpected Rally mesh layout, retaining complete factory lighting");
                Destroy(pod);
                return null;
            }
            target.sharedMesh=pod.shell;
            pod.Hardware=Part(target,pod.bar,new[]{slots[1],slots[2],slots[4]});
            if(lens){
                lamps.sharedMesh=pod.main;
                pod.Emitters=Part(lamps,pod.projectors,new[]{optics.sharedMaterial});
            }
            pod.SetMounted(true);
            return pod;
        }

        // Measured in RallyHatchback_Body space. The two bumper brackets start
        // below the rail. The central plate (same grip material) ends at y=.462.
        // The optical z gap is present in both stand and racing coordinates.
        static bool IsBar(Vector3 v,int slot)
        {
            switch(slot){
                case 1:return v.z>2.145f;                 // housings and bright rims
                case 2:return v.z>2.03f&&v.y>.47f;      // rail, brackets and feet
                case 4:return v.z>2.2f;                  // original clear covers
                default:return v.z>2.1f;                 // R152 inserts
            }
        }

        static bool IsFlap(Vector3 v)
        {
            float x=Mathf.Abs(v.x);
            return x>=.659f&&x<=.886f&&v.y>=.059f&&v.y<=.331f&&
                ((v.z>.954f&&v.z<.966f)||(v.z>-1.646f&&v.z< -1.634f));
        }

        bool Split(Mesh source,Mesh fixedPart,bool optics,out Mesh removable)
        {
            removable=null;
            var slots=optics?new[]{0}:new[]{1,2,4};
            var expected=optics?new[]{2960}:new[]{896,308,560};
            var groups=new List<int>[slots.Length];
            var vertexIds=new List<int>(2200);
            var remap=new Dictionary<int,int>(2200);
            int Map(int originalId){
                if(!remap.TryGetValue(originalId,out int local)){
                    local=vertexIds.Count;
                    vertexIds.Add(originalId);
                    remap.Add(originalId,local);
                }
                return local;
            }
            // Decode attributes into temporary native storage once. Only the
            // detached assembly gets compact buffers, never a second full body.
            using(var data=Mesh.AcquireReadOnlyMeshData(source))
            using(var scratch=new NativeArray<Vector3>(source.vertexCount,Allocator.TempJob,NativeArrayOptions.UninitializedMemory)){
                var mesh=data[0];
                mesh.GetVertices(scratch);
                for(int k=0;k<slots.Length;k++){
                    int slot=slots[k];
                    var group=groups[k]=new List<int>(expected[k]*3);
                    int[] tris=source.GetTriangles(slot);
                    int keep=0;
                    for(int j=0;j<tris.Length;j+=3){
                        int a=tris[j],b=tris[j+1],c=tris[j+2];
                        var p=scratch[a];
                        if(IsBar(p,slot)&&IsBar(scratch[b],slot)&&IsBar(scratch[c],slot)){
                            group.Add(Map(a));group.Add(Map(b));group.Add(Map(c));
                            continue;
                        }
                        if(slot==1&&IsFlap(p)&&IsFlap(scratch[b])&&IsFlap(scratch[c])){
                            // Preserve the seat/lever triangle runs used at close range.
                            b=c=a;
                            MudTriangles++;
                        }
                        tris[keep++]=a;tris[keep++]=b;tris[keep++]=c;
                    }
                    if(group.Count!=expected[k]*3||(slot==1&&MudTriangles!=176))return false;
                    fixedPart.SetTriangles(tris,0,keep,slot,false);
                    if(optics)OpticTriangles=group.Count/3;
                    else BodyTriangles+=group.Count/3;
                }
                int count=vertexIds.Count;
                var pos=new Vector3[count];
                var normal=new Vector3[count];
                for(int i=0;i<count;i++)pos[i]=scratch[vertexIds[i]];
                mesh.GetNormals(scratch);
                for(int i=0;i<count;i++)normal[i]=scratch[vertexIds[i]];
                removable=new Mesh{name=optics?"R154 four auxiliary projectors":"R154 four lamps and mounting rail",
                    vertices=pos,normals=normal,subMeshCount=slots.Length};
                if(optics){
                    var uv=new List<Vector4>(source.vertexCount);
                    source.GetUVs(0,uv);
                    var channels=new Vector4[count];
                    for(int i=0;i<count;i++)channels[i]=uv[vertexIds[i]];
                    removable.SetUVs(0,channels);
                }
                else if(mesh.HasVertexAttribute(VertexAttribute.TexCoord0)){
                    mesh.GetUVs(0,scratch);
                    var channels=new Vector2[count];
                    for(int i=0;i<count;i++)channels[i]=scratch[vertexIds[i]];
                    removable.uv=channels;
                }
                for(int k=0;k<groups.Length;k++)removable.SetTriangles(groups[k],k,false);
                removable.RecalculateBounds();
                removable.UploadMeshData(true);
            }
            // The cockpit still needs to read shell vertices; the front insert
            // will never be edited again, even when toggling the accessory.
            if(optics)fixedPart.UploadMeshData(true);
            return true;
        }

        static MeshRenderer Part(MeshFilter parent,Mesh geo,Material[] mats)
        {
            var node=new GameObject(geo.name){layer=parent.gameObject.layer};
            node.transform.SetParent(parent.transform,false);
            node.AddComponent<MeshFilter>().sharedMesh=geo;
            var renderer=node.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=mats;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            return renderer;
        }

        public void SetMounted(bool mounted)
        {
            Mounted=mounted;
            // R10Fleet independently suppresses exterior draws in the cockpit.
            if(Hardware)Hardware.enabled=mounted;
            if(Emitters)Emitters.enabled=mounted;
        }

        void OnDestroy()
        {
            if(body&&body.sharedMesh==shell)body.sharedMesh=original;
            if(frontFilter&&frontFilter.sharedMesh==main)frontFilter.sharedMesh=fullFront;
            if(Hardware)Destroy(Hardware.gameObject);
            if(Emitters)Destroy(Emitters.gameObject);
            if(shell)Destroy(shell);
            if(main)Destroy(main);
            if(bar)Destroy(bar);
            if(projectors)Destroy(projectors);
        }
    }
}
