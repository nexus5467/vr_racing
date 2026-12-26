using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace VRRacing.Desktop
{
    // 812 display only. Welt centre lines sampled in millimetres on the
    // outboard faces of the original bucket, in the closed chassis frame.
    public sealed class R151Sport : MonoBehaviour
    {
        Mesh mesh;
        MeshRenderer piping;
        Material finish;
        Transform observer;
        static Vector3 P(int x,int y,int z)=>new Vector3(-x,y,z)*.001f;
        public void Setup(R147Catalogue book,Transform eye)
        {
            observer=eye;
            var chassis=book.cars[0].root.GetChild(0);
            var donor=System.Array.Find(chassis.GetComponentsInChildren<MeshFilter>(),p=>p.name=="interior_car");
            if(!donor||!donor.sharedMesh||donor.sharedMesh.vertexCount!=91272){enabled=false;return;}
            var v=new List<Vector3>();
            var uv=new List<Vector2>();
            var indices=new List<int>();
            void Welt(Vector3[] path){
                // Rolled leather with a narrow recessed red cord at the crown.
                // Filter out millimetre quantisation on the section samples while
                // keeping the terminal points buried inside the seat shell.
                for(int pass=0;pass<2;pass++){
                    var smooth=new Vector3[path.Length];
                    smooth[0]=path[0];smooth[smooth.Length-1]=path[path.Length-1];
                    for(int k=1;k<path.Length-1;k++)
                        smooth[k]=.18f*(path[k-1]+path[k+1])+.64f*path[k];
                    path=smooth;
                }
                const int sides=10;
                for(int i=0;i<path.Length;i++){
                    var tangent=(path[Mathf.Min(i+1,path.Length-1)]-path[Mathf.Max(0,i-1)]).normalized;
                    var axis=Vector3.Cross(tangent,Vector3.left).normalized;
                    var normal=Vector3.Cross(axis,tangent);
                    int start=v.Count;
                    for(int j=0;j<sides;j++){
                        float a=(j-.5f)*2*Mathf.PI/sides;
                        v.Add(path[i]+normal*.00045f+.0034f*(normal*Mathf.Cos(a)+axis*Mathf.Sin(a)));
                        uv.Add(new Vector2(j==0||j==1?2:1,.72f));
                        if(i==0)continue;
                        int m=start+j,n=start+(j+1)%sides;
                        indices.Add(m-sides);indices.Add(n-sides);indices.Add(m);
                        indices.Add(m);indices.Add(n-sides);indices.Add(n);
                    }
                }
            }
            Welt(new[]{
                P(720,325,-375),P(726,350,-355),P(725,380,-350),P(726,410,-360),P(726,440,-380),
                P(726,460,-395),P(726,480,-415),P(726,500,-440),P(726,520,-463),P(726,540,-485),
                P(725,560,-510),P(725,580,-535),P(724,600,-555),P(723,620,-570),P(727,640,-587),
                P(733,660,-605),P(735,680,-620),P(741,700,-637),P(745,720,-650),P(748,740,-665),
                P(748,760,-675),P(744,780,-684),P(736,800,-691),P(724,820,-700),P(708,840,-710),
                P(688,860,-722),P(664,880,-736),P(642,900,-750),P(620,920,-763),P(600,940,-776),
                P(580,960,-789),P(570,980,-803),P(564,1000,-814),P(560,1020,-820),P(551,1040,-826)});
            Welt(new[]{
                P(718,280,-330),P(724,300,-300),P(724,320,-270),P(724,335,-240),P(724,350,-210),
                P(723,363,-180),P(722,373,-150),P(721,380,-120),P(719,386,-90),P(718,392,-60),
                P(716,397,-30),P(714,401,0),P(711,403,20),P(706,403,40),P(698,401,60),P(683,395,80),P(662,380,100)});
            mesh=new Mesh{name="812 driver bolster piping"};
            mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();mesh.UploadMeshData(true);
            finish=new Material(Resources.Load<Shader>("R147Finish")){name="812 bolster cord"};
            finish.SetVector("_Pack",new Vector4(.18f,.02f,0,7));
            finish.SetVector("_Tint",new Vector4(.46f,.019f,.012f,1));
            var node=new GameObject(mesh.name){layer=chassis.gameObject.layer};
            node.transform.SetParent(chassis,false);
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            piping=node.AddComponent<MeshRenderer>();
            piping.sharedMaterial=finish;
            piping.receiveShadows=false;piping.shadowCastingMode=ShadowCastingMode.Off;
            piping.lightProbeUsage=LightProbeUsage.Off;piping.reflectionProbeUsage=ReflectionProbeUsage.Off;
            LateUpdate();
        }
        void LateUpdate(){
            if(observer&&piping)
                piping.enabled=(observer.position-piping.transform.position).sqrMagnitude<(piping.enabled?16:12);
        }
        void OnDisable(){if(piping)piping.enabled=false;}
        void OnDestroy(){
            if(piping)Destroy(piping.gameObject);
            if(mesh)Destroy(mesh);
            if(finish)Destroy(finish);
        }
    }
}
