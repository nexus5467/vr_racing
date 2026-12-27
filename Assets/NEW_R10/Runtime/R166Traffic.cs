using UnityEngine;

namespace VRRacing.Desktop
{
    // One vehicle per grid slot. All distances and velocities below are in
    // metres and seconds. The player remains under the normal wheel solver.
    public sealed partial class R162Rivals
    {
        static int Level=>Mathf.Clamp(R164Race.ContactLevel,0,2);
        float yawKick,lastYaw,contestUntil;
        public float PeakYawRate {get;private set;}
        public float SlipAngle(int i)=>i>=0&&i<field?cars[i].slip*Mathf.Rad2Deg:0;
        public float LastClosingSpeed {get;private set;}
        public int TrafficHits=>ContactCount+RivalHitCount;
        public int DoorChallenges {get;private set;}
        public int SafetyYields {get;private set;}
        static bool RightInside(Pace a)=>a.rank==3||a.rank==5;
        static float SpeedProfile(Pace a)=>a.number==6?.37f:a.number==5?.18f:
            a.number==4?-.13f:a.number==3?.27f:(a.number-1)*.19f;
        float GridOffset(int i){
            if(field!=7)return i==0?17:i==1?8:i==2?(field==5?-1.65f:-5.3f):i==3?-3.6f:-5.65f;
            // The starting straight has only seven metres behind the
            // driver's axle. Stagger the front rows, not a fictitious tail.
            return i==0?17:i==1?14:i==2?7.8f:i==3?-.55f:i==4?-2.2f:i==5?-4.05f:-4.3f;
        }
        static bool IsLeader(Pace a,Pace b){
            if(a==b||b.rank>=4)return false;
            if(a.rank==4)return b.lane<0;
            if(a.rank==5)return b.rank==3||b.lane>0;
            return a.rank==6&&b.lane==0&&b.rank<3;
        }
        bool GateClear(Pace a){
            if(a.rank<4)return true;
            for(int j=0;j<field;j++){
                var b=cars[j];
                if(IsLeader(a,b)&&b.s+Cloud<Arrival+11)return false;
            }
            return true;
        }
        void ClearImpacts(){
            ClearTactics();StartPack();
            RearCount=SideHitCount=RubCount=RivalHitCount=SlideCount=StabilizedCount=0;
            DoorChallenges=SafetyYields=0;contestUntil=0;
            PeakYawRate=PeakSlip=LastClosingSpeed=yawKick=lastYaw=0;
            LastImpactKind=-1;
            foreach(var a in cars){
                a.slip=a.skidTime=a.skidAngle=a.skidAway=a.impactLock=a.blockRest=0;
                a.overtaking=false;
            }
        }

