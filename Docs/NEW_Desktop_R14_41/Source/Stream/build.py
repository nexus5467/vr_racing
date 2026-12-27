"""Rebuild NEW R14.41 from a clean R14.40 Assets folder into a staging folder."""
from pathlib import Path
import sys
src,target=map(Path,sys.argv[1:3])
assert target.resolve()!=src.resolve()
def source(path):
    global s,out
    out=target/path
    s=(src/path).read_text(encoding='utf-8-sig')
def sub(a,b):
    global s
    assert s.count(a)==1,a
    s=s.replace(a,b)
def save():
    out.parent.mkdir(parents=True,exist_ok=True)
    out.write_bytes(s.encode())
source('NEW_R10/Runtime/R10Route.cs')
sub('public Bounds box;', '''public Bounds box;
            public bool shown;
            public float range;''')
sub('readonly List<Mesh> meshes=', '''// NEW R14.41. The tile renderers are private to this component.
        // The shortlist omits only disabled tiles that cannot enter range
        // until the next search. It never culls by one eye's frustum.
        const float SearchStep=36;
        Block[] nearby;
        Vector3 searchPoint;
        int searchTier=-1,nearbyCount;
        bool searchHarbour;
        readonly List<Mesh> meshes=''')
sub('            BindWaterline();','''            nearby=new Block[blocks.Count];
            BindWaterline();''')
sub('        void LateUpdate(){','''        void RefreshTiles(Vector3 pos,int tier,bool inside){
            searchPoint=pos;searchTier=tier;searchHarbour=inside;nearbyCount=0;
            foreach(var b in blocks){
                bool boat=b.kind==2||b.kind==3;
                // Keep visible entries even after a teleport. They must be
                // retired by the ordinary test this frame, in the same order.
                if(boat||inside){
                    if(b.shown||boat)nearby[nearbyCount++]=b;
                    continue;
                }
                bool box=b.kind>=9&&b.kind<=12;
                float far=b.kind==8?930:b.kind==5?181:b.kind==6?298:b.kind==7?234:b.kind==0?212:520;
                b.range=box?Cutoff(b.kind,tier):b.reach+far*(tier==0?.72f:1);
                // Enclose the box in its existing bounding sphere. The extra
                // metre covers floating-point roundoff at world-scale offsets.
                float span=b.range+(box?b.reach:0)+SearchStep+1;
                if(b.shown||(pos-b.center).sqrMagnitude<=span*span)
                    nearby[nearbyCount++]=b;
            }
        }
        void LateUpdate(){''')
i=s.index('            foreach(var b in blocks)',s.index('            Visible=0;'))
j=s.index('        void OnDestroy()',i)
s=s[:i]+'''            if(tier!=searchTier||inside!=searchHarbour||(pos-searchPoint).sqrMagnitude>=SearchStep*SearchStep)
                RefreshTiles(pos,tier,inside);
            for(int i=0;i<nearbyCount;i++){
                var b=nearby[i];
                bool show;
                if(b.kind==2||b.kind==3)show=inside;
                else if(inside)show=false;
                else{
                    float radius=b.range+(b.kind>=5&&b.shown?16:0);
                    float distance=b.kind>=9&&b.kind<=12?b.box.SqrDistance(pos):(pos-b.center).sqrMagnitude;
                    show=distance<radius*radius;
                }
                if(show!=b.shown){
                    b.render.enabled=show;
                    b.shown=show;
                }
                if(show)Visible++;
            }
        }
'''+s[j:]
save()
source('NEW_R09/Runtime/R09Detail.cs')
sub('        struct Cluster { public Bounds extent; public int sleeping,count; }','''        // NEW R14.41. Fold the padded bounds once on registration, keeping
        // timed scans in managed code even when checking both sides of a gate.
        struct Cluster {
            public Vector3 lower,upper;
            public int sleeping,count;
            public bool Contains(Vector3 p){
                return p.x>=lower.x&&p.x<=upper.x&&p.z>=lower.z&&p.z<=upper.z&&
                       p.y>=lower.y&&p.y<=upper.y;
            }
        }''')
sub('''            var bounds=new Bounds(p, Vector3.one*(2.21f*radius));
            if(at==clusters.Count)clusters.Add(new Cluster{extent=bounds,count=1});
            else {var c=clusters[at];c.count++;c.extent.Encapsulate(bounds);clusters[at]=c;}''','''            var pad=Vector3.one*(1.105f*radius);
            if(at==clusters.Count)clusters.Add(new Cluster{lower=p-pad,upper=p+pad,count=1});
            else {
                var c=clusters[at];
                c.lower=Vector3.Min(c.lower,p-pad);
                c.upper=Vector3.Max(c.upper,p+pad);
                c.count++;
                clusters[at]=c;
            }''')
sub('!cluster.extent.Contains(p) && (!approach||!cluster.extent.Contains(destination))','!cluster.Contains(p) && (!approach||!cluster.Contains(destination))')
save()
