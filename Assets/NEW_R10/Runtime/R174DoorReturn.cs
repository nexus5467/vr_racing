using UnityEngine;

namespace VRRacing.Desktop
{
    public sealed partial class R148Door
    {
        // NEW R14.34. The 812's painted return rises to y=.975 near the
        // latch; the generic end plate stops at .904. Bridge the two in
        // chassis space and keep all inserts on the rotating leaf.
        void Seal812Rail(Material rubber)
        {
            if(model!=0 || !Hinge)return;
            var key=(Hinge,hide);
            if(!batches.TryGetValue(key,out var shell))batches[key]=shell=new Batch();
            var v=shell.v;var f=shell.tri;
            const int count=24, sides=12;
            int begin=v.Count;
            var seam=new Vector3[count+1];
            var sweep=new Vector3[count+1];
            var axis=Hinge.localPosition;
            for(int i=0;i<=count;i++)
            {
                float u=i/(float)count;
                float end=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.63f,1f,u));
                float z=Mathf.Lerp(-.977f,-.627f,u);
                float inner=.708f+.116f*u-.017f*u*u+.006f*end;
                float upper=.972f-.059f*u-.014f*end;
                float outer=.866f-.025f*u;
                float floor=.806f+.015f*u;
                float slope=.458f-.19f*u;
                float crest=upper-(outer-inner)*slope-.013f;
                float middle=Mathf.Lerp(inner,outer,.57f);
                float shoulder=upper-(middle-inner)*slope;
                float width=outer-inner;
                float Z(float y)=>Mathf.Lerp(JambZ(false,y)+.0036f,z,Mathf.SmoothStep(0f,1f,Mathf.Min(1f,u*5f)));
                Vector3 Edge(float x,float y)=>Point(x,y,Z(y));
                void Add(float x,float y)=>v.Add(Edge(x,y)-axis);
                // Convex roll, a broad inner fascia, thin radiused corners
                // under the painted edge and a lower return into the card.
                float radius=Mathf.Min(.013f,width*.22f);
                Add(inner+.016f,floor+.012f);
                Add(inner+.006f,Mathf.Lerp(floor,upper,.38f));
                Add(inner,upper-.026f);
                Add(inner,upper-.011f);
                Add(inner+.003f,upper-.005f);
                Add(inner+.008f,upper-.004f);
                Add(middle,shoulder-.004f);
                Add(outer-radius,crest+.005f);
                Add(outer-.002f,crest);
                Add(outer,crest-.011f);
                Add(outer-.004f,floor+.013f);
                Add(outer-.012f,floor+.005f);
                seam[i]=Edge(inner+.0033f,upper-.0071f);
                sweep[i]=Edge(inner+.0025f,upper-.023f);
                if(i==0)continue;
                for(int j=0;j<sides;j++){
                    int a=begin+(i-1)*sides+j,b=begin+(i-1)*sides+(j+1)%sides;
                    f.Add(a);f.Add(b);f.Add(a+sides);
                    f.Add(a+sides);f.Add(b);f.Add(b+sides);
                }
            }
            // Close both ends with inset centres, including the slanted
            // weather face. No open edge is left behind the original lock.
            for(int k=0;k<2;k++){
                int offset=begin+k*count*sides;
                Vector3 mid=Vector3.zero;
                for(int j=0;j<sides;j++)mid+=v[offset+j];
                int center=v.Count;v.Add(mid/sides);
                for(int j=0;j<sides;j++){
                    int a=offset+j,b=offset+(j+1)%sides;
                    f.Add(center);f.Add(k==0?b:a);f.Add(k==0?a:b);
                }
            }
            // Both ends of the seals turn in under the cap. Flocked rubber
            // catches the room's highlights; the inner bead shades its base.
            for(int k=0;k<2;k++){
                int n=k==0?0:count;
                seam[n]+=new Vector3(-.007f,-.009f,.002f);
                sweep[n]+=new Vector3(-.009f,-.006f,.002f);
            }
            Cord(Hinge,rubber,.0042f,seam);
            Cord(Hinge,trim,.0024f,sweep);
            Bead(Hinge,.764f,.939f,-.787f,.030f,.015f,.040f,.006f,trim);
        }
    }
}
