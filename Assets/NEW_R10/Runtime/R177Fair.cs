// NEW R14.37. Offline panel adjustments for the three measured late imports.
// Keep every index, UV chart, hard edge, panel boundary and animation channel.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VRRacing.Desktop
{
    internal sealed class R177Fair
    {
        sealed class Panel{
            public int size,begin,count;
            public bool hall;
            public string name;
        }
        static byte[] bank;
        static Panel[] panels;
        readonly List<(MeshFilter part,Mesh prior,Mesh copy)> owners=new List<(MeshFilter,Mesh,Mesh)>(8);
        public int Count{get;private set;}
        public int Moved{get;private set;}
        public int NormalCount{get;private set;}

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){bank=null;panels=null;}
        static bool Prepare(){
            if(bank!=null)return true;
            var data=Resources.Load<TextAsset>("R177Fair");
            if(!data)return false;
            var raw=data.bytes;Resources.UnloadAsset(data);
            using(var b=new BinaryReader(new MemoryStream(raw,false))){
                if(b.ReadInt32()!=177)return false;
                int total=b.ReadInt32();
                if(total<1||total>64)return false;
                var records=new Panel[total];
                for(int i=0;i<total;i++){
                    var r=records[i]=new Panel{hall=b.ReadBoolean(),name=b.ReadString(),size=b.ReadInt32(),count=b.ReadInt32()};
                    r.begin=(int)b.BaseStream.Position;
                    if(r.size<3||r.size>65535||r.count<1||r.count>r.size||r.begin+26*r.count>raw.Length)return false;
                    b.BaseStream.Position=r.begin+26*r.count;
                }
                if(b.BaseStream.Position!=raw.Length)return false;
                panels=records;bank=raw;return true;
            }
        }
        static Panel Match(string name,bool hall){
            if(Prepare())foreach(var panel in panels)
                if(panel.hall==hall&&panel.name==name)return panel;
            return null;
        }
        public void Driver(Transform root){
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>()){
                var src=filter.sharedMesh;
                if(!src||!src.isReadable)continue;
                var spec=Match(filter.name,false);
                if(spec==null||spec.size!=src.vertexCount)continue;
                var p=src.vertices;var n=src.normals;var uvT=src.tangents;
                // Preserve positions on any object that owns a physics mesh.
                bool move=!filter.TryGetComponent<MeshCollider>(out _);
                if(!Fit(spec,p,n,uvT,null,move))continue;
                var copy=Object.Instantiate(src);copy.name=src.name;
                if(move)copy.vertices=p;
                copy.normals=n;
                if(uvT.Length==p.Length)copy.tangents=uvT;
                owners.Add((filter,src,copy));filter.sharedMesh=copy;
            }
        }
        public void Display(string name,List<Vector3> p,List<Vector3> n,List<Vector4> tangent,int[][] triangles){
            var panel=Match(name,true);
            if(panel!=null)Fit(panel,p,n,tangent,triangles,true);
        }
        static Vector3Int Key(Vector3 v)=>Vector3Int.RoundToInt(v*1000);
        bool Fit(Panel panel,IList<Vector3> p,IList<Vector3> n,IList<Vector4> tangent,int[][] triangles,bool move){
            if(n.Count!=p.Count||p.Count<3||Mathf.Abs(p.Count-panel.size)>3500)return false;
            var shift=new Dictionary<int,Vector3>(panel.count);
            var normals=new Dictionary<int,Vector3>(panel.count);
            // A seat-mask revision can reorder generated samples without
            // moving the original panel. Resolve by donor-space location.
            Dictionary<Vector3Int,int> lookup=null;
            bool reordered=panel.hall&&panel.size!=p.Count;
            using(var b=new BinaryReader(new MemoryStream(bank,false))){
                b.BaseStream.Position=panel.begin;
                for(int j=0;j<panel.count;j++){
                    int k=b.ReadUInt16();
                    var refPoint=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                    var delta=new Vector3(b.ReadInt16(),b.ReadInt16(),b.ReadInt16())*.000001f;
                    var normal=new Vector3(b.ReadInt16(),b.ReadInt16(),b.ReadInt16()).normalized;
                    if(reordered){
                        if(lookup==null){
                            lookup=new Dictionary<Vector3Int,int>(p.Count);
                            for(int i=0;i<p.Count;i++){
                                var key=Key(p[i]-p[0]);
                                if(lookup.ContainsKey(key))lookup[key]=-1;else lookup.Add(key,i);
                            }
                        }
                        if(!lookup.TryGetValue(Key(refPoint),out k)||k<0)continue;
                    }
                    if(k>=p.Count)continue;
                    float distance=(p[k]-p[0]-refPoint).sqrMagnitude;
                    if(distance>(panel.hall?1.44e-6f:1e-8f)||Vector3.Dot(n[k],normal)<.83f)continue;
                    normals[k]=normal;
                    if(move&&delta.sqrMagnitude>0)shift[k]=delta;
                }
            }
            if(normals.Count<Mathf.CeilToInt(panel.count*.30f)){
                Debug.LogWarning("R177 skipped donor "+panel.name+" anchors="+normals.Count+"/"+panel.count);
                return false;
            }
            // Recheck the actual post-seat-cut triangulation before applying.
            // Retire all offending shifts, including their incident faces.
            if(triangles!=null&&shift.Count>0)for(int pass=0;pass<5;pass++){
                int prior=shift.Count;
                foreach(var t in triangles)for(int j=0;j<t.Length;j+=3){
                    int a=t[j],b=t[j+1],c=t[j+2];
                    if(!(shift.TryGetValue(a,out var da)|shift.TryGetValue(b,out var db)|shift.TryGetValue(c,out var dc)))continue;
                    var x=p[b]-p[a];var y=p[c]-p[a];var before=Vector3.Cross(x,y);
                    var after=Vector3.Cross(x+db-da,y+dc-da);
                    if(Vector3.Dot(before,after)>.91f*before.sqrMagnitude)continue;
                    shift.Remove(a);shift.Remove(b);shift.Remove(c);
                }
                if(prior==shift.Count)break;
                if(pass==4)shift.Clear();
            }
            int smoothed=0;
            foreach(var item in shift)p[item.Key]+=item.Value;
            foreach(var item in normals){
                int i=item.Key;
                float facing=Vector3.Dot(n[i],item.Value);
                if(facing<.931f||facing>.999999f)continue;
                var normal=Vector3.Lerp(n[i],item.Value,panel.hall?.48f:.37f).normalized;
                n[i]=normal;smoothed++;
                if(tangent!=null&&tangent.Count==p.Count){
                    var v=tangent[i];
                    var u=Vector3.ProjectOnPlane(new Vector3(v.x,v.y,v.z),normal).normalized;
                    if(u.sqrMagnitude>.95f)tangent[i]=new Vector4(u.x,u.y,u.z,v.w);
                }
            }
            if(shift.Count+smoothed==0)return false;
            Count++;Moved+=shift.Count;NormalCount+=smoothed;
            Debug.Log($"R177 panel {panel.name} gallery={panel.hall} moved={shift.Count} normals={smoothed} anchors={normals.Count}/{panel.count}");
            return true;
        }
        public void Release(){
            foreach(var item in owners){
                if(item.part&&item.part.sharedMesh==item.copy)item.part.sharedMesh=item.prior;
                if(item.copy)Object.Destroy(item.copy);
            }
            owners.Clear();
        }
    }
}
