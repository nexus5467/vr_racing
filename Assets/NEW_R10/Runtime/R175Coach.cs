// NEW R14.35. A compact, position-checked delta against R150's near meshes.
// Apply only before upload. No source mesh, submesh, material or collider writes.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VRRacing.Desktop
{
    public static class R175Coach
    {
        static byte[] delta;
        public static void Fit(string panelName,List<Vector3> p,List<Vector3> n,
                               List<Vector4> tangents,int[][] triangles=null){
            if(panelName!="PG86_Hood_2"&&panelName!="PG86_Wing_L"&&panelName!="PG86_Wing_R"&&
               panelName!="PG86_Bumper_F_2"&&panelName!="PG86_Bumper_B_1")return;
            if(delta==null){
                var src=Resources.Load<TextAsset>("R175CoachData");if(!src)return;
                delta=src.bytes;Resources.UnloadAsset(src);
            }
            if(delta.Length!=41898||n.Count!=p.Count||p.Count<3)return;
            using(var b=new BinaryReader(new MemoryStream(delta,false))){
                if(b.ReadInt32()!=175||b.ReadInt32()!=5)return;
                for(int j=0;j<5;j++){
                    string name=b.ReadString();
                    int size=b.ReadInt32(),count=b.ReadInt32();
                    long end=b.BaseStream.Position+26L*count;
                    if(count<1||count>size||end>delta.Length)return;
                    if(name!=panelName){b.BaseStream.Position=end;continue;}
                    if(size!=p.Count){ Debug.LogWarning("R175 fit skipped "+name+" vertices="+p.Count);return; }
                    // Independent anchors from the undeformed R13 import. R168
                    // may change normals, never the original vertex positions.
                    int original;Vector3 last;
                    switch(name){
                        case "PG86_Wing_L":original=114;last=new Vector3(.1436533f,-.0300748f,1.2433624f);break;
                        case "PG86_Wing_R":original=112;last=new Vector3(-.1436534f,-.0300749f,1.2433624f);break;
                        case "PG86_Hood_2":original=149;last=new Vector3(.3483467f,-.1777304f,1.0151383f);break;
                        case "PG86_Bumper_F_2":original=503;last=new Vector3(.5489965f,-.1354292f,.1505989f);break;
                        default:original=168;last=new Vector3(.5972266f,-.152651f,.2443228f);break;
                    }
                    if((p[original-1]-last).sqrMagnitude>1e-7f){
                        Debug.LogWarning("R175 fit skipped "+name+" donor="+p[original-1]);return;
                    }
                    var moved=new Vector3[size];var guide=new Vector3[size];
                    int off=0,skipped=0,limited=0;
                    float largest=0;
                    for(int k=0;k<count;k++){
                        int index=b.ReadUInt16();
                        if(index>=size)return;
                        var point=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                        float dist=(point-(p[index]-p[0])).sqrMagnitude;
                        // R168 normal edits slightly alter a few R150 midpoints.
                        if(index<original&&dist>1e-7f){
                            Debug.LogWarning("R175 fit skipped "+name+" anchor="+index);return;
                        }
                        if(dist>.00015f*.00015f)off++;
                        largest=Mathf.Max(largest,dist);
                        var shift=new Vector3(b.ReadInt16(),b.ReadInt16(),b.ReadInt16())*.000001f;
                        var normal=new Vector3(b.ReadInt16(),b.ReadInt16(),b.ReadInt16()).normalized;
                        if(dist>.004f*.004f){skipped++;continue;}
                        moved[index]=shift*(1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.00015f,.004f,Mathf.Sqrt(dist))));
                        guide[index]=normal;
                    }
                    if(skipped>count/3){Debug.LogWarning("R175 fit skipped "+name+" mismatch="+skipped);return;}
                    // Reject incompatible imports before changing any live position.
                    if(triangles!=null){
                        for(int pass=0;pass<8;pass++){
                        int beforePass=limited;
                        foreach(var sub in triangles)
                        for(int h=0;h<sub.Length;h+=3){
                            int a=sub[h],x=sub[h+1],y=sub[h+2];
                            Vector3 v=p[x]-p[a],w=p[y]-p[a];
                            Vector3 before=Vector3.Cross(v,w);
                            Vector3 after=Vector3.Cross(v+moved[x]-moved[a],w+moved[y]-moved[a]);
                            if(Vector3.Dot(after,before)>=.90f*before.sqrMagnitude)continue;
                            if(pass==7){Debug.LogWarning("R175 fit skipped "+name+" foldover");return;}
                            moved[a]=moved[x]=moved[y]=Vector3.zero;limited++;
                        }
                        if(limited==beforePass)break;
                        }
                    }
                    int changed=0,smoothed=0;
                    for(int i=0;i<size;i++){
                        if(guide[i].sqrMagnitude<.9f)continue;
                        if(moved[i].sqrMagnitude>0){p[i]+=moved[i];changed++;}
                        float facing=Vector3.Dot(n[i],guide[i]);
                        if(facing<.935f||facing>.999999f)continue;
                        var normal=Vector3.Lerp(n[i],guide[i],.46f).normalized;
                        n[i]=normal;smoothed++;
                        if(tangents!=null&&tangents.Count==size){
                            Vector4 prior=tangents[i];
                            Vector3 u=Vector3.ProjectOnPlane(new Vector3(prior.x,prior.y,prior.z),normal);
                            if(u.sqrMagnitude>1e-7f){
                                u.Normalize();tangents[i]=new Vector4(u.x,u.y,u.z,prior.w);
                            }
                        }
                    }
                    Debug.Log("R175 Coach "+name+" moved="+changed+" normals="+smoothed+" total="+size+" adjustedBase="+off+" maxMM="+(Mathf.Sqrt(largest)*1000).ToString("F4")+" frozen="+skipped+" limited="+limited);
                    return;
                }
            }
        }
    }
}
