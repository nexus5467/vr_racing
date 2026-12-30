using UnityEngine;
using System.Collections.Generic;

namespace VRRacing.Desktop
{
    public sealed class R148Arrival : MonoBehaviour
    {
        static readonly int Bays=Shader.PropertyToID("_R148Bays");
        static readonly int Welcome=Shader.PropertyToID("_R148Welcome");
        static readonly int Guest=Shader.PropertyToID("_R158Guest");
        static readonly int FootLamp=Shader.PropertyToID("_R158Foot");
        static readonly int SillLamp=Shader.PropertyToID("_R158Sill");
        static readonly int SeatLamp=Shader.PropertyToID("_R158Seat");
        static readonly int Marker=Shader.PropertyToID("_R158Marker");
        readonly Vector4[] lights=new Vector4[12];
        readonly List<Vector3> points=new List<Vector3>(6);
        R147Catalogue book;
        R148Foley sound;
        Camera eye;
        public R148Door Door {get;private set;}
        public int Focused {get;private set;}=-1;
        public int Unlocked {get;private set;}=-1;
        public float Elapsed {get;private set;}
        public float ActionTime=>Elapsed-approach;
        public float Brightness(int id)=>lights[id].w;
        public float Entry {get;private set;}
        public float Courtesy {get;private set;}
        public float SillLight {get;private set;}
        public float Footwell {get;private set;}
        public float SeatLight {get;private set;}
        public float DoorLight {get;private set;}
        public int LightBay=>Unlocked;
        public Vector3 FootPoint {get;private set;}
        public Vector3 SillPoint {get;private set;}
        public Vector3 SeatPoint {get;private set;}
        public Vector3 DoorPoint {get;private set;}
        float dwell,since,away,stride,approach,travel,entryTime,plateLength,lastAngle;
        int lastPublished=-1;
        R155Garage shop;
        bool handle,opening,closing;
        Vector3 previous;
        Quaternion initial;
        public void Setup(R147Catalogue cat,Camera camera){
            eye=camera;book=cat;previous=eye.transform.position;
            sound=gameObject.AddComponent<R148Foley>();
            shop=GetComponent<R155Garage>();
            for(int k=0;k<12;k++)lights[k]=book.cars[k].root.position;
            Publish(0);
        }
        static float Fade(float x)=>Mathf.SmoothStep(0,1,x);
        void Unlock(int id){
            if(Unlocked==id)return;
            Unlocked=id;since=away=0;
            R148Door.CourtesyPoints(book.cars[id],id,out var foot,out var sill,out var seat,out plateLength);
            FootPoint=foot;SillPoint=sill;SeatPoint=seat;
            sound.Play("unlock",id,book.cars[id].root.position+Vector3.up*.91f);
            Debug.Log("R148 unlocked "+id);
        }
        static Vector4 Lamp(Vector3 point,float intensity)=>new Vector4(point.x,point.y,point.z,intensity);
        void Publish(float dt){
            lastPublished=Time.frameCount;
            entryTime=Mathf.Min(2,entryTime+dt);
            Entry=Fade(entryTime/1.55f);
            since+=dt;
            float flash=0,white=0;
            Courtesy=Footwell=SillLight=SeatLight=DoorLight=0;
            lastAngle=Door?Door.Angle:0;
            DoorPoint=Vector3.zero;
            if(Unlocked>=0){
                float phase=since% .32f;
                flash=since<.61f?Fade(phase/.034f)*(1-Fade((phase-.135f)/.055f)):0;
                float linger=1-Fade((away-.49f)/.86f);
                white=Fade((since-.36f)/.52f)*linger;
                float settle=Door?Fade((ActionTime-2.81f)/.98f):0;
                Courtesy=Fade((since-.145f)/.57f)*linger*(1-settle);
                if(Door&&Door.Hinge){
                    DoorPoint=Door.CourtesyMarker;
                    DoorLight=Fade((lastAngle-.6f)/19f);
                }
                Footwell=Courtesy*(.55f+.45f*DoorLight);
                SeatLight=Courtesy*(.36f+.64f*DoorLight);
                SillLight=DoorLight*Fade(since/.27f);
                // Lamp pools remain lit while the VR visitor waits at the door.
            }
            Shader.SetGlobalVectorArray(Bays,lights);
            Shader.SetGlobalVector(Welcome,new Vector4(Unlocked,flash,white,0));
            Shader.SetGlobalVector(Guest,new Vector4(Entry,LightBay,Courtesy,DoorLight));
            Shader.SetGlobalVector(FootLamp,Lamp(FootPoint,Footwell));
            Shader.SetGlobalVector(SeatLamp,Lamp(SeatPoint,SeatLight));
            Shader.SetGlobalVector(SillLamp,Lamp(SillPoint,SillLight));
            Shader.SetGlobalVector(Marker,Lamp(DoorPoint,plateLength));
        }
        void LateUpdate(){
            if(lastPublished==Time.frameCount||!eye)return;
            // VR cancellation rotates the hinge outside Tick. The workshop
            // can also freeze gaze input mid-flash. Do not leave the lamp on.
            if(Door&&Door.Hinge&&Mathf.Abs(Door.Angle-lastAngle)>.001f)Publish(0);
            else if(shop&&shop.Active>=0){
                int k=shop.Active;
                float dt=Mathf.Min(.055f,Time.unscaledDeltaTime);
                lights[k].w=Mathf.Lerp(lights[k].w,.96f,1-Mathf.Exp(-dt*6));
                Publish(dt);
            }
        }
        void Step(Vector3 p){
            float ds=Vector3.Distance(previous,p);
            if(ds<.64f)stride+=ds;
            previous=p;
            if(stride>.73f){stride-=.73f;sound.Play("step",0,p-Vector3.up*1.29f);}
        }
        public void Observe(int near,float dt){
            var cam=eye.transform;Step(cam.position);
            float score=.085f;
            Vector3 look=cam.forward,pos=cam.position;
            int next=-1;
            for(int k=0;k<12;k++){
                Vector3 delta=(Vector3)lights[k]+Vector3.up*.88f-pos;
                float dist=delta.magnitude;
                if(dist>10.6f)continue;
                float dot=Vector3.Dot(delta,look)/Mathf.Max(.01f,dist);
                float rating=Fade((dot-.635f)/.294f)*(1-Fade((dist-3)/7.6f));
                if(k==Focused)rating*=1.16f;
                if(rating>score){next=k;score=rating;}
            }
            if(next!=Focused){dwell=0;Focused=next;}else dwell+=dt;
            if(next>=0&&near==next&&dwell>.32f)Unlock(next);
            if(Unlocked>=0){
                away=near==Unlocked?0:away+dt;
                if(away>1.35f)Unlocked=-1;
            }
            // A single restrained sweep from the first to the last pair.
            // Head direction and proximity act independently. Do not unlock
            // while just walking past or looking at another car.
            float rise=1-Mathf.Exp(-dt*4.8f),fall=1-Mathf.Exp(-dt*2.75f);
            for(int k=0;k<12;k++){
                float phase=entryTime-.148f*(k/2);
                float wave=Fade(phase/.52f);
                float rest=.038f+.106f*wave+.171f*wave*(1-Fade((phase-.56f)/.75f));
                // A dim stone bounce follows position, independent of a quick head turn.
                Vector3 offset=(Vector3)lights[k]-pos;
                float walk=1-Fade((Mathf.Sqrt(offset.x*offset.x+offset.z*offset.z)-2.2f)/3.2f);
                rest+=.125f*walk;
                float focus=next==k?Fade((dwell-.062f)/.42f)*Mathf.Clamp01(score*1.55f):0;
                float target=Mathf.Lerp(rest,.965f,focus);
                if(near==k)target=Mathf.Max(target,.46f);
                if(k==Unlocked)target=Mathf.Max(target,.71f*(1-Fade((away-.35f)/.93f)));
                lights[k].w=Mathf.Lerp(lights[k].w,target,target>lights[k].w?rise:fall);
            }
            Publish(dt);
        }
        // The catalogue can highlight a distant stand, but previewing it is
        // not a physical approach. Do not play footsteps or unlock the doors.
        internal void Preview195(int id,float dt){
            previous=eye.transform.position;dwell=stride=away=0;
            Focused=id;Unlocked=-1;
            float rise=1-Mathf.Exp(-dt*6.5f),fall=1-Mathf.Exp(-dt*4.4f);
            for(int k=0;k<lights.Length;k++){
                float target=k==id?.965f:.16f;
                lights[k].w=Mathf.Lerp(lights[k].w,target,target>lights[k].w?rise:fall);
            }
            Publish(dt);
        }
        public void Begin(int id,bool xr){
            Unlock(id);Focused=id;away=0;
            Elapsed=travel=stride=0;
            handle=opening=closing=false;points.Clear();
            var car=book.cars[id];
            Door=car.root.GetComponent<R148Door>();
            if(!Door||!Door.Hinge){Door=car.root.gameObject.AddComponent<R148Door>();Door.Rig(car,id);}
            Door.Open(0);Door.Connect(sound);
            var t=car.root;initial=eye.transform.rotation;
            points.Add(eye.transform.position);
            var q=t.InverseTransformPoint(points[0]);
            float side=Door.Side;
            float width=car.half.x+.44f;
            float length=car.half.z+.39f;
            // Walk round the closer bumper if the visitor is on the passenger side.
            if(q.x*side<car.half.x+.15f){
                float z=q.z<-.36f?-length:length;
                if(Mathf.Abs(q.z)<car.half.z+.18f)
                    points.Add(t.TransformPoint(new Vector3(-side*width,1.55f,z)));
                points.Add(t.TransformPoint(new Vector3(side*width,1.55f,z)));
            }
            points.Add(Door.Waiting);
            for(int k=1;k<points.Count;k++)travel+=Vector3.Distance(points[k-1],points[k]);
            approach=xr?.42f:Mathf.Clamp(.36f+travel/2.45f,.64f,4.42f);
            Debug.Log($"R148 approach {id} segments={points.Count-1} length={travel:F2} duration={approach:F2}");
        }
        Vector3 Walk(float progress){
            float d=travel*progress;
            for(int j=1;j<points.Count;j++){
                var a=points[j-1];var b=points[j];float l=Vector3.Distance(a,b);
                if(d<=l)return Vector3.Lerp(a,b,d/Mathf.Max(.001f,l));
                d-=l;
            }
            return points[points.Count-1];
        }
        static Quaternion Aim(Vector3 p,Vector3 aim)=>Quaternion.LookRotation(aim-p,Vector3.up);
        void Desktop(float t){
            Transform cam=eye.transform;
            if(t<0){
                float progress=Elapsed/approach;
                var pos=Walk(progress*.53f+.47f*Fade(progress));
                Step(pos);
                var target=Vector3.Lerp(Door.Seat,Door.Handle+Vector3.up*.2f,Fade(progress));
                cam.SetPositionAndRotation(pos,Quaternion.Slerp(initial,Aim(pos,target),Fade(progress*1.43f)));
                return;
            }
            Vector3 wait=Door.Waiting;
            // Stay behind the trailing edge until the panel has swung clear. Duck
            // below the cant rail, shift hips through the sill and settle into the seat.
            Vector3 low=Door.Threshold;
            Vector3 pass=Vector3.Lerp(low,Door.Seat,.54f)-Vector3.up*.069f;
            float down=Fade((t-1.04f)/.82f);
            float cross=Fade((t-1.62f)/.77f);
            float settle=Fade((t-2.17f)/.54f);
            var p=Vector3.Lerp(wait,low,down);
            p=Vector3.Lerp(p,pass,cross);p=Vector3.Lerp(p,Door.Seat,settle);
            var attention=Vector3.Lerp(Door.Handle+Vector3.up*.2f,Door.Seat+Door.Facing*.33f,Fade((t-.22f)/.82f));
            var look=Aim(wait,attention);
            var inSeat=Aim(Door.Seat,Door.Seat+Door.InsideLook);
            var turn=Quaternion.Slerp(look,inSeat,Fade((t-1.02f)/1.43f));
            float glance=Fade((t-2.42f)/.52f)*(1-Fade((t-3.39f)/.55f));
            turn=Quaternion.Slerp(turn,Aim(Door.Seat,Door.Handle+Vector3.up*.048f),.76f*glance);
            cam.SetPositionAndRotation(p,turn);
        }
        // Hold only the door clock while the player sits down. Update light and
        // sound envelopes at real speed so a long wait never freezes a flash.
        public float Tick(float dt,bool xr,bool waitForSeat=false){
            Elapsed+=dt;
            if(waitForSeat)Elapsed=Mathf.Min(Elapsed,approach+1.06f);
            float t=ActionTime;
            float blend=1-Mathf.Exp(-dt*5);
            float level=.965f-.29f*Fade((t-1.15f)/1.47f);
            for(int i=0;i<12;i++)lights[i].w=Mathf.Lerp(lights[i].w,i==Focused?level:.14f,blend);
            Door.Release(t);
            if(!handle&&t>=0){handle=true;sound.Play("handle",Focused,Door.Handle);}
            if(!opening&&t>=.193f){opening=true;sound.Play("open",Focused,Door.Handle);}
            if(!closing&&t>=2.79f)closing=true;
            float swing=Fade((t-.21f)/.79f);
            if(closing){
                float u=Mathf.Clamp01((t-2.79f)/.57f);
                // The closer picks up speed after the initial pull.
                swing=1-Fade(u*(.81f+.19f*u));
            }
            Door.Open(swing);
            Publish(dt);
            if(!xr)Desktop(t);
            return t;
        }
        public void ReturnToHall(){
            if(Door){Door.RestoreExhibit();Door=null;}
            previous=eye.transform.position;
            Focused=Unlocked=-1;since=dwell=away=stride=0;
            Publish(0);
        }
        void OnDestroy(){
            Shader.SetGlobalVector(Guest,new Vector4(0,-1,0,0));
            Shader.SetGlobalVector(FootLamp,Vector4.zero);Shader.SetGlobalVector(SeatLamp,Vector4.zero);
            Shader.SetGlobalVector(SillLamp,Vector4.zero);Shader.SetGlobalVector(Marker,Vector4.zero);
            System.Array.Clear(lights,0,lights.Length);
            Shader.SetGlobalVectorArray(Bays,lights);Shader.SetGlobalVector(Welcome,new Vector4(-1,0,0,0));
        }
    }

    // Access the exact dimensions used by DressJamb and the existing red marker.
    // No extra geometry, component, material or per-view light is created.
    public sealed partial class R148Door
    {
        internal static void CourtesyPoints(R147Catalogue.Entry entry,int id,out Vector3 foot,out Vector3 sill,
                                           out Vector3 seat,out float span){
            var frame=entry.root.GetChild(0);
            var profile=sizes[id];
            float mid=.5f*(profile.front+profile.rear);
            foot=frame.TransformPoint(new Vector3(profile.side*.383f,profile.sill+.174f,profile.front-.084f));
            sill=frame.TransformPoint(new Vector3(profile.side*(profile.inner+.044f),profile.sill+.0545f,mid+.052f));
            seat=entry.root.TransformPoint(new Vector3(entry.seat.x,entry.seat.y*.59f,entry.seat.z+.056f));
            span=(profile.front-profile.rear)*.381f;
        }
        internal Vector3 CourtesyMarker=>Hinge.TransformPoint(
            Point(shape.x-.109f,shape.sill+.22f*(shape.rail-shape.sill),shape.rear+.158f)-Hinge.localPosition);
    }
}
