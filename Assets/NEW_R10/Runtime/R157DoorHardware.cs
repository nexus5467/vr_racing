using UnityEngine;
using System.Collections.Generic;

namespace VRRacing.Desktop
{
    public sealed partial class R148Door
    {
        // All dimensions below are in closed chassis axes. Both faces of
        // the return follow the same cut as R148Clip, including the belt rise.
        float JambZ(bool front,float y){
            float low=y-shape.sill;
            if(model>=9){
                if(front)return shape.front-(model==10?.058f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.70f,.89f,y)):0);
                float kick=model==10?.14f:model==9?.025f:0;
                return shape.rear+kick*Mathf.Clamp01(1-low/.165f);
            }
            float h=Mathf.Clamp01((y-shape.rail)/(shape.roof-shape.rail));
            float edge=front?shape.front-.075f*Mathf.Clamp01(1-low*5)-h*shape.rake:
                shape.rear+.17f*Mathf.Clamp01(1-low*2.25f)+.048f*h;
            if(model==0)return front?Mathf.Min(edge,.291f-.122f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.864f,.952f,y))):edge;
            var glass=windows[model];
            float belt=Mathf.SmoothStep(0,1,Mathf.InverseLerp(glass.z-.205f,glass.z-.012f,y));
            float pane=Mathf.Clamp01((y-glass.z)/(glass.w-glass.z));
            return front?Mathf.Lerp(edge,glass.y+.006f-pane*shape.rake,belt):
                Mathf.Max(edge,Mathf.Lerp(shape.rear,glass.x-.012f,belt));
        }

        // Outboard margin measured at both jambs, in mm. A recessed intake
        // limits the sports coupes. The native three doors keep their skins.
        static readonly int[,] skin={
            {905,904,933,868,894,951,967,924},
            {838,867,894,837,847,881,907,869},
            {817,887,895,813,813,876,892,832},
            {837,853,866,700,821,802,805,738},
            {736,777,781,705,741,781,785,719},
            {798,841,859,784,803,844,869,821},
            {792,829,837,746,801,824,819,742},
            {837,853,866,699,821,802,805,738},
            {795,831,838,746,806,832,829,751},
            {747,749,739,699,746,749,739,704},
            {789,797,794,772,793,801,797,772},
            {771,786,775,718,771,788,779,721}
        };
        float Margin(bool front,float y){
            float t=Mathf.Clamp01((y-shape.sill)/(shape.rail-shape.sill))*3;
            int j=Mathf.Min(2,(int)t);
            int k=j+(front?0:4);
            float margin=.001f*Mathf.Lerp(skin[model,k],skin[model,k+1],t-j);
            // The open 812 quarter panel rolls sharply inward above the belt.
            if(model==0&&!front)margin-=.044f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.794f,.892f,y));
            return margin;
        }
        Vector3 Point(float x,float y,float z)=>new Vector3(Side*x,y,z);

        // Sweep a closed round section through a polyline. Project the old
        // section axis onto the new tangent plane to avoid twisting at bends.
        void Cord(Transform parent,Material finish,float radius,params Vector3[] line){
            var key=(parent,finish);
            if(!batches.TryGetValue(key,out var batch))batches[key]=batch=new Batch();
            var v=batch.v;var tri=batch.tri;
            var offset=parent==Hinge?Hinge.localPosition:Vector3.zero;
            int first=v.Count;
            const int sides=10;
            var axis=Vector3.right;
            for(int i=0;i<line.Length;i++){
                var tangent=(line[Mathf.Min(i+1,line.Length-1)]-line[Mathf.Max(0,i-1)]).normalized;
                if(Mathf.Abs(Vector3.Dot(axis,tangent))>.97f)axis=Vector3.up;
                axis=Vector3.ProjectOnPlane(axis,tangent).normalized;
                var other=Vector3.Cross(tangent,axis);
                int start=v.Count;
                for(int j=0;j<sides;j++){
                    float a=j*(Mathf.PI*2/sides);
                    v.Add(line[i]-offset+radius*(axis*Mathf.Cos(a)+other*Mathf.Sin(a)));
                    if(i==0)continue;
                    int m=start+j,n=start+(j+1)%sides;
                    tri.Add(m-sides);tri.Add(n-sides);tri.Add(m);
                    tri.Add(m);tri.Add(n-sides);tri.Add(n);
                }
            }
            int last=v.Count-sides;
            for(int j=1;j<sides-1;j++){
                tri.Add(first);tri.Add(first+j+1);tri.Add(first+j);
                tri.Add(last);tri.Add(last+j);tri.Add(last+j+1);
            }
        }
        // Form a matched lip and backing flange along each return. Shared with
        // existing trim batches, so opening the door introduces no new draw calls.
        void FoldJamb(Material rubber){
            foreach(bool leaf in new[]{false,true}){
                var parent=leaf?Hinge:chassis;
                float clearance=leaf?.0067f:.0083f;
                foreach(bool front in new[]{true,false}){
                    float top=model==0?(front?.857f:.891f):model<9?windows[model].z-.068f:shape.rail-.049f;
                    var path=new Vector3[44];var bead=new Vector3[44];
                    float dir=front!=leaf?1:-1;
                    for(int i=0;i<path.Length;i++){
                        float u=(float)i/(path.Length-1);
                        float y=Mathf.Lerp(shape.sill+.039f,top,u);
                        float x=Margin(front,y)-(leaf?.0155f:.019f);
                        float z=JambZ(front,y);
                        float radius=.012f*(1-Mathf.SmoothStep(0,1,Mathf.Min(u,1-u)*13));
                        path[i]=Point(x-radius,y,z+dir*(clearance+radius*.45f));
                        bead[i]=Point(x-.005f-radius,y,z+dir*(.0046f+radius*.45f));
                    }
                    Cord(parent,trim,.0054f,path);
                    Cord(parent,rubber,.0033f,bead);
                }
                // Sill seal tucked inboard of the moving skin. A curved end
                // turns up into the heel of each jamb without crossing the pivot.
                float x0=leaf?shape.inner+.085f:shape.inner+.018f;
                var sill=new Vector3[37];
                for(int i=0;i<sill.Length;i++){
                    float u=i/36f;
                    float lift=.035f*Mathf.Pow(Mathf.Abs(2*u-1),10);
                    float y=shape.sill+(leaf?.008f:-.005f)+lift;
                    float z=Mathf.Lerp(JambZ(false,y)+.036f,JambZ(true,y)-.037f,u);
                    sill[i]=Point(x0+.006f*Mathf.Sin(u*Mathf.PI),y,z);
                }
                Cord(parent,rubber,.0052f,sill);
            }
            if(model==0){
                // Exposed frameless window channel and flocked wiper lip, only
                // on the 812 leaf. Stop before the mirror mounting foot.
                var belt=new Vector3[32];
                for(int i=0;i<belt.Length;i++){
                    float u=i/31f;
                    belt[i]=Point(.856f+.010f*(1-u),.845f+.024f*(1-u)*(1-u),Mathf.Lerp(-.912f,.085f,u));
                }
                Cord(Hinge,trim,.0051f,belt);
                Seal812Rail(rubber);
            }
        }
        void DressJamb(Material rubber,Material nickel){
            FoldJamb(rubber);
            float h=shape.rail-shape.sill;
            float lockY=shape.sill+h*.60f;
            // Clear the electric saloon's factory support behind the strike.
            float z=JambZ(false,lockY)+(model==2?.016f:0);
            float x=Mathf.Lerp(model==0?.759f:shape.inner,Margin(false,lockY),.52f);
            latch=Point(x,lockY,z);
            // Two continuous bulb seals sit on the returns, a few millimetres
            // proud of the fold. Leave space for the striker at mid-height.
            foreach(bool front in new[]{true,false}){
                float high=model==0?(front?.857f:.893f):model<9?windows[model].z-.065f:shape.rail-.04f;
                foreach(bool moving in new[]{false,true}){
                    var path=new Vector3[29];
                    for(int j=0;j<path.Length;j++){
                        float y=Mathf.Lerp(shape.sill+.026f,high,j/28f);
                        float inner=model==0?(moving?.759f:.693f):shape.inner-.007f;
                        float sidewall=Mathf.Lerp(inner,Margin(front,y),moving?.78f:.19f);
                        float sign=front!=moving?1:-1;
                        path[j]=Point(sidewall,y,JambZ(front,y)+sign*.0045f);
                    }
                    Cord(moving?Hinge:chassis,rubber,moving?.008f:.010f,path);
                }
            }

            // The U-bolt is on the fixed pillar. Its complement is a recessed
            // catch on the rotating leaf. Dark inserts keep the slot legible.
            Bead(chassis,x,lockY,z-.021f,.113f,.133f,.052f,.012f,rubber);
            Bead(chassis,x,lockY,z+.004f,.060f,.084f,.008f,.003f,nickel);
            Cord(chassis,nickel,.0053f,
                Point(x,lockY-.018f,z+.005f),Point(x,lockY-.018f,z+.031f),
                Point(x,lockY-.013f,z+.037f),Point(x,lockY+.013f,z+.037f),
                Point(x,lockY+.018f,z+.031f),Point(x,lockY+.018f,z+.005f));
            Bead(Hinge,x,lockY,z+.025f,.108f,.142f,.050f,.013f,rubber);
            Bead(Hinge,x,lockY,z-.002f,.074f,.102f,.008f,.003f,satin);
            Bead(Hinge,x,lockY,z-.007f,.055f,.037f,.008f,.003f,trim);
            for(int j=-1;j<=1;j+=2){
                float face=lockY+j*.030f;
                Cord(chassis,trim,.0043f,Point(x,face,z+.007f),Point(x,face,z+.010f));
                Cord(Hinge,nickel,.005f,Point(x,face,z-.005f),Point(x,face,z-.009f));
            }
            // The hinge pin is concentric with the original yaw pivot. Each
            // moving sleeve runs between two fixed knuckles on a common shaft.
            float pin=shape.x-.05f;
            for(int j=0;j<2;j++){
                float y=shape.sill+h*(j==0?.33f:.70f);
                float pivot=shape.front;
                Bead(chassis,pin-.046f,y,pivot+.023f,.090f,.087f,.050f,.012f,rubber);
                Bead(Hinge,pin-.031f,y,pivot-.022f,.070f,.034f,.053f,.009f,satin);
                Cord(chassis,nickel,.0075f,Point(pin,y-.048f,pivot),Point(pin,y+.048f,pivot));
                Cord(Hinge,satin,.015f,Point(pin,y-.018f,pivot),Point(pin,y+.018f,pivot));
                for(int a=-1;a<=1;a+=2){
                    Cord(chassis,rubber,.0154f,Point(pin,y+a*.019f,pivot),Point(pin,y+a*.041f,pivot));
                    Cord(chassis,nickel,.006f,Point(pin-.064f,y+a*.023f,pivot-.004f),
                        Point(pin-.064f,y+a*.023f,pivot-.009f));
                }
            }
            // Soft lower weather strip and the stepped metal scuff insert.
            float reach=shape.front-shape.rear;
            float centre=(shape.front+shape.rear)*.5f;
            float lip=shape.inner+.044f;
            Bead(chassis,lip,shape.sill+.052f,centre+.052f,.048f,.005f,reach*.381f,.002f,nickel);
            for(int j=-1;j<=1;j+=2)
                Bead(chassis,lip+.019f*j,shape.sill+.055f,centre+.052f,.002f,.0015f,reach*.367f,.0006f,trim);
            if(model==0)Hardware812(rubber,nickel);
        }

        R148Foley cues;
        Vector3 latch;
        bool caught,detent,stop;
        float command;
        Transform lever;
        public Vector3 Latch=>chassis.TransformPoint(latch);
        internal void Connect(R148Foley foley){
            cues=foley;command=0;detent=stop=caught=false;
        }
        internal void Release(float seconds,float amount=1){
            if(!lever)return;
            float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.028f,.151f,seconds));
            lift*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.20f,.33f,seconds));
            lever.localRotation=Quaternion.Euler(0,-Side*8.4f*lift*amount,0);
        }
        // Remap the shared command rather than integrating by frame. A VR
        // cancellation passes the same command back through this curve.
        float Travel(float fraction){
            float q=Mathf.Clamp01(fraction);
            float check=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,.67f,q));
            float heavy=model==11||model==1?1.14f:model==3||model==7?.85f:1;
            return q+heavy*(.041f*(q-check)+.34f*q*(1-q)*(q-.5f));
        }
        void Contact(float fraction){
            if(!cues)return;
            if(fraction<command&&lever)lever.localRotation=Quaternion.identity;
            if(!detent&&command<.56f&&fraction>=.56f){
                detent=true;cues.Play("check",model,Hinge.TransformPoint(Vector3.up*(shape.sill+.53f*(shape.rail-shape.sill))));
            }
            if(!stop&&command<.954f&&fraction>=.954f){
                stop=true;cues.Play("stop",model,Hinge.TransformPoint(Vector3.up*(shape.sill+.53f*(shape.rail-shape.sill))));
            }
            if(!caught&&fraction<command&&command>.046f&&fraction<=.046f){
                caught=true;cues.Play("close",model,Latch);
            }
            command=fraction;
        }
    }
}
