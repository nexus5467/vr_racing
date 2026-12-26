using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Both banks share one world-space mesh. The enamel and stone shaders
    // use the same diffuser centres and dimensions for the reflected strips.
    public sealed class R152Studio : MonoBehaviour
    {
        Mesh fixture;
        Material housing;
        public void Setup(R147Catalogue book){
            var shader=Resources.Load<Shader>("R147Hall");
            if(!shader||!shader.isSupported)return;
            var v=new List<Vector3>(6000);
            var n=new List<Vector3>(6000);
            var uv=new List<Vector2>(6000);
            var triangles=new List<int>(9000);
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int slot){
                int start=v.Count;
                var normal=Vector3.Cross(b-a,c-a).normalized;
                v.Add(a);v.Add(b);v.Add(c);v.Add(d);
                for(int j=0;j<4;j++){n.Add(normal);uv.Add(new Vector2(slot,0));}
                triangles.Add(start);triangles.Add(start+1);triangles.Add(start+2);
                triangles.Add(start);triangles.Add(start+2);triangles.Add(start+3);
            }
            void Bar(Vector3 centre,Vector3 right,Vector3 up,Vector3 forward,int slot){
                var a=centre-right-up;var b=centre+right-up;var c=centre+right+up;var d=centre-right+up;
                Quad(a+forward,b+forward,c+forward,d+forward,slot);
                Quad(d-forward,c-forward,b-forward,a-forward,slot);
                Quad(b+forward,b-forward,c-forward,c+forward,slot);
                Quad(d+forward,d-forward,a-forward,a+forward,slot);
                Quad(a+forward,a-forward,b-forward,b+forward,slot);
                Quad(c+forward,c-forward,d-forward,d+forward,slot);
            }
            foreach(var car in book.cars){
                var anchor=car.root.localPosition;anchor.y=3.55f;
                var axis=car.root.localRotation*Vector3.forward;
                for(int s=-1;s<=1;s+=2){
                    var outside=car.root.localRotation*Vector3.right*s;
                    var center=anchor+outside*1.5f;
                    // Slight inward tilt directs the strip toward the belt line.
                    var up=(Vector3.up+outside*.31f).normalized;
                    var across=(outside-Vector3.up*.31f).normalized;
                    var x=across*.07f;
                    var z=axis*1.8f;
                    Bar(center+up*.045f,across*.085f,up*.042f,axis*1.84f,12);
                    Quad(center-x-z,center+x-z,center+x+z,center-x+z,s<0?24:25);
                    Bar(center+across*.0855f+up*.033f,across*.0015f,up*.005f,z,4);
                    for(int end=-1;end<=1;end+=2){
                        var bottom=center+axis*(end*1.27f)+up*.076f;
                        var top=anchor+axis*(end*1.27f)+outside*1.17f+Vector3.up*1.37f;
                        Bar((top+bottom)*.5f,across*.007f,(top-bottom)*.5f,axis*.009f,3);
                        Bar(bottom,across*.059f,up*.021f,axis*.037f,3);
                        Bar(top,outside*.049f,Vector3.up*.024f,axis*.037f,12);
                        Bar(center+axis*(end*1.816f),across*.084f,up*.012f,axis*.017f,3);
                    }
                }
            }
            var go=new GameObject("R152 suspended strips");
            go.transform.SetParent(transform,false);
            fixture=new Mesh{name="R152 paired diffusers"};
            fixture.SetVertices(v);fixture.SetNormals(n);fixture.SetUVs(0,uv);
            fixture.SetTriangles(triangles,0);fixture.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh=fixture;
            housing=new Material(shader){name="R152 display fixtures"};
            var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=housing;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            Debug.Log($"R152 rails={book.cars.Length*2} triangles={triangles.Count/3}");
        }
        void OnDestroy(){if(fixture)Destroy(fixture);if(housing)Destroy(housing);}
    }
}
