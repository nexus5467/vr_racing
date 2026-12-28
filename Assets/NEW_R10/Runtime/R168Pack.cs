using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.28. The traffic solver advances the other drivers once per
    // LateUpdate. Sample their centres together after all drivers have moved.
    public sealed partial class R162Rivals
    {
        public int ParallelRuns {get;private set;}
        public float ParallelSeconds {get;private set;}
        public int RepeatContacts {get;private set;}
        public int SuppressedRepeats {get;private set;}
        public int PredictiveYields {get;private set;}
        public int SweepCorrections {get;private set;}
        struct PairState {
            public bool touching,blocked;
            public float clear,parallel,at;
        }
        struct Box {
            public Vector3 p,f,r;
            public float length,width;
            public bool valid;
            public float Project(Vector3 axis){
                return Mathf.Abs(Vector3.Dot(f,axis))*length+Mathf.Abs(Vector3.Dot(r,axis))*width;
            }
        }
        // All storage is owned by this race, including the player in slot 7.
        readonly PairState[] pairs=new PairState[64];
        readonly Box[] previousBox=new Box[8],currentBox=new Box[8];
        readonly float[] holdLane=new float[7],response=new float[7];
        float lastPlayerStrike;
        static int PairKey(int i,int j)=>i<j?i*8+j:j*8+i;
        void StartPack(){
            System.Array.Clear(pairs,0,64);
            System.Array.Clear(previousBox,0,8);
            System.Array.Clear(holdLane,0,7);
            System.Array.Clear(response,0,7);
            ParallelRuns=RepeatContacts=SuppressedRepeats=PredictiveYields=SweepCorrections=0;
            ParallelSeconds=0;lastPlayerStrike=-30;
        }
        // A pair must separate before it can generate another blow. A
        // different car can still make contact while the first one recovers.
        bool PairReady(int i,int j){
            ref PairState p=ref pairs[PairKey(i,j)];
            if(!p.touching)return true;
            if(!p.blocked){p.blocked=true;SuppressedRepeats++;}
            return false;
        }
        float RegisterBlow(int i,int j){
            ref PairState p=ref pairs[PairKey(i,j)];
            p.touching=true;p.blocked=false;p.clear=0;p.at=Time.time;
            if(j!=7)return 1;
            float since=Time.time-lastPlayerStrike;
            lastPlayerStrike=Time.time;
            if(since>3)return 1;
            RepeatContacts++;
            return Mathf.Lerp(.46f,.88f,Ramp(.4f,3,since));
        }
        void ReserveCorners(Pace a,float s,float dt,ref float aim,ref float shift){
            int i=a.number;
            holdLane[i]=Mathf.Max(0,holdLane[i]-dt);
            if(s<1540||s>Cloud+2000||a.speed<21||a.portal)return;
            for(int j=0;j<field;j++){
                var b=cars[j];
                if(j==i||b.portal||b.air||b.joining)continue;
                float gap=b.s-a.s;
                if(Mathf.Abs(gap)>12||Mathf.Abs(a.lateral-b.lateral)>4.5f)continue;
                if(a.alternate!=b.alternate&&s>14675&&s<16380&&(a.p-b.p).sqrMagnitude>225)continue;
                // A later index is still at its preceding integration step.
                float close=gap+(j>i?b.speed*dt:0);
                float next=close+(b.speed-a.speed)*.65f;
                if(Mathf.Min(Mathf.Abs(close),Mathf.Abs(next))>6.8f&&next*close>0)continue;
                float dir=Mathf.Sign(a.lateral-b.lateral);
                if(Mathf.Abs(a.lateral-b.lateral)<1.6f||Mathf.Abs(Strip(i)-Strip(j))<1)continue;
                if(!ApproachPair(a,b)&&s<Cloud+120&&Mathf.Abs(a.lateral-b.lateral)>2.75f)continue;
                float yaw=(Mathf.Abs(a.curveYaw+a.slip)+Mathf.Abs(a.corner.yaw))*a.model.HalfLength+
                          (Mathf.Abs(b.curveYaw+b.slip)+Mathf.Abs(b.corner.yaw))*b.model.HalfLength;
                // Extra reserve on a bank or during an oblique slide, with
                // a narrower shoulder for a deliberate side challenge.
                float extra=ApproachPair(a,b)&&!ComfortProtected&&Level>0?.072f:.62f;
                float width=a.model.HalfWidth+b.model.HalfWidth+extra+Mathf.Min(.42f,yaw*.68f);
                float bound=b.lateral+width*dir;
                if((bound-aim)*dir>.001f){
                    if(holdLane[i]<=0)PredictiveYields++;
                    holdLane[i]=.5f;
                    aim=bound;shift=Mathf.Max(shift,1.85f);
                }
            }
        }
        // Keep throttle recovery gradual after heavy braking. Never defer
        // braking for a slower car, nor change launch or parking behaviour.
        float Reapply(Pace a,float s,float target,float dt,float acceleration){
            int i=a.number;
            if(s<9700||s>14375||a.speed<20){response[i]=0;return acceleration;}
            if(target<a.speed-.18f)response[i]=.56f;
            else response[i]=Mathf.Max(0,response[i]-dt);
            if(target<=a.speed)return acceleration;
            return Mathf.Lerp(acceleration,2.45f,Ramp(0,.46f,response[i]));
        }
        static float AxisGap(ref Box a,ref Box b,Vector3 axis,Vector3 delta){
            return Mathf.Abs(Vector3.Dot(delta,axis))-a.Project(axis)-b.Project(axis);
        }
        // Span both the actual endpoint and intermediate car centres when a
        // corner crosses the other car's shoulder in one render step.
        static float Clearance(ref Box a,ref Box b,Vector3 delta){
            float gap=AxisGap(ref a,ref b,a.r,delta);
            gap=Mathf.Max(gap,AxisGap(ref a,ref b,b.r,delta));
            gap=Mathf.Max(gap,AxisGap(ref a,ref b,a.f,delta));
            return Mathf.Max(gap,AxisGap(ref a,ref b,b.f,delta));
        }
        void SlideAway(int i,Vector3 axis,float amount,float dt){
            if(i==7)return;
            ref Box box=ref currentBox[i];
            var a=cars[i];
            float m=Cloud+a.s;
            if(!ThroughRace||m<1500||m>Cloud+2000||a.portal||a.air||a.joining)return;
            float width=m>10920&&m<13090?8.865f:Stage(i)==2?7.28f:7.94f;
            Vector3 right=Across(a,m,Direction(a,m));
            float dir=Vector3.Dot(axis,right);
            if(Mathf.Abs(dir)<.86f)return;
            float delta=Mathf.Clamp(amount/dir,-4.15f*dt,4.15f*dt);
            float end=Mathf.Clamp(a.lateral+delta,-width,width);
            if((end-a.lateral)*dir<=.0002f)return;
            box.p+=right*(end-a.lateral);
            a.lateral=end;a.root.position=box.p;
            a.p=frame.InverseTransformPoint(box.p);
            SweepCorrections++;
        }
        void InspectPair(int i,int j,float dt){
            ref Box a=ref currentBox[i];ref Box b=ref currentBox[j];
            ref PairState pair=ref pairs[PairKey(i,j)];
            Vector3 d=b.p-a.p;
            bool close=a.valid&&b.valid&&d.sqrMagnitude<67&&Vector3.Dot(a.f,b.f)>.86f&&
                Mathf.Abs(Vector3.Dot(d,Vector3.Cross(a.f,a.r)))<.88f;
            float gap=close?Clearance(ref a,ref b,d):999;
            if(pair.touching){
                pair.clear=gap>.45f?pair.clear+dt:0;
                if(pair.clear>.17f&&Time.time-pair.at>.58f)pair.touching=false;
            }
            float z=Vector3.Dot(d,a.f),x=Vector3.Dot(d,a.r);
            if(close&&Mathf.Abs(z)<3.6f&&Mathf.Abs(x)<4.6f&&Mathf.Abs(x)>1.5f&&
                cars[i].speed>=25&&(j==7?body.velocity.sqrMagnitude>=625:cars[j].speed>=25)){
                float t=pair.parallel;pair.parallel+=dt;
                if(pair.parallel>=.25f){
                    if(t<.25f){ParallelRuns++;ParallelSeconds+=t;}
                    ParallelSeconds+=dt;
                }
            }else pair.parallel=0;
            if(!close||gap>.52f||Mathf.Abs(x)<1.45f||Mathf.Abs(z)>a.length+b.length+.15f)return;
            if(previousBox[i].valid&&previousBox[j].valid){
                Vector3 past=previousBox[j].p-previousBox[i].p;
                Vector3 change=d-past;
                if(change.sqrMagnitude<2.25f&&change.sqrMagnitude>.00004f){
                    float t=Mathf.Clamp(-Vector3.Dot(past,change)/change.sqrMagnitude,.35f,1);
                    float interim=Clearance(ref a,ref b,past+change*t);
                    if(interim<0)gap=Mathf.Min(gap,interim/t);
                }
            }
            float amount=(cars[i].skidTime>0?.112f:.038f)-gap;
            if(amount<=0)return;
            Vector3 normal=x>0?a.r:-a.r;
            if(j==7)SlideAway(i,-normal,amount,dt);
            else{
                SlideAway(i,-normal,amount*.5f,dt);
                SlideAway(j,normal,amount*.5f,dt);
            }
        }
        void ReviewPack(float dt){
            if(dt<=0)return;
            for(int i=0;i<8;i++){
                if(i>=field&&i<7)continue;
                Pace a=i==7?null:cars[i];
                Transform tr=i==7?driver.transform:a.root;
                currentBox[i]=new Box{p=tr.position,r=tr.right,f=tr.forward,
                    width=i==7?(roster.CurrentIndex==0?1.065f:1.12f):a.model.HalfWidth,
                    length=i==7?PlayerHalfLength:a.model.HalfLength,
                    valid=i==7?!R164Course.Relocated:!a.portal&&!a.air};
            }
            for(int i=0;i<field;i++){
                for(int j=i+1;j<field;j++)InspectPair(i,j,dt);
                InspectPair(i,7,dt);
            }
            System.Array.Copy(currentBox,previousBox,8);
        }
    }
}
