using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Per-encounter optics. The streamer continues to own the scene fog and lighting.
    internal sealed class R145Abyss
    {
        static readonly int Water = Shader.PropertyToID("_Water145");
        static readonly int Body = Shader.PropertyToID("_Body145");
        static readonly int Axis = Shader.PropertyToID("_Forward145");
        static readonly int Fog = Shader.PropertyToID("_Fog145");
        static readonly int Response = Shader.PropertyToID("_Response191");
        static readonly int PivotA = Shader.PropertyToID("_PivotA192");
        static readonly int PivotB = Shader.PropertyToID("_PivotB192");
        static readonly int RollA = Shader.PropertyToID("_RollA192");
        static readonly int RollB = Shader.PropertyToID("_RollB192");
        static readonly int Upper = Shader.PropertyToID("_Upper192");
        static readonly int Action = Shader.PropertyToID("_Action192");
        static readonly int Pump193 = Shader.PropertyToID("_Pump193");
        static readonly int Trail193 = Shader.PropertyToID("_Trail193");
        static readonly int Flow = Shader.PropertyToID("_Flow145");

        sealed class Binding
        {
            public SkinnedMeshRenderer skin;
            public Material[] old;
        }

        // NEW R14.46. Small post-animation hinge offsets on the supplied
        // skeleton. Only undo the previous offset if the animator did not
        // replace it. Never accumulate rotations on stationary or culled rigs.
        struct Hinge
        {
            public Transform bone;
            public Vector3 axis;
            Quaternion rest,written;
            bool applied;
            public void Set(float degrees)
            {
                if(!bone)return;
                Quaternion current=bone.localRotation;
                if(applied&&Mathf.Abs(Quaternion.Dot(current,written))>.9999998f)
                    current=rest;
                else if(degrees==0){applied=false;return;}
                rest=current;
                written=degrees==0?rest:rest*Quaternion.AngleAxis(degrees,axis);
                bone.localRotation=written;
                applied=degrees!=0;
            }
        }

        sealed class Animal
        {
            public Transform root;
            public readonly List<Binding> bound=new List<Binding>();
            public readonly Dictionary<Material,Material> films=new Dictionary<Material,Material>();
            public float distance;
            public float fin;
            public int eyes,heads;
            public float jaw;
            public int looks;
            public Vector4 response;
            // FBX +X and -X motor angles in degrees, lid closure, torso contraction.
            public Vector4 detail;
            // Bucco-opercular pump: mouth, paired opercula, outflow, tail wash.
            public Vector4 pump;
            public Transform Tip193=>hinges[10].bone;
            public Transform Peduncle193=>hinges[5].bone;
            Vector4 state,action,pivotA,pivotB,rollA,rollB,upper;
            Vector2 aimA,aimB;
            float unit;
            Vector3 pitchAxis,yawAxis;
            float attention,heading,nod,age,whipDir,follow,down;
            bool aware;
            public int JawBones=>hinges[6].bone?1:0;
            public int BodyBones=>(hinges[7].bone?1:0)+(hinges[8].bone?1:0);
            static readonly string[] nodes={
                "shld_tent_L","shld_tent_R","joint2_L","joint2_R","tail3","tail5","jaw_top","chest","hips","head","tail7"
            };
            readonly Hinge[] hinges=new Hinge[nodes.Length];
            int hingeCount;
            bool waved;
            void BindFins(Transform owner)
            {
                foreach(var child in owner.GetComponentsInChildren<Transform>(true)){
                    int index=System.Array.IndexOf(nodes,child.name);
                    if(index<0||hinges[index].bone)continue;
                    // NEW R14.47. jaw_top is terminal. Use the actor basis
                    // from the original patrol, transformed into each local rest frame.
                    if(index==9){
                        pitchAxis=child.InverseTransformDirection(owner.right).normalized;
                        yawAxis=child.InverseTransformDirection(owner.up).normalized;
                        hinges[index]=new Hinge{bone=child,axis=yawAxis};
                        continue;
                    }
                    if(index==10){
                        hinges[index]=new Hinge{bone=child,axis=child.InverseTransformDirection(owner.up).normalized};
                        continue;
                    }
                    if(index>=6){
                        Vector3 direction=index==6?-owner.right:owner.up;
                        hinges[index]=new Hinge{bone=child,axis=child.InverseTransformDirection(direction).normalized};
                        continue;
                    }
                    if(child.childCount==0)continue;
                    // Reconstruct the hinge from the authored child segment.
                    // Shoulder lobes flex up/down; the tail sweeps laterally.
                    Vector3 ray=child.GetChild(0).localPosition.normalized;
                    Vector3 axis=Vector3.Cross(ray,child.InverseTransformDirection(index<4?owner.up:owner.right));
                    if(axis.sqrMagnitude<.001f)continue;
                    hinges[index]=new Hinge{bone=child,axis=axis.normalized};
                    hingeCount++;
                }
            }
            void Rest()
            {
                aware=false;
                aimA=aimB=Vector2.zero;
                pump=detail=action=upper=Vector4.zero;
                attention=heading=nod=age=follow=down=0;
                state=response=Vector4.zero;
                if(!waved)return;
                for(int i=0;i<hinges.Length;i++)hinges[i].Set(0);
                waved=false;fin=jaw=0;
            }
            public void ResetLook(){ Rest();looks=0; }

            // The car, never either eye camera, is the target. Use the animated
            // jaw pivot as a head landmark so the existing banking clip still leads.
            static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            void Stroke(float time,float companion,float proximity,bool eco,Vector3 target,float dt,float speed,float call)
            {
                if(proximity<=.0001f){Rest();return;}
                waved=true;
                float beat=time*(companion>.5f?1.43f:1.07f)+companion*1.25f;
                float pull=proximity*(eco?.74f:1);
                float swing=pull*(.83f*Mathf.Sin(beat)+.22f*Mathf.Sin(2*beat-.56f));
                fin=hinges[0].bone?swing:0;
                hinges[0].Set(swing);
                hinges[1].Set(swing+.09f*pull*Mathf.Sin(beat-.38f));
                hinges[2].Set(eco?0:.72f*pull*Mathf.Sin(beat-.57f));
                hinges[3].Set(eco?0:.72f*pull*Mathf.Sin(beat-.68f));
                // Acquire once per pass. A gap between thresholds prevents
                // re-triggering the tail impulse when parked on the boundary.
                Vector3 head=hinges[6].bone?hinges[6].bone.position:root.position;
                Vector3 ray=root.InverseTransformDirection((target-head).normalized);
                if(!aware&&proximity>.16f){
                    aware=true;looks++;age=0;
                    whipDir=ray.x<0?1f:-1f;
                }
                if(proximity<.056f)aware=false;
                float surge=Ease(4,46,speed);
                float alert=Ease(.05f,.48f,proximity)*(.84f+.16f*surge);
                float rate=companion>.5f?3.9f:2.55f;
                attention=Mathf.Lerp(attention,alert,1-Mathf.Exp(-dt*rate));
                float iris=1-Mathf.Exp(-dt*7.5f);
                follow=Mathf.Lerp(follow,ray.z*attention,iris);
                down=Mathf.Lerp(down,ray.y*attention,iris);
                // The eye tracks before the head. Bounded local yaw and pitch
                // ride on the supplied head joint without rotating the patrol.
                // The escort leans in almost immediately. The main animal
                // watches from under its brow before committing its neck.
                float lead=companion>.5f?1:.21f+.79f*Ease(.33f,1.23f,age);
                float lag=1-Mathf.Exp(-dt*rate*.55f*lead);
                heading=Mathf.Lerp(heading,ray.x*attention*(companion>.5f?5.8f:4.9f),lag);
                nod=Mathf.Lerp(nod,-ray.y*attention*2.4f,lag);
                Vector3 turn=yawAxis*heading+pitchAxis*nod;
                float angle=turn.magnitude;
                if(angle>.0001f) hinges[9].axis=turn/angle;
                hinges[9].Set(angle>.0001f?angle:0);
                age+=dt*(companion>.5f?1f:.83f);
                float sweep=whipDir*attention*(.74f+.26f*surge);
                float a=Ease(.55f,1.34f,age)*(1-Ease(1.34f,3.25f,age));
                float b=Ease(1.42f,2.26f,age)*(1-Ease(2.26f,4.1f,age));
                float c=Ease(2.35f,3.15f,age)*(1-Ease(3.15f,4.65f,age));
                float whip=sweep*(a-.69f*b+.27f*c);
                float tip=sweep*(b-.58f*c);
                hinges[4].Set(.26f*pull*Mathf.Sin(beat-1.07f)+1.5f*whip);
                hinges[5].Set(.43f*pull*Mathf.Sin(beat-1.63f)+2.45f*tip);
                hinges[10].Set(1.12f*sweep*c);
                // The existing animation owns the broad motion. A smaller
                // phase offset travels through the chest, pelvis and tail.
                float breathe=.5f+.5f*Mathf.Sin(beat*.78f+.35f);
                float inhale=breathe*attention;
                float gape=Ease(.18f,.87f,age)*(1-Ease(.87f,2.7f,age));
                jaw=hinges[6].bone?pull*(.16f+1.62f*breathe*breathe)+
                    attention*(.75f*breathe+1.55f*Mathf.Max(gape,call)):0;
                // R14.53. The buccal volume leads the operculum. As the
                // mouth closes, the raised cover lets water out. A second
                // narrower jet keeps the lip and the gill slit in phase.
                float pressure=Mathf.Clamp01(jaw*.248f);
                float mouth=Mathf.Lerp(pump.x,pressure,1-Mathf.Exp(-dt*(companion>.5f?6.4f:4.75f)));
                float gate=Mathf.Lerp(pump.y,mouth,1-Mathf.Exp(-dt*(companion>.5f?2.8f:1.98f)));
                float compression=Mathf.Clamp01((gate-mouth)*4.2f);
                float jet=Mathf.Lerp(pump.z,gate*(.28f+.72f*compression),
                    1-Mathf.Exp(-dt*(companion>.5f?5f:3.6f)));
                // Fin recoil follows the third travelling pulse. The far
                // layer is off at economy quality, as in the stock wake.
                float wash=eco||!hinges[10].bone?0:
                    Mathf.Clamp01(.54f*pull+.46f*Mathf.Abs(tip)+.32f*attention*c);
                float trail=eco?0:Mathf.Lerp(pump.w,wash,1-Mathf.Exp(-dt*3.1f));
                pump=new Vector4(mouth,gate,jet,trail);
                // A small elastic component on top of the jaw animation,
                // bounded between its instantaneous and low-pass states.
                jaw=.78f*jaw+.22f*(mouth*4.032f);
                hinges[6].Set(jaw);
                hinges[7].Set(eco?0:.23f*pull*Mathf.Sin(beat+.29f)+.46f*whip);
                hinges[8].Set(eco?0:.34f*pull*Mathf.Sin(beat-.48f)-.62f*whip);
                // The escort blinks, reopens and inspects. The larger actor
                // brings a slower translucent lid across later in the pass.
                float lid=companion>.5f?
                    Ease(.47f,.66f,age)*(1-Ease(.72f,1.04f,age)):
                    Ease(1.08f,1.57f,age)*(1-Ease(1.68f,2.28f,age));
                float tension=eco?0:attention*(.22f+.78f*Mathf.Max(a,b));
                action=new Vector4(lid*attention,tension,jaw*.244f,0);
                state=new Vector4(follow,down,inhale,attention);
                response=new Vector4(attention,Mathf.Sqrt(follow*follow+down*down),inhale,
                    hinges[5].bone?2.45f*tip:0);
            }
            // NEW R14.52. Both 382-point globes are rigidly weighted to head.
            // Their centres are the imported bind-space centres relative to
            // that bone (FBX X reflected by the importer). Use the measured
            // head-to-jaw scale, not a scene-specific conversion or camera pose.
            static float Eye(Vector3 eye,Vector3 outside,Vector3 up,Vector3 forward,
                             Vector3 target,float spring,float focus,ref Vector2 motor,out Vector4 spin)
            {
                Vector3 ray=(target-eye).normalized;
                Vector3 front=.736f*forward-.677f*outside;
                Vector3 vertical=.993f*up+.118f*(.736f*outside+.677f*forward);
                Vector3 iris=.993f*(.736f*outside+.677f*forward)-.118f*up;
                // A partial bias towards the facing eye leaves the far eye
                // less active without switching sides abruptly as the car passes.
                float gain=focus*(.73f+.27f*Vector3.Dot(ray,outside));
                Vector2 wish=new Vector2(Vector3.Dot(ray,front)*.123f,Vector3.Dot(ray,vertical)*.093f)*gain;
                motor=Vector2.Lerp(motor,wish,spring);
                Vector3 arc=Vector3.Cross(iris,front*motor.x+vertical*motor.y);
                float a2=arc.sqrMagnitude;
                // Half-angle expansions on [0,.124] radians, kept unit
                // length by reconstructing the scalar quaternion component.
                Vector3 s=arc*(.5f-a2*(1f/48f));
                spin=new Vector4(s.x,s.y,s.z,Mathf.Sqrt(Mathf.Max(0f,1-s.sqrMagnitude)));
                return Mathf.Sqrt(a2)*Mathf.Rad2Deg;
            }
            void Focus(Vector3 target,float dt,float companion)
            {
                var bone=hinges[9].bone;
                if(!bone||unit<=0||attention<.001f){
                    upper=Vector4.zero;
                    aimA=aimB=Vector2.zero;
                    detail=new Vector4(0,0,action.x,action.y);
                    return;
                }
                Vector3 forward=-bone.right,up=bone.up,outside=-bone.forward;
                float metres=unit*Mathf.Abs(bone.lossyScale.x);
                Vector3 centre=bone.position+metres*(.26040963f*forward-.1393084f*up);
                Vector3 offset=outside*(metres*.2387609f);
                pivotA=centre+offset;
                pivotB=centre-offset;
                upper=new Vector4(up.x,up.y,up.z,1/Mathf.Max(.0001f,metres*.095f));
                float focus=attention*(companion>.5f?1f:.90f);
                float spring=1-Mathf.Exp(-dt*(companion>.5f?8.5f:5.65f));
                float a=Eye(centre+offset,outside,up,forward,target,spring,focus,ref aimA,out rollA);
                float b=Eye(centre-offset,-outside,up,forward,target,spring,focus,ref aimB,out rollB);
                detail=new Vector4(a,b,action.x,action.y);
            }

            // Eyes and plates share their original texture atlas but need
            // distinct optical responses. Reuse one film per original and type.
            readonly Dictionary<Material,Material> lenses=new Dictionary<Material,Material>();
            readonly Dictionary<Material,Material> masks=new Dictionary<Material,Material>();
            public int Hinges=>hingeCount;

            public void Attach(Transform target,Shader shader)
            {
                root=target;
                if(!target||!shader||!shader.isSupported)return;
                BindFins(target);
                var upperJaw=hinges[6].bone;
                unit=upperJaw&&upperJaw.parent==hinges[9].bone?
                    upperJaw.localPosition.magnitude/.746375f:0;
                foreach(var skin in target.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                    bool eye=skin.sharedMesh&&skin.sharedMesh.name.StartsWith("Eyes_");
                    bool head=skin.sharedMesh&&skin.sharedMesh.name.StartsWith("Head_");
                    var library=eye?lenses:head?masks:films;
                    var original=skin.sharedMaterials;
                    Material[] next=null;
                    for(int k=0;k<original.Length;k++){
                        var source=original[k];
                        if(!source||!source.HasProperty("_BaseMap")||!source.HasProperty("_EmissionMap")||
                           !source.GetTexture("_BaseMap")||!source.GetTexture("_EmissionMap"))continue;
                        if(!library.TryGetValue(source,out var film)){
                            film=new Material(shader){name="R145 "+source.name,hideFlags=HideFlags.DontSave};
                            film.CopyPropertiesFromMaterial(source);
                            film.SetFloat("_Lens186",eye?1f:0f);
                            film.SetFloat("_Head187",head?1f:0f);
                            library.Add(source,film);
                        }
                        if(next==null)next=(Material[])original.Clone();
                        next[k]=film;
                    }
                    if(next==null)continue;
                    if(eye)eyes++;
                    if(head)heads++;
                    bound.Add(new Binding{skin=skin,old=original});
                    skin.sharedMaterials=next;
                }
            }

            public float Update(Vector3 driver,float time,float depth,float near,float companion,bool eco,Vector4 fog,Vector3 target,float dt,float speed,float call)
            {
                distance=float.PositiveInfinity;
                if(!root||!root.gameObject.activeInHierarchy||bound.Count==0){Rest();return 0;}
                var p=root.position;
                var forward=root.forward;
                distance=Vector3.Distance(driver,p);
                float maps=eco?0:1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(141,244,distance));
                var water=new Vector4(time,depth,Mathf.Clamp01(near),eco?1:0);
                var body=new Vector4(p.x,p.y,p.z,companion);
                var axis=new Vector4(forward.x,forward.y,forward.z,maps);
                Stroke(time,companion,water.z*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(170,280,distance))),eco,target,dt,speed,call);
                Focus(target,dt,companion);
                foreach(var film in masks.Values){
                    film.SetVector(Pump193,pump);
                    film.SetVector(Action,action);
                    film.SetVector(Response,state);
                    film.SetVector(Water,water);film.SetVector(Body,body);
                    film.SetVector(Axis,axis);film.SetVector(Fog,fog);
                }
                foreach(var film in lenses.Values){
                    film.SetVector(Action,action);
                    film.SetVector(Upper,upper);
                    film.SetVector(PivotA,pivotA);film.SetVector(PivotB,pivotB);
                    film.SetVector(RollA,rollA);film.SetVector(RollB,rollB);
                    film.SetVector(Response,state);
                    film.SetVector(Water,water);film.SetVector(Body,body);
                    film.SetVector(Axis,axis);film.SetVector(Fog,fog);
                }
                foreach(var film in films.Values){
                    film.SetVector(Pump193,pump);
                    film.SetVector(Action,action);
                    film.SetVector(Response,state);
                    film.SetVector(Water,water);film.SetVector(Body,body);
                    film.SetVector(Axis,axis);film.SetVector(Fog,fog);
                }
                return Mathf.Clamp01(near)*Mathf.SmoothStep(1,0,Mathf.InverseLerp(91,194,distance));
            }

            public void Release()
            {
                foreach(var b in bound)if(b.skin)b.skin.sharedMaterials=b.old;
                foreach(var film in films.Values)if(film)Object.Destroy(film);
                Rest();
                foreach(var film in lenses.Values)if(film)Object.Destroy(film);
                foreach(var film in masks.Values)if(film)Object.Destroy(film);
                masks.Clear();lenses.Clear();heads=eyes=hingeCount=0;
                System.Array.Clear(hinges,0,hinges.Length);
                films.Clear();bound.Clear();root=null;
            }
        }

        readonly Animal escort=new Animal(),hero=new Animal();
        public Vector4 EscortResponse=>escort.response;
        public Vector4 PrimaryResponse=>hero.response;
        public Vector4 EscortDetail=>escort.detail;
        public Vector4 PrimaryDetail=>hero.detail;
        public Vector4 EscortFlow=>escort.pump;
        public Vector4 PrimaryFlow=>hero.pump;
        public int EscortLooks=>escort.looks;
        public int PrimaryLooks=>hero.looks;
        Vector3 previous,velocity;
        bool tracking;
        public void ResetLook(){
            escort.ResetLook();hero.ResetLook();
            tracking=false;velocity=Vector3.zero;
            lastActor193=null;lag193=Vector3.zero;
        }
        public float EscortJawDegrees=>escort.jaw;
        public float PrimaryJawDegrees=>hero.jaw;
        public float EscortFinDegrees=>escort.fin;
        public float PrimaryFinDegrees=>hero.fin;
        Mesh motes;
        Material light;
        GameObject school;
        Animal lastActor193;
        Vector3 previousTip193,lag193;

        public void Bind(Transform companion,Transform primary)
        {
            Clear();
            var shader=Resources.Load<Shader>("R145Abyss");
            ResetLook();
            escort.Attach(companion,shader);
            hero.Attach(primary,shader);
            Debug.Log($"R145 abyss skins escort={escort.bound.Count} hero={hero.bound.Count}");
            Debug.Log($"R186 anatomy hinges={escort.Hinges}/{hero.Hinges} eyes={escort.eyes}/{hero.eyes}");
            Debug.Log($"R187 anatomy jaw={escort.JawBones}/{hero.JawBones} body={escort.BodyBones}/{hero.BodyBones} head={escort.heads}/{hero.heads}");
            var plume=Resources.Load<Shader>("R145Motes");
            if(!plume||!plume.isSupported||(!companion&&!primary))return;
            // A single small patch of drifting spores. No geometry around the camera or dashboard.
            const int count=40;
            var rng=new System.Random(145);
            var p=new Vector3[count*4];var uv=new Vector2[count*4];var t=new int[count*6];
            for(int k=0;k<count;k++){
                int j=4*k,q=6*k;
                float side=k%2==0?1:-1;
                var seed=new Vector3(side*(6+19*(float)rng.NextDouble()),
                    -11+20*(float)rng.NextDouble(),48*((float)rng.NextDouble()-.5f));
                for(int m=0;m<4;m++){p[j+m]=seed;uv[j+m]=new Vector2(m%2+(k<24?2:0),m/2);}
                t[q]=j;t[q+1]=j+1;t[q+2]=j+2;t[q+3]=j+1;t[q+4]=j+3;t[q+5]=j+2;
            }
            motes=new Mesh{name="R145 side currents",vertices=p,uv=uv,triangles=t,
                           bounds=new Bounds(Vector3.zero,new Vector3(68,39,69))};
            motes.UploadMeshData(true);
            light=new Material(plume){name="R145 side currents",hideFlags=HideFlags.DontSave};
            school=new GameObject("R145 side currents"){layer=(companion?companion:primary).gameObject.layer};
            school.SetActive(false);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(school,(companion?companion:primary).gameObject.scene);
            school.AddComponent<MeshFilter>().sharedMesh=motes;
            var r=school.AddComponent<MeshRenderer>();
            r.sharedMaterial=light;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;r.lightProbeUsage=LightProbeUsage.Off;
        }

        public void Tick(Vector3 driver,float time,float depth,float nearA,float nearB,float voice=0)
        {
            depth=Mathf.Clamp01(depth);
            bool eco=R10Fleet.Instance&&R10Fleet.Instance.Mode==0;
            Color c=RenderSettings.fogColor;
            float d=Mathf.Clamp(RenderSettings.fogDensity,.0052f,.012f);
            var fog=new Vector4(c.r,c.g,c.b,d);
            float dt=Mathf.Min(Time.deltaTime,.125f);
            if(!tracking||depth<=0||(driver-previous).sqrMagnitude>225) velocity=Vector3.zero;
            else if(dt>.0001f) velocity=Vector3.Lerp(velocity,Vector3.ClampMagnitude((driver-previous)/dt,76),
                1-Mathf.Exp(-dt*4.6f));
            tracking=depth>0;previous=driver;
            float speed=velocity.magnitude;
            Vector3 target=driver+velocity*.23f+Vector3.up;
            float a=escort.Update(driver,time,depth,nearA,1,eco,fog,target,dt,speed,nearA>nearB?voice:0);
            float b=hero.Update(driver,time,depth,nearB,0,eco,fog,target,dt,speed,nearB>=nearA?voice:0);
            if(!school)return;
            float visibility=Mathf.Max(a,b)*Mathf.SmoothStep(0,1,depth*2);
            bool show=!eco&&visibility>.012f;
            if(school.activeSelf!=show)school.SetActive(show);
            if(!show){lastActor193=null;return;}
            var animal=a>b?escort:hero;
            var tip=animal.Tip193;
            var baseJoint=animal.Peduncle193;
            bool linked=tip&&baseJoint;
            Vector3 p=linked?tip.position:animal.root.position;
            Vector3 axis=linked?p-baseJoint.position:-animal.root.forward;
            if(axis.sqrMagnitude<.001f)axis=-animal.root.forward;
            axis.Normalize();
            var up=animal.root.up;
            if(Mathf.Abs(Vector3.Dot(axis,up))>.97f)up=animal.root.right;
            var orientation=Quaternion.LookRotation(axis,up);
            // Centre each trail at the moving tail. Filter the old water's
            // lateral offset in world space. Never connect separate animals
            // with a streak, even on an abrupt switch or a seek.
            Vector3 advance=p-previousTip193;
            if(lastActor193!=animal||advance.sqrMagnitude>225f||dt<=0)
                lag193=Vector3.zero;
            else{
                Vector3 v=-advance/dt;
                lag193=Vector3.Lerp(lag193,Vector3.ClampMagnitude(v-axis*Vector3.Dot(v,axis),28),
                    1-Mathf.Exp(-dt*6f));
            }
            lastActor193=animal;
            previousTip193=p;
            Vector3 back=Quaternion.Inverse(orientation)*lag193;
            school.transform.SetPositionAndRotation(p,orientation);
            light.SetVector(Trail193,new Vector4(.24f*back.x,.24f*back.y,
                linked?animal.pump.w:0,Mathf.Clamp01(lag193.magnitude/18f)));
            light.SetVector(Flow,new Vector4(time,visibility,a>b?1:0,driver.y));
        }

        public void Clear()
        {
            escort.Release();hero.Release();
            if(school){school.SetActive(false);Object.Destroy(school);}
            if(motes)Object.Destroy(motes);
            if(light)Object.Destroy(light);
            school=null;motes=null;light=null;
        }
    }
}