        // Only continue an approach when longitudinal contact is possible
        // on a safe straight. On curves the ordinary braking rule owns it.
        bool Contested(Pace a,float s,float ahead,float lateral,float velocity){
            if(Level==0||ComfortProtected||!OpenStraight(s)||touchCooldown>0||a.impactLock>0)return false;
            float side=Mathf.Abs(lateral);
            if(side>2.8f||velocity<12||Mathf.Abs(ahead)>13)return false;
            if(ahead>3.65f&&velocity>a.speed+.22f)return true;
            if(ahead< -4.5f&&a.speed>velocity+1.5f&&Level==2)return true;
            return Mathf.Abs(ahead)<3.25f&&side>1.94f&&Mathf.Abs(velocity-a.speed)<6;
        }
        // Reserve side space for a car that could actually come alongside.
        // A runner twenty metres up the bridge must not displace an AI
        // into the human already beside it. Include two seconds of closing
        // speed and a braking reserve before borrowing that runner's strip.
        bool CanBorrowStrip(Pace a,Pace b,float s){
            if(s<10920||s>13090||Mathf.Abs(a.s-PlayerProgress)>10||!ApproachPair(a,b))return false;
            float gap=b.s-a.s;
            float closing=Mathf.Max(0,(a.speed-b.speed)*Mathf.Sign(gap));
            return Mathf.Abs(gap)>10+closing*2+closing*closing/18;
        }
        void AdjustTraffic(Pace a,float s,float lead,float side,float speed,float dt,
                           ref float aim,ref float rate,ref float shift){
            a.blockRest=Mathf.Max(0,a.blockRest-dt);
            float gap=lead+dt*a.speed;
            // Let an inside challenger take the open line, without
            // inviting a second challenger to squeeze the same pair.
            if(OpenStraight(s)&&a.rank>=5&&Level>0&&a.draft<=0&&a.skidTime<=0&&
                gap>8&&gap<24&&speed>a.speed-.3f&&Mathf.Abs(side)>4&&a.blockRest<=0){
                a.shield=Level==2?1.32f:.94f;
                a.blockRest=8;DoorChallenges++;BlockCount++;DefenseCount++;
            }
            // Peel off behind a car on the opposite side of the fork.
            // Acquire a full length of longitudinal clearance before our
            // branch starts moving sideways across the main road.
            if(a.alternate&&s>14535&&s<14745&&a.lateral<1.1f&&lead<0&&lead>-14&&Mathf.Abs(side)<6)
                rate=Mathf.Min(rate,Mathf.Max(0,speed+(-lead-8.7f)*1.65f));
            // On the bridge, begin yielding before running out of shoulder
            // when a rear quarter would otherwise be trapped at the wall.
            if(s>10920&&s<13090&&Mathf.Abs(a.lateral)>7.43f&&gap<-2.65f&&gap>-5.6f&&
               Mathf.Abs(side)<2.64f&&a.lateral*side>0&&a.skidTime<=0)
                rate=Mathf.Min(rate,Mathf.Max(0,speed-5.25f));
            if(a.skidTime>0){
                float u=Skid(a);
                rate=Mathf.Max(0,rate-(2.0f+1.9f*Level)*u);
                if(s>10920&&s<13090&&Mathf.Abs(a.lateral)>8.12f&&gap<0&&gap>-5)
                    rate=Mathf.Min(rate,Mathf.Max(0,speed-8.8f));
                aim+=a.skidAway*u;
                a.action=a.skidTime>.64f?6:4;
            }
            // A pursuing car already within the rear silhouette should
            // not cause the leading car to zig-zag across its nose.
            bool inWake=Level>0&&!ComfortProtected&&OpenStraight(s)&&gap>4.2f&&gap<15&&
                Mathf.Abs(side)<SideGap(a)*.87f&&speed>a.speed+.22f&&a.impactLock<=0&&touchCooldown<=0;
            if(inWake){
                aim=a.lateral;
                a.shield=0;
            }
            if(!inWake&&Mathf.Abs(gap)<5.2f&&Mathf.Abs(side)<SideGap(a)+.52f){
                float dir=side>=0?1:-1;
                float extra=ComfortProtected?.48f:.078f;
                float margin=SideGap(a)+extra;
                if(Mathf.Abs(side)<margin){
                    float goal=a.lateral-side+dir*margin;
                    aim=dir>0?Mathf.Max(aim,goal):Mathf.Min(aim,goal);
                    shift=Mathf.Max(shift,3.6f);
                    GiveSpace(a);
                }
            }
            // An inside driver has no available line when the adjacent
            // outer lane is occupied. Never evade into that car.
            if(field>=5&&s>1800&&s<14400&&Mathf.Abs(cars[0].s-cars[3].s)<18){
                if(a.number==0&&!CanBorrowStrip(a,cars[3],s))aim=Mathf.Min(aim,Mathf.Min(5.43f,cars[3].lateral-2.205f));
                if(a.number==3&&!CanBorrowStrip(a,cars[0],s))aim=Mathf.Max(aim,cars[0].lateral+2.205f);
            }
            // Reserve both longitudinal and lateral escape room. Alternate
            // routes can share a station while being hundreds of metres apart.
            if(field==7&&a.rank>=5){
                Pace front=cars[a.rank==5?0:2];
                float headway=front.s-a.s;
                if(headway<28&&headway>0&&a.draft>0)
                    rate=Mathf.Min(rate,Mathf.Max(0,front.speed+(headway-12)*.8f));
                if(a.rank==5&&Mathf.Abs(cars[3].s-a.s)<9&&s<Cloud+1900)
                    aim=Mathf.Min(aim,cars[3].lateral-2.65f);
                if(a.rank==6&&Mathf.Abs(cars[4].s-a.s)<9&&s<Cloud+1900)
                    aim=Mathf.Max(aim,cars[4].lateral+2.65f);
            }
        }

        // Last steering constraint after all tactical corrections. An
        // escape from the player must not consume another driver's space.
        void ReserveLines(Pace a,float s,ref float aim,ref float rate){
            if(s<9680||s>14410)return;
            for(int i=0;i<field;i++){
                var b=cars[i];
                if(b==a||b.portal)continue;
                float gap=b.s-a.s;
                if(Mathf.Abs(gap)>21||CanBorrowStrip(a,b,s))continue;
                float order=Strip(a.number)-Strip(i);
                if(Mathf.Abs(order)<.5f)continue;
                float half=a.model.HalfWidth+b.model.HalfWidth;
                float yaw=Mathf.Abs(a.curveYaw+a.slip)*a.model.HalfLength+Mathf.Abs(b.curveYaw+b.slip)*b.model.HalfLength;
                float room=half+(ApproachPair(a,b)?.09f+Mathf.Min(.14f,yaw*.58f):.31f);
                float low=b.lateral+Mathf.Sign(order)*room;
                if(order>0)aim=Mathf.Max(aim,low);
                else aim=Mathf.Min(aim,low);
                if(gap>4.9f&&Mathf.Abs(a.lateral-b.lateral)<half+.06f){
                    rate=Mathf.Min(rate,Mathf.Max(0,b.speed+(gap-10)*.85f));
                }
            }
        }

