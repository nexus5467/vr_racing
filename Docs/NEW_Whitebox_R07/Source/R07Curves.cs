using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Refine the selected project's original static cabin in the editor.
// Topology is welded for curvature only. Each UV seam keeps independent vertices.
public static class R07Curves
{
    class Edge
    {
        public Vector3 firstNormal;
        public int count;
        public bool hard;
    }
    static long Pair(int a,int b) => ((long)Math.Min(a,b)<<32) | (uint)Math.Max(a,b);
    public static Mesh Refine(Mesh source)
    {
        var original = source.vertices;
        var uv = source.uv;
        var sourceNormals = source.normals;
        if (source.name != "Fer_Interior_NoWheel" || original.Length != 35936 || source.subMeshCount != 10 ||
            uv.Length != original.Length || sourceNormals.Length != original.Length || source.blendShapeCount > 0)
            throw new InvalidOperationException("R07 expects the original 812 interior with 10 material slots. No changes were applied.");
        var verts = new List<Vector3>(original);
        var tex = new List<Vector2>(uv);
        var normals = new List<Vector3>(sourceNormals);
        var lookup = new Dictionary<Vector3Int,int>();
        var index = new int[original.Length];
        var faces = new List<List<Vector3>>();
        var neighbors = new Dictionary<long,Edge>();
        var mids = new Dictionary<long,int>();
        var split = new Dictionary<long,Vector3>();
        var indices = new int[source.subMeshCount][];
        for (int i=0;i<index.Length;i++)
        {
            var key = Vector3Int.RoundToInt(original[i]*1000000f);
            if (!lookup.TryGetValue(key,out var v))
            {
                v = faces.Count;
                lookup.Add(key,v);
                faces.Add(new List<Vector3>());
            }
            index[i] = v;
        }
        void EdgeNormal(int i,int j,Vector3 normal)
        {
            long key = Pair(index[i],index[j]);
            if (!neighbors.TryGetValue(key,out var edge))
            {
                edge = new Edge { firstNormal=normal };
                neighbors.Add(key,edge);
            }
            edge.count++;
            edge.hard |= Vector3.Dot(edge.firstNormal,normal)<.59f;
        }
        for (int s=0;s<indices.Length;s++)
        {
            var tri = indices[s] = source.GetTriangles(s);
            for (int i=0;i<tri.Length;i+=3)
            {
                int a=tri[i], b=tri[i+1], c=tri[i+2];
                var n=Vector3.Cross(original[b]-original[a],original[c]-original[a]);
                if (n.sqrMagnitude < 1e-19f) continue;
                n /= n.magnitude;
                faces[index[a]].Add(n);
                faces[index[b]].Add(n);
                faces[index[c]].Add(n);
                EdgeNormal(a,b,n);
                EdgeNormal(b,c,n);
                EdgeNormal(c,a,n);
            }
        }
        Vector3 FilletNormal(int i,Vector3 seed)
        {
            Vector3 sum=Vector3.zero;
            foreach (var n in faces[index[i]])
                if (Vector3.Dot(n,seed)>.60f) sum+=n;
            return sum.sqrMagnitude>1e-5f?sum.normalized:seed.normalized;
        }
        for (int i=0;i<original.Length;i++) normals[i]=FilletNormal(i,normals[i]);
        int curved=0;
        float maximum=0;
        int Mid(int a,int b)
        {
            long key=Pair(a,b);
            if (mids.TryGetValue(key,out var i)) return i;
            var p=(original[a]+original[b])*.5f;
            var joint=Pair(index[a],index[b]);
            if (neighbors.TryGetValue(joint,out var e) && e.count==2 && !e.hard)
            {
                if (!split.TryGetValue(joint,out var q))
                {
                    var n=FilletNormal(a,e.firstNormal);
                    var m=FilletNormal(b,e.firstNormal);
                    var d=original[b]-original[a];
                    var offset=.125f*(Vector3.Dot(d,m)*m-Vector3.Dot(d,n)*n);
                    float cap = p.y>.75f && p.z>-.15f ? .00275f : .0018f;
                    offset=Vector3.ClampMagnitude(offset,Mathf.Min(d.magnitude*.087f,cap));
                    q=p+offset;
                    split.Add(joint,q);
                    if (offset.magnitude>.00001f) curved++;
                    maximum=Mathf.Max(maximum,offset.magnitude);
                }
                p=q;
            }
            i=verts.Count;
            mids.Add(key,i);
            verts.Add(p);
            tex.Add((uv[a]+uv[b])*.5f);
            Vector3 nn=normals[a]+normals[b];
            normals.Add(nn.sqrMagnitude>.0001f?nn.normalized:normals[a]);
            return i;
        }
        var mesh=new Mesh {name="NEW_R07_CabinCurves",indexFormat=IndexFormat.UInt32};
        for (int s=0;s<indices.Length;s++)
        {
            var previous=indices[s];
            var dst=indices[s]=new int[previous.Length*4];
            int j=0;
            for (int i=0;i<previous.Length;i+=3)
            {
                int a=previous[i],b=previous[i+1],c=previous[i+2];
                int ab=Mid(a,b),bc=Mid(b,c),ca=Mid(c,a);
                dst[j++]=a;dst[j++]=ab;dst[j++]=ca;
                dst[j++]=ab;dst[j++]=b;dst[j++]=bc;
                dst[j++]=ca;dst[j++]=bc;dst[j++]=c;
                dst[j++]=ab;dst[j++]=bc;dst[j++]=ca;
            }
        }
        mesh.SetVertices(verts);
        mesh.SetUVs(0,tex);
        mesh.SetNormals(normals);
        mesh.subMeshCount=indices.Length;
        for(int i=0;i<indices.Length;i++) mesh.SetTriangles(indices[i],i,false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        Debug.Log("R07 CURVE displacedEdges="+curved+" max_mm="+(maximum*1000f).ToString("F3")+" vertices="+verts.Count+" uv0="+tex.Count+" slots="+indices.Length);
        return mesh;
    }
}
