using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

public static class R07Reef
{
    // Three nearest rest-pose samples. Fit only in the original submesh's own bind space.
    sealed class Neighbors
    {
        readonly Vector3[] points;
        readonly int[] order;
        public Neighbors(Vector3[] p)
        {
            points=p;
            order=Enumerable.Range(0,p.Length).ToArray();
            Build(0,p.Length,0);
        }
        void Build(int lo,int hi,int axis)
        {
            if(hi-lo<2)return;
            Array.Sort(order,lo,hi-lo,Comparer<int>.Create((a,b)=>points[a][axis].CompareTo(points[b][axis])));
            int k=(lo+hi)/2;
            Build(lo,k,(axis+1)%3);
            Build(k+1,hi,(axis+1)%3);
        }
        readonly float[] dist=new float[3];
        readonly int[] idx=new int[3];
        void Visit(Vector3 p,int lo,int hi,int axis)
        {
            if(hi<=lo)return;
            int k=(lo+hi)/2;
            var q=points[order[k]];
            float d=(p-q).sqrMagnitude;
            if(d<dist[2])
            {
                int h=2;
                while(h>0 && d<dist[h-1]) { dist[h]=dist[h-1]; idx[h]=idx[h-1]; --h; }
                dist[h]=d; idx[h]=order[k];
            }
            float delta=p[axis]-q[axis];
            int n=(axis+1)%3;
            if(delta<0)
            {
                Visit(p,lo,k,n);
                if(delta*delta<dist[2]) Visit(p,k+1,hi,n);
            }
            else
            {
                Visit(p,k+1,hi,n);
                if(delta*delta<dist[2]) Visit(p,lo,k,n);
            }
        }
        readonly Dictionary<int,float> weights = new Dictionary<int,float>();
        public BoneWeight Weigh(Vector3 p,BoneWeight[] src)
        {
            for(int i=0;i<3;i++)dist[i]=float.PositiveInfinity;
            Visit(p,0,points.Length,0);
            weights.Clear();
            for(int i=0;i<3;i++)
            {
                var a=src[idx[i]];
                float f=1f/(dist[i]+1e-10f);
                void Sum(int n,float value)
                {
                    if(value<=0)return;
                    weights.TryGetValue(n,out var before);
                    weights[n]=before+value*f;
                }
                Sum(a.boneIndex0,a.weight0);Sum(a.boneIndex1,a.weight1);
                Sum(a.boneIndex2,a.weight2);Sum(a.boneIndex3,a.weight3);
            }
            var sel=weights.OrderByDescending(pair=>pair.Value).Take(4).ToArray();
            float total=sel.Sum(x=>x.Value);
            if(total<=0)throw new InvalidOperationException("Empty source bone weights.");
            float W(int id)=>id<sel.Length?sel[id].Value/total:0;
            int B(int id)=>id<sel.Length?sel[id].Key:0;
            return new BoneWeight {boneIndex0=B(0),boneIndex1=B(1),boneIndex2=B(2),boneIndex3=B(3),
                weight0=W(0),weight1=W(1),weight2=W(2),weight3=W(3)};
        }
    }
    public static void Fit(Transform root)
    {
        var parts=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var kit=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NEW_R07/Prefabs/NEW_R07_Leviathan.prefab");
        if(!kit)throw new InvalidOperationException("Missing the R07 plates prefab.");
        foreach(Transform part in kit.transform)
        {
            string target=part.name.Substring("Plates_".Length);
            var renderer=parts.Single(m=>m.sharedMesh && m.sharedMesh.name==target);
            var original=renderer.sharedMesh;
            string label="NEW_R07_"+part.name;
            if(renderer.transform.Find(label)) throw new InvalidOperationException("Plates already installed.");
            var mesh=UnityEngine.Object.Instantiate(part.GetComponent<MeshFilter>().sharedMesh);
            mesh.name=label;
            var local=mesh.vertices;
            var source=original.vertices;
            var src=original.boneWeights;
            if(src.Length!=source.Length||original.bindposes.Length!=renderer.bones.Length)
                throw new InvalidOperationException("Unsupported source rig on "+target);
            var tree=new Neighbors(source);
            var output=new BoneWeight[local.Length];
            for(int i=0;i<local.Length;i++)
            {
                local[i]*=.001f;
                output[i]=tree.Weigh(local[i],src);
            }
            mesh.vertices=local;
            mesh.boneWeights=output;
            mesh.bindposes=original.bindposes;
            mesh.RecalculateBounds();
            NEW_R07_Setup.Store(mesh);
            var go=new GameObject(label);
            go.layer=renderer.gameObject.layer;
            go.transform.SetParent(renderer.transform,false);
            var skin=go.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=mesh;
            skin.rootBone=renderer.rootBone;
            skin.bones=renderer.bones;
            skin.sharedMaterials=part.GetComponent<MeshRenderer>().sharedMaterials;
            skin.quality=renderer.quality;
            skin.shadowCastingMode=renderer.shadowCastingMode;
            skin.updateWhenOffscreen=renderer.updateWhenOffscreen;
            var bounds=renderer.localBounds;
            bounds.Expand(.024f);
            skin.localBounds=bounds;
            Undo.RegisterCreatedObjectUndo(go,"R07 attach "+target);
            Debug.Log("R07 SKIN "+target+" vertices="+mesh.vertexCount+" bones="+renderer.bones.Length);
        }
    }
}