        // Integrate the remaining safe travel of a closing pair. Never
        // rewind either car, snap the player, or advance across a portal.
        void AdvanceSafely(Pace a,float s,Vector3 f,Vector3 right,Vector3 origin,float dt,float oldX,ref float ds){
            if(a.rank>=4){
                for(int j=0;j<field;j++){
                    var b=cars[j];
                    if(!IsLeader(a,b)||b.portal)continue;
                    float gap=b.s-a.s;
                    if(gap<0||gap>16)continue;
                    float length=a.model.HalfLength+b.model.HalfLength+.55f;
                    if(ds>gap-length){
                        float before=ds;
                        ds=Mathf.Max(0,gap-length);
                        if(before>ds+.05f)SafetyYields++;
                    }
                }
            }
            if(Mathf.Abs(a.s-PlayerProgress)>18||!(OpenStraight(s)||s>=12970&&s<13120))return;
            Vector3 offset=origin+right*a.lateral-body.position;
            float x=Vector3.Dot(offset,right),lateral=Mathf.Abs(x);
            if(lateral>SideGap(a)+.44f)return;
            float dz=Vector3.Dot(offset,f);
            // The human vehicle has already advanced this tick. Use the
            // predicted end separation so an abreast car is never mistaken
            // for a following car at high speed.
            float predicted=dz+ds;
            float nose=a.model.HalfLength+PlayerHalfLength;
            float carYaw=Vector3.Dot(body.transform.forward,right);
            float corner=Mathf.Abs(carYaw)+Mathf.Abs(a.curveYaw+a.slip);
            float projected=SideGap(a)+Mathf.Min(.35f,.041f+corner*2.4f);
            if(Mathf.Abs(predicted)<nose-.74f&&lateral>.64f){
                // End-of-step separation. After a collision the player may
                // steer back across the other lane faster than a normal lane
                // change. Correct the AI only and recheck its escape corridor.
                float dir=x>=0?1:-1;
                float closing=Vector3.Dot(body.velocity,right)*dir;
                float motion=closing>2?Mathf.Min(.32f,closing*.051f):0;
                float needed=Mathf.Max(projected,SideGap(a)+motion)-lateral;
                if(needed>0){
                    // Bridge wall begins 10.58 m from centre. Preserve a
                    // 4 cm reserve even at maximum yaw and emergency slip.
                    float width=s>10920&&s<13090?8.865f:7.94f;
                    float avoid=Mathf.Clamp(a.lateral+dir*needed,-width,width);
                    float rate=a.speed;
                    ReserveLines(a,s,ref avoid,ref rate);
                    if((avoid-a.lateral)*dir>0){
                        float bound=dt*Mathf.Clamp(Mathf.Abs(closing)+2.4f,4.4f,9.5f);
                        float previous=a.lateral;
                        a.lateral=Mathf.MoveTowards(oldX,avoid,bound);
                        if(Mathf.Abs(a.lateral-previous)>.015f)SafetyYields++;
                    }
                }
                return;
            }
            if(lateral>Mathf.Max(SideGap(a)+.11f,projected))return;
            if(Mathf.Abs(predicted)<nose-1.25f)return;
            float lengthSum=nose+.079f+Mathf.Min(.13f,corner*1.1f);
            float original=ds;
            if(predicted<0)ds=Mathf.Min(ds,Mathf.Max(0,-dz-lengthSum));
            else if(predicted<lengthSum){
                // Transfer the closing speed to the leading car's travel
                // until the chassis impulse can be integrated by FixedUpdate.
                ds=Mathf.Max(ds,Mathf.Min(lengthSum-dz,ds+dt*16f));
            }
            if(Mathf.Abs(ds-original)>.04f)SafetyYields++;
        }
        float PlayerHalfLength=>roster.CurrentIndex==0?2.382f:roster.CurrentIndex==9?2.12f:
            roster.CurrentIndex==10?2.32f:2.52f;

