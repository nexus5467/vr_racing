using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.27. Aerodynamic assistance changes the speed request only.
    // Longitudinal travel, steering, contact guards and XR own the final pose.
    public sealed partial class R162Rivals
    {
        sealed class Slipstream
        {
            public int state,leader=-2;
            public float charge,gain,timer,lockout,line,start,brake,deny,cover,guard;
            public bool counted,clear,abreast,legacy;
            public void End(float rest){
                state=0;leader=-2;timer=charge=gain=line=start=0;lockout=rest;
                clear=counted=abreast=legacy=false;
            }
        }
        public int DraftCount {get;private set;}
        public int PullOutCount {get;private set;}
        public int DraftPassCount {get;private set;}
        public int DraftAbortCount {get;private set;}
        public int LateBrakeCount {get;private set;}
        public int TacticalBlocks {get;private set;}
        public int ClearanceCount {get;private set;}
        public float PeakTow {get;private set;}
        public float Tow(int i)=>i>=0&&i<field?cars[i].tow.charge:0;
        public float DraftBoost(int i)=>i>=0&&i<field?cars[i].tow.gain:0;
        public int DraftTarget(int i)=>i>=0&&i<field?cars[i].tow.leader:-2;
        public int DraftState(int i)=>i>=0&&i<field?cars[i].tow.state:0;
        void ClearTactics(){
            DraftCount=PullOutCount=DraftPassCount=DraftAbortCount=LateBrakeCount=TacticalBlocks=ClearanceCount=0;
            PeakTow=0;
            foreach(var car in cars){car.tow.End(0);car.tow.brake=car.tow.deny=car.tow.cover=0;}
        }
        // No wake across portals, the disconnected seabed lanes or flight.
        static bool TowRoad(float s)=>s>1410&&s<14400||s>16520&&s<17850||s>18300&&s<19200;
        void AbortTow(Slipstream w){
            if(w.counted&&w.state!=3)DraftAbortCount++;
            w.End(1.6f);
        }
        float LateBrake(Pace a,float s,float lead,float side,float early,float target,float cap,float look){
            if(a.draft>0||a.skidTime>0||a.impactLock>0||!TowRoad(s)||a.speed<19||
                (a.battle<=0&&a.tow.state!=2&&a.style!=1)||a.action==5||
                (lead<0&&lead>-19&&Mathf.Abs(side)<3.3f))return early;
            // Never add speed here. Postpone part of the normal lift only
            // while the preview permits a stop with less than 8.2 m/s².
            float ceiling=Mathf.Sqrt(cap*cap+16.3f*look)-.28f;
            float later=Mathf.Min(Mathf.Min(ceiling,target),Mathf.Min(a.speed,early+(a.style==1?.42f:.26f)));
            if(later<=early+.025f)return early;
            if(a.tow.brake<=0)LateBrakeCount++;
            a.tow.brake=1.2f;
            return later;
        }
        // Test the swept strip, both now and at the end of the lane change.
        // A faster car arriving from behind also owns its space.
        bool Corridor(Pace a,int target,float line,float lead,float side,float speed,float seconds){
            if(Mathf.Abs(line)>7.93f)return false;
            float lo=Mathf.Min(a.lateral,line),hi=Mathf.Max(a.lateral,line);
            float pad=ComfortProtected?.86f:Level==0?.69f:.45f;
            for(int j=-1;j<field;j++){
                if(j==target||j==a.number)continue;
                var other=j<0?null:cars[j];
                if(other!=null&&other.portal)continue;
                float gap=j<0?-lead:other.s-a.s;
                float end=gap+((j<0?speed:other.speed)-a.speed)*seconds;
                if(Mathf.Min(gap,end)>10||Mathf.Max(gap,end)<-9)continue;
                float x=j<0?a.lateral-side:other.lateral;
                float width=(j<0?SideGap(a):a.model.HalfWidth+other.model.HalfWidth)+pad;
                float dx=j<0?Vector3.Dot(body.velocity,driver.transform.right):other.curveYaw*other.speed;
                float future=x+Mathf.Clamp(dx*seconds,-1.4f,1.4f);
                if(Mathf.Min(x,future)<hi+width&&Mathf.Max(x,future)>lo-width)return false;
            }
            return true;
        }
        // One modest cover move against a real pursuer. Don't shadow a
        // challenger already drawing alongside or squeeze a third vehicle.
        void CoverLine(Pace a,float lead,float side,float speed,ref float aim,ref float shift){
            if(a.shield>0||a.draft>0||Level==0||ComfortProtected||a.action!=0)return;
            if(a.tow.cover>0){
                if(!Corridor(a,-2,a.tow.guard,lead,side,speed,1.3f)){a.tow.cover=0;return;}
                aim=a.tow.guard;shift=Mathf.Min(shift,1.2f);a.action=2;
                return;
            }
            if(a.tow.deny>0)return;
            for(int j=0;j<field;j++){
                var b=cars[j];
                float behind=a.s-b.s;
                if(b.tow.leader!=a.number||b.tow.charge<.33f||b.tow.state!=1||behind<16||behind>32||
                   b.speed<a.speed-.15f||Mathf.Abs(Strip(j)-Strip(a.number))<2.9f)continue;
                float dir=Mathf.Sign(Strip(j)-Strip(a.number));
                float line=Strip(a.number)+dir*(Level==2?.53f:.34f);
                if(!Corridor(a,-2,line,lead,side,speed,1.45f))continue;
                aim=line;shift=Mathf.Min(shift,1.2f);a.action=2;
                a.tow.deny=7.4f;TacticalBlocks++;DefenseCount++;BlockCount++;
                a.tow.cover=1.05f;a.tow.guard=line;
                return;
            }
        }
        void Tactics(Pace a,float s,float lead,float side,float speed,bool occupied,float dt,
                     ref float rate,ref float aim,ref float shift){
            var w=a.tow;
            w.brake=Mathf.Max(0,w.brake-dt);
            w.deny=Mathf.Max(0,w.deny-dt);
            w.cover=Mathf.Max(0,w.cover-dt);
            w.lockout=Mathf.Max(0,w.lockout-dt);
            w.gain=0;
            if(!TowRoad(s)||a.speed<17||a.skidTime>0||a.impactLock>0||a.air||a.portal){
                if(w.state!=0)AbortTow(w);
                return;
            }
            if(w.state==3){
                w.timer-=dt;
                if(w.timer<=0)w.End(4);
                return;
            }
            // Sample the human's own road section. At 40 m range a
            // chord through a banked spiral can miss the lane by metres.
            if(Mathf.Abs(lead)<50){
                float at=PlayerProgress+Cloud;
                side=a.lateral-Vector3.Dot(driver.transform.position-Axis(a,at),R164Course.Right(at));
            }
            if(w.state==0){
                if(!occupied&&a.weatherRisk<.58f)CoverLine(a,lead,side,speed,ref aim,ref shift);
                if(w.lockout>0||a.shield>0||a.action==2||a.lift>0)return;
                // Find the nearest viable wake, including the human car.
                float nearest=43;
                int index=-2;
                for(int j=-1;j<field;j++){
                    if(j==a.number)continue;
                    var b=j<0?null:cars[j];
                    float distance=j<0?-lead:b.s-a.s;
                    if(distance<11||distance>=nearest)continue;
                    if(j<0?R164Course.Relocated:b.air||b.portal||b.skidTime>0)continue;
                    float v=j<0?speed:b.speed;
                    if(v<17||v>a.speed+3.2f||a.speed-v>8)continue;
                    float delta=Mathf.Abs(j<0?side:a.lateral-b.lateral);
                    if(delta>1.35f+distance*.093f)continue;
                    nearest=distance;index=j;
                }
                if(index==-2)return;
                w.state=1;w.leader=index;
            }
            int id=w.leader;
            var front=id<0?null:cars[id];
            float gap=id<0?-lead:front.s-a.s;
            float leaderSpeed=id<0?speed:front.speed;
            float x=id<0?a.lateral-side:front.lateral;
            float diff=a.lateral-x;
            float closing=a.speed-leaderSpeed;
            float half=id<0?SideGap(a):a.model.HalfWidth+front.model.HalfWidth;
            if(gap>47||leaderSpeed<13||(id<0?R164Course.Relocated:front.air||front.portal||front.skidTime>0)){
                AbortTow(w);return;
            }
            w.timer+=dt;
            if(w.state==1){
                if(gap<8||w.timer>44||Mathf.Abs(diff)>5.5f||a.shield>0){AbortTow(w);return;}
                float lane=Strip(a.number);
                float sign=Mathf.Sign(lane-x);
                float margin=half+(ComfortProtected?.98f:Level==0?.86f:.57f);
                float safeLine=x+sign*Mathf.Max(Mathf.Abs(lane-x),margin+.26f);
                float reserve=12+Mathf.Max(0,closing)*1.16f+Mathf.Max(0,closing)*Mathf.Max(0,closing)/18;
                // A rain plume raises the minimum gap for a new move.
                // Leave committed passes to the normal corridor checks.
                reserve+=a.weatherRisk*(3.8f+.16f*Mathf.Max(0,closing));
                if(a.weatherRisk>.48f&&gap<reserve&&Mathf.Abs(diff)<half+.61f){
                    R170Weather.AiYields++;AbortTow(w);return;
                }
                bool fixedQueue=id>=0&&a.rank>=4&&IsLeader(a,front);
                // At long range a driver may tuck in, but keeps an escape
                // route, a closing-speed reserve and the original lane order.
                if(!occupied&&!fixedQueue&&gap>reserve+2&&a.lift<=0&&
                   Mathf.Abs(lane-x)>2.02f&&Mathf.Abs(lane-x)<4.7f&&Mathf.Abs(safeLine)<7.93f){
                    float inside=Mathf.MoveTowards(lane,x,Mathf.Min(1.64f,Mathf.Abs(lane-x)-1.1f));
                    if(Corridor(a,id,inside,lead,side,speed,1.5f)&&Corridor(a,id,safeLine,lead,side,speed,1.5f)){
                        aim=inside;shift=Mathf.Min(shift,1.39f);
                    }
                }
                float exposure=(1-Ramp(.5f,1.6f+.105f*gap,Mathf.Abs(diff)))*
                    (1-Ramp(14,48,gap))*Mathf.Clamp01(leaderSpeed*leaderSpeed/1089f);
                w.charge=Mathf.Clamp01(w.charge+dt*(exposure*.96f-.046f));
                if(w.charge>.16f&&!w.counted){DraftCount++;w.counted=true;}
                if(!fixedQueue&&!occupied&&a.lift<=0&&gap>reserve&&w.charge>.34f&&
                    gap<(18f+Mathf.Clamp(closing*1.22f,0,6.4f))&&closing>-.2f&&Mathf.Abs(safeLine-a.lateral)>.42f){
                    if(!Corridor(a,id,safeLine,lead,side,speed,1.7f)){
                        ClearanceCount++;AbortTow(w);return;
                    }
                    w.line=safeLine;w.start=a.lateral;w.timer=0;w.state=2;
                    AttackCount++;
                }else if(!occupied&&gap>reserve&&exposure>0&&a.lift<=0){
                    w.gain=exposure*(.51f+1.16f*w.charge)*(1-.67f*a.weatherRisk);
                }
            }
            if(w.state==2){
                if(id<0&&a.passing)w.legacy=true;
                if(!w.clear&&Mathf.Abs(a.lateral-w.start)>.35f&&Mathf.Abs(diff)>half+.28f){
                    PullOutCount++;w.clear=true;
                }
                if(w.clear&&Mathf.Abs(gap)<2.7f&&Mathf.Abs(diff)>=half-.02f)w.abreast=true;
                float length=a.model.HalfLength+(id<0?PlayerHalfLength:front.model.HalfLength);
                if(gap< -length-.4f){
                    if(w.abreast){
                        DraftPassCount++;w.state=3;w.timer=1.4f;w.charge=0;
                        if(id<0&&!w.legacy){OvertakeCount++;CoursePasses++;}
                    }else AbortTow(w);
                    return;
                }
                if(occupied||w.timer>34||Mathf.Abs(diff)>6.2f||gap>30||
                   !Corridor(a,id,w.line,lead,side,speed,1.15f)){
                    ClearanceCount++;AbortTow(w);return;
                }
                if(Mathf.Abs(diff)<half+.24f&&gap<8+Mathf.Max(0,closing)*.92f){
                    ClearanceCount++;AbortTow(w);return;
                }
                // The leader can still cover a few decimetres before
                // turn-in. Follow its outside shoulder without cutting in.
                float outward=Mathf.Sign(w.line-w.start);
                float width=half+(ComfortProtected?.91f:Level==0?.72f:.32f);
                float outside=x+outward*width;
                aim=outward>0?Mathf.Max(w.line,outside):Mathf.Min(w.line,outside);
                if(Mathf.Abs(aim-w.line)>.001f&&!Corridor(a,id,aim,lead,side,speed,1.15f)){
                    ClearanceCount++;AbortTow(w);return;
                }
                shift=Mathf.Max(shift,1.92f);a.action=1;
                // Let stored speed run out, without stacking the ordinary
                // duel bonus or defeating a braking or following command.
                if(a.lift<=0&&a.battle<=0)w.gain=w.charge*(a.style==1?2.44f:a.style==2?2.28f:1.84f);
                w.charge=Mathf.MoveTowards(w.charge,0,dt*.107f);
            }
            if(w.gain>0){
                float v=R164Course.SpeedLimit(s+24)*RoadFactor203(challenge);
                w.gain=Mathf.Clamp(Mathf.Sqrt(v*v+480)-rate,0,w.gain);
                rate+=w.gain;PeakTow=Mathf.Max(PeakTow,w.gain);
            }
        }
    }
}
