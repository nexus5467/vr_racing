using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    public sealed partial class R148Door
    {
        const string Housing175="812 flush pocket";
        const string Handle175="812 pull lever";

        // One set in the normal exhibit. Rig re-parents these same renderers.
        internal static void Mount812(Transform parent,List<Object> lifetime)
        {
            if(!parent||parent.Find(Housing175))return;
            var shader=Resources.Load<Shader>("R147Finish");
            if(!shader)return;
            void Build(bool moving){
                var vertices=new List<Vector3>(540);
                var triangles=new List<int>(2900);
                // Variable-radius swept grip and two short mounting returns.
                void Part(float z0,float z1,float x0,float x1,float y0,float y1,
                          float depth,float h,float arch,float rise,float exponent)
                {
                    const int steps=24,sides=16;
                    int begin=vertices.Count;
                    for(int k=0;k<=steps;k++){
                        float u=.5f-.5f*Mathf.Cos(Mathf.PI*k/steps);
                        float curve=Mathf.Sin(Mathf.PI*u);
                        float half=Mathf.Sqrt(Mathf.Clamp01(Mathf.Min(u,1-u)*15));
                        float r=.24f+.76f*half;
                        float x=Mathf.Lerp(x0,x1,u)+curve*arch;
                        float y=Mathf.Lerp(y0,y1,u)+curve*rise;
                        float z=Mathf.Lerp(z0,z1,u);
                        float Round(float d)=>Mathf.Sign(d)*Mathf.Pow(Mathf.Abs(d),exponent);
                        for(int j=0;j<sides;j++){
                            float phi=j*(2f*Mathf.PI/sides);
                            float a=r*depth*Round(Mathf.Cos(phi));
                            float b=r*h*Round(Mathf.Sin(phi));
                            vertices.Add(new Vector3(-x-a+.19f*b,y+b,z));
                            if(k==0)continue;
                            int p=begin+(k-1)*sides+j,q=begin+(k-1)*sides+(j+1)%sides;
                            triangles.Add(p);triangles.Add(q);triangles.Add(p+sides);
                            triangles.Add(q);triangles.Add(q+sides);triangles.Add(p+sides);
                        }
                    }
                    for(int k=0;k<2;k++){
                        int a=begin+k*sides*steps;
                        for(int j=1;j<sides-1;j++){
                            triangles.Add(a);
                            triangles.Add(a+j+(k==0?1:0));
                            triangles.Add(a+j+(k==0?0:1));
                        }
                    }
                }
                if(moving){
                    Part(-.690f,-.875f,.958f,.971f,.770f,.792f,.0081f,.0096f,.008f,.002f,.59f);
                }else{
                    Part(-.682f,-.888f,.936f,.946f,.768f,.789f,.0135f,.0231f,.0035f,.000f,.58f);
                    Part(-.692f,-.720f,.949f,.951f,.768f,.774f,.0117f,.0124f,0,0,.76f);
                    Part(-.849f,-.879f,.958f,.961f,.789f,.792f,.0097f,.0112f,0,0,.72f);
                }
                string label=moving?Handle175:Housing175;
                var mesh=new Mesh{name=label};
                mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();mesh.UploadMeshData(true);lifetime.Add(mesh);
                var finish=new Material(shader){name=label};
                finish.SetColor("_Tint",moving?new Color(.27f,.285f,.30f):new Color(.023f,.027f,.035f));
                finish.SetVector("_Pack",moving?new Vector4(.58f,.67f,0,0):new Vector4(.19f,.13f,0,0));
                lifetime.Add(finish);
                Piece(parent,mesh,new[]{finish},label);
            }
            Build(false);Build(true);
        }

        void Hardware812(Material rubber,Material nickel)
        {
            if(model!=0||!Hinge||!lever)return;
            var cup=chassis.Find(Housing175);var bar=chassis.Find(Handle175);
            if(cup&&bar){
                lever.localPosition=Point(.958f,.770f,-.706f)-Hinge.localPosition;
                handle=Point(.977f,.784f,-.786f)-Hinge.localPosition;
                Hang(cup);Hang(bar);
                bar.SetParent(lever,true);
            }
            // Fixed washers flank the revolving sleeve with axial clearance.
            float pin=shape.x-.05f;
            for(int k=0;k<2;k++){
                float centre=shape.sill+(shape.rail-shape.sill)*(k==0?.33f:.70f);
                foreach(int sign in new[]{-1,1}){
                    float y=centre+sign*.0412f;
                    Cord(chassis,satin,.0162f,Point(pin,y,shape.front),Point(pin,y+sign*.0022f,shape.front));
                    Cord(chassis,nickel,.0098f,Point(pin,y+sign*.0022f,shape.front),Point(pin,y+sign*.0053f,shape.front));
                    Cord(chassis,trim,.0034f,Point(pin,y+sign*.0066f,shape.front),Point(pin,y+sign*.0076f,shape.front));
                    float z=shape.front;
                    Cord(chassis,satin,.0084f,Point(pin-.064f,centre+sign*.023f,z-.003f),
                        Point(pin-.064f,centre+sign*.023f,z-.006f));
                }
            }
            // Rolled striker escutcheon. Keep the centre open and do not
            // bridge the leaf to the fixed post at the moving boundary.
            float x=Side*latch.x;
            foreach(int sign in new[]{-1,1}){
                Cord(Hinge,nickel,.0017f,
                    Point(x+sign*.025f,latch.y-.014f,latch.z-.010f),
                    Point(x+sign*.028f,latch.y-.010f,latch.z-.009f),
                    Point(x+sign*.028f,latch.y+.010f,latch.z-.009f),
                    Point(x+sign*.025f,latch.y+.014f,latch.z-.010f));
                foreach(var parent in new[]{Hinge,chassis}){
                    bool mobile=parent==Hinge;
                    float y=latch.y+.030f*sign;
                    float d=mobile?-1:1;
                    Cord(parent,rubber,.0079f,Point(x,y,latch.z+.0057f*d),Point(x,y,latch.z+.0073f*d));
                    Cord(parent,trim,.0021f,Point(x,y,latch.z+.0089f*d),Point(x,y,latch.z+.0104f*d));
                }
            }
        }
    }
}