        // Lateral recovery is an underdamped return towards the original
        // heading. Slip is in radians internally and degrees in telemetry.
        static float Skid(Pace a)=>Ramp(0,.55f,a.skidTime);
        void Unsettle(Pace a,float dir,float strength){
            if(a.air||a.portal)return;
            if(a.skidTime<=0)SlideCount++;
            a.skidTime=1.25f;a.impactLock=1.65f;
            a.skidAngle=dir*(Level==0?.018f:Level==1?.069f:.127f)*strength;
            a.skidAway=dir*(Level==0?.12f:Level==1?.48f:.86f)*strength;
            a.action=6;
        }
        void RecoverTraction(Pace a,float dt){
            a.impactLock=Mathf.Max(0,a.impactLock-dt);
            if(a.skidTime<=0)return;
            a.skidTime=Mathf.Max(0,a.skidTime-dt);
            float t=1.25f-a.skidTime;
            a.slip=a.skidAngle*Mathf.Sin(8.3f*t)*Mathf.Exp(-2.65f*t)*Skid(a);
            PeakSlip=Mathf.Max(PeakSlip,Mathf.Abs(a.slip)*Mathf.Rad2Deg);
            if(a.skidTime<=0){a.slip=0;StabilizedCount++;}
        }

        void RivalStrike(Pace source,Pace other,int kind,Vector3 normal,float force){
            if(source.air||other.air||source.portal||other.portal)return;
            RivalHitCount++;
            RegisterBlow(source.number,other.number);
            float intensity=Mathf.Clamp01(force*(Level==0?.55f:Level==1?1:1.35f));
            float dir=Vector3.Dot(source.root.right,normal)>0?1:-1;
            Unsettle(source,-dir,intensity);Unsettle(other,dir,intensity*.65f);
            Vector3 point=(source.root.position+other.root.position)*.5f+Vector3.up*.57f;
            if((point-body.position).sqrMagnitude<140*140)
                R166Impact.Emit(source.number,point,normal,intensity,kind,false,other.number);
        }
        void TrailingContact(Pace a,float s,Vector3 right,Vector3 forward){
            if(!OpenStraight(s)||a.impactLock>0||a.air||a.portal)return;
            for(int i=0;i<field;i++){
                var b=cars[i];
                if(b==a||b.portal||b.air||b.impactLock>0||Mathf.Abs(a.s-b.s)>9)continue;
                var d=b.root.position-a.root.position;
                float gap=Vector3.Dot(d,forward),x=Vector3.Dot(d,right);
                if(gap>3.25f&&gap<=a.model.HalfLength+b.model.HalfLength+.62f&&
                   Mathf.Abs(x)<1.55f&&a.speed>b.speed+.85f){
                    if(!PairReady(a.number,b.number))continue;
                    float delta=Mathf.Min(4,a.speed-b.speed);
                    a.speed-=delta*.73f;b.speed+=delta*.19f;
                    RivalStrike(a,b,2,forward,.26f+delta*.1f);return;
                }
                if(Mathf.Abs(gap)<1.8f&&Mathf.Abs(x)<a.model.HalfWidth+b.model.HalfWidth+.06f){
                    float approach=(a.curveYaw*a.speed-b.curveYaw*b.speed)*Mathf.Sign(x);
                    if(approach>.82f&&PairReady(a.number,b.number)){
                        a.speed*=.982f;b.speed*=.993f;
                        RivalStrike(a,b,1,right*Mathf.Sign(x),.23f+.18f*approach);return;
                    }
                }
            }
        }
        void CheckContact(Pace a,Vector3 world,Vector3 right,Vector3 ahead,float speed,
                          bool course,R161Flight ride){
            if(a.air||a.portal||speed<12||ComfortProtected||
               !driver||!body||body.isKinematic||!ride||ride.LockVehicle||Protected(ride))return;
            if(course){
                if(!SafeRub(ride))return;
            }else if(!SafeDeck(frame.InverseTransformPoint(body.position),ride))return;
            Vector3 d=world-body.position;
            if(d.sqrMagnitude>40||Vector3.Dot(driver.transform.forward,ahead)<.96f)return;
            var up=Vector3.Cross(ahead,right).normalized;
            if(Mathf.Abs(Vector3.Dot(d,up))>.48f)return;
            float side=Vector3.Dot(d,right),dz=Vector3.Dot(d,ahead);
            float x=Mathf.Abs(side),z=Mathf.Abs(dz);
            float half=SideGap(a),longitudinal=a.model.HalfLength+PlayerHalfLength;
            float forwardClosure=(Vector3.Dot(body.velocity,ahead)-a.speed)*Mathf.Sign(dz);
            float sideClosure=(Vector3.Dot(body.velocity,right)-a.curveYaw*a.speed)*Mathf.Sign(side);
            bool rear=x<half*.87f&&z>longitudinal-.98f&&
                      z<longitudinal+.27f&&forwardClosure>.38f;
            float frontCorner=Mathf.Abs(Vector3.Dot(driver.transform.forward,right))*PlayerHalfLength+
                              Mathf.Abs(a.curveYaw+a.slip)*a.model.HalfLength;
            float sideLimit=half+Mathf.Clamp(frontCorner+.041f,.085f,.17f);
            bool flank=x>half-.38f&&x<sideLimit&&z<3.45f&&sideClosure>.64f;
            bool rub=x>=half-.16f&&x<=half+.085f&&z<Mathf.Min(2.42f,longitudinal*.53f)&&
                     Mathf.Abs(speed-a.speed)<8.25f&&sideClosure>=-.69f;
            if(!rear&&!flank&&!rub)return;
            int kind=rear?2:flank?1:0;
            float closure=rear?forwardClosure:Mathf.Max(0,sideClosure);
            float force=rear?.28f+Mathf.Min(12,closure)*.056f:
                        flank?.27f+Mathf.Min(4,closure)*.155f:
                        .14f+.014f*Mathf.Abs(speed-a.speed);
            float intensity=Mathf.Clamp01(force*(Level==0?.47f:Level==1?1:1.28f));
            Vector3 normal=(rear?-Mathf.Sign(dz)*ahead:-Mathf.Sign(side)*right);
            Vector3 horizontal=Vector3.ProjectOnPlane(normal,Vector3.up).normalized;
            if(!rear){
                if(course&&Mathf.Abs(Vector3.Dot(body.position-Axis(a,CourseMetres(a.number)),right))>6.45f)return;
                for(int k=0;k<field;k++){
                    var nearby=cars[k];
                    if(nearby==a||nearby.portal)continue;
                    var q=nearby.root.position-body.position;
                    if(Mathf.Abs(Vector3.Dot(q,ahead))<5.8f&&Vector3.Dot(q,horizontal)>0&&q.sqrMagnitude<43)return;
                }
            }
            if(!PairReady(a.number,7)||a.impactLock>0||touchCooldown>0||pulseTime>0)return;
            float fatigue=RegisterBlow(a.number,7);
            float sign=Mathf.Sign(side);
            float maxDV=Level==0?.16f:Level==1?.72f:1.48f;
            float kick=rear?.31f+.14f*closure:flank?.27f+.23f*closure:.155f+.012f*Mathf.Abs(a.speed-speed);
            pulse=Mathf.Min(maxDV,kick*(Level==0?.32f:Level==1?1:1.46f));
            pushAxis=horizontal;courseRub=course;
            pulseTime=.18f;pulseApplied=lastYaw=0;
            yawKick=Level==0?0:(Level==1?.047f:.091f)*intensity*(rear?Mathf.Clamp(side,-1,1):-sign);
            Vector3 point=world+up*.54f;
            if(rear)point+=normal*a.model.HalfLength-right*Mathf.Clamp(side*.5f,-.8f,.8f);
            else point+=normal*a.model.HalfWidth-ahead*Mathf.Clamp(dz*.5f,-1.7f,1.7f);
            R167Grip.Resolve(driver,ModelSlot(a.number),point,horizontal,kind,Level,closure,ref pulse,ref yawKick);
            pulse*=fatigue;yawKick*=fatigue;
            PeakYawRate=Mathf.Max(PeakYawRate,Mathf.Abs(yawKick)*Mathf.Rad2Deg);
            touchCooldown=Level==0?2.25f:Level==1?.84f:.42f;
            if(course)contestUntil=CourseMetres(a.number)+840;
            LastTouchDriver=a.number;LastTouchStation=CourseMetres(a.number);
            LastTouchSide=side>0?1:-1;LastContactZ=frame.InverseTransformPoint(world).z;
            LastClosingSpeed=closure;LastImpactKind=kind;ContactCount++;
            if(course)CourseTouchCount++;
            if(rear){
                RearCount++;
                float transfer=Mathf.Min(10,closure*(Level==0?.7f:Level==1?.86f:.94f));
                a.speed=Mathf.Max(0,a.speed+Mathf.Sign(dz)*transfer);
            }else{
                if(flank)SideHitCount++;else RubCount++;
                a.speed=Mathf.Max(0,a.speed-.25f-intensity*1.15f);
            }
            a.scuff=.54f;a.brush=.43f;
            Unsettle(a,sign,intensity);
            R166Impact.Emit(a.number,point,normal,intensity,kind,true);
        }
    }
}
