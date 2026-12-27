// NEW R14.34. Chassis-local lock and narrow painted backing for the 812 door.
// Both main paint meshes keep all panel boundaries and their original topology.
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    [DisallowMultipleComponent]
    public sealed class R174Seam : MonoBehaviour
    {
        public const string Label="R174 lock return";
        Mesh insert;
        PG.VehicleDamageController damage;
        MeshFilter slip;
        // Private body_car copy only, before UploadMeshData. Submesh 7 still
        // contains these two independent lock components after pipe removal.
        public static void Align(Mesh trim){
            if(!trim||!trim.isReadable||trim.vertexCount!=45471||trim.subMeshCount!=22)return;
            var v=trim.vertices;
            if((v[31111]-new Vector3(-.95289457f,.70660466f,-.74632370f)).sqrMagnitude>1e-10f||
               (v[33443]-new Vector3(-.9512834f,.7121741f,-.7370749f)).sqrMagnitude>1e-10f)return;
            // Keep the barrel seated while the outer bevel and key face clear the skin.
            var shift=new Vector3(-.983f,.180f,.044f).normalized*.00255f;
            for(int i=31111;i<=31276;i++)v[i]+=shift;
            for(int i=33379;i<=33443;i++)v[i]+=shift;
            trim.vertices=v;
            Debug.Log("R174 812 lock seated 231 vertices");
        }
        // The skin remains the owner even while the door has borrowed its child.
        public static void Attach(Transform panel){
            if(!panel||panel.GetComponent<R174Seam>()||!panel.TryGetComponent<MeshRenderer>(out var paint))return;
            var owner=panel.gameObject.AddComponent<R174Seam>();
            var g=new GameObject(Label){layer=panel.gameObject.layer};
            g.transform.SetParent(panel,false);
            owner.insert=Build();
            g.AddComponent<MeshFilter>().sharedMesh=owner.insert;
            var r=g.AddComponent<MeshRenderer>();
            r.sharedMaterial=paint.sharedMaterial;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            var damage=panel.GetComponentInParent<PG.VehicleDamageController>();
            owner.damage=damage;owner.slip=g.GetComponent<MeshFilter>();
            if(damage)damage.IgnoreDeformMeshes.Add(g.GetComponent<MeshFilter>());
        }
        static Mesh Build(){
            // Each station is the midpoint of a pair of disconnected panel edges.
            var path=new[]{
                new Vector3(-.9574952f,.7515574f,-.8940215f),
                new Vector3(-.9717625f,.6551550f,-.8703050f),
                new Vector3(-.9860418f,.5588064f,-.8465143f),
                new Vector3(-.9861650f,.5498200f,-.8408159f),
                new Vector3(-.9862950f,.5408909f,-.8353503f),
                new Vector3(-.9863725f,.5380372f,-.8337582f),
                new Vector3(-.9864500f,.5351836f,-.8321662f)
            };
            var ns=new[]{
                new Vector3(-.97591f,.19121f,.10508f),
                new Vector3(-.98736f,.13491f,.08317f),
                new Vector3(-.99902f,.03006f,.03262f),
                new Vector3(-.99944f,.00943f,.03222f),
                new Vector3(-.99961f,-.00213f,.02776f),
                new Vector3(-.99969f,-.00706f,.02368f),
                new Vector3(-.99969f,-.00706f,.02368f)
            };
            var v=new Vector3[path.Length*2];
            var n=new Vector3[v.Length];var t=new int[(path.Length-1)*6];
            for(int j=0;j<path.Length;j++){
                var normal=ns[j].normalized;
                var centre=path[j]-normal*.00083f;
                var spread=new Vector3(normal.z/-normal.x,0,1)*.0034f;
                int a=j*2;
                v[a]=centre-spread;v[a+1]=centre+spread;
                n[a]=n[a+1]=normal;
                if(j==0)continue;
                int k=(j-1)*6;
                t[k]=a-2;t[k+1]=a;t[k+2]=a-1;
                t[k+3]=a-1;t[k+4]=a;t[k+5]=a+1;
            }
            var mesh=new Mesh{name=Label,vertices=v,normals=n,uv=new Vector2[v.Length],triangles=t};
            mesh.UploadMeshData(true);return mesh;
        }
        void OnDestroy(){if(damage)damage.IgnoreDeformMeshes.Remove(slip);if(insert)Destroy(insert);}
    }
}
