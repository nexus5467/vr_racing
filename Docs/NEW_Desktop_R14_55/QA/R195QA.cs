#if !UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using VRRacing;
using VRRacing.Desktop;
using VRRacing.Finale;
using S=VRRacing.Desktop.R195Session;

[DefaultExecutionOrder(2530)]
public sealed class R195QA:MonoBehaviour,PG.ICarControl
{
    Keyboard keys;
    R195Menu menu;
    string folder,tag;
    int issues,tests,mode;
    float start;
    bool driving,quiet;
    PG.CarController car;
    Rigidbody rb;
    readonly List<Vector3> line=new List<Vector3>();
    readonly List<float> limit=new List<float>();
    readonly List<int> stages=new List<int>();
    int index=4,best,j;
    float bestT;
    int[] begins=new int[7];
    public float Horizontal{get;private set;}
    public float Acceleration{get;private set;}
    public float BrakeReverse{get;private set;}
    public float Pitch=>0;
    public bool Boost=>false;
    int pulse=-100,turnIndex,holdTicks=5;
    int[] turns={82,125,168,207,310,407,453,541};
    public bool HandBrake=>mode==2&&j-pulse>=0&&j-pulse<holdTicks;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch(){
        var argv=System.Environment.GetCommandLineArgs();
        if(!argv.Contains("-journey195")||!argv.Contains("-r160probe"))return;
        int i=System.Array.IndexOf(argv,"-r160probe");
        var go=new GameObject("R195 journey");
        DontDestroyOnLoad(go);
        var test=go.AddComponent<R195QA>();
        test.folder=argv[i+1];test.tag=argv[i+2];
        S.TestDirectory=Path.Combine(test.folder,"Profile_"+test.tag);
        Debug.Log("JOURNEY boot "+test.tag+" testing="+S.Testing+" enabled="+S.Enabled);
    }
    void Check(bool result,string name){
        Debug.Log($"JOURNEY check={result} {name}");
        tests++;if(!result)issues++;
    }
    void Stop(){
        quiet=true;Debug.Log($"JOURNEY complete={issues==0} assertions={tests} failed={issues} time={Time.realtimeSinceStartup-start:F2}");
        Application.Quit(issues==0?0:9);
    }
    void Update(){
        if(!quiet&&Time.realtimeSinceStartup-start>170){
            Debug.LogError($"FAIL journey timeout {tag} at={SceneManager.GetActiveScene().name} page={menu?.ScreenName} stage={R164Course.PlayerStage} index={index}");
            Application.Quit(8);quiet=true;
        }
    }
    IEnumerator Tap(Key k){
        InputSystem.QueueStateEvent(keys,new KeyboardState(k));yield return null;
        InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;yield return null;
    }
    IEnumerator TestKey(Key k,string page){
        yield return Tap(k);
        bool pass=menu&&menu.ScreenName==page;
        Check(pass,k+" "+page+" received="+(menu?menu.ScreenName:"missing"));
    }
    IEnumerator Delay(int frames){while(frames-->0)yield return null;}
    void Shot(string name){
        var hall=FindObjectOfType<R147Showroom>();
        Camera eye=hall?hall.Eye:FindObjectOfType<XrViewDirector>().ActiveCamera;
        var panel=GameObject.Find("R195 • Race centre");
        Canvas c=panel?panel.GetComponent<Canvas>():null;
        var old=eye.targetTexture;
        RenderTexture prev=RenderTexture.active;
        int w=Screen.width,h=Screen.height;
        var buf=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,2);
        eye.targetTexture=buf;
        Material capture=null;
        if(c){
            capture=new Material(Resources.Load<Shader>("R149Text"));
            foreach(var g in c.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))g.material=capture;
            c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=eye;c.planeDistance=4;Canvas.ForceUpdateCanvases();
        }
        eye.Render();RenderTexture.active=buf;
        var t=new Texture2D(w,h,TextureFormat.RGB24,false);
        t.ReadPixels(new Rect(0,0,w,h),0,0);t.Apply();
        File.WriteAllBytes(Path.Combine(folder,tag+"_"+name+".jpg"),t.EncodeToJPG(96));
        Destroy(t);
        if(c){foreach(var g in c.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))g.material=null;
            Destroy(capture);c.renderMode=RenderMode.ScreenSpaceOverlay;c.worldCamera=null;Canvas.ForceUpdateCanvases();}
        eye.targetTexture=old;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(buf);
    }
    IEnumerator Start(){
        start=Time.realtimeSinceStartup;
        Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=90;
        keys=InputSystem.AddDevice<Keyboard>();if(!keys.enabled)InputSystem.EnableDevice(keys);
        yield return new WaitForSecondsRealtime(.9f);
        menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&S.Blocked&&S.Testing&&S.Configured,"initial menu");
        if(!menu){Stop();yield break;}
        bool tour=tag.Contains("Full");
        if(tag.Contains("Slide"))holdTicks=int.Parse(tag.Substring(tag.IndexOf("Slide")+5,2));
        bool press=tag.Contains("Shell");
        mode=tag.Contains("Trial")?1:tag.Contains("Drift")?2:tag.Contains("Free")?3:0;
        if(tag.Contains("Restore")){
            Check(S.Car==9&&S.Guided&&S.Contact==0&&S.Field==4&&S.Difficulty==2&&S.Weather==4,"settings from disk");
            Check(S.Restored==tag.Contains("Backup"),"backup="+S.Restored);
            Stop();yield break;
        }
        if(press||tag.Contains("Art")){
            Shot("Home");
            yield return TestKey(Key.Escape,"Exit");yield return TestKey(Key.Enter,"Home");
            yield return Tap(Key.DownArrow);yield return TestKey(Key.Enter,"Off");
            Check(!S.Blocked&&FindObjectOfType<R147Showroom>().Eye,"walk");
            yield return TestKey(Key.Tab,"Home");
            yield return Tap(Key.DownArrow);yield return Tap(Key.DownArrow);yield return TestKey(Key.Enter,"Guide");
            Shot("Guide");yield return Tap(Key.RightArrow);yield return Tap(Key.RightArrow);yield return TestKey(Key.Enter,"Home");
            yield return TestKey(Key.Enter,"Cars");
            for(int i=0;i<12;i++){
                Check(S.Car==i&&!string.IsNullOrEmpty(R195Cars.Brief(i))&&!string.IsNullOrEmpty(R195Cars.Advice(i))&&!string.IsNullOrEmpty(R195Cars.Specs(i)),"vehicle "+i);
                yield return Delay(7);
                if(i==0||i==9||i==11||tag.Contains("Art"))Shot("Car"+i.ToString("D2"));
                yield return Tap(Key.RightArrow);
            }
            Check(S.Car==0,"carousel wrap");
            if(tag.Contains("Art")){Stop();yield break;}
            yield return Tap(Key.LeftArrow);yield return Tap(Key.LeftArrow);yield return Tap(Key.LeftArrow);
            Check(S.Car==9,"pg86");
        }else yield return TestKey(Key.Enter,"Cars");
        yield return TestKey(Key.Enter,"Grid");
        yield return Tap(Key.DownArrow);
        for(int i=0;i<mode;i++)yield return Tap(Key.RightArrow);
        Check(mode==S.Mode,"mode="+S.Mode);
        if(press){
            yield return Tap(Key.DownArrow);yield return Tap(Key.LeftArrow);
            yield return Tap(Key.DownArrow);yield return Tap(Key.RightArrow);
            yield return Tap(Key.DownArrow);yield return Tap(Key.RightArrow);
            yield return Tap(Key.DownArrow);yield return Tap(Key.LeftArrow);
            Check(S.Weather==4&&S.Field==4&&S.Difficulty==2&&S.Contact==0,"setup edits");
            Shot("Grid");
            yield return Tap(Key.DownArrow);
        }else{
            yield return Tap(Key.UpArrow);
            if(mode==1)Shot("Grid");
        }
        bool first=!S.Guided;
        yield return Tap(Key.Enter);
        if(first){
            Check(menu.ScreenName=="Guide","first run guide");
            yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        }
        while(!SceneManager.GetSceneByName(R147Showroom.Race).isLoaded)yield return null;
        while(R148Drive.Starting||!R164Course.Ready||!SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded)yield return null;
        yield return Delay(20);
        menu=FindObjectOfType<R195Menu>();
        var race=R164Race.Current;
        var roster=FindObjectOfType<PlayerVehicleSwitcher>();
        Check(menu&&menu.ScreenName=="Off"&&race.EventMode==mode&&roster.CurrentIndex==S.Car,"grid slot="+S.Car+" mode="+race.EventMode);
        Check(R164Race.FieldSize==(mode==0?S.Field:1)&&R164Race.Difficulty==S.Difficulty&&R164Race.ContactLevel==S.Contact&&R170Weather.Mode==S.Weather,"applied field="+R164Race.FieldSize+" weather="+R170Weather.Mode);
        Check(mode==0?(R162Rivals.Current&&R162Rivals.Current.Count==S.Field-1):!R162Rivals.Current,"opponents");
        Check(File.Exists(Path.Combine(S.TestDirectory,"career-v1.json"))&&File.Exists(Path.Combine(S.TestDirectory,"career-v1.json.bak"))&&!S.Failed,"atomic profile");
        if(press){
            yield return TestKey(Key.Escape,"Pause");
            float before=Time.time;
            yield return Delay(9);
            Check(Time.timeScale==0&&AudioListener.pause&&Time.time==before,"pause stopped");
            Shot("Pause");
            yield return TestKey(Key.Enter,"Off");
            Check(Time.timeScale==1&&!AudioListener.pause,"resume");
            for(int i=0;i<540&&(!race.Started||race.Elapsed<1.8f);i++){
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));yield return null;
            }
            InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
            Check(race.Started&&race.GreenCues==1&&race.CountdownCues==3,"launch");
            yield return TestKey(Key.Escape,"Pause");
            yield return Tap(Key.DownArrow);yield return TestKey(Key.Enter,"Off");
            yield return new WaitForSecondsRealtime(1.25f);
            Check(R195Recovery.Current.Resets==1&&S.Recovered&&race.Practising,"manual recovery count="+R195Recovery.Current.Resets+" message="+R195Recovery.Current.Hint);
            if(tag.Contains("Auto")){
                var b=roster.CurrentCar.GetComponent<Rigidbody>();
                yield return new WaitForSecondsRealtime(3.4f);
                b.velocity=b.angularVelocity=Vector3.zero;
                var savedConstraints=b.constraints;
                b.constraints=RigidbodyConstraints.FreezeAll;
                b.rotation=Quaternion.AngleAxis(180,b.transform.forward)*b.rotation;
                float max=Time.realtimeSinceStartup+6;
                while(!R195Recovery.Current.Busy&&Time.realtimeSinceStartup<max)yield return null;
                b.constraints=savedConstraints;
                while(R195Recovery.Current.Resets<2&&Time.realtimeSinceStartup<max)yield return null;
                yield return new WaitForSecondsRealtime(.7f);
                Check(R195Recovery.Current.Resets>=2&&b.transform.up.y>.55f,"auto rollover="+R195Recovery.Current.Resets);
                yield return new WaitForSecondsRealtime(3.5f);
                b.position-=Vector3.up*12;
                max=Time.realtimeSinceStartup+6;
                while(R195Recovery.Current.Resets<3&&Time.realtimeSinceStartup<max)yield return null;
                yield return new WaitForSecondsRealtime(.7f);
                Check(R195Recovery.Current.Resets>=3&&b.transform.up.y>.55f,"auto drop="+R195Recovery.Current.Resets);
            }
            yield return TestKey(Key.Escape,"Pause");
            yield return Tap(Key.DownArrow);yield return Tap(Key.DownArrow);yield return TestKey(Key.Enter,"Restart");
            yield return TestKey(Key.Enter,"Pause");
            yield return Tap(Key.DownArrow);yield return Tap(Key.DownArrow);yield return TestKey(Key.Enter,"Restart");
            yield return Tap(Key.UpArrow);yield return Tap(Key.Enter);
            while(!R164Race.Current||race==R164Race.Current||!R164Course.Ready)yield return null;
            yield return Delay(45);
            race=R164Race.Current;menu=FindObjectOfType<R195Menu>();
            Check(!race.Finished&&!race.Started&&!S.Recovered&&race.CompletedStages==0&&race.Slot==9&&R164Race.FieldSize==4&&R170Weather.Mode==4,"restart slot="+race.Slot);
            yield return TestKey(Key.Escape,"Pause");
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Leave");yield return Tap(Key.UpArrow);yield return Tap(Key.Enter);
            while(!FindObjectOfType<R147Showroom>())yield return null;
            yield return Delay(45);
            menu=FindObjectOfType<R195Menu>();
            Check(menu&&menu.ScreenName=="Home"&&!AudioListener.pause&&Time.timeScale==1&&S.Car==9,"back to main");
            Stop();yield break;
        }
        if(!tour){Stop();yield break;}
        car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
        foreach(string row in File.ReadLines(Path.Combine(folder,"routeL.csv"))){
            var f=row.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        bestT=Time.time;
        Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
        while(!R164Finish.Current.Parked)yield return null;
        Time.captureDeltaTime=0;Application.targetFrameRate=90;
        yield return Delay(25);
        Check(menu.ScreenName=="Results"&&race.Finished&&race.CompletedStages==7&&R164Course.ValidRun,"seven finish locked");
        Check(race.GreenCues==(mode==3?0:1)&&race.FinishCues==(mode==3?0:1),"start finish cues");
        Check(mode==3?S.Finishes==0:S.Finishes==1,"saved finishes="+S.Finishes+" practice="+race.Practising+" points="+race.DriftScore);
        if(tag.Contains("Slide"))Check(race.DriftScore>0&&race.CleanDrifts>0&&race.NewBest&&
            R195Event.Best(mode,0,S.Weather,S.Field,S.Difficulty,S.Contact)==race.DriftScore&&S.LastPoints==race.DriftScore,
            "banked drift, best and career match "+race.DriftScore);
        Shot("Results");
        Debug.Log($"JOURNEY RESULT mode={race.EventMode} slot={race.Slot} time={race.Elapsed:F2} field={R164Race.FieldSize} position={race.Position} valid={R164Course.ValidRun} practiced={race.Practising} best={race.NewBest} points={race.DriftScore}");
        yield return Tap(Key.Enter);
        while(!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(30);
        menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&S.Mode==mode,"returned to menu");
        yield return Tap(Key.DownArrow);yield return Tap(Key.DownArrow);yield return Tap(Key.DownArrow);yield return TestKey(Key.Enter,"Career");
        Shot("Career");Stop();
    }
    void LateUpdate(){
        if(!driving||!car||!rb)return;
        var finish=R164Finish.Current;
        if(finish&&finish.Crossed){
            driving=false;finish.Assist(true);return;
        }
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
        int stage=stages[index];int m=(index-begins[stage])*2;
        if(index>best){best=index;bestT=Time.time;}
        var tr=car.transform;
        var look=tr.InverseTransformPoint(line[Mathf.Min(index+Mathf.RoundToInt(Mathf.Clamp(v*.31f+3.2f,4,22)/2),line.Count-1)]);
        float desired=limit[index];
        float angle=Mathf.Atan2(look.x,look.z);
        if(stage==6&&m>4200)desired=Mathf.Min(desired,Mathf.Sqrt(Mathf.Max(0,4455-m)*8));
        Horizontal=Mathf.Clamp(angle*(stage==0?1.88f:1.4f),-1,1);
        Acceleration=Mathf.Clamp01((desired-v)*.35f+.19f);BrakeReverse=Mathf.Clamp01((v-desired-.2f)*.23f);
        if(mode==2&&turnIndex<turns.Length&&index>=turns[turnIndex]){
            if(R164Race.Current.DriftScore==0)pulse=j;turnIndex++;
        }
        if(HandBrake){
            // Short driver input in the actual direction of the bend, never gated on distance.
            float sign=turnIndex==1||turnIndex==3||turnIndex==4||turnIndex==6||turnIndex==8?-1:1;
            Horizontal=sign*Mathf.Max(.65f,Mathf.Abs(Horizontal));Acceleration=.72f;BrakeReverse=0;
        }
        if(j<18)Acceleration=BrakeReverse=Horizontal=0;
        var ride=R161Flight.Current;
        if(ride&&ride.InAir){Acceleration=.83f;Horizontal=BrakeReverse=0;}
        if(mode==2&&index<580&&R168Drift.Current)Debug.Log($"DRIFT195 index={index} v={v:F1} held={HandBrake} enabled={R168Drift.Current.CanScore} entries={R168Drift.Current.Entries} active={R168Drift.Current.Active} slip={Mathf.Atan2(tr.InverseTransformDirection(rb.velocity).x,v)*57.3f:F1} earned={R164Race.Current.DriftScore}");
        if(j%1500==0)Debug.Log($"JOURNEY ROAD stage={stage} at={m} v={v:F1} step={j} practice={R164Race.Current.Practising}");
        if(Time.time-bestT>22){Debug.LogError("FAIL journey stuck "+index+" pos="+p);Application.Quit(12);}
        j++;
    }
}
#endif
