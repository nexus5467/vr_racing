using UnityEngine;
using System.Collections.Generic;

namespace VRRacing.Desktop
{
    public sealed class R148Arrival : MonoBehaviour
    {
        static readonly int Bays=Shader.PropertyToID("_R148Bays");
        static readonly int Welcome=Shader.PropertyToID("_R148Welcome");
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
        float dwell,since,away,stride,approach,travel;
        bool handle,opening,closing;
        Vector3 previous;
        Quaternion initial;
        public void Setup(R147Catalogue cat,Camera camera){
            eye=camera;book=cat;previous=eye.transform.position;
            sound=gameObject.AddComponent<R148Foley>();
            for(int k=0;k<12;k++)lights[k]=book.cars[k].root.position;
            Publish(0);
        }
        static float Fade(float x)=>Mathf.SmoothStep(0,1,x);
        void Unlock(int id){
            if(Unlocked==id)return;
            Unlocked=id;since=away=0;
            sound.Play("unlock",id,book.cars[id].root.position+Vector3.up*.91f);
            Debug.Log("R148 unlocked "+id);
        }
        void Publish(float dt){
            since+=dt;
            float flash=0,white=0;
            if(Unlocked>=0){
                float phase=since% .32f;
                flash=since<.61f?Fade(phase/.034f)*(1-Fade((phase-.135f)/.055f)):0;
                white=Fade((since-.36f)/.52f);
            }
            Shader.SetGlobalVectorArray(Bays,lights);
            Shader.SetGlobalVector(Welcome,new Vector4(Unlocked,flash,white,0));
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
            int next=-1;
            for(int k=0;k<12;k++){
                Vector3 delta=book.cars[k].root.position+Vector3.up*.88f-cam.position;
                float dist=delta.magnitude;
                if(dist>10.6f)continue;
                float dot=Vector3.Dot(delta,cam.forward)/Mathf.Max(.01f,dist);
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
            for(int k=0;k<12;k++){
                float target=next==k?Fade((dwell-.075f)/.4f)*Mathf.Clamp01(score*1.5f):0;
                if(k==Unlocked)target=Mathf.Max(.52f,target);
                lights[k].w=Mathf.Lerp(lights[k].w,target,1-Mathf.Exp(-dt*(target>lights[k].w?5.8f:3.4f)));
            }
            Publish(dt);
        }
        public void Begin(int id,bool xr){
            Unlock(id);Focused=id;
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
            for(int i=0;i<12;i++)lights[i].w=Mathf.Lerp(lights[i].w,i==Focused?1:0,1-Mathf.Exp(-dt*5));
            Publish(dt);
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
            if(!xr)Desktop(t);
            return t;
        }
        public void ReturnToHall(){
            if(Door){Door.RestoreExhibit();Door=null;}
            previous=eye.transform.position;
            Focused=Unlocked=-1;since=dwell=away=stride=0;
        }
        void OnDestroy(){
            System.Array.Clear(lights,0,lights.Length);
            Shader.SetGlobalVectorArray(Bays,lights);Shader.SetGlobalVector(Welcome,new Vector4(-1,0,0,0));
        }
    }
}
