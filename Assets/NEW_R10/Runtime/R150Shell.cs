using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Only the three original low-poly imports. Never modify the shared FBXs,
    // replace a transform, or detach the glass from its native opening door.
    [DefaultExecutionOrder(35)]
    public sealed class R150Shell : MonoBehaviour
    {
        sealed class Display
        {
            public Transform root;
            public MeshRenderer cabin;
            public bool near;
            public readonly List<(MeshFilter filter, Mesh source, Mesh detail)> parts =
                new List<(MeshFilter,Mesh,Mesh)>();
            public readonly List<MeshRenderer> seals = new List<MeshRenderer>();
            public void Show(bool value)
            {
                if (value == near) return;
                near = value;
                foreach (var p in parts)
                    if (p.filter) p.filter.sharedMesh = near ? p.detail : p.source;
                foreach (var r in seals) if (r) r.enabled = near;
            }
        }
        readonly List<Display> cars = new List<Display>(3);
        Transform cameraEye;
        Material rubber;

        public void Setup(R147Catalogue book, Transform eye)
        {
            cameraEye = eye;
            foreach (var entry in book.cars)
            {
                bool pg = entry.prefab == "PG86_Drift";
                if (!pg && entry.prefab != "S34_Race" && entry.prefab != "GMS_4x4") continue;
                var coach=R176Coach.Install(entry.root,pg?9:entry.prefab=="S34_Race"?10:11,null);
                var car = new Display {root = entry.root};
                var cabin = entry.root.GetChild(0).Find("R150 cabin");
                if (!pg && cabin) car.cabin = cabin.GetComponent<MeshRenderer>();
                cars.Add(car);
                int faces = 0, curved = 0;
                foreach (var filter in entry.root.GetComponentsInChildren<MeshFilter>())
                {
                    string name = filter.name;
                    if (!(name.StartsWith("PG86_") || name.StartsWith("G34_") || name.StartsWith("GMS_4x4_"))) continue;
                    if (name.Contains("Light") || name.Contains("Turn") || name.Contains("trim")) continue;
                    bool glass = name.Contains("Glass");
                    if (!glass && !name.EndsWith("_Body") && !name.Contains("_Door") &&
                        !name.Contains("_Wing") && !name.Contains("_Hood") && !name.Contains("_Trunk") &&
                        !name.Contains("_Bumper")) continue;
                    var src = filter.sharedMesh;
                    if (!src || !src.isReadable || !src.HasVertexAttribute(VertexAttribute.Normal)) continue;
                    float scale = Mathf.Max(.0001f, Mathf.Abs(filter.transform.lossyScale.x));
                    var patch = new Patch(src, scale, glass, name, car.cabin != null);
                    var mesh = patch.Build(name,coach);
                    if (!mesh) continue;
                    car.parts.Add((filter,src,mesh));
                    faces += patch.faces;
                    curved += patch.curved;
                    if (pg && glass)
                    {
                        var bead = patch.Seal(.009f / scale);
                        if (bead) AddSeal(car, filter.transform, bead);
                    }
                }
                if(coach)coach.Describe();
                Debug.Log($"R150 {entry.prefab} panels={car.parts.Count} curvedEdges={curved} triangles={faces}->{faces*9} seals={car.seals.Count}");
            }
            LateUpdate();
        }

        void AddSeal(Display car, Transform parent, Mesh mesh)
        {
            if (!rubber)
            {
                rubber = new Material(Resources.Load<Shader>("R147Finish")) { name = "PG86 window gasket" };
                rubber.SetColor("_Tint",new Color(.023f,.027f,.032f,1));
                rubber.SetVector("_Pack",new Vector4(.24f,.025f,0,0));
            }
            sealMeshes.Add(mesh);
            var go = new GameObject("Glazing seal");
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = rubber;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.receiveShadows = false;
            r.enabled = false;
            car.seals.Add(r);
        }

        void LateUpdate()
        {
            if (!cameraEye) return;
            foreach (var car in cars)
                if (car.root) car.Show(car.cabin ? car.cabin.enabled :
                    (cameraEye.position - car.root.position).sqrMagnitude < (car.near ? 100f : 64f));
        }
        void OnDestroy()
        {
            foreach (var car in cars)
            {
                car.Show(false);
                foreach (var p in car.parts) Destroy(p.detail);
                foreach (var r in car.seals) if (r) Destroy(r.gameObject);
            }
            foreach (var mesh in sealMeshes) Destroy(mesh);
            if (rubber) Destroy(rubber);
        }
        readonly List<Mesh> sealMeshes = new List<Mesh>();

        // A quadratic patch through the three original vertices. Geometric edges
        // share sag even across UV splits. Attributes use the original indices,
        // so creases, mirrored tangent frames and atlas borders remain separate.
        sealed class Patch
        {
            readonly Mesh source;
            readonly List<Vector3> p, n;
            readonly List<Vector2> uv;
            readonly List<Vector4> tangents;
            readonly int[] ids;
            readonly int[][] triangles;
            readonly float scale, maxSag;
            readonly bool pillar;
            readonly float belt;
            readonly Dictionary<(int,int),Vector3> sag = new Dictionary<(int,int),Vector3>();
            readonly Dictionary<(int,int),int> samples = new Dictionary<(int,int),int>();
            public int faces, curved;

            // Original front seats share submesh 1 with the wipers. Only
            // remove complete seat triangles on the two verified imports.
            static int[] WithoutSeats(int[] indices,bool truck)
            {
                bool Seat(int v) => truck ? (v>=1489 && v<=1506) || (v>=7641 && v<=7770) :
                    (v>=1159 && v<=1170) || (v>=2479 && v<=2618);
                var keep = new List<int>(indices.Length);
                for (int i=0;i<indices.Length;i+=3)
                {
                    int a=indices[i], b=indices[i+1], c=indices[i+2];
                    if (Seat(a) && Seat(b) && Seat(c)) continue;
                    keep.Add(a); keep.Add(b); keep.Add(c);
                }
                return keep.ToArray();
            }

            public Patch(Mesh mesh, float units, bool glass, string name, bool replaceSeats)
            {
                source = mesh;
                scale = units;
                // Separate windscreens sit almost flush with the narrow pillars.
                // Preserve their mating edges to within a millimetre. The S34
                // mesh origin is 760 mm above the chassis, the pickup's is zero.
                pillar = name=="G34_Body" || name=="GMS_4x4_Body";
                belt = (name=="G34_Body" ? .09f : 1.02f)/scale;
                maxSag = (glass ? (name.StartsWith("PG86_") ? .0045f : .001f) : .014f) / scale;
                p = new List<Vector3>(mesh.vertices);
                n = new List<Vector3>(mesh.normals);
                if (mesh.HasVertexAttribute(VertexAttribute.TexCoord0)) uv = new List<Vector2>(mesh.uv);
                if (mesh.HasVertexAttribute(VertexAttribute.Tangent)) tangents = new List<Vector4>(mesh.tangents);
                var unique = new Dictionary<Vector3,int>();
                ids = new int[p.Count];
                for (int i=0;i<p.Count;i++)
                {
                    if (!unique.TryGetValue(p[i],out int id)) unique.Add(p[i],id=i);
                    ids[i]=id;
                }
                triangles = new int[mesh.subMeshCount][];
                for (int i=0;i<triangles.Length;i++)
                {
                    var t = mesh.GetTriangles(i);
                    if (replaceSeats && i==1 && triangles.Length==2 &&
                        ((name=="GMS_4x4_Body" && p.Count==8039) || (name=="G34_Body" && p.Count==5968)))
                        t = WithoutSeats(t,p.Count==8039);
                    triangles[i]=t;
                    faces += t.Length/3;
                    for (int j=0;j<t.Length;j+=3)
                    {
                        Measure(t[j],t[j+1]); Measure(t[j+1],t[j+2]); Measure(t[j+2],t[j]);
                    }
                }
            }
            (int,int) Key(int a,int b) => ids[a] < ids[b] ? (ids[a],ids[b]) : (ids[b],ids[a]);
            void Measure(int a,int b)
            {
                Vector3 d = p[b]-p[a];
                float length = d.magnitude;
                if (length*scale < .028f || Vector3.Dot(n[a],n[b]) < .64f) return;
                Vector3 normal = (n[a]+n[b]).normalized;
                if (Mathf.Abs(Vector3.Dot(normal,d)) > .24f*length) return;
                // Sagitta from the change of endpoint normals along the chord.
                float h = Vector3.Dot(n[b]-n[a],d)*.125f;
                if (Mathf.Abs(h)*scale < .00016f) return;
                float cap = maxSag;
                if (pillar && Mathf.Max(p[a].y,p[b].y)>belt)
                {
                    var mid = (p[a]+p[b])*(.5f*scale);
                    if (mid.z>.09f && mid.z<1.12f && Mathf.Abs(mid.x)>.41f) cap=.001f/scale;
                }
                Vector3 shift = normal * Mathf.Clamp(h,-cap,cap);
                var key = Key(a,b);
                if (!sag.TryGetValue(key,out var old) || shift.sqrMagnitude > old.sqrMagnitude)
                    sag[key] = shift;
            }
            Vector3 Offset(int a,int b) => sag.TryGetValue(Key(a,b),out var v) ? v : Vector3.zero;

            // Short, skinny triangles at trims must not invert on an arch.
            void Limit(int a,int b,int c)
            {
                var key = Key(a,b);
                if (!sag.TryGetValue(key,out var v)) return;
                var altitude = Vector3.ProjectOnPlane(p[c]-p[a],p[b]-p[a]);
                float intrusion = Mathf.Abs(Vector3.Dot(altitude,v));
                float limit = .16f*altitude.sqrMagnitude;
                if (intrusion > limit) sag[key] = v*(limit/intrusion);
            }
            int Point(int a,int b,int c,Vector3 shift)
            {
                int index=p.Count;
                p.Add((p[a]+p[b]+p[c])/3f+shift);
                n.Add((n[a]+n[b]+n[c]).normalized);
                if (uv!=null) uv.Add((uv[a]+uv[b]+uv[c])/3f);
                if (tangents!=null)
                {
                    Vector4 t=(tangents[a]+tangents[b]+tangents[c])/3f;
                    t.w=Mathf.Sign(t.w);
                    tangents.Add(t);
                }
                return index;
            }
            int Edge(int a,int b)
            {
                if (!samples.TryGetValue((a,b),out int index))
                    samples.Add((a,b),index=Point(a,a,b,Offset(a,b)*(8f/9)));
                return index;
            }
            public Mesh Build(string panelName,R176Coach coach)
            {
                if (sag.Count==0) return null;
                foreach (var t in triangles)
                    for (int i=0;i<t.Length;i+=3)
                    {
                        int a=t[i], b=t[i+1], c=t[i+2];
                        Limit(a,b,c); Limit(b,c,a); Limit(c,a,b);
                    }
                curved=sag.Count;
                for (int k=0;k<triangles.Length;k++)
                {
                    var t=triangles[k];
                    var result=new int[t.Length*9];
                    int j=0;
                    void Tri(int x,int y,int z){ result[j++]=x; result[j++]=y; result[j++]=z; }
                    for (int i=0;i<t.Length;i+=3)
                    {
                        int a=t[i], b=t[i+1], c=t[i+2];
                        int ab=Edge(a,b), ba=Edge(b,a), bc=Edge(b,c), cb=Edge(c,b), ca=Edge(c,a), ac=Edge(a,c);
                        int m=Point(a,b,c,(Offset(a,b)+Offset(b,c)+Offset(c,a))*(4f/9));
                        Tri(a,ab,ac); Tri(b,bc,ba); Tri(c,ca,cb);
                        Tri(ab,ba,m); Tri(ba,bc,m); Tri(bc,cb,m);
                        Tri(cb,ca,m); Tri(ca,ac,m); Tri(ac,ab,m);
                    }
                    triangles[k]=result;
                }
                R175Coach.Fit(panelName,p,n,tangents,triangles);
                if(coach)coach.Fair.Display(panelName,p,n,tangents,triangles);
                var mesh=new Mesh {name=source.name+" • gallery", indexFormat=p.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.SetVertices(p); mesh.SetNormals(n);
                if (uv!=null) mesh.SetUVs(0,uv);
                if (tangents!=null) mesh.SetTangents(tangents);
                mesh.subMeshCount=triangles.Length;
                for (int k=0;k<triangles.Length;k++) mesh.SetTriangles(triangles[k],k,false);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                return mesh;
            }

            // Two raised sealing lips with a recessed channel and a flat foot
            // against the glass. Cross-section is in units of the 9 mm radius.
            static readonly Vector2[] Weatherstrip={
                new Vector2(.72f,-.49f),new Vector2(.48f,-.07f),new Vector2(.51f,.10f),
                new Vector2(.75f,.54f),new Vector2(.64f,.93f),new Vector2(.21f,1.08f),
                new Vector2(-.35f,1.02f),new Vector2(-.53f,.72f),new Vector2(-.53f,-.75f),
                new Vector2(-.31f,-1.0f),new Vector2(.27f,-1.03f),new Vector2(.67f,-.87f)
            };
            // Sweep a closed black rubber section along the actual free borders
            // of a single-layer window. Skip split or non-manifold outlines.
            public Mesh Seal(float radius)
            {
                var border=new HashSet<(int,int)>();
                void Visit(int a,int b){ if (!border.Remove((b,a))) border.Add((a,b)); }
                foreach (var t in triangles)
                    for (int i=0;i<t.Length;i+=3)
                    {
                        Visit(t[i],t[i+1]); Visit(t[i+1],t[i+2]); Visit(t[i+2],t[i]);
                    }
                if (border.Count<6) return null;
                var next=new Dictionary<int,int>();
                var prev=new Dictionary<int,int>();
                foreach (var (a,b) in border)
                {
                    if (next.ContainsKey(a)||prev.ContainsKey(b)) return null;
                    next.Add(a,b); prev.Add(b,a);
                }
                int sides=Weatherstrip.Length;
                var v=new List<Vector3>(); var normals=new List<Vector3>(); var tris=new List<int>();
                var start=new Dictionary<int,int>();
                foreach (var (a,b) in border)
                {
                    if (!prev.TryGetValue(a,out int prior)) return null;
                    Vector3 tangent=((p[b]-p[a]).normalized+(p[a]-p[prior]).normalized).normalized;
                    Vector3 side=Vector3.Cross(tangent,n[a]).normalized;
                    Vector3 up=Vector3.Cross(side,tangent).normalized;
                    start.Add(a,v.Count);
                    for (int i=0;i<sides;i++)
                    {
                        Vector2 section=Weatherstrip[i];
                        Vector2 edge=Weatherstrip[(i+1)%sides]-Weatherstrip[(i+sides-1)%sides];
                        var normal=(up*edge.y-side*edge.x).normalized;
                        v.Add(p[a]+radius*(up*section.x+side*section.y));normals.Add(normal);
                    }
                }
                foreach (var (a,b) in border)
                    for (int i=0;i<sides;i++)
                    {
                        int j=(i+1)%sides, x=start[a], y=start[b];
                        tris.Add(x+i); tris.Add(x+j); tris.Add(y+i);
                        tris.Add(y+i); tris.Add(x+j); tris.Add(y+j);
                    }
                var mesh=new Mesh {name="PG86 glazing bead"};
                mesh.SetVertices(v); mesh.SetNormals(normals); mesh.SetTriangles(tris,0);
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
