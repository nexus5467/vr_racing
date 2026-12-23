#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using VRRacing;
using VRRacing.Finale;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(2100)]
public class R10Probe:MonoBehaviour,PG.ICarControl {
 const string work="../VRwork/R14/Abyss/";
 string run;Camera view;GameObject go;Rigidbody rb;PG.CarController car;ArcadeDriftController drift;Keyboard keys;
 DriverInputRouter router;UvcpDriverAdapter input;WheelCollider[] wheels;StreamWriter csv;
 float start;int j;int count;
 bool drive;bool done;int index;Vector3 origin;
 const int round=233;
 static readonly int[] speeds={14,24,50,80,110,70,60,64,55,60,62,48,80,60};
 static readonly int[] hold={32,38,38,60,66,99,7,0,102,78,6,5,64,8};
 static readonly int[] side={1,1,-1,1,1,-1,1,1,1,1,1,-1,1,1};
 public float Acceleration{get;private set;}
 public float BrakeReverse{get;private set;}
 public float Horizontal{get;private set;}
 public bool HandBrake{get;private set;}
 public float Pitch=>0;
 public bool Boost=>false;
 List<Vector3> line=new List<Vector3>();List<float> limit=new List<float>();List<int> stages=new List<int>();
 string[] stagesText={"City","Spiral","Stone","Exit","Bridge","Ocean","R08"};
 int[] begins=new int[7]; int prevStage=-1,best;float bestT;int shot=0;
 R08Passage pass;
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
 static void Init(){
    string key=SessionState.GetString("R10study","");
    if(key.Length==0)return;
    SessionState.EraseString("R10study");
    var o=new GameObject("NEW_R10_Probe");
    var probe=o.AddComponent<R10Probe>();probe.run=key;
 }
 void Start(){
    try{
     CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
     start=Time.realtimeSinceStartup;
     go=GameObject.Find("Player Car");
     car=go.GetComponent<PG.CarController>();rb=go.GetComponent<Rigidbody>();drift=go.GetComponent<ArcadeDriftController>();
     router=go.GetComponent<DriverInputRouter>();input=go.GetComponent<UvcpDriverAdapter>();
     wheels=go.GetComponentsInChildren<WheelCollider>();
     drive=run!="look"&&!run.Contains("studio")&&run!="review"&&run!="layout"&&run!="garage"&&run!="controls";Time.captureDeltaTime=drive?1f/20:1f/60;QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
     var flag=work+"study-tag.txt";string tag=run; Directory.CreateDirectory(work+run);
     csv=new StreamWriter(work+tag+".csv");csv.AutoFlush=true;
     Debug.Log("STUDY started "+tag+" drive="+drive+" fpsStep="+Time.captureDeltaTime+" fixed="+Time.fixedDeltaTime+" controller="+car.GetType().Name+" drift="+(drift&&drift.enabled)+" adapter="+(input&&input.enabled)+" router="+(bool)router+" wheels="+wheels.Length);
     if(run.Contains("studio")){StartCoroutine(Studio());return;}
     if(run=="look"||run=="garage"||run=="review"||run=="layout"){StartCoroutine(ShowCars());return;}
     if(drive){
       pass=FindObjectOfType<R08Passage>();
       InitRoad();InitBench();InitFilm();
     }else{
       if(!drift||!input||!router)throw new Exception("missing player components");
       router.Mode=DriverInputRouter.SourceMode.Keyboard;
       InputSystem.settings=Instantiate(InputSystem.settings);InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;keys=InputSystem.AddDevice<Keyboard>();InputSystem.EnableDevice(keys);keys.MakeCurrent();gameObject.AddComponent<R10KeyFeed>().owner=this;
       var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);
       origin=new Vector3(2900,5,3100);ground.transform.position=origin-Vector3.up*.5f;ground.transform.localScale=new Vector3(500,1,500);
       csv.WriteLine("test,t,requested,handbrake,steer,throttle,speed,slip,yawDeg,headingDeg,courseDeg,drifting,rears,wheels,gear");
     }
    }catch(Exception e){Fail(e);}
 }
 void Stop(string msg,bool fail=false){
    if(passageTrace!=null){passageTrace.Close();passageTrace=null;}
    if(done)return;
    reef?.Dispose();
    var fleet=VRRacing.Desktop.R10Fleet.Instance;
    var ex=FindObjectOfType<VRRacing.Desktop.R10Exhaust>();
    Debug.Log($"R10 summary {run} mirror={(fleet?fleet.MirrorFrames:0)} overrun={(ex?ex.Overruns:0)}");
    done=true;Debug.Log("STUDY "+msg+" seconds="+(Time.realtimeSinceStartup-start).ToString("F1"));csv?.Dispose();
    if(keys!=null)InputSystem.RemoveDevice(keys);
    if(recording)AudioRenderer.Stop();stream?.Dispose();mixer?.Dispose();
    report?.Dispose();if(bench)bench.Release();Time.captureDeltaTime=0;
    EditorApplication.Exit(fail?3:0);
 }
 void Fail(Exception e){Debug.LogException(e);Stop("failed",true);}
 void Update(){
    if(done)return;
    if(Time.realtimeSinceStartup-start>530){Stop("timeout",true);return;}
    try{if(run=="controls")KeyboardFrame();}catch(Exception e){Fail(e);}
 }
 KeyboardState frameKeys; public void SampleKey(){if(keys==null)return;if(!keys.enabled)InputSystem.EnableDevice(keys);keys.MakeCurrent();InputState.Change(keys,frameKeys);if(j==72)Debug.Log("STUDY key check "+keys.wKey.isPressed+" "+Keyboard.current.spaceKey.isPressed+" active="+keys.enabled+" router="+router.Mode+" adapter="+input.enabled);}
 string queuedShot;
 int detailId=-1,detailIndex,detailTick;
 Transform drivingBody;
 Transform checkWheel,checkPivot;
 float maxError,maxDegrees,maxOffset;
 int ticks;
 void LateUpdate(){
    if(checkWheel && checkPivot){
       var m=checkWheel.localToWorldMatrix;
       var u=m.MultiplyVector(Vector3.right);var v=m.MultiplyVector(Vector3.up);var z=m.MultiplyVector(Vector3.forward);
       maxError=Mathf.Max(maxError,Mathf.Max(Mathf.Abs(u.magnitude-1),Mathf.Abs(v.magnitude-1),Mathf.Abs(z.magnitude-1),
          Mathf.Abs(Vector3.Dot(u,v)),Mathf.Abs(Vector3.Dot(v,z)),Mathf.Abs(Vector3.Dot(z,u))));
       maxDegrees=Mathf.Max(maxDegrees,Quaternion.Angle(checkPivot.rotation,checkWheel.rotation));
       maxOffset=Mathf.Max(maxOffset,Vector3.Distance(checkPivot.position,checkWheel.position));
       ticks++;
    }
    if(detailId>=0){
       int i=detailId;float side=i>=13&&i<=16?-1:1;
       var tmp=view.transform.rotation;
       float fov=view.fieldOfView;
       view.fieldOfView=63;
       view.transform.rotation=drivingBody.rotation*Quaternion.Euler(i==0?22:i==19?29:i==4||i==10?30:40,side*(i==0?9:i==19?19:33),0);
       Shot("Gear"+detailIndex.ToString("D4"));
       if(detailTick==183)Shot("Brake"+i.ToString("D2"));
       view.transform.rotation=tmp;view.fieldOfView=fov;
       detailId=-1;
    }
    if(!string.IsNullOrEmpty(queuedShot)){Shot(queuedShot);queuedShot=null;}if(drive&&!done)try{RoadFrame();}catch(Exception e){Fail(e);}}
 void KeyboardFrame(){
    if(Time.time<3)return;
    int s=j/round;int t=j%round;
    if(s>=speeds.Length){Stop("KEYDONE");return;}
    if(s==0&&(t==17||t==26||t==47||t==52)){
       var d=FindObjectOfType<VRRacing.Desktop.R09Soundscape>();Debug.Log("R09 KEYS "+t+" music="+d.MusicOn+" panel="+new SerializedObject(d).targetObject.GetType().GetField("panel",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(d));
    }
    if(t==28){
      rb.position=origin+Vector3.up*.45f;rb.rotation=Quaternion.identity;rb.velocity=rb.angularVelocity=Vector3.zero;
      go.transform.SetPositionAndRotation(rb.position,rb.rotation);
    }
    if(t==49){rb.rotation=Quaternion.identity;rb.velocity=Vector3.forward*speeds[s]/3.6f;rb.angularVelocity=Vector3.zero;}
    if(t>=52){
      float speed=rb.velocity.magnitude*3.6f;float yaw=rb.angularVelocity.y*Mathf.Rad2Deg;
      Vector3 vf=Vector3.ProjectOnPlane(rb.velocity,Vector3.up);
      float slip=Vector3.SignedAngle(Vector3.ProjectOnPlane(go.transform.forward,Vector3.up),vf,Vector3.up);
      csv.WriteLine($"{s},{(t-54)/60f:F5},{speeds[s]},{(input.LastInput.Handbrake?1:0)},{input.LastInput.Steer:F4},{input.LastInput.Throttle},{speed:F3},{slip:F3},{yaw:F3},{Mathf.DeltaAngle(0,go.transform.eulerAngles.y):F3},{Vector3.SignedAngle(Vector3.forward,vf,Vector3.up):F3},{(drift.IsDrifting?1:0)},{wheels.Count(w=>w.isGrounded&&w.transform.localPosition.z<0)},{wheels.Count(w=>w.isGrounded)},{car.CurrentGear}");
      if(t==78||t==121)Debug.Log($"STUDY Key {s} t={t} v={speed:F1} slip={slip:F1} yaw={yaw:F1} steer={input.LastInput.Steer:F2} held={input.LastInput.Handbrake} drift={drift.IsDrifting}");
    }
    var pressed=new List<Key>();
    if(s==0&&(t==13||t==21))pressed.Add(Key.M);
    if(s==0&&(t==41||t==48))pressed.Add(Key.F6);
    if(t>=53&&t<175&&s!=9&&!(s==12&&t>=68))pressed.Add(Key.W);if(s==12&&t>=68&&t<119)pressed.Add(Key.S);
    if(s!=11&&!(s==13&&t>=61)&&t>=(s==10?61:53)&&t<53+Mathf.Max(35,s==7?69:hold[s]))pressed.Add((s==8&&t>=98?-side[s]:side[s])>0?Key.D:Key.A);
    if(t>=53&&t<53+hold[s])pressed.Add(Key.Space);
    frameKeys=new KeyboardState(pressed.ToArray());
    j++;
 }
 void SurveyCabin(PG.CarController pg, int index,string title) {
   var root=pg.transform;
   var path=work+"datum/";
   Directory.CreateDirectory(path);
   using(var log=new StreamWriter(path+index.ToString("D2")+".tsv"))
   using(var bw=new BinaryWriter(File.Create(path+index.ToString("D2")+".dat"))){
    void Vector(Vector3 v){bw.Write(v.x);bw.Write(v.y);bw.Write(v.z);}
    void Basis(Transform t){
      var m=root.worldToLocalMatrix*t.localToWorldMatrix;
      for(int row=0;row<3;row++)for(int col=0;col<4;col++)bw.Write(m[row,col]);
    }
    var eye=root.InverseTransformPoint(view.transform.position);
    log.WriteLine($"{title}\t{eye:F5}\t{view.fieldOfView}");
    Basis(view.transform);
    foreach(var f in pg.GetComponentsInChildren<MeshFilter>(true)){
      if(!f.sharedMesh||!f.TryGetComponent<MeshRenderer>(out var r))continue;
      var mesh=f.sharedMesh;
      bool read=mesh.isReadable && r.enabled && f.gameObject.activeInHierarchy;
      var p=root.InverseTransformPoint(f.transform.position);
      var mn=string.Join(",",r.sharedMaterials.Select(t=>t?t.name:"None"));
      log.WriteLine($"{f.name}\t{mesh.name}\t{p:F5}\t{mn}\t{read}");
      Basis(f.transform);bw.Write(read?mesh.vertexCount:0);
      if(!read)continue;
      foreach(var x in mesh.vertices)Vector(x);
      bw.Write(mesh.subMeshCount);
      for(int j=0;j<mesh.subMeshCount;j++){var a=mesh.GetTriangles(j);bw.Write(a.Length);foreach(int k in a)bw.Write(k);}
    }
   }
 }
 void Angles(int i,Vector3 eye,Transform t){
    var pose=view.transform;var pos=pose.position;var rot=pose.rotation;var fov=view.fieldOfView;
    view.fieldOfView=65;
    void At(string label,float pitch,float yaw){
      pose.SetPositionAndRotation(t.TransformPoint(eye),t.rotation*Quaternion.Euler(pitch,yaw,0));
      Shot(label+i.ToString("D2"));
    }
    float side=eye.x>0?-1:1;
    view.fieldOfView=fov;
    Debug.Log($"R143 eye {i} pos={eye:F5} rot={Quaternion.Inverse(t.rotation)*rot:F5} fov={fov:F3}");
    At("Door",31,side*(-54));At("Core",23,side*32);
    At("Foot",54,side*(-24));At("Sill",45,side*(-72));
    At("Floor",44,side*51);At("Glass",2,side*(-52));At("Wing",4,side*58);
    if(run=="review"){pose.SetPositionAndRotation(pos,rot);view.fieldOfView=fov;return;}
    var driver=t.GetComponent<PG.CarController>();
    var rig=t.GetComponent<R08WheelRig>();
    Transform pivot=rig?rig.steering:driver.SteerWheel;
    if(i==0)pivot=t.GetComponentsInChildren<Transform>(true).FirstOrDefault(it=>it.name=="Fer_SteerWheel");
    if(!pivot)throw new Exception("wheel axis "+i);
    Debug.Log($"R14 axis {i} {pivot.name} scale={pivot.lossyScale:F4}");
    var center=pivot.position;
    var gaze=(center-pos).normalized;
    pose.SetPositionAndRotation(center-gaze*.568f,Quaternion.LookRotation(gaze,t.up));
    view.fieldOfView=42;
    Shot("Full"+i.ToString("D2"));
    var hand=center+Vector3.Scale(Vector3.one,pivot.right)*-.134f+pivot.up*.035f;
    pose.SetPositionAndRotation(hand-gaze*.395f,Quaternion.LookRotation(gaze,t.up));
    view.fieldOfView=34;Shot("Grip"+i.ToString("D2"));
    // Aim normal to the spindle, then use an orthographic lens to remove perspective.
    var previousSize=view.orthographicSize;
    var previousOrtho=view.orthographic;
    var previousNear=view.nearClipPlane;
    var previousFar=view.farClipPlane;
    var previousClear=view.clearFlags;
    var previousBackground=view.backgroundColor;
    view.orthographic=true;view.orthographicSize=.238f;
    view.nearClipPlane=.28f;view.farClipPlane=.572f;
    view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=new Color(.11f,.127f,.148f);
    pose.SetPositionAndRotation(pivot.position-pivot.forward*.462f,pivot.rotation);
    Shot("Axis"+i.ToString("D2"));
    view.orthographic=previousOrtho;view.orthographicSize=previousSize;
    view.nearClipPlane=previousNear;view.farClipPlane=previousFar;
    view.clearFlags=previousClear;view.backgroundColor=previousBackground;
    pose.SetPositionAndRotation(pos,rot);view.fieldOfView=fov;
 }

 // Same pose and simulation tick. Only the live texture switch changes.
 int Contrast(Camera camera,Material mat){
    var rt=RenderTexture.GetTemporary(640,360,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,1);
    var before=camera.targetTexture;var active=RenderTexture.active;
    var sample=new Texture2D(640,360,TextureFormat.RGB24,false);
    float keep=mat.GetFloat("_Live");
    Color32[] Image(){
       camera.Render(); RenderTexture.active=rt;sample.ReadPixels(new Rect(0,0,640,360),0,0);sample.Apply();return sample.GetPixels32();
    }
    var fleet=VRRacing.Desktop.R10Fleet.Instance;
    var capture=fleet.GetType().GetField("capturing",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
    capture.SetValue(fleet,true);
    try{
       camera.targetTexture=rt;
       var a=Image();
       mat.SetFloat("_Live",0);var b=Image();
       int change=0;
       for(int k=0;k<a.Length;k++)
         if(Math.Abs(a[k].r-b[k].r)+Math.Abs(a[k].g-b[k].g)+Math.Abs(a[k].b-b[k].b)>32)change++;
       return change;
    }finally{
       capture.SetValue(fleet,false);mat.SetFloat("_Live",keep);
       Destroy(sample);camera.targetTexture=before;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);
    }
 }
 Vector3[][] glassCenters=new Vector3[][]{
  new[]{new Vector3(-0.96000f,0.95900f,0.00000f),new Vector3(0.97400f,0.95900f,0.00000f),new Vector3(0.00000f,1.09500f,-0.11300f)},
  new[]{new Vector3(-0.95119f,1.03508f,0.29924f),new Vector3(0.95119f,1.03508f,0.29924f),new Vector3(-0.00003f,1.24999f,-0.05471f)},
  new[]{new Vector3(-0.95122f,1.03508f,0.29929f),new Vector3(0.95122f,1.03508f,0.29929f),new Vector3(-0.00005f,1.24999f,-0.05467f)},
  new[]{new Vector3(-0.95080f,1.02009f,0.58466f),new Vector3(0.95080f,1.02009f,0.58466f),new Vector3(0.00003f,1.30001f,0.07297f)},
  new[]{new Vector3(-0.97113f,0.89008f,0.59872f),new Vector3(0.97113f,0.89008f,0.59872f),new Vector3(0.00003f,1.04000f,0.15283f)},
  new[]{new Vector3(-0.97121f,0.89007f,0.59869f),new Vector3(0.97121f,0.89007f,0.59869f),new Vector3(-0.00005f,1.04000f,0.15279f)},
  new[]{new Vector3(-0.88150f,0.98511f,0.51051f),new Vector3(0.88150f,0.98511f,0.51051f),new Vector3(-0.00000f,1.36000f,0.09940f)},
  new[]{new Vector3(-0.94617f,0.98509f,0.51411f),new Vector3(0.94617f,0.98509f,0.51411f),new Vector3(-0.00001f,1.31000f,0.00924f)},
  new[]{new Vector3(-0.95106f,1.00007f,0.46729f),new Vector3(0.95106f,1.00007f,0.46729f),new Vector3(0.00010f,1.24999f,0.06510f)},
  new[]{new Vector3(-0.90120f,0.93509f,0.31191f),new Vector3(0.90120f,0.93509f,0.31191f),new Vector3(-0.00003f,1.15000f,0.03184f)},
  new[]{new Vector3(-0.97113f,0.89007f,0.59866f),new Vector3(0.97113f,0.89007f,0.59866f),new Vector3(0.00003f,1.04000f,0.15277f)},
  new[]{new Vector3(-0.93620f,0.97009f,0.31270f),new Vector3(0.93620f,0.97009f,0.31270f),new Vector3(-0.00003f,1.19000f,-0.05936f)},
  new[]{new Vector3(-0.90120f,0.93509f,0.31191f),new Vector3(0.90120f,0.93509f,0.31191f),new Vector3(-0.00003f,1.15000f,0.03184f)},
  new[]{new Vector3(0.00300f,1.20700f,0.18300f),new Vector3(-0.81100f,0.95000f,0.43600f),new Vector3(0.81100f,0.95000f,0.43600f)},
  new[]{new Vector3(0.00300f,1.20700f,0.18300f),new Vector3(-0.81100f,0.95000f,0.43600f),new Vector3(0.81100f,0.95000f,0.43600f)},
  new[]{new Vector3(0.00100f,1.17900f,0.25700f),new Vector3(-0.90400f,0.96500f,0.34400f),new Vector3(0.90400f,0.96500f,0.34400f)},
  new[]{new Vector3(0.00100f,1.17900f,0.25700f),new Vector3(-0.90400f,0.96500f,0.34400f),new Vector3(0.90400f,0.96500f,0.34400f)},
  new[]{new Vector3(-0.83600f,1.19000f,0.56200f),new Vector3(0.83600f,1.19000f,0.56200f)},
  new[]{new Vector3(-0.40200f,1.19600f,0.47300f),new Vector3(0.40200f,1.19600f,0.47300f)},
  new[]{new Vector3(-1.22100f,2.35300f,1.72300f),new Vector3(-1.20300f,2.12000f,1.69200f),new Vector3(1.22100f,2.35300f,1.72300f),new Vector3(1.20300f,2.12000f,1.69200f)}
 };
 System.Collections.IEnumerator ShowCars(){
    var sw=FindObjectOfType<PlayerVehicleSwitcher>();
    var viewer=FindObjectOfType<XrViewDirector>();
    mix=FindObjectOfType<VRRacing.Desktop.R09Soundscape>();
    var list=new SerializedObject(sw).FindProperty("carPrefabs");
    for(int a=1;a<=3;a++){var ai=GameObject.Find("AI Car "+a);if(ai)ai.SetActive(false);}
    csv.WriteLine("id,car,driverXYZ,wheelCount,distance,contacts,turn,rig,patch,timbre");
    for(int n=0;n<315;n++)yield return null;
    // Keep the repeated grid launches free of unrelated traffic in the close-up captures.
    foreach(var agent in FindObjectsOfType<PG.CarController>())if(agent!=sw.CurrentCar) agent.gameObject.SetActive(false);
    var p=go.transform.position;
    var orient=go.transform.rotation;
    int failures=0;
    if(run=="garage"){
        InputSystem.settings=Instantiate(InputSystem.settings);
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keys=InputSystem.AddDevice<Keyboard>();InputSystem.EnableDevice(keys);keys.MakeCurrent();
        gameObject.AddComponent<R10KeyFeed>().owner=this;
    }
    int[] roster={0,1,3,4,6,7,9,10,12,13,15,17};
    if(list.arraySize!=roster.Length){Stop("unexpected roster",true);yield break;}
    for(int slot=0;slot<list.arraySize;slot++){
        int i=roster[slot];
        if(i>0){
          var lastBody=sw.CurrentCar.GetComponent<Rigidbody>();
          lastBody.velocity=lastBody.angularVelocity=Vector3.zero;
          lastBody.position=p;lastBody.rotation=orient;
          sw.CurrentCar.transform.SetPositionAndRotation(p,orient);
          Physics.SyncTransforms();
          sw.SwitchToNext();yield return null;
        }
        var pg=sw.CurrentCar;
        var rig=pg.GetComponent<R08WheelRig>();
        var name=list.GetArrayElementAtIndex(slot).objectReferenceValue.name;
        var body=pg.GetComponent<Rigidbody>();body.position=p+Vector3.up*.25f;body.rotation=orient;body.velocity=body.angularVelocity=Vector3.zero;
        pg.transform.SetPositionAndRotation(body.position,orient);
        var contacts=pg.GetComponentsInChildren<WheelCollider>();
        var so=new SerializedObject(viewer);so.FindProperty("desktopCockpit").boolValue=true;so.ApplyModifiedPropertiesWithoutUndo();viewer.SendMessage("Apply");
        for(int k=0;k<45;k++)yield return null;
        view=viewer.ActiveCamera;var d0=body.position;
        var pos=pg.transform.InverseTransformPoint(view.transform.position);
        var cab=pg.GetComponentInChildren<VRRacing.Desktop.R11Cabins>(true);
        var oldCab=pg.GetComponentInChildren<VRRacing.Desktop.R11Heritage>(true);
        var stock=pg.GetComponentInChildren<VRRacing.Desktop.R10Cluster>(true);
        string id=cab?cab.name:oldCab?oldCab.name:stock?stock.name:"Missing";
        Debug.Log($"R11 installed {i} {name} {id}");
        if(id=="Missing"||(cab?1:0)+(oldCab?1:0)+(stock?1:0)!=1||i==0&&!stock)failures++;
        if(run!="layout"){
           var workshop=FindObjectOfType<VRRacing.Desktop.R12Coach>();
           bool ok=workshop && workshop.Index==i && workshop.Visible && workshop.Count==2;
           if(!ok)failures++;
           Debug.Log($"R12 actual {i} ok={ok} kit={(workshop?workshop.Index:-1)} count={(workshop?workshop.Count:0)}");
        }
        if(run=="layout")SurveyCabin(pg,i,name);
        Shot("Interior"+i.ToString("D2"));
        Angles(i,pos,pg.transform);
        var rear=FindObjectOfType<VRRacing.Desktop.R14Rear>();
        bool bench=i==1||i==3||i==6||i==7||i==9||i==12;
        Debug.Log($"R14 rear fit {i} visible={rear&&rear.Visible} removed={(rear?rear.Removed:0)}");
        if(!rear || !rear.Visible || (bench && rear.Removed<2000))failures++;
        if(run=="garage"){
           var live=FindObjectOfType<VRRacing.Desktop.R13Cockpit>();
           var rain=FindObjectOfType<VRRacing.Desktop.R11Weather>();
           var fleet=VRRacing.Desktop.R10Fleet.Instance;
           if(!live){Stop("missing R13",true);yield break;}
           int prior=fleet.MirrorFrames;
           float at=Time.realtimeSinceStartup;
           while(Time.realtimeSinceStartup-at<.105f)yield return null;
           Shot("Mirror"+i.ToString("D2"));
           float side=pos.x>.1f?1:-1;
           var savedAngle=view.transform.rotation;
           view.transform.rotation=pg.transform.rotation*Quaternion.Euler(5,side*(i>=17?59:42),0);
           Shot("Side"+i.ToString("D2"));
           view.transform.rotation=savedAngle;
           var liveMat=i==0?(Material)fleet.GetType().GetField("mirror",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(fleet):live.Rear;
           var pixels=new List<int>();
           float priorFov=view.fieldOfView;
           int kMirror=0;
           foreach(var m in glassCenters[i]){
             view.transform.LookAt(pg.transform.TransformPoint(m),pg.transform.up);
             view.fieldOfView=39;
             pixels.Add(Contrast(view,liveMat));
             if(kMirror++==(i==13||i==15?2:0))Shot("Close"+i.ToString("D2"));
           }
           view.fieldOfView=priorFov;view.transform.rotation=savedAngle;
           if(pixels.Any(x=>x<160)||(i!=0&&live.Removed==0))failures++;
           Debug.Log($"R13 optical {i} changed={string.Join("/",pixels)} parked={live.Removed}");
           int mirrors=i==0?3:live.Surfaces;
           int panes=i==0?1:live.FilmTriangles;
           bool rearOK=fleet.MirrorFrames>prior&&mirrors>=2&&panes>0;
           if(!rearOK)failures++;
           Debug.Log($"R13 glass {i} mirrors={mirrors} film={panes} update={rearOK} count={fleet.MirrorFrames}");
           rain.Toggle();
           for(int k=0;k<186;k++){
              if(k==105||k==149)queuedShot=(k==105?"Wet":"Wipe")+i.ToString("D2");

              yield return null;
           }
           if(Shader.GetGlobalVector("_R11Wet").x<.98f)failures++;
           rain.Toggle();
           for(int k=0;k<251;k++)yield return null;
        }
        if(run=="layout"||run=="review")continue;
        if(run=="garage"){
          var turnMouse=InputSystem.AddDevice<Mouse>();
          InputSystem.EnableDevice(turnMouse);
          var cam=view.GetComponent<DesktopCockpitCamera>();
          float sign=pos.x>0?-1:1;
          for(int frame=0;frame<43;frame++){
            if(!turnMouse.enabled)InputSystem.EnableDevice(turnMouse);
            turnMouse.MakeCurrent();
            var state=new MouseState{delta=frame<17?new Vector2(62*sign,-6.5f):Vector2.zero};
            state.buttons=2;InputState.Change(turnMouse,state);
            yield return null;
          }
          Vector3 fwd=pg.transform.InverseTransformDirection(view.transform.forward);
          float yaw=Mathf.Abs(Mathf.Atan2(fwd.x,fwd.z)*Mathf.Rad2Deg);
          float shift=Vector3.Distance(view.transform.position,cam.Target.position);
          Shot("LookBack"+i.ToString("D2"));
          InputState.Change(turnMouse,new MouseState());
          for(int frame=0;frame<27;frame++)yield return null;
          float drift=Vector3.Distance(view.transform.position,cam.Target.position);
          float angle=Quaternion.Angle(view.transform.rotation,cam.Target.rotation);
          if(yaw<130||angle>1||drift>.002f||shift<.08f)failures++;
          Debug.Log($"R14 look {i} yaw={yaw:F2} shift={shift:F3} return={angle:F3} distance={drift:F5}");
          InputSystem.RemoveDevice(turnMouse);
        }
        // Exercise the game's real right-button input via an editor-only mouse device.
        if(i==0&&run=="look"){
          InputSystem.settings=Instantiate(InputSystem.settings);
          InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
          InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
          var mouse=InputSystem.AddDevice<Mouse>();
          InputSystem.EnableDevice(mouse);mouse.MakeCurrent();
          var dc=view.GetComponent<DesktopCockpitCamera>();
          if(!dc||!dc.Target){Debug.LogError("R12 desktop camera not bound");failures++;}
          else{
             for(int k=0;k<24;k++){
                if(!mouse.enabled)InputSystem.EnableDevice(mouse);
                mouse.MakeCurrent();
                var state=new MouseState{delta=new Vector2(9,-7)};
                state.buttons=2;InputState.Change(mouse,state);
                if(k==12)Debug.Log("R12 feed "+Mouse.current.rightButton.isPressed+" / "+Mouse.current.delta.ReadValue()+" enabled="+dc.enabled+" target="+dc.Target.name+" cockpit="+viewer.DesktopCockpit);
                yield return null;
             }
             float offset=Quaternion.Angle(view.transform.rotation,dc.Target.rotation);
             Shot("Look"); InputState.Change(mouse,new MouseState());
             for(int k=0;k<25;k++)yield return null;
             float returned=Quaternion.Angle(view.transform.rotation,dc.Target.rotation);
             Debug.Log($"R12 mouse yaw/pitch distance={offset:F2} return={returned:F2}");
             if(offset<15||returned>1)failures++;
          }
          InputSystem.RemoveDevice(mouse);
          Shot("Back");
          Stop("LOOK done failures="+failures,failures>0);yield break;
        }
        so.Update();so.FindProperty("desktopCockpit").boolValue=false;so.ApplyModifiedPropertiesWithoutUndo();viewer.SendMessage("Apply");
        for(int k=0;k<12;k++)yield return null;
        view=viewer.ActiveCamera;
        if(FindObjectOfType<VRRacing.Desktop.R12Coach>().Visible)failures++;
        if(rear && rear.Visible)failures++;
        Shot("Model"+i.ToString("D2"));
        so.Update();so.FindProperty("desktopCockpit").boolValue=true;so.ApplyModifiedPropertiesWithoutUndo();viewer.SendMessage("Apply");
        view=viewer.ActiveCamera;
        float travel=0,steer=0;int hits=0;
        var linkage=FindObjectOfType<VRRacing.Desktop.R13Cockpit>();
        Vector4 mx=Vector4.zero;float distance=0f;
        int startGear=pg.CurrentGear;
        var moving=pg.GetComponentsInChildren<MeshRenderer>(true).Single(it=>it.name=="R12 steering").transform;
        var home=Quaternion.Inverse(pg.transform.rotation)*moving.rotation;
        var controls=pg.GetComponent<UvcpDriverAdapter>();
        var actualRouter=pg.GetComponent<DriverInputRouter>();
        if(!controls||!controls.enabled||!actualRouter)throw new Exception("missing keyboard driver "+i);
        actualRouter.Mode=DriverInputRouter.SourceMode.Keyboard;
        pg.CarControl=controls;
        checkWheel=moving;checkPivot=rig?rig.steering:pg.SteerWheel;
        if(i==0)checkPivot=pg.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Fer_SteerWheel");
        maxError=maxDegrees=maxOffset=0;ticks=0;
        float rotation=0;float inputPeak=0;float sourcePeak=0;
        var hiddenStart=rig?rig.originalSteering.localRotation:Quaternion.identity;

        for(int k=0;k<213;k++){
            var testKeys=new List<Key>{k<160?Key.W:Key.S};
            if(k>=84&&k<91)testKeys.Add(Key.D);
            if(k>=116&&k<123)testKeys.Add(Key.A);
            if(k>=173&&k<200)testKeys.Add(Key.Space);
            frameKeys=new KeyboardState(testKeys.ToArray());
            inputPeak=Mathf.Max(inputPeak,Mathf.Abs(controls.LastInput.Steer));
            if(rig)sourcePeak=Mathf.Max(sourcePeak,Quaternion.Angle(hiddenStart,rig.originalSteering.localRotation));
            mx=Vector4.Max(mx,new Vector4(linkage.Travel.x,linkage.Travel.y,linkage.Travel.z,Mathf.Abs(linkage.Travel.w)));
            distance=Mathf.Max(distance,linkage.Linkage.magnitude);
            if(k==145)queuedShot="Drive"+i.ToString("D2");
            if(k>=60 && k<204 && k%3==0){
              queuedShot="Turn"+(48*slot+(k-60)/3).ToString("D4");
            }
            rotation=Mathf.Max(rotation,Quaternion.Angle(home,Quaternion.Inverse(pg.transform.rotation)*moving.rotation));
            if(k==183){
               detailId=i;detailIndex=70*slot+k/3;detailTick=k;drivingBody=pg.transform;
            }
            yield return null;
            if(k>45)hits=Math.Max(hits,contacts.Count(w=>w.isGrounded));
            foreach(var w in contacts)steer=Mathf.Max(steer,Mathf.Abs(w.steerAngle));
        }
        so.Update();so.FindProperty("desktopCockpit").boolValue=true;so.ApplyModifiedPropertiesWithoutUndo();viewer.SendMessage("Apply");
        for(int k=0;k<6;k++)yield return null;
        view=viewer.ActiveCamera;
        frameKeys=new KeyboardState();
        Debug.Log($"R14 keys {i} peak={inputPeak:F3} source={sourcePeak:F2} control={(pg.SteerWheel?pg.SteerWheel.name:"none")} rig={(rig?rig.originalSteering.name:"none")}");
        Debug.Log($"R13 rig {i} range={startGear}/{pg.CurrentGear} changes={linkage.Changes} signal={mx:F3} distance={distance:F3}");
        HandBrake=false;BrakeReverse=0;
        var pivot=rig?rig.steering:pg.SteerWheel;
        if(i==0)pivot=pg.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Fer_SteerWheel");
        bool aligned=pivot && checkPivot==pivot && ticks>=210 && maxError<.0001f && maxDegrees<.15f && maxOffset<.00035f;
        Debug.Log($"R14 wheel travel {i} angle={rotation:F2} aligned={aligned}");
        Debug.Log($"R14 frame {i} samples={ticks} strain={maxError:F8} angular={maxDegrees:F5} offset_m={maxOffset:F7}");
        if(inputPeak<.2f||!aligned||rotation<5f)failures++;
        checkWheel=null;checkPivot=null;
        travel=Vector3.Distance(d0,body.position);
        var patch=pg.GetComponent<VRRacing.Desktop.R09Footprint>();
        csv.WriteLine($"{i},{name},{pos.x:F3}/{pos.y:F3}/{pos.z:F3},{contacts.Length},{travel:F3},{hits},{steer:F2},{(rig&&rig.enabled)},{(patch&&patch.enabled)},{mix.Timbre}");
        Debug.Log($"STUDY car {name} {travel:F2} contacts={hits} steer={steer:F2} mix={mix.Timbre}");
        if(VRRacing.Desktop.R10Fleet.Instance.Equipped!=(i==0))failures++;
        if(travel<1||steer<.05f||hits<2||!patch||!patch.enabled)failures++;
        if(linkage.Changes<1||mx.x<.45f||mx.y<.23f||mx.z<.4f||mx.w<.2f)failures++;
        Acceleration=Horizontal=0;
    }
    sw.SwitchToNext();yield return null;yield return null;
    if(!VRRacing.Desktop.R10Fleet.Instance.Equipped)failures++;
    Stop("garage done failures="+failures,failures>0);
 }
 int[] clipStage={0,1,2,3,4,5,5,6,6,6};
 int[] clipMetres={10,440,250,620,740,1830,3850,1900,3850,4170};
 int part, local;
 bool recording;
 FileStream stream;
 StreamWriter mixer;
 VRRacing.Desktop.R09Soundscape mix;
 VRRacing.Desktop.R09Detail detail;
 void InitFilm(){
    mix=FindObjectOfType<VRRacing.Desktop.R09Soundscape>();
    detail=FindObjectOfType<VRRacing.Desktop.R09Detail>();
    if(run=="before"||run=="survey"||run=="sea"||run=="right"||run=="left")return;
    Directory.CreateDirectory(work+run+"Film");
    mixer=new StreamWriter(work+run+"_mix.csv");mixer.AutoFlush=true;
    mixer.WriteLine("t,section,m,zone,cabin,timbre,speed,score0,score1,score2,bed,duck,events,meshes,parts,hidden,lods,shadowTrim,patches,playing,clip,offset");
    stream=new FileStream(work+run+".f32",FileMode.Create,FileAccess.Write);
    recording=AudioRenderer.Start();
    Debug.Log($"R09 recording {recording} {AudioSettings.outputSampleRate} {AudioSettings.speakerMode} listeners={FindObjectsOfType<AudioListener>().Count(x=>x.enabled)}");
 }
 void Film(int stage,int metres){
    if(mixer==null)return;
    var fleet=VRRacing.Desktop.R10Fleet.Instance;
    if(j%400==0)Debug.Log($"R10 route {run} t={Time.time:F1} stage={stage} metres={metres} reflection={fleet.ActiveProbe} cockpit={mix.Cabin} mirror={fleet.MirrorFrames}");
    bool take=part<clipStage.Length && (local>0||stage==clipStage[part]&&metres>=clipMetres[part]);
    if(recording){
       int count=AudioRenderer.GetSampleCountForCaptureFrame();
       if(count>0){
         using(var block=new Unity.Collections.NativeArray<float>(count*2,Unity.Collections.Allocator.Temp)){
            bool ok=AudioRenderer.Render(block);
            if(j==1)Debug.Log($"R09 recording samples={count} OK={ok}");
            if(take){
              var data=new byte[block.Length*4];Buffer.BlockCopy(block.ToArray(),0,data,0,data.Length);stream.Write(data,0,data.Length);
            }
         }
       }
    }
    if(j%4==0||take)mixer.WriteLine($"{Time.time:F2},{stage},{metres},{mix.Zone},{mix.Cabin},{mix.Timbre},{mix.Speed:F3},{mix.Score[0].volume:F4},{mix.Score[1].volume:F4},{mix.Score[2].volume:F4},{mix.Beds[(int)mix.Zone].volume:F4},{mix.Duck:F3},{mix.Events},{detail.VisualMeshes},{detail.Registrations},{detail.Hidden},{detail.LodGroups},{detail.ShadowSavings},{detail.Footprints},{mix.Score.Count(a=>a.isPlaying)},{(take?part:-1)},{local}");
    if(take){
       Shot("../"+run+"Film/"+(part*120+local).ToString("D4"));
       if(++local==120){Debug.Log("R09 clip "+part+" complete");local=0;part++;}
    }
 }

 System.Collections.IEnumerator Studio(){
    var viewer=FindObjectOfType<XrViewDirector>();
    var props=new SerializedObject(viewer);
    void Set(bool cockpit){
        props.Update();props.FindProperty("desktopCockpit").boolValue=cockpit;
        props.ApplyModifiedPropertiesWithoutUndo();viewer.SendMessage("Apply");view=viewer.ActiveCamera;
    }
    Set(true);
    for(int i=0;i<28;i++)yield return null;
    Shot("Cabin");
    for(int i=0;i<46;i++)yield return null;
    Shot("Near");
    Set(false);
    for(int i=0;i<385;i++)yield return null;
    Set(true);
    for(int i=0;i<7;i++)yield return null;
    Shot("Settled");
    var kit=VRRacing.Desktop.R10Fleet.Instance;
    if(kit&&kit.RearTexture){
       var dst=(RenderTexture)kit.RearTexture;var prev=RenderTexture.active;RenderTexture.active=dst;
       var tex=new Texture2D(dst.width,dst.height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,dst.width,dst.height),0,0);
       tex.Apply();File.WriteAllBytes(work+run+"/Feed.jpg",tex.EncodeToJPG(94));Destroy(tex);RenderTexture.active=prev;
       Debug.Log("R10 feed count="+kit.MirrorFrames);
    }
    var a=view.transform;
    a.position=go.transform.TransformPoint(new Vector3(-.38f,1.069f,-.534f));a.LookAt(go.transform.TransformPoint(new Vector3(0,1.096f,-.113f)));
    float original=view.fieldOfView;view.fieldOfView=33;Shot("Inspect");view.fieldOfView=original;
    Set(false);for(int i=0;i<3;i++)yield return null;
    var v=view.transform;var t=go.transform;
    void Take(string name,Vector3 point,Vector3 aim,float fov){
        v.position=t.TransformPoint(point);v.LookAt(t.TransformPoint(aim));view.fieldOfView=fov;Shot(name);
    }
    Take("Front",new Vector3(-3.42f,1.30f,4.53f),new Vector3(0,.59f,0),38);
    Take("Rear",new Vector3(-3.48f,1.25f,-4.32f),new Vector3(0,.57f,0),38);
    Take("Rim",new Vector3(-2.11f,.51f,1.89f),new Vector3(-.94f,.387f,1.35f),41);
    Take("Light",new Vector3(-1.84f,.97f,-3.03f),new Vector3(-.606f,.834f,-2.10f),27);
    Take("Head",new Vector3(-1.56f,.86f,3.23f),new Vector3(-.60f,.603f,1.90f),31);
    Take("Side",new Vector3(-6.71f,.84f,-.2f),new Vector3(0,.60f,0),27);
    Take("Mirror",new Vector3(-.38f,1.069f,-.534f),new Vector3(0,1.096f,-.113f),33);
    Take("Arch",new Vector3(-2.20f,.62f,1.015f),new Vector3(-.922f,.602f,1.358f),26);
    Take("Right",new Vector3(2.46f,.592f,2.49f),new Vector3(.936f,.572f,1.391f),31);
    Take("Nose",new Vector3(-1.95f,.81f,3.51f),new Vector3(-.374f,.50f,1.64f),36);
    Take("High",new Vector3(-1.38f,1.988f,3.956f),new Vector3(0,.642f,1.404f),36);
    Take("Tail",new Vector3(-2.44f,.788f,-1.92f),new Vector3(-.88f,.486f,-1.31f),34);
    Take("Glass",new Vector3(-.944f,.902f,2.742f),new Vector3(-.609f,.595f,2.041f),33);
    Take("Flank",new Vector3(-2.854f,1.125f,-2.062f),new Vector3(-.723f,.653f,.333f),34);
    if(run=="studio10"){
       var items=go.GetComponentsInChildren<MeshRenderer>(true);
       var hides=new List<MeshRenderer>();
       foreach(var item in items){
          if(item.name!="R10_Enamel"&&item.enabled&&!item.forceRenderingOff){item.forceRenderingOff=true;hides.Add(item);}
       }
       Take("Body",new Vector3(-2.11f,.51f,1.89f),new Vector3(-.94f,.387f,1.35f),41);
       Take("BodyArch",new Vector3(-2.20f,.62f,1.015f),new Vector3(-.922f,.602f,1.358f),26);
       foreach(var item in hides)item.forceRenderingOff=false;
    }
    if(run=="studioOrbit"){
       if(!kit||!kit.Equipped){Stop("812 unavailable",true);yield break;}
       foreach(var other in FindObjectsOfType<PG.CarController>()){
          if(other!=car)foreach(var r in other.GetComponentsInChildren<Renderer>())r.enabled=false;
       }
       for(int n=0;n<360;n++){
          float t0=n%120/119f;
          float e=t0*t0*(3-2*t0);
          Vector3 at,aim;float fov;
          if(n<120){
             float ang=Mathf.Lerp(.48f,2.29f,e);
             aim=new Vector3(-.868f,.48f,1.374f);
             at=aim+new Vector3(-1.49f*Mathf.Sin(ang),.265f+.126f*Mathf.Cos(ang),1.49f*Mathf.Cos(ang));fov=38;
          }else if(n<240){
             float ang=Mathf.Lerp(.28f,1.41f,e);
             aim=new Vector3(-.44f,.577f,1.74f);
             at=aim+new Vector3(-2.44f*Mathf.Sin(ang),.62f-.37f*e,2.44f*Mathf.Cos(ang));fov=34;
          }else{
             float ang=Mathf.Lerp(.68f,2.73f,e);
             aim=new Vector3(0,.586f,0);
             at=new Vector3(-6.45f*Mathf.Sin(ang),1.12f+.75f*e,6.45f*Mathf.Cos(ang));fov=30;
          }
          Take(n.ToString("D4"),at,aim,fov);
          if(n%4==3)yield return null;
       }
       Set(true);yield return null;
       for(int n=0;n<3;n++){
         int mode=(kit.Mode+n+1)%3;
         var field=typeof(VRRacing.Desktop.R10Fleet).GetProperty("Mode");
         var old=kit.Mode;field.SetValue(kit,mode);
         var limitTime=Time.realtimeSinceStartup+.17f;
         while(Time.realtimeSinceStartup<limitTime)yield return null;
         Shot("Mirror"+mode);yield return null;
         Debug.Log($"R10 tier {mode} rear={kit.RearTexture.width} count={kit.MirrorFrames}");
         field.SetValue(kit,old);
         if(kit.RearTexture.width!=new[]{320,576,864}[mode]){Stop("quality tier failed",true);yield break;}
       }
    }
    var rain=FindObjectOfType<VRRacing.Desktop.R11Weather>();
    Set(true);yield return null;
    if(!rain){Stop("Weather missing",true);yield break;}
    foreach(var other in FindObjectsOfType<PG.CarController>()){
      if(other!=car)foreach(var r in other.GetComponentsInChildren<Renderer>())r.enabled=false;
    }
    rain.Toggle();
    for(int n=0;n<255;n++){
      if(n==138||n==163||n==198)queuedShot="Rain"+n;
      if(n==215)Set(false);
      if(n==246)queuedShot="RoadRain";
      yield return null;
    }
    var state=Shader.GetGlobalVector("_R11Wet");
    if(state.x<.99f||state.y<.99f){Stop("Rain never reached its target "+state,true);yield break;}
    rain.Toggle();for(int n=0;n<262;n++)yield return null;
    if(Shader.GetGlobalVector("_R11Wet").sqrMagnitude>.00001f){Stop("Rain failed to clear",true);yield break;}
    Debug.Log("R11 weather test OK "+state);
    Stop("STUDIO done");
 }


 static readonly int[] envStage={0,0,0,0,1,1,1,2,2,3,4,5,5,6,6,6,6};
 static readonly int[] envDist={10,282,590,967,340,1700,3930,365,1575,770,750,1560,3830,1340,2670,3650,4220};
 int envIndex;
 void SampleEnvironment(int stage,int m){
    if(envIndex>=envDist.Length||stage!=envStage[envIndex]||m<envDist[envIndex]||j<20)return;
    var o=new GameObject("Reflection survey");
    var c=o.AddComponent<Camera>();c.CopyFrom(view);c.enabled=false;c.stereoTargetEye=StereoTargetEyeMask.None;
    c.transform.position=go.transform.TransformPoint(new Vector3(0,1.35f,.1f));
    c.farClipPlane=stage==6?6500:2200;c.nearClipPlane=.22f;
    c.fieldOfView=94;c.aspect=1;c.allowMSAA=false;c.allowHDR=false;
    var rt=RenderTexture.GetTemporary(160,160,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
    var tex=new Texture2D(160,160,TextureFormat.RGBA32,false,false);
    var list=FindObjectsOfType<PG.CarController>().SelectMany(c=>c.GetComponentsInChildren<Renderer>(true)).Distinct().Where(r=>!r.forceRenderingOff).ToArray();
    foreach(var r in list)r.forceRenderingOff=true;
    var active=RenderTexture.active;
    var ns=new[]{Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
    Directory.CreateDirectory(work+"env");
    using(var w=new BinaryWriter(File.Create(work+"env/"+envIndex.ToString("D2")+".raw"))){
        var p=go.transform.position;
        w.Write(p.x);w.Write(p.y);w.Write(p.z);
        c.targetTexture=rt;
        for(int k=0;k<6;k++){
          c.transform.rotation=Quaternion.LookRotation(ns[k],k==2?Vector3.back:k==3?Vector3.forward:Vector3.up);
          c.Render();RenderTexture.active=rt;
          tex.ReadPixels(new Rect(0,0,160,160),0,0);tex.Apply();
          w.Write(tex.GetRawTextureData());
          File.WriteAllBytes(work+"env/"+envIndex.ToString("D2")+"_"+k+".jpg",tex.EncodeToJPG(94));
        }
    }
    foreach(var r in list)r.forceRenderingOff=false;
    c.targetTexture=null;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);Destroy(tex);Destroy(o);
    Debug.Log("R10 probe "+envIndex+" "+stage+" "+m);envIndex++;
 }


 VRRacing.Desktop.R11Companion escort;
 Renderer[] extra,mainRender;
 StreamWriter reef;
 int countWater;
 int PixelDelta(Renderer[] list,Texture2D frame,RenderTexture tmp){
     var src=frame.GetPixels32();
     bool[] old=list.Select(r=>r.forceRenderingOff).ToArray();
     foreach(var r in list)r.forceRenderingOff=true;
     view.Render();RenderTexture.active=tmp;
     frame.ReadPixels(new Rect(0,0,tmp.width,tmp.height),0,0);frame.Apply();
     for(int k=0;k<list.Length;k++)list[k].forceRenderingOff=old[k];
     var pixels=frame.GetPixels32();int changed=0;
     for(int i=0;i<src.Length;i++){
       if(Mathf.Abs(src[i].r-pixels[i].r)+Mathf.Abs(src[i].g-pixels[i].g)+Mathf.Abs(src[i].b-pixels[i].b)>15)changed++;
     }
     frame.SetPixels32(src);frame.Apply();return changed;
 }
 void SurveyWater(int stage,int metres){
   if(stage!=5||metres<470||j%8!=0)return;
   if(!escort)escort=FindObjectOfType<VRRacing.Desktop.R11Companion>();
   if(!escort||!escort.Companion||!escort.Primary)return;
   if(reef==null){
      Directory.CreateDirectory(work+run+"Water");
      reef=new StreamWriter(work+run+"_water.csv");reef.AutoFlush=true;
      reef.WriteLine("time,m,lane,active,escort_pixels,main_pixels,calls,car_x,car_y,car_z,animal_x,animal_y,animal_z,qx,qy,qz,qw");
      extra=escort.Companion.GetComponentsInChildren<Renderer>(true);mainRender=escort.Primary.GetComponentsInChildren<Renderer>(true);
      Debug.Log("R11 water render groups="+extra.Length+" "+string.Join(",",extra.Select(x=>x.sharedMaterial?x.sharedMaterial.name:"-")));
   }
   int live=FindObjectsOfType<VRRacing.OceanTunnel.OceanCreaturePatrol>(true).Count(x=>x.gameObject.activeInHierarchy&&x.name.StartsWith("Hero_MoonHarvest_Leviathan_"));
   var tmp=RenderTexture.GetTemporary(640,360,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,1);
   var prev=view.targetTexture;var active=RenderTexture.active;
   view.targetTexture=tmp;view.Render();RenderTexture.active=tmp;
   var tex=new Texture2D(tmp.width,tmp.height,TextureFormat.RGB24,false);
   tex.ReadPixels(new Rect(0,0,tmp.width,tmp.height),0,0);tex.Apply();
   File.WriteAllBytes(work+run+"Water/"+metres.ToString("D4")+".jpg",tex.EncodeToJPG(92));
   int epx=PixelDelta(extra,tex,tmp);
   tex.ReadPixels(new Rect(0,0,tmp.width,tmp.height),0,0);tex.Apply();
   view.Render();RenderTexture.active=tmp;tex.ReadPixels(new Rect(0,0,tmp.width,tmp.height),0,0);tex.Apply();
   int mpx=metres>=3000?PixelDelta(mainRender,tex,tmp):0;
   var p=go.transform.position;var q=escort.Companion.transform.position;var r0=escort.Companion.transform.rotation;
   reef.WriteLine($"{Time.time:F2},{metres},{escort.Channel:F2},{live},{epx},{mpx},{escort.Calls},{p.x:F2},{p.y:F2},{p.z:F2},{q.x:F2},{q.y:F2},{q.z:F2},{r0.x:F5},{r0.y:F5},{r0.z:F5},{r0.w:F5}");
   if(countWater++%12==0)Debug.Log($"R11 ocean m={metres} live={live} escortPx={epx} primaryPx={mpx} calls={escort.Calls}");
   Destroy(tex);view.targetTexture=prev;RenderTexture.active=active;RenderTexture.ReleaseTemporary(tmp);
 }

 void InitRoad(){
    foreach(var row in File.ReadLines(work+(run=="left"?"routeL.csv":"routeR.csv"))){
     var f=row.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
     int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
     stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
    }
    csv.WriteLine("time,section,metres,x,y,z,offLine,dy,kmh,steer,throttle,brake,contacts,bridge,ocean,night,chimes");
    var viewer=FindObjectOfType<XrViewDirector>();
    view=viewer?viewer.ActiveCamera:Camera.main;
    if(viewer){
        var so=new SerializedObject(viewer);
        var v=so.FindProperty("desktopCockpit");if(v!=null){v.boolValue=run=="left"||run=="sea"||run=="right";so.ApplyModifiedPropertiesWithoutUndo();viewer.SendMessage("Apply");}
        view=viewer.ActiveCamera;
    }
    index=run=="sea"?begins[4]+280:4;
    if(run=="sea"){
      var a=Quaternion.LookRotation(line[index+2]-line[index]);var m=line[index]+Vector3.up*.08f;
      rb.position=m;rb.rotation=a;rb.velocity=a*Vector3.forward*42;go.transform.SetPositionAndRotation(m,a);
    }
    var res=work+"jump.csv";
    if(File.Exists(res)){
      var a=File.ReadAllText(res).Trim().Split(',').Select(int.Parse).ToArray();
      index=begins[a[0]]+a[1]/2;
      var q=Quaternion.LookRotation(line[index+2]-line[index]);var p=line[index]+Vector3.up*.55f;
      rb.position=p;rb.rotation=q;rb.velocity=rb.angularVelocity=Vector3.zero;go.transform.SetPositionAndRotation(p,q);
      Debug.Log("STUDY RESTART "+index);
    }
    bestT=Time.time;best=index;car.CarControl=this;
    Directory.CreateDirectory(work+"live");
 }
 void Shot(string name){
    if(!view)return;
    var rt=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,2);
    var prev=view.targetTexture;var active=RenderTexture.active;
    view.targetTexture=rt;view.Render();
    RenderTexture.active=rt;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
    tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
    File.WriteAllBytes(work+run+"/"+name+".jpg",tex.EncodeToJPG(94));Destroy(tex);
    view.targetTexture=prev;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);
 }
 int step;
 int[] seg={0,0,1,1,2,3,4,5,5,5,5,5,5,5,5,5,5,5,5,5,5,6,6,6,6};
 int[] dist={12,290,538,1250,302,781,900,1080,1420,1560,1820,2320,2834,3180,3320,3450,3580,3990,4100,4240,4430,2050,2840,3710,4370};
 Texture2D sample;
 RenderTexture bench;
 StreamWriter report;
 void InitBench(){
    bench=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);bench.antiAliasing=4;bench.Create();
    sample=new Texture2D(1,1,TextureFormat.RGB24,false);
    report=new StreamWriter(work+run+"_timing.csv"); report.AutoFlush=true;
    report.WriteLine("station,stage,metres,sample,wall_ms");
 }
 void Capture(int stage,int m){
    if(step>=seg.Length||j<16||stage!=seg[step]||m<dist[step])return;
    var viewer=FindObjectOfType<XrViewDirector>(); view=viewer.ActiveCamera;
    var prev=view.targetTexture;var active=RenderTexture.active;
    view.targetTexture=bench;
    for(int k=-6;k<18;k++){
       var sw=System.Diagnostics.Stopwatch.StartNew();
       view.Render();RenderTexture.active=bench;
       sample.ReadPixels(new Rect(800,450,1,1),0,0,false);
       sw.Stop();
       if(k>=0)report.WriteLine($"{step},{stage},{m},{k},{sw.Elapsed.TotalMilliseconds:F5}");
    }
    view.targetTexture=prev;RenderTexture.active=active;
    Shot(step.ToString("D2"));
    var untouched=view.transform.rotation;
    view.transform.rotation=untouched*Quaternion.Euler(19,24,0);
    Shot("Dash"+step.ToString("D2"));
    view.transform.rotation=untouched;
    Debug.Log($"R144 snap {step} at={go.transform.position:F1} env={Shader.GetGlobalVector("_R09Environment"):F3} sky={Shader.GetGlobalVector("_R144Sky"):F3} bounce={Shader.GetGlobalVector("_R144Bounce"):F3}");
    Debug.Log($"R09 measure {step} stage={stage} m={m} car={car.name} cam={view.name}");
    step++;
 }
 int picture;
 void WatchPair(int stage,int m){
    if(stage!=5||!escort||!escort.InWater||!escort.Companion||!escort.Primary||m<620||j%8!=0)return;
    var saved=view.transform.rotation;
    bool big=-go.transform.position.x>7650;
    var creature=big?escort.Primary.transform:escort.Companion.transform;
    Vector3 center=creature.position-creature.forward*(big?61:44);
    var pt=go.transform.InverseTransformPoint(center);
    var snapped=Quaternion.LookRotation(center-view.transform.position,go.transform.up);
    float yaw=Mathf.Atan2(pt.x,pt.z)*Mathf.Rad2Deg;
    float pitch=Mathf.Atan2(pt.y,Mathf.Sqrt(pt.z*pt.z+pt.x*pt.x))*Mathf.Rad2Deg;
    string stamp=m.ToString("D4");
    if(j%24==0||m>=3130&&m<=3670||m>=3810&&m<4570){
       Shot("Ahead"+stamp);
       view.transform.rotation=saved*Quaternion.Euler(-Mathf.Clamp(pitch+4,2,53),Mathf.Clamp(yaw,-53,53),0);
       Shot("Look"+stamp);
       view.transform.rotation=saved;
    }
    var w=escort.Wake;var shade=Shader.GetGlobalVector("_R144Sky");
    var pop=escort.Primary.transform;var ac=escort.Companion.transform;
    Debug.Log($"R145 watch {Time.time:F3},{m},{go.transform.position.x:F2},{ac.position.x:F2},{ac.position.y:F2},{ac.position.z:F2},{pop.position.x:F2},{pop.position.y:F2},{pop.position.z:F2},{ac.localScale.x:F1},{pop.localScale.x:F1},{escort.NearA:F3},{escort.NearB:F3},{w.w:F3},{shade.z:F3},{yaw:F2},{pitch:F2},{pt.magnitude:F2}");
 }

 int filmN;
 StreamWriter passageTrace;
 float Pulse(float low,float high,float p) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(low,high,p));
 void RecordOcean(int stage,int m){
    if(run!="left"||stage!=5||!escort||!escort.InWater||!view)return;
    float x=-go.transform.position.x;
    if(x<5170||x>8665)return;
    if(passageTrace==null){
       passageTrace=new StreamWriter(work+"film.csv"){AutoFlush=true};
       passageTrace.WriteLine("frame,time,m,x,yaw,pitch,rpm,duck,escort,hero,shade,cyan");
    }
    // QA replay only. Script gentle head motion at the current driver's eye.
    // The production vehicle has no automatic camera behaviour here.
    float up=7*(Pulse(5170,5280,x)-Pulse(5620,5710,x));
    float h=Pulse(6850,7100,x)-Pulse(7415,7560,x);
    up+=h*36;
    float look=h*(-18+46*Pulse(7260,7430,x));
    float hero=Pulse(8015,8220,x)-Pulse(8525,8660,x);
    up+=hero*37;
    look+=hero*(-5-36*Pulse(8170,8330,x)+22*Pulse(8425,8560,x));
    var rot=view.transform.rotation;
    try{
       view.transform.rotation=rot*Quaternion.Euler(-up,look,0);
       Shot("Pass"+filmN.ToString("D4"));
    }finally{view.transform.rotation=rot;}
    passageTrace.WriteLine(FormattableString.Invariant($"{filmN},{Time.time:F3},{m},{x:F2},{look:F2},{up:F2},{car.EngineRPM:F1},{(mix?mix.Duck:0):F3},{escort.NearA:F3},{escort.NearB:F3},{escort.Wake.w:F3},{escort.Scatter.z:F3}"));
    filmN++;
 }

 void RoadFrame(){
    car.CarControl=this;
    var p=rb.position;
    if(index<begins[1]&&p.y>420)index=begins[1]+6;
    if(index>begins[5]&&index<begins[6]&&p.x < -8730)index=begins[6]+44;
    int at=index;float cost=999999;
    for(int i=Mathf.Max(0,index-7);i<Mathf.Min(line.Count,index+30);i++){
      float q=(line[i]-p).sqrMagnitude;
      if(q<cost){cost=q;at=i;}
    }
    index=at;
    float v=rb.velocity.magnitude;
    var forward=(line[Mathf.Min(index+2,line.Count-1)]-line[Mathf.Max(index-1,0)]).normalized;
    float across=Vector3.Dot(p-line[index],Vector3.Cross(Vector3.up,forward).normalized);
    float dy=p.y-line[index].y;
    int stage=stages[index];int m=(index-begins[stage])*2; if(stage==4 && m>150 && !SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded)System.Threading.Thread.Sleep(12);
    if(index>best){best=index;bestT=Time.time;}
    var look=go.transform.InverseTransformPoint(line[Mathf.Min(index+Mathf.RoundToInt(Mathf.Clamp(v*.31f+3.2f,4,22)/2),line.Count-1)]);
    float angle=Mathf.Atan2(look.x,look.z);
    float desired=limit[index];
    if(stage==6&&m>4200)desired=Mathf.Min(desired,Mathf.Sqrt(Mathf.Max(0,4455-m)*8));
    Horizontal=Mathf.Clamp(angle*(stage==0?1.88f:1.4f),-1,1);
    Acceleration=Mathf.Clamp01((desired-v)*.35f+.19f);BrakeReverse=Mathf.Clamp01((v-desired-.2f)*.23f);
    if(j<18)Acceleration=BrakeReverse=Horizontal=0;
    bool change=prevStage!=stage;
    if(change||j%800==0)Debug.Log($"STUDY ROAD {stagesText[stage]} m={m} pos={p:F1} offset={across:F2} speed={v*3.6f:F1} floor={dy:F2} contacts={wheels.Count(w=>w.isGrounded)} steer={Horizontal:F2} night={(pass&&pass.Inside)}");
    if(change||j%4==0)csv.WriteLine($"{Time.time:F3},{stage},{m},{p.x:F2},{p.y:F2},{p.z:F2},{across:F3},{dy:F3},{v*3.6f:F1},{Horizontal:F3},{Acceleration:F3},{BrakeReverse:F3},{wheels.Count(w=>w.isGrounded)},{SceneManager.GetSceneByName("Bridge_Standalone").isLoaded},{SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded},{(pass&&pass.Inside)},{(pass?pass.Chimes:0)}");
    SurveyWater(stage,m);
    WatchPair(stage,m); RecordOcean(stage,m);

    if(run=="survey")SampleEnvironment(stage,m);else {Capture(stage,m);if(run!="before")Film(stage,m);}
    prevStage=stage;
    if(run=="sea"&&stage==6)Stop("SEA DONE");
    if(stage==6&&m>4430){Shot("End");Stop("FINISH m="+m+" chimes="+(pass?pass.Chimes:0));}
    if(!done&&(Time.time-bestT>9||Mathf.Abs(dy)>12||Mathf.Abs(across)>40)){
      Shot("Halt_"+stagesText[stage]+"_"+m);
      Stop($"BLOCK {stagesText[stage]} m={m} pos={p:F2} offset={across:F1} floor={dy:F1} speed={v*3.6f:F1}",true);
    }
    j++;
 }
}
[DefaultExecutionOrder(-16000)]public class R10KeyFeed:MonoBehaviour{public R10Probe owner;void Update(){owner.SampleKey();}}
#endif
