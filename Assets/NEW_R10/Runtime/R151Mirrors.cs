using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Gallery order omits the inactive race variants. The 812 already has its
    // own lens submesh and centre insert, and the 4x4 has only two mirrors.
    public sealed class R151Mirrors : MonoBehaviour
    {
        static readonly int[] raceId={0,1,3,4,6,7,9,10,12,13,15,17};
        readonly List<Object> owned=new List<Object>();
        readonly List<MeshRenderer> parts=new List<MeshRenderer>();
        Transform view;
        Material glass;
        float next;

        sealed class Pane
        {
            readonly List<Vector3> points=new List<Vector3>(),normals=new List<Vector3>();
            readonly List<Vector2> uv=new List<Vector2>(),size=new List<Vector2>();
            readonly List<int> faces=new List<int>();

            // R13Windows stores a rounded perimeter followed by the fan centre.
            // Keep the measured rim. Aim the optical axis from the actual seat
            // towards the rear quarter, then add a shallow convex field of view.
            public void Add(Vector3[] fan,Vector3 seat){
                int first=points.Count;
                var c=fan[24];
                bool side=Mathf.Abs(c.x)>.5f;
                var target=new Vector3(side?.19f*Mathf.Sign(c.x):0,.017f,-1).normalized;
                var normal=((seat-c).normalized+target).normalized;
                var right=Vector3.Cross(normal,Vector3.up).normalized;
                float w=0,h=0;
                foreach(var p in fan){
                    var delta=p-c;
                    float x=Mathf.Sign(delta.x)*new Vector2(delta.x,delta.z).magnitude;
                    float y=delta.y;
                    w=Mathf.Max(w,Mathf.Abs(x));h=Mathf.Max(h,Mathf.Abs(y));
                    points.Add(p);uv.Add(new Vector2(x,y));
                    normals.Add((normal+(right*x+Vector3.up*y)*(side?1.27f:.15f)).normalized);
                }
                for(int j=0;j<25;j++)size.Add(new Vector2(w,h));
                for(int j=0;j<24;j++){
                    faces.Add(first+24);faces.Add(first+(j+1)%24);faces.Add(first+j);
                }
            }
            public Mesh Build(string label){
                var mesh=new Mesh{name=label};
                mesh.SetVertices(points);mesh.SetNormals(normals);
                mesh.SetUVs(0,uv);mesh.SetUVs(1,size);mesh.SetTriangles(faces,0);
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
        void Mount(Transform body,Pane group,string label){
            var mesh=group.Build(label);
            var go=new GameObject(label){layer=body.gameObject.layer};
            go.transform.SetParent(body,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=glass;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            owned.Add(mesh);owned.Add(go);parts.Add(r);
        }
        void Roadster(Transform body){
            var native=new Material(glass){name="812 silvered glass"};
            native.SetFloat("_Native",1);owned.Add(native);
            foreach(var r in body.GetComponentsInChildren<MeshRenderer>()){
                if(r.name=="Exhibit 6")r.sharedMaterial=native;
                if(r.name!="body_car")continue;
                var mats=r.sharedMaterials;
                if(mats.Length>10){mats[10]=native;r.sharedMaterials=mats;}
            }
        }
        public void Setup(R147Catalogue book,Transform eye){
            if(glass||!book||!eye||book.cars.Length!=raceId.Length)return;
            var shader=Resources.Load<Shader>("R151Mirror");
            if(!shader||!shader.isSupported)return;
            var source=Resources.Load<TextAsset>("R13Windows");
            if(!source)return;
            view=eye;
            glass=new Material(shader){name="Showroom silvered glass"};owned.Add(glass);
            var data=source.bytes;
            Resources.UnloadAsset(source);
            Roadster(book.cars[0].root.GetChild(0));
            int count=3;
            using(var b=new BinaryReader(new MemoryStream(data,false))){
                var fan=new Vector3[25];
                for(int id=0,k=1;k<raceId.Length;id++){
                    int n=b.ReadInt32(),indices=b.ReadInt32(),screen=b.ReadInt32();
                    long end=b.BaseStream.Position+8+20L*(n+screen)+2L*indices;
                    if(id==raceId[k]){
                        if(n!=(id==17?50:75)||indices!=n/25*72)throw new InvalidDataException("R151 mirror calibration");
                        b.BaseStream.Position+=8;
                        var entry=book.cars[k];
                        var body=entry.root.GetChild(0);
                        var seat=body.InverseTransformPoint(entry.root.TransformPoint(entry.seat));
                        var fixedGlass=new Pane();var driver=new Pane();
                        for(int l=0;l<n;l+=25){
                            for(int j=0;j<25;j++){
                                fan[j]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                                b.BaseStream.Position+=8;
                            }
                            (fan[24].x*Mathf.Sign(seat.x)>.5f?driver:fixedGlass).Add(fan,seat);
                            count++;
                        }
                        Mount(body,fixedGlass,"R151 fixed mirrors");
                        // R148Door reparents this group and restores it on cancel.
                        Mount(body,driver,"R151 driver mirror");
                        k++;
                    }
                    b.BaseStream.Position=end;
                }
            }
            LateUpdate();
            Debug.Log($"R151 gallery mirrors={count} cameras=0");
        }
        void LateUpdate(){
            if(!view||Time.unscaledTime<next)return;
            next=Time.unscaledTime+.18f;
            var p=view.position;
            foreach(var part in parts)if(part)
                part.enabled=(p-part.transform.position).sqrMagnitude<(part.enabled?144f:100f);
        }
        void OnDestroy(){foreach(var item in owned)if(item)Destroy(item);}
    }
}
