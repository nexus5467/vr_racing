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
public class R08Probe:MonoBehaviour,PG.ICarControl {
 const string work="R08_QA/";
 string run;Camera view;GameObject go;Rigidbody rb;PG.CarController car;ArcadeDriftController drift;Keyboard keys;
 DriverInputRouter router;UvcpDriverAdapter input;WheelCollider[] wheels;StreamWriter csv;
 float start;int j;
 bool drive;bool done;int index;Vector3 origin;
 const int round=233;
 static readonly int[] speeds={14,24,50,80,110,70,60,64,55,60,62,48,80,60};
 static readonly int[] hold={32,38,38,60,66,99,7,0,102,78,6,5,64,8};
 static readonly int[] side={1,1,-1,1,1,-1,1,1,1,1,1,-1,1,1};
 public float Acceleration{get;private set;}
 public float BrakeReverse{get;private set;}
 public float Horizontal{get;private set;}
 public bool HandBrake=>false;
 public float Pitch=>0;
 public bool Boost=>false;
 List<Vector3> line=new List<Vector3>();List<float> limit=new List<float>();List<int> stages=new List<int>();
 string[] stagesText={"City","Spiral","Stone","Exit","Bridge","Ocean","R08"};
 int[] begins=new int[7]; int prevStage=-1,best;float bestT;
 R08Passage pass;
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
 static void Init(){
    string key=SessionState.GetString("R08study","");
    if(key.Length==0)return;
    SessionState.EraseString("R08study");
    var o=new GameObject("NEW_R08_Probe");
    var probe=o.AddComponent<R08Probe>();probe.run=key;
 }
 void Start(){
    try{
     CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
     start=Time.realtimeSinceStartup;
     go=GameObject.Find("Player Car");
     car=go.GetComponent<PG.CarController>();rb=go.GetComponent<Rigidbody>();drift=go.GetComponent<ArcadeDriftController>();
     router=go.GetComponent<DriverInputRouter>();input=go.GetComponent<UvcpDriverAdapter>();
     wheels=go.GetComponentsInChildren<WheelCollider>();
     drive=run=="drive";Time.captureDeltaTime=drive?1f/20:1f/60;QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
     string tag=run;
     csv=new StreamWriter(work+tag+".csv");csv.AutoFlush=true;
     Debug.Log("STUDY started "+tag+" drive="+drive+" fpsStep="+Time.captureDeltaTime+" fixed="+Time.fixedDeltaTime+" controller="+car.GetType().Name+" drift="+(drift&&drift.enabled)+" adapter="+(input&&input.enabled)+" router="+(bool)router+" wheels="+wheels.Length);
     if(run=="garage"){StartCoroutine(ShowCars());return;}
     if(drive){
       pass=FindObjectOfType<R08Passage>();
       InitRoad();
     }else{
       if(!drift||!input||!router)throw new Exception("missing player components");
       router.Mode=DriverInputRouter.SourceMode.Keyboard;
       InputSystem.settings=Instantiate(InputSystem.settings);InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;keys=InputSystem.AddDevice<Keyboard>();InputSystem.EnableDevice(keys);keys.MakeCurrent();gameObject.AddComponent<R08KeyFeed>().owner=this;
       var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);
       origin=new Vector3(2900,5,3100);ground.transform.position=origin-Vector3.up*.5f;ground.transform.localScale=new Vector3(500,1,500);
       csv.WriteLine("test,t,requested,handbrake,steer,throttle,speed,slip,yawDeg,headingDeg,courseDeg,drifting,rears,wheels,gear");
     }
    }catch(Exception e){Fail(e);}
 }
 void Stop(string msg,bool fail=false){
    if(done)return;done=true;Debug.Log("STUDY "+msg+" seconds="+(Time.realtimeSinceStartup-start).ToString("F1"));csv?.Dispose();
    if(keys!=null)InputSystem.RemoveDevice(keys);
    Time.captureDeltaTime=0;
    EditorApplication.Exit(fail?3:0);
 }
 void Fail(Exception e){Debug.LogException(e);Stop("failed",true);}
 void Update(){
    if(done)return;
    if(Time.realtimeSinceStartup-start>900){Stop("timeout",true);return;}
    try{if(!drive&&run!="garage")KeyboardFrame();}catch(Exception e){Fail(e);}
 }
 KeyboardState frameKeys; public void SampleKey(){if(keys==null)return;if(!keys.enabled)InputSystem.EnableDevice(keys);keys.MakeCurrent();InputState.Change(keys,frameKeys);if(j==72)Debug.Log("STUDY key check "+keys.wKey.isPressed+" "+Keyboard.current.spaceKey.isPressed+" active="+keys.enabled+" router="+router.Mode+" adapter="+input.enabled);}
 void LateUpdate(){if(drive&&!done)try{RoadFrame();}catch(Exception e){Fail(e);}}
 void KeyboardFrame(){
    if(Time.time<3)return;
    int s=j/round;int t=j%round;
    if(s>=speeds.Length){Stop("KEYDONE");return;}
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
    if(t>=53&&t<175&&s!=9&&!(s==12&&t>=68))pressed.Add(Key.W);if(s==12&&t>=68&&t<119)pressed.Add(Key.S);
    if(s!=11&&!(s==13&&t>=61)&&t>=(s==10?61:53)&&t<53+Mathf.Max(35,s==7?69:hold[s]))pressed.Add((s==8&&t>=98?-side[s]:side[s])>0?Key.D:Key.A);
    if(t>=53&&t<53+hold[s])pressed.Add(Key.Space);
    frameKeys=new KeyboardState(pressed.ToArray());
    j++;
 }
 System.Collections.IEnumerator ShowCars(){
    var sw=FindObjectOfType<PlayerVehicleSwitcher>();
    var viewer=FindObjectOfType<XrViewDirector>();view=viewer.ActiveCamera;
    if(viewer){var so=new SerializedObject(viewer);so.FindProperty("desktopCockpit").boolValue=true;so.ApplyModifiedPropertiesWithoutUndo();view=viewer.ActiveCamera;}
    csv.WriteLine("car,driverXYZ,wheelCount,distance,contacts,turn,rig");
    for(int n=0;n<90;n++)yield return null;
    var pose=go.transform;
    var p=pose.position;
    var orient=pose.rotation;
    var a=view.transform;var eye=car.FirstPersonCameraPos.Find("Player Target");
    var ctr=pose.InverseTransformPoint(eye.position);
    void Take(string name,float fov,float h,float z,float pitch=0f){
      a.SetPositionAndRotation(pose.TransformPoint(ctr+new Vector3(0,h,z)),pose.rotation*Quaternion.Euler(pitch,0,0));
      view.fieldOfView=fov;
      Shot(name);
    }
    Take("Eye0",70,0,0);
    Take("Eye1",70,.05f,0);
    Take("Eye2",70,-.05f,0);
    Take("Eye3",70,0,.105f);
    Take("Eye4",65,-.018f,.088f,2);
    Take("Eye5",65,.025f,.088f,2);
    Take("Eye6",62,0,.075f,1);
    Take("Eye7",70,0,-.075f);
    Take("Eye8",68,0,.062f,1.5f);
    view.fieldOfView=70;
    for(int n=0;n<700;n++)yield return null;
    for(int i=0;i<12;i++){
        sw.SwitchToNext();yield return null;
        var pg=sw.CurrentCar;
        var rig=pg.GetComponent<R08WheelRig>();
        if(!rig){Stop("missing garage rig "+i,true);yield break;}
        var name=rig.steering.parent.name;
        var body=pg.GetComponent<Rigidbody>();body.position=p+Vector3.up*.15f;body.rotation=orient;body.velocity=body.angularVelocity=Vector3.zero;
        pg.transform.SetPositionAndRotation(body.position,orient);
        var target=pg.FirstPersonCameraPos.Find("Player Target");
        for(int k=0;k<33;k++)yield return null;
        var d0=body.position;
        var pos=pg.transform.InverseTransformPoint(target.position);
        a.SetPositionAndRotation(target.position,target.rotation);Shot("Interior"+i.ToString("D2"));
        a.position=pg.transform.TransformPoint(new Vector3(-3.18f,1.44f,3.93f));a.LookAt(pg.transform.TransformPoint(new Vector3(0,.65f,0)));view.fieldOfView=41;
        Shot("Model"+i.ToString("D2"));view.fieldOfView=70;
        float travel=0,steer=0;int hits=0;
        for(int k=0;k<116;k++){
            pg.CarControl=this;Acceleration=.84f;Horizontal=k>60?.18f:0;
            yield return null;
            if(k>75)hits=Math.Max(hits,rig.contacts.Count(w=>w.isGrounded));
            steer=Mathf.Max(steer,Mathf.Abs(rig.contacts[0].steerAngle));
        }
        travel=Vector3.Distance(d0,body.position);
        csv.WriteLine($"{name},{pos.x:F3}/{pos.y:F3}/{pos.z:F3},{rig.tyres.Length},{travel:F3},{hits},{steer:F2},{rig.enabled}");
        Debug.Log($"STUDY car {name} {travel:F2} contacts={hits} steer={steer:F2}");
        Acceleration=Horizontal=0;
    }
    Stop("garage done");
 }
 void InitRoad(){
    foreach(var row in File.ReadLines(work+"stages.csv")){
     var f=row.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
     int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
     stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
    }
    csv.WriteLine("time,section,metres,x,y,z,offLine,dy,kmh,steer,throttle,brake,contacts,bridge,ocean,night,chimes");
    var viewer=FindObjectOfType<XrViewDirector>();
    view=viewer?viewer.ActiveCamera:Camera.main;
    if(viewer){
        var so=new SerializedObject(viewer);
        var v=so.FindProperty("desktopCockpit");if(v!=null){v.boolValue=true;so.ApplyModifiedPropertiesWithoutUndo();}
        view=viewer.ActiveCamera;
    }
    index=4;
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
    File.WriteAllBytes(work+"live/"+name+".jpg",tex.EncodeToJPG(94));Destroy(tex);
    view.targetTexture=prev;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);
 }
 int lastShot=-100000;
 int section, still;
 int[] seg={0,1,2,4,5,5,5,6,6,6,6};
 int[] atMetre={8,1100,270,810,1680,3740,4630,2040,2670,3460,4110};
 void Capture(int stage,int m){
    if(section>=seg.Length||j<16)return;
    if(still==0&&(stage!=seg[section]||m<atMetre[section]))return;
    if(still==0)Debug.Log("STUDY clip "+section+" "+stage+" "+m);
    Shot("../rightfilm/"+(section*100+still).ToString("D4"));
    if(++still==100){section++;still=0;}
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
    if(change||j%200==0)Debug.Log($"STUDY ROAD {stagesText[stage]} m={m} pos={p:F1} offset={across:F2} speed={v*3.6f:F1} floor={dy:F2} contacts={wheels.Count(w=>w.isGrounded)} steer={Horizontal:F2} night={(pass&&pass.Inside)}");
    if(change||j%4==0)csv.WriteLine($"{Time.time:F3},{stage},{m},{p.x:F2},{p.y:F2},{p.z:F2},{across:F3},{dy:F3},{v*3.6f:F1},{Horizontal:F3},{Acceleration:F3},{BrakeReverse:F3},{wheels.Count(w=>w.isGrounded)},{SceneManager.GetSceneByName("Bridge_Standalone").isLoaded},{SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded},{(pass&&pass.Inside)},{(pass?pass.Chimes:0)}");
    if(File.Exists(work+"film.flag"))Capture(stage,m);
    prevStage=stage;
    if(j>14&&(change||index-lastShot>240)){Shot(stagesText[stage]+"_"+m.ToString("D4"));lastShot=index;}
    if(stage==6&&m>4430){Shot("End");Stop("FINISH m="+m+" chimes="+(pass?pass.Chimes:0));}
    if(!done&&(Time.time-bestT>9||Mathf.Abs(dy)>12||Mathf.Abs(across)>40)){
      Shot("Halt_"+stagesText[stage]+"_"+m);
      Stop($"BLOCK {stagesText[stage]} m={m} pos={p:F2} offset={across:F1} floor={dy:F1} speed={v*3.6f:F1}",true);
    }
    j++;
 }
}
[DefaultExecutionOrder(-16000)]public class R08KeyFeed:MonoBehaviour{public R08Probe owner;void Update(){owner.SampleKey();}}
#endif
