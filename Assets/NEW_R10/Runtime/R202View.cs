using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using VRRacing.Finale;
using VRRacing.BridgeExt;
using VRRacing.OceanTunnel;
using Object=UnityEngine.Object;

namespace VRRacing.Desktop
{
    // NEW R14.62. Inspect a recorded grid using renderers only. No rewinding
    // physics bodies, driver rig, racing clock, scoring triggers or inputs.
    internal static class R202View
    {
        internal static Camera Eye {get;private set;}
        internal static RenderTexture Screen {get;private set;}
        internal static int Stage {get;private set;}
        internal static int Focus {get;private set;}
        internal static int Visible {get;private set;}
        const int Layer=30;
        static readonly int Gear=Shader.PropertyToID("_Gear");
        static readonly int BodyFrame=Shader.PropertyToID("_BodyLocal");
        static readonly int Inside=Shader.PropertyToID("_Inside");
        static GameObject rig;
        static Camera original;
        static int originalMask;
        static bool originallyEnabled,stereo;
        static float nextMonitor,lastMonitor;
        static int oldMode,oldFocus;
        static R08Passage finale;
        static BridgeSceneStreamer bridge;
        static OceanTunnelStreamer sea;
        static Transform oldFinal,oldBridge,oldSea;
        static bool upstream;
        static Actor[] actors;
        static Vector3 seat;
        static Quaternion seatRotation;
        static readonly List<Material> owned=new List<Material>();
        static readonly List<Renderer> source=new List<Renderer>();
        static readonly List<Renderer> masked=new List<Renderer>();
        static readonly List<Material> paint=new List<Material>();
        static readonly List<Material> glass=new List<Material>();
        static Transform Node(string label,Transform parent){
            var obj=new GameObject(label){layer=Layer};
            obj.transform.SetParent(parent,false);
            return obj.transform;
        }
        sealed class Wheel {
            internal Transform swivel,rotor;
            internal float radius;
            internal bool steering;
        }
        sealed class Actor {
            internal Transform body;
            internal readonly List<Wheel> wheels=new List<Wheel>(4);
            internal Material rival;
            internal MeshFilter mesh;
            internal Mesh high,low;
            internal float radius;
            internal bool valid;
            internal float station;
            internal int stage;
            internal Vector3 point;
            internal Quaternion orientation;
        }
        static Transform MeshNode(Transform t,Dictionary<Transform,Transform> map){
            if(map.TryGetValue(t,out var copy))return copy;
            copy=Node(t.name,MeshNode(t.parent,map));
            copy.SetLocalPositionAndRotation(t.localPosition,t.localRotation);
            copy.localScale=t.localScale;map.Add(t,copy);return copy;
        }
        static Material Duplicate(Material m){
            var result=new Material(m);
            owned.Add(result);
            return result;
        }
        static MeshRenderer Skin(Transform t,Mesh shared){
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=shared;
            var mr=t.gameObject.AddComponent<MeshRenderer>();
            mr.shadowCastingMode=ShadowCastingMode.Off;
            mr.lightProbeUsage=LightProbeUsage.Off;
            mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            return mr;
        }
        // Match only the three fitted instrument shaders. Each entry points
        // to a material copy owned by this viewing session, never a live car.
        static readonly int Data=Shader.PropertyToID("_Data");
        static readonly int Signals=Shader.PropertyToID("_R179Signals");
        static readonly int Telemetry=Shader.PropertyToID("_Telemetry");
        static readonly int Mechanical=Shader.PropertyToID("_R179Mechanical");
        static readonly int Inputs=Shader.PropertyToID("_InputData");
        static Material cluster,strip,cabin,heritage;
        static Transform speedArrow,revArrow;
        static float maxRPM,shiftRPM,fullSpeed;
        static Vector4 scales;
        internal static Vector4 LastDials {get;private set;}
        static void BindDials(Material copy){
            switch(copy.shader.name){
                case "VRRacing/NewR10/Cluster":
                    if(copy.GetVector("_Shift").x>.5f)strip=copy;else cluster=copy;
                    break;
                case "VRRacing/R11/Heritage":heritage=copy;break;
                case "VRRacing/R11/Cabins":
                    if(copy.GetFloat("_TrimMode")<.5f)cabin=copy;
                    break;
            }
        }
        static void Calibrate(PG.CarController car,Dictionary<Transform,Transform> map){
            maxRPM=Mathf.Max(1,car.MaxRPM);
            float cap=car.Engine.RPMToNextGear;
            if(cap<=car.MinRPM||cap>maxRPM)cap=maxRPM;
            if(car.Engine.CutOffRPM>car.MinRPM)cap=Mathf.Min(cap,car.Engine.CutOffRPM);
            shiftRPM=cap;
            if(!heritage)return;
            var dash=car.GetComponentInChildren<PG.DashboardInsideCar>(true);
            if(!dash)return;
            fullSpeed=3.6f*Mathf.Max(.01f,dash.MaxSpeed);
            scales=new Vector4(dash.MinSpeedAngle,dash.MaxSpeedAngle,dash.MinRPMAngle,dash.MaxRPMAngle);
            if(dash.SpeedArrow)map.TryGetValue(dash.SpeedArrow,out speedArrow);
            if(dash.RPMArrow)map.TryGetValue(dash.RPMArrow,out revArrow);
        }
        static void Instruments(float time){
            var v=R202Tape.Dials(time);
            LastDials=v;
            float rpm=v.y*maxRPM;
            var lamps=new Vector4(R202Tape.Slot(0)==2?0:Mathf.InverseLerp(shiftRPM*.55f,shiftRPM,rpm),0,0,0);
            if(cluster){cluster.SetVector(Data,v);cluster.SetVector(Signals,lamps);}
            if(strip)strip.SetVector(Data,new Vector4(v.x,lamps.x,v.z,0));
            if(cabin){
                cabin.SetVector(Telemetry,v);
                cabin.SetVector(Signals,lamps);
                cabin.SetVector(Mechanical,new Vector4(v.x,0,0,0));
                cabin.SetVector(Inputs,new Vector4(0,0,0,rpm));
            }
            if(heritage){
                heritage.SetVector(Data,v);heritage.SetVector(Signals,lamps);
                if(speedArrow)speedArrow.localRotation=Quaternion.AngleAxis(Mathf.Lerp(scales.x,scales.y,v.x/fullSpeed),Vector3.forward);
                if(revArrow)revArrow.localRotation=Quaternion.AngleAxis(Mathf.Lerp(scales.z,scales.w,v.y),Vector3.forward);
            }
        }
        static void Player(PG.CarController car,XrViewDirector view){
            var a=actors[0];
            var map=new Dictionary<Transform,Transform>{{car.transform,a.body}};
            var mats=new Dictionary<Material,Material>();
            a.body.localScale=car.transform.lossyScale;
            var cam=view.DesktopCockpitCamera;
            var seatMount=cam&&cam.TryGetComponent<DesktopCockpitCamera>(out var cockpit)?cockpit.Target:null;
            if(!seatMount||!seatMount.IsChildOf(car.transform)){
                seatMount=car.FirstPersonCameraPos;
                if(seatMount){
                    var mount=seatMount.Find(CockpitMounts.PlayerTargetName);
                    if(mount)seatMount=mount;
                }
            }
            seat=seatMount?car.transform.InverseTransformPoint(seatMount.position):new Vector3(-.36f,1,.1f);
            seatRotation=seatMount?Quaternion.Inverse(car.transform.rotation)*seatMount.rotation:Quaternion.identity;
            var block=new MaterialPropertyBlock();
            foreach(var render in car.GetComponentsInChildren<MeshRenderer>(true)){
                source.Add(render);
                // The 812 disables its screen when the driving camera changes.
                // The replay has its own cockpit mode regardless of that choice.
                if((!render.enabled&&!render.TryGetComponent<R10Cluster>(out _))||
                   !render.gameObject.activeInHierarchy||render.gameObject.layer==5||
                   !render.TryGetComponent<MeshFilter>(out var f)||!f.sharedMesh)continue;
                // Reuse the actual paint, fitted body, wheels, and cabin. No
                // MonoBehaviours, listeners, physics or live mirror cameras.
                var copy=Skin(MeshNode(render.transform,map),f.sharedMesh);
                var set=render.sharedMaterials;
                for(int i=0;i<set.Length;i++){
                    var m=set[i];
                    if(!m)continue;
                    if(!mats.TryGetValue(m,out var n)){
                        n=Duplicate(m);mats.Add(m,n);BindDials(n);
                        if(n.HasProperty(Inside))glass.Add(n);
                        if(n.HasProperty("_Live"))n.SetFloat("_Live",0);
                        paint.Add(n);
                    }
                    set[i]=n;
                }
                copy.sharedMaterials=set;
                if(render.HasPropertyBlock()){
                    render.GetPropertyBlock(block);copy.SetPropertyBlock(block);block.Clear();
                }
            }
            Calibrate(car,map);
            if(car.TryGetComponent<R155Wheels>(out var hubs)){
                for(int k=0;k<4;k++){
                    var rim=hubs.Rim(k);
                    if(!rim||!map.TryGetValue(rim.transform,out var wheel))continue;
                    a.wheels.Add(new Wheel{swivel=wheel.parent,rotor=wheel,
                        radius=Mathf.Max(.21f,hubs.Radius(k)),steering=a.body.InverseTransformPoint(wheel.position).z>0});
                }
            }
        }
        static void Rival(int n,R163Models model){
            var a=actors[n];
            if(!model){
                // A replay opened from a single-car grid may not have donors.
                // Fit from the existing stripped model resource in that case.
                model=R163Models.Fit(a.body,n-1);
                if(!model)throw new InvalidOperationException("missing opponent "+n);
                a.rival=model.Finish;
            }else{
                var r=Skin(a.body,model.CloseRoadMesh);
                a.rival=Duplicate(model.Finish);r.sharedMaterial=a.rival;
            }
            a.radius=model.Radius;a.mesh=a.body.GetComponent<MeshFilter>();
            a.high=model.CloseRoadMesh;a.low=model.RoadMesh;
            var audio=Resources.Load<R09AudioBank>("R09Mix");
            if(!audio||!audio.contact)return;
            var pad=Node("Contact",a.body);
            pad.localPosition=new Vector3(0,.021f,0);
            pad.localRotation=Quaternion.Euler(90f,0,0);
            pad.localScale=new Vector3(2.6f,4.7f,1);
            var quad=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if(quad)Skin(pad,quad).sharedMaterial=audio.contact;
        }
        static void OnBegin(ScriptableRenderContext context,Camera camera){
            if(camera!=Eye)return;
            Unmask();
            foreach(var r in source)if(r&&!r.forceRenderingOff){r.forceRenderingOff=true;masked.Add(r);}
        }
        static void Unmask(){
            foreach(var r in masked)if(r)r.forceRenderingOff=false;
            masked.Clear();
        }
        static void OnEnd(ScriptableRenderContext context,Camera camera){
            if(camera==Eye)Unmask();
        }
        static void Streamers(){
            if(R202Tape.Sand)return;
            if(!finale){
                finale=Object.FindObjectOfType<R08Passage>();
                if(finale){oldFinal=finale.listenerOverride;finale.listenerOverride=Eye.transform;}
            }
            if(!bridge){
                bridge=Object.FindObjectOfType<BridgeSceneStreamer>();
                if(bridge){oldBridge=bridge.player;bridge.player=Eye.transform;}
            }
            if(!sea){
                sea=Object.FindObjectOfType<OceanTunnelStreamer>();
                if(sea){oldSea=sea.player;sea.ReplayTarget202(Eye.transform);}
            }
        }
        static void Loaded(Scene scene,LoadSceneMode mode){
            if(Eye&&mode==LoadSceneMode.Additive)Streamers();
        }
        internal static bool Open(R164Race race,bool xr){
            if(Eye)return true;
            if(!race||!R202Tape.Ready||R202Tape.Count<1||R202Tape.Count>8)return false;
            var roster=Object.FindObjectOfType<PlayerVehicleSwitcher>();
            var view=Object.FindObjectOfType<XrViewDirector>();
            if(!roster||!roster.CurrentCar||!view||!view.ActiveCamera)return false;
            try{
                original=view.ActiveCamera;originalMask=original.cullingMask;originallyEnabled=original.enabled;
                stereo=xr;Stage=-1;upstream=false;
                rig=new GameObject("R202 Replay");
                Eye=Node("R202 Observer",rig.transform).gameObject.AddComponent<Camera>();
                Eye.CopyFrom(original);Eye.targetTexture=null;
                Eye.stereoTargetEye=StereoTargetEyeMask.None;Eye.useOcclusionCulling=false;
                Eye.cullingMask=(originalMask|1<<Layer)&~(1<<5);
                Eye.clearFlags=CameraClearFlags.Skybox;Eye.orthographic=false;
                Eye.depth=original.depth+2;Eye.rect=new Rect(0,0,1,1);
                Eye.ResetProjectionMatrix();Eye.ResetWorldToCameraMatrix();
                var data=Eye.GetUniversalAdditionalCameraData();
                data.allowXRRendering=false;data.renderPostProcessing=false;
                data.allowDeepLearningSuperSampling=false;data.renderShadows=!xr;
                if(xr){
                    Screen=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32){name="R202 spectator monitor",antiAliasing=1};
                    if(!Screen.Create())throw new InvalidOperationException("monitor");
                    Eye.targetTexture=Screen;Eye.aspect=16f/9;
                    original.cullingMask=originalMask&~(1<<Layer);
                }else {
                    Eye.ResetAspect();original.enabled=false;
                }
                Eye.enabled=!xr;
                nextMonitor=0;lastMonitor=-1;oldMode=oldFocus=-1;
                actors=new Actor[R202Tape.Count];
                for(int i=0;i<actors.Length;i++)actors[i]=new Actor{body=Node("Recorded "+i,rig.transform)};
                Player(roster.CurrentCar,view);
                var grid=new R163Models[8];
                foreach(var m in Object.FindObjectsOfType<R163Models>(true)){
                    if(!m.Finish)continue;
                    int driver=Mathf.RoundToInt(m.Finish.GetVector("_Entry").z);
                    if(driver>=0&&driver<7)grid[driver+1]=m;
                    source.AddRange(m.GetComponentsInChildren<Renderer>(true));
                }
                for(int i=1;i<actors.Length;i++)Rival(i,grid[i]);
                RenderPipelineManager.beginCameraRendering+=OnBegin;
                RenderPipelineManager.endCameraRendering+=OnEnd;
                SceneManager.sceneLoaded+=Loaded;
                Streamers();Draw(0,0,0,new Vector2(35,14),7);
                if(R195Session.Testing)Debug.Log($"R202 VIEW open cars={actors.Length} stereo={stereo} surfaces={paint.Count} wheels={actors[0].wheels.Count} dials={((cluster||cabin||heritage)?1:0)}");
                return true;
            }catch(Exception e){
                Debug.LogWarning("R202 view open failed "+e);
                Close();return false;
            }
        }
        static void Motion(Actor a,int i,float time,bool inside){
            float s=a.station;
            float yaw=0,stop=0;
            if(R202Tape.Pose(Mathf.Max(time-.095f,0),i,out var prev,out var q0,out var h0,out _)&&
               R202Tape.Pose(Mathf.Min(time+.095f,R202Tape.Duration),i,out var next,out var q1,out var h1,out _)&&
               h0==a.stage&&h1==a.stage&&(next-prev).sqrMagnitude<400){
                yaw=Mathf.Clamp(Vector3.SignedAngle(q0*Vector3.forward,q1*Vector3.forward,a.orientation*Vector3.up)*2.4f,-24,24);
                if(time>.12f&&time<R202Tape.Duration-.12f)
                    stop=Mathf.Clamp01((Vector3.Distance(a.point,prev)-Vector3.Distance(next,a.point))*10);
            }
            if(i==0){
                foreach(var w in a.wheels){
                    if(w.steering)w.swivel.localRotation=Quaternion.Euler(0,yaw,0);
                    w.rotor.localRotation=Quaternion.Euler(s*Mathf.Rad2Deg/w.radius,0,0);
                }
                Instruments(time);
                var matrix=a.body.worldToLocalMatrix;
                foreach(var m in paint)m.SetMatrix(BodyFrame,matrix);
                foreach(var m in glass)m.SetFloat(Inside,inside?1:0);
            }else{
                a.rival.SetVector(Gear,new Vector4(Mathf.Repeat(s/a.radius,Mathf.PI*2),yaw*Mathf.Deg2Rad,stop,-stop*.012f));
                var level=(Eye.transform.position-a.point).sqrMagnitude<45*45?a.high:a.low;
                if(a.mesh.sharedMesh!=level)a.mesh.sharedMesh=level;
            }
        }
        static Vector3 Up(Quaternion rotation)=>Vector3.Lerp(Vector3.up,rotation*Vector3.up,.36f).normalized;
        static Vector3 Direction(Actor a){
            var f=a.orientation*Vector3.forward;
            var up=Up(a.orientation);
            var heading=Vector3.ProjectOnPlane(f,up);
            return heading.sqrMagnitude<.1f?Vector3.forward:heading.normalized;
        }
        static void Frame(float t,Actor a,int mode,Vector2 orbit,float zoom){
            var up=Up(a.orientation);
            var f=Direction(a);
            var right=Vector3.Cross(up,f).normalized;
            var aim=a.point+up*.76f;
            var position=aim-f*6.6f+up*1.82f;
            float fov=56;
            Eye.nearClipPlane=.12f;
            Eye.farClipPlane=Stage==6?7400:Mathf.Max(original.farClipPlane,2050);
            if(mode==1){
                Eye.nearClipPlane=.029f;Eye.fieldOfView=66;
                if(Focus==0)Eye.transform.SetPositionAndRotation(a.body.TransformPoint(seat),a.orientation*seatRotation);
                else Eye.transform.SetPositionAndRotation(a.point+a.orientation*new Vector3(-.315f,1.12f,.19f),a.orientation);
                return;
            }
            if(mode==4){
                // Deterministic editorial cuts. Seeking to the same clock and
                // car must always reproduce the same shot, including in reverse.
                float phase=t/5.2f;
                int shot=Mathf.FloorToInt(phase)%5;
                float u=Mathf.SmoothStep(0,1,phase-Mathf.Floor(phase));
                if(shot==1)mode=2;
                else if(shot==0)position=aim-f*(7.8f-2.3f*u)+right*(2.8f-1.2f*u)+up*(1.65f-u*.8f);
                else if(shot==2)position=aim+f*5.5f-right*(3.2f-u*1.7f)+up*(.38f+.48f*u);
                else if(shot==3)position=aim-f*4.2f+up*(Stage==5?3:10-5*u)+right*(u*4-2);
                else position=aim+right*5.8f+f*(2.6f-6.1f*u)+up*.55f;
                fov=46;
            }
            if(mode==2){
                float start=Mathf.Floor(t/2.6f)*2.6f;
                bool valid=R202Tape.Pose(Mathf.Min(start+1.38f,R202Tape.Duration),Focus,out var p,out var rot,out var stage,out var s);
                if(valid&&stage==Stage&&(p-a.point).sqrMagnitude<90*90){
                    var axis=rot*Vector3.right;
                    var baseP=p;
                    if(R164Course.Ready){
                        var road=R164Course.Point(s);
                        if((road-p).sqrMagnitude<180)baseP=road;
                    }
                    float sign=((int)(start/2.6f)%2)==0?1:-1;
                    position=baseP+axis*(8.75f*sign)+rot*Vector3.up*2.4f;
                    fov=Mathf.Clamp(68-Vector3.Distance(position,aim)*.96f,21,59);
                }
            }
            if(mode==3){
                float el=Mathf.Clamp(orbit.y,-3,82)*Mathf.Deg2Rad;
                float az=orbit.x*Mathf.Deg2Rad;
                position=aim+Mathf.Clamp(zoom,3.8f,35)*(Mathf.Cos(el)*(right*Mathf.Sin(az)-f*Mathf.Cos(az))+up*Mathf.Sin(el));
                fov=52;
            }
            if(mode==0)aim+=f*2f;
            var ray=position-aim;
            // Only scenery layers. Live and replay cars cannot obstruct the camera ray.
            if(Physics.SphereCast(aim,.18f,ray.normalized,out var hit,ray.magnitude,(1<<9)|(1<<10)|(1<<11)|(1<<13),QueryTriggerInteraction.Ignore)){
                if(hit.distance>3.35f)position=aim+ray.normalized*(hit.distance-.24f);
                else position=a.point-f*4.5f+up*1.86f;
            }
            Eye.fieldOfView=fov;
            Eye.transform.SetPositionAndRotation(position,Quaternion.LookRotation(aim-position,up));
        }
        internal static void Draw(float time,int target,int mode,Vector2 orbit,float zoom){
            if(!Eye||actors==null)return;
            time=Mathf.Clamp(time,0,R202Tape.Duration);
            Focus=Mathf.Clamp(target,0,actors.Length-1);
            for(int i=0;i<actors.Length;i++){
                var a=actors[i];
                a.valid=R202Tape.Pose(time,i,out a.point,out a.orientation,out a.stage,out a.station);
            }
            if(!actors[Focus].valid){
                Focus=0;
                while(Focus<actors.Length-1&&!actors[Focus].valid)Focus++;
                if(!actors[Focus].valid)return;
            }
            var current=actors[Focus];
            Stage=current.stage;
            current.body.SetPositionAndRotation(current.point,current.orientation);
            Frame(time,current,mode,orbit,zoom);
            if(bridge){
                bool before=Stage<4;
                if(before&&!upstream)bridge.Restore();
                upstream=before;
            }
            Visible=0;
            float reach=stereo?240:420;
            for(int i=0;i<actors.Length;i++){
                var a=actors[i];
                bool show=a.valid&&(a.point-current.point).sqrMagnitude<reach*reach&&!(mode==1&&i>0&&i==Focus);
                if(a.body.gameObject.activeSelf!=show)a.body.gameObject.SetActive(show);
                if(!show)continue;
                a.body.SetPositionAndRotation(a.point,a.orientation);
                Motion(a,i,time,mode==1&&i==Focus);
                Visible++;
            }
            // A separate mono target must be rendered independently of the
            // headset camera list. Never render a second observer per eye.
            if(stereo&&Screen&&Eye){
                float now=Time.realtimeSinceStartup;
                bool changed=oldMode!=mode||oldFocus!=Focus||Mathf.Abs(lastMonitor-time)>.15f;
                if(changed||now>=nextMonitor){
                    var saved=RenderTexture.active;
                    try{
                        Eye.targetTexture=Screen;
                        Eye.Render();
                    }finally{RenderTexture.active=saved;Unmask();}
                    oldMode=mode;oldFocus=Focus;
                    nextMonitor=now+(time==lastMonitor&&mode!=3?.12f:1f/45);
                    lastMonitor=time;
                }
            }
        }
        internal static void Close(){
            SceneManager.sceneLoaded-=Loaded;
            RenderPipelineManager.beginCameraRendering-=OnBegin;
            RenderPipelineManager.endCameraRendering-=OnEnd;
            Unmask();source.Clear();
            if(Eye){
                if(finale&&finale.listenerOverride==Eye.transform)finale.listenerOverride=oldFinal;
                if(sea&&sea.player==Eye.transform)sea.ReplayTarget202(oldSea);
                if(bridge&&bridge.player==Eye.transform){bridge.player=oldBridge;bridge.Restore();}
                Eye.enabled=false;Eye.targetTexture=null;
            }
            if(original){original.cullingMask=originalMask;original.enabled=originallyEnabled;}
            if(rig){rig.SetActive(false);Object.Destroy(rig);}
            foreach(var material in owned)if(material)Object.Destroy(material);
            if(Screen){Screen.Release();Object.Destroy(Screen);}
            cluster=strip=cabin=heritage=null;speedArrow=revArrow=null;LastDials=default;
            owned.Clear();paint.Clear();glass.Clear();
            Screen=null;Eye=null;original=null;
            actors=null;rig=null;oldSea=oldBridge=oldFinal=null;sea=null;bridge=null;finale=null;
            Focus=Stage=Visible=0;
        }
    }
}
