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
using G=VRRacing.Desktop.R197Ghost;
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
        S.TestDirectory=Path.Combine(test.folder,"Profile_"+test.tag.Replace("Cold",""));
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
        if(!quiet&&Time.realtimeSinceStartup-start>(tag.Contains("SeasonAll")||tag.StartsWith("Series")||tag.StartsWith("SetupFresh")?700:195)){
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
        Camera eye=R202Replay.Active?R202View.Eye:hall?hall.Eye:FindObjectOfType<XrViewDirector>().ActiveCamera;
        var panel=GameObject.Find("R195 • Race centre");
        Canvas c=panel?panel.GetComponent<Canvas>():null;
        int mask202=eye.cullingMask;if(R202Replay.Active&&!name.StartsWith("Clean"))eye.cullingMask|=1<<5;var old=eye.targetTexture;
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
        eye.cullingMask=mask202;eye.targetTexture=old;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(buf);
    }
    // R14.56. Enter through the live menus. Only PG.ICarControl drives the
    // vehicle after the real grid has placed it. No scene or result injection.
    IEnumerator Leg196(int index){
        if((uint)index>=7||!menu){Check(false,"invalid practice or home");Stop();yield break;}
        int normal=S.Mode,finishes=S.Finishes,wins=S.Wins;
        mode=3;
        yield return Tap(Key.DownArrow);
        yield return TestKey(Key.Enter,"Tracks");
        for(int k=0;k<=index;k++)yield return Tap(Key.DownArrow);
        Shot("Route");yield return TestKey(Key.Enter,"Cars");
        Check(R196Practice.Active&&R196Practice.Stage==index,"selected segment "+index);
        yield return TestKey(Key.Enter,"Grid");
        if(issues!=0){Stop();yield break;}
        int slot=S.Car,weather=S.Weather;
        var records=new float[3];
        for(int k=0;k<3;k++)records[k]=R195Event.Best(k,slot,weather,S.Field,S.Difficulty,S.Contact);
        bool first=!S.Guided;
        yield return Tap(Key.Enter);
        if(first){
            Check(menu&&menu.ScreenName=="Guide","practice first run guide");
            if(issues!=0){Stop();yield break;}
            yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        }
        string route=Path.Combine(folder,"routeL.csv");
        if(!File.Exists(route)){Check(false,"routeL.csv missing");Stop();yield break;}
        foreach(string row in File.ReadLines(route)){
            var f=row.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        R164Race previous=null;
        for(int attempt=0;attempt<(index==0?2:1);attempt++){
            float deadline=Time.realtimeSinceStartup+36;
            while(Time.realtimeSinceStartup<deadline){
                if(R164Race.Current&&R164Race.Current!=previous&&R164Course.Ready&&
                   (R196Practice.Failed||(R196Practice.Ready&&!R148Drive.Starting&&!S.Blocked)))break;
                yield return null;
            }
            yield return Delay(14);
            menu=FindObjectOfType<R195Menu>();
            var race=R164Race.Current;
            var roster=FindObjectOfType<PlayerVehicleSwitcher>();
            Check(menu&&menu.ScreenName=="Off"&&race&&race!=previous&&roster&&roster.CurrentCar&&
                  R196Practice.Ready&&!R196Practice.Failed&&!R196Practice.Completed&&!R148Drive.Starting&&
                  R196Practice.Stage==index&&Time.timeScale>0&&!S.Blocked,
                  $"practice ready stage={index} attempt={attempt} scene={SceneManager.GetActiveScene().name} page={(menu?menu.ScreenName:"missing")} actual={R164Course.PlayerMetres:F2}");
            if(issues!=0){Stop();yield break;}
            car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
            float from=R196Practice.StartFor(index),to=R196Practice.EndFor(index);
            Check(rb&&R164Course.PlayerStage==index&&Mathf.Abs(R164Course.PlayerMetres-from)<2&&
                  Vector3.Distance(car.transform.position,R164Course.Point(from))<5&&to>from+1000,
                  $"practice grid metres={R164Course.PlayerMetres:F2} target={from:F2} end={to:F2}");
            Check(race.Practising&&!race.Started&&!race.Finished&&race.GridHeld&&race.EventMode==3&&
                  race.Elapsed==0&&race.CompletedStages==0&&R164Race.FieldSize==1&&!R162Rivals.Current&&
                  race.Slot==slot&&R170Weather.Mode==weather&&!S.Recovered,
                  $"practice interlock solo car={race.Slot} mode={race.EventMode} slot={slot} weather={R170Weather.Mode}");
            Check(!GameObject.Find("AI Car 1")&&!GameObject.Find("AI Car 2")&&!GameObject.Find("AI Car 3"),
                  "legacy city opponents inactive");
            this.index=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);
            Check(this.index>=0&&this.index<line.Count&&stages[this.index]==index,"route index="+this.index);
            if(issues!=0){Stop();yield break;}
            best=this.index;bestT=Time.time;j=0;
            Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
            bool closeChart=false,shot=false,relocated=false;
            deadline=Time.realtimeSinceStartup+75;
            while(Time.realtimeSinceStartup<deadline&&race&&!R196Practice.Completed&&!R196Practice.Failed){
                if(race.Started&&R164Course.Relocated)relocated=true;
                if(index>=5&&!closeChart&&race.Started&&j%8==0){
                    var forkMap=FindObjectOfType<R196Map>();
                    if(forkMap&&forkMap.Showing&&forkMap.ChartId==index+2){
                        closeChart=true;yield return new WaitForEndOfFrame();Shot("Fork");
                    }
                }
                if(!shot&&attempt==0&&R164Course.PlayerMetres>from+(to-from)*.34f){
                    shot=true;yield return new WaitForEndOfFrame();
                    var minimap=FindObjectOfType<R196Map>();
                    Check(minimap&&minimap.Showing&&minimap.ChartId>=0,"practice map "+(minimap?minimap.ChartId:-1));
                    Shot("Practice");
                }
                if(Time.time-bestT>=21||j>15000)break;
                yield return null;
            }
            driving=false;Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=0;Application.targetFrameRate=90;
            yield return Delay(14);
            Check(race&&race.Started&&R196Practice.Completed&&menu&&menu.ScreenName=="Segment"&&Time.timeScale==0,
                  $"practice result stage={index} metre={R164Course.PlayerMetres:F2} seconds={R196Practice.Elapsed:F3} ticks={j} page={(menu?menu.ScreenName:"missing")}");
            if(issues!=0){Stop();yield break;}
            Check(!relocated&&R195Recovery.Current&&R195Recovery.Current.Resets==0&& R164Course.PlayerMetres>=to-.01f&&
                  R164Course.PlayerMetres<=to+10&&Mathf.Abs(race.Progress-to)<.02f&&R196Practice.Elapsed>(to-from)/120f,
                  "continuous drive, no jumps or resets, interpolated finish");
            Check(race.Practising&&!race.Finished&&!race.NewBest&&race.CompletedStages==1&&
                  race.FinishCues==1&&!R164Course.ValidRun&&(!R164Finish.Current||!R164Finish.Current.Crossed)&&
                  S.Finishes==finishes&&S.Wins==wins,"no full race finish or parking");
            for(int k=0;k<3;k++)
                Check(records[k]==R195Event.Best(k,slot,weather,S.Field,S.Difficulty,S.Contact),"unchanged record mode "+k);
            if(index>=5)Check(closeChart,"local map on split");
            if(attempt==0)Shot("Segment");
            if(issues!=0){Stop();yield break;}
            if(index==0&&attempt==0){
                previous=race;
                yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
            }
        }
        yield return Tap(Key.Enter);
        float back=Time.realtimeSinceStartup+28;
        while(Time.realtimeSinceStartup<back&&!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(30);
        menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&Time.timeScale==1&&!AudioListener.pause&&
              !R196Practice.Active&&!R196Practice.Completed&&!R196Practice.Ready&&S.Mode==normal&&
              S.Car==slot&&S.Finishes==finishes&&S.Wins==wins,"practice returned to regular menu mode="+S.Mode);
        Stop();
    }


    IEnumerator Down(int n){for(int i=0;i<n;i++)yield return Tap(Key.DownArrow);}
    IEnumerator Options196(){
        yield return Down(4);yield return TestKey(Key.Enter,"Options");
        Shot("Options");
        string display=R196Settings.Value(0,2);
        yield return Down(3);yield return Tap(Key.RightArrow);
        yield return Down(2);yield return TestKey(Key.Enter,"Display");
        Shot("Confirm");yield return TestKey(Key.Escape,"Options");
        Check(display==R196Settings.Value(0,2)&&!R196Settings.Confirming,"display rollback");
        yield return Tap(Key.RightArrow);yield return Down(1);
        yield return Tap(Key.LeftArrow);Shot("Audio");
        yield return Tap(Key.UpArrow);yield return Tap(Key.RightArrow);Shot("Assist");
        yield return Tap(Key.RightArrow);yield return Down(5);
        yield return Tap(Key.Enter);
        Check(R196Settings.Capturing,"rebind");
        yield return Tap(Key.Q);
        yield return Down(2);yield return TestKey(Key.Enter,"Options");Shot("Keys");
        Check(R196Settings.Saved&&R196Settings.Binding(4)==Key.Q&&R196Settings.Value(1,0)=="95%","settings committed");
        yield return TestKey(Key.Escape,"Home");
        R196Settings.Reload();R196Settings.Begin(false);
        Check(R196Settings.Binding(4)==Key.Q&&R196Settings.Value(1,0)=="95%","settings reloaded");
        R196Settings.Cancel();yield return TestKey(Key.Enter,"Options");
        yield return Tap(Key.RightArrow);yield return Down(1);yield return Tap(Key.LeftArrow);
        yield return TestKey(Key.Escape,"Home");
        Check(R196Settings.Value(1,0)=="95%","discard changes");
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Career");
        yield return TestKey(Key.Enter,"Tasks");yield return Down(3);Shot("Tasks");yield return TestKey(Key.Enter,"Cars");
        Check(S.Weather==4&&S.Mode==0&&R196Career.Selected==3,"task preset");
        yield return TestKey(Key.Escape,"Home");
        yield return Down(3);yield return TestKey(Key.Enter,"Career");
        yield return Down(1);yield return TestKey(Key.Enter,"Badges");Shot("Badges");yield return TestKey(Key.Escape,"Career");
        yield return Down(1);yield return TestKey(Key.Enter,"Stats");Shot("Stats");
        for(int i=0;i<12;i++)yield return Tap(Key.RightArrow);
        yield return TestKey(Key.Escape,"Career");yield return TestKey(Key.Escape,"Home");
    }
    bool lag197;
    IEnumerator Replay197(R164Race first){
        float target=first.Elapsed;
        float[] splits=Enumerable.Range(0,7).Select(i=>first.Split(i)).ToArray();
        string file=Path.Combine(S.TestDirectory,"Ghosts","slot_00_weather_0.bin");
        Check(G.Saved&&G.SampleCount>4500&&File.Exists(file)&&File.Exists(file+".bak"),"record sealed "+G.SampleCount+" samples "+G.Status);
        Check(Mathf.Abs(G.Preview(0,0)-target)<.003f&&G.Preview(1,0)<0&&G.Preview(0,1)<0,"keyed by model and weather");
        if(issues!=0){Stop();yield break;}
        byte[] data=File.ReadAllBytes(file);
        bool faster=tag.Contains("Faster");
        if(faster){
            File.WriteAllBytes(file,new byte[]{1,2,3});
            Check(Mathf.Abs(G.Preview(0,0)-target)<.003f,"damaged active file recovered from backup");
        }
        yield return Down(2);yield return TestKey(Key.Enter,"Restart");yield return Tap(Key.UpArrow);yield return Tap(Key.Enter);
        while(!R164Race.Current||R164Race.Current==first||!R164Course.Ready||R148Drive.Starting)yield return null;
        yield return Delay(35);
        var r=R164Race.Current;
        menu=FindObjectOfType<R195Menu>();
        Check(G.HasGhost&&Mathf.Abs(G.BestTime-target)<.003f,"ghost loaded "+G.Status+" goal="+G.BestTime);
        Check(Mathf.Abs(R197Times.Old(7)-target)<.003f&&Mathf.Abs(R197Times.Last(7)-target)<.003f,"reference and previous race snapshot");
        for(int part=0;part<7;part++)
            Check(Mathf.Abs(R197Times.Old(part)-splits[part])<.003f&&Mathf.Abs(R197Times.Last(part)-splits[part])<.003f,"previous split "+part);
        if(issues!=0){Stop();yield break;}
        car=FindObjectOfType<PlayerVehicleSwitcher>().CurrentCar;rb=car.GetComponent<Rigidbody>();
        index=best=4;bestT=Time.time;j=0;turnIndex=0;
        Acceleration=Horizontal=BrakeReverse=0;lag197=!faster;
        Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
        int visible=0,deltas=0,mask=0,flash=0;
        bool paused=false,shot=false,inspect=false,close=false,street=false,ridge=false;
        while(!R164Finish.Current.Parked){
            if(r.Started&&!r.Finished){
                if(G.HasDelta&&Mathf.Abs(G.Delta)>.1f)deltas++;
                if(G.Visible){
                    visible++;mask|=1<<R164Course.PlayerStage;
                    if(G.GhostStage!=R164Course.PlayerStage)flash++;
                    if(!inspect){
                        var shell=GameObject.Find("R197 Ghost 0");
                        Check(shell&&!shell.GetComponentInChildren<Collider>(true)&&!shell.GetComponentInChildren<Rigidbody>(true)&&
                            !shell.GetComponentInChildren<AudioSource>(true),"no ghost colliders, dynamics or audio");
                        inspect=true;
                    }
                    if(!close&&r.Progress>20&&r.Progress<42){close=true;yield return new WaitForEndOfFrame();Shot("Start");}
                    if(!street&&r.Progress>149&&r.Progress<206){street=true;yield return new WaitForEndOfFrame();Shot("Street");}
                    if(!ridge&&r.Progress>2100&&r.Progress<2260){ridge=true;yield return new WaitForEndOfFrame();Shot("Ridge");}
                    if(!shot&&r.Progress>48&&r.Progress<150){
                        shot=true;yield return new WaitForEndOfFrame();Shot("Ghost");
                    }
                    if(!paused&&r.Progress>215&&r.Progress<530){
                        paused=true;
                        yield return TestKey(Key.Escape,"Pause");
                        int frozen=G.SampleCount;
                        yield return Delay(6);
                        Check(G.SampleCount==frozen&&!G.Visible,"pause freezes recording and hides body");
                        yield return Down(6);yield return Tap(Key.RightArrow);
                        Check(!G.Enabled,"ghost hidden from pause");
                        yield return Tap(Key.LeftArrow);yield return TestKey(Key.Escape,"Off");
                        Check(G.Enabled,"ghost on after resume");bestT=Time.time;
                    }
                    if(!faster&&r.Progress>10200&&r.Progress<10210&&!File.Exists(Path.Combine(folder,tag+"_Bridge.jpg"))){
                        yield return new WaitForEndOfFrame();Shot("Bridge");
                    }
                }
            }
            yield return null;
        }
        Time.captureDeltaTime=0;Application.targetFrameRate=90;yield return Delay(25);
        Check(visible>850&&deltas>1000&&mask==127&&flash==0&&paused,$"replay visibility frames={visible} diff={deltas} stages={mask} wrongStage={flash}");
        Check(r.Finished&&!r.Practising&&r.CompletedStages==7&&r.NewBest==faster&&G.Saved==faster,"replacement rule "+G.Status);
        Check(G.HasDelta&&Mathf.Abs((r.Elapsed-target)-G.Delta)<.003f,"final comparison "+G.Delta);
        Check(faster?Mathf.Abs(G.Preview(0,0)-r.Elapsed)<.003f:data.SequenceEqual(File.ReadAllBytes(file)),"fastest retained on disk");
        for(int i=0;i<7;i++)Check(Mathf.Abs(R164Race.BestSplit(0,R164Race.Difficulty,i)-Mathf.Min(splits[i],r.Split(i)))<.003f,"split minimum "+i);
        Check(S.Finishes==2&&R196Career.Car(0).Finishes==2,"two valid finishes");
        Debug.Log($"R197 REPLAY target={target:F3} result={r.Elapsed:F3} delta={G.Delta:F3} saved={G.Saved} count={G.SampleCount} visible={visible} mask={mask} mismatch={flash}");
        Shot("Finish");yield return Down(1);yield return TestKey(Key.Enter,"Times");Shot("Compare");
        yield return TestKey(Key.Escape,"Results");yield return Tap(Key.Enter);
        while(!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(30);menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&S.Mode==1,"returned to menu");
        yield return TestKey(Key.Enter,"Cars");yield return TestKey(Key.Enter,"Grid");Shot("Record");
        yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Times");Shot("Best");
        Stop();
    }
        // R14.57 live UI and real physics. No direct placement or profile injection.
    IEnumerator Warp197(){
        Check(!R197Warp.CanWarp&&!R197Warp.Go(0),"showroom cannot warp");
        int finishes=S.Finishes,wins=S.Wins,slot=S.Car;
        mode=3;
        yield return TestKey(Key.Enter,"Cars");
        yield return TestKey(Key.Enter,"Grid");
        yield return Tap(Key.DownArrow);yield return Tap(Key.LeftArrow);yield return Tap(Key.UpArrow);
        Check(S.Mode==3&&!R196Practice.Active,"free drive selected");
        bool first=!S.Guided;
        yield return Tap(Key.Enter);
        if(first){
            Check(menu&&menu.ScreenName=="Guide","free drive first guide");
            yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        }
        if(issues>0){Stop();yield break;}
        float until=Time.realtimeSinceStartup+36;
        while(Time.realtimeSinceStartup<until&&(!R164Race.Current||R148Drive.Starting||!R197Warp.CanWarp))
            yield return null;
        yield return Delay(14);
        menu=FindObjectOfType<R195Menu>();
        var race=R164Race.Current;
        var roster=FindObjectOfType<PlayerVehicleSwitcher>();
        Check(menu&&menu.ScreenName=="Off"&&race&&race.EventMode==3&&roster&&roster.CurrentCar&&
              !race.Started&&R197Warp.CanWarp&&!S.Blocked,"free drive ready");
        if(issues>0){Stop();yield break;}
        var original=roster.CurrentCar;
        var carBody=original.RB;
        var tyres=original.GetComponentsInChildren<WheelCollider>();
        var scene=SceneManager.GetActiveScene();
        var records=new float[3];
        for(int n=0;n<3;n++)records[n]=R195Event.Best(n,slot,S.Weather,S.Field,S.Difficulty,S.Contact);
        Check(!R197Warp.Go(-1)&&!R197Warp.Go(7)&&!R197Warp.Busy,"reject invalid stations");
        yield return TestKey(Key.F2,"Warp");
        yield return TestKey(Key.Escape,"Off");
        Check(!S.Blocked&&Time.timeScale>0&&!AudioListener.pause,"cancel quick selector");
        yield return Delay(4);

        int step=0;
        foreach(int target in new[]{5,6,4,1,2,3,0}){
            until=Time.realtimeSinceStartup+4;
            while(!R197Warp.CanWarp&&Time.realtimeSinceStartup<until)yield return null;
            if(step==0){
                yield return TestKey(Key.Escape,"Pause");
                yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
                yield return TestKey(Key.Enter,"Warp");
                Check(Time.timeScale==0&&S.Blocked,"hold while choosing");
                yield return Down(target);
                Shot("Warp");
                yield return Tap(Key.Enter);
            }else if(step==1){
                yield return TestKey(Key.F2,"Warp");
                yield return Down(target);
                yield return Tap(Key.Enter);
            }else yield return Tap((Key)((int)Key.Digit1+target));
            Check(menu&&menu.ScreenName=="Transfer"&&R197Warp.Busy&&R197Warp.Stage==target&&
                  S.Blocked&&Time.timeScale==1&&!AudioListener.pause&&!R197Warp.Go((target+1)%7),
                  $"transfer input interlock to={target} page={menu?.ScreenName} hint={R197Warp.Hint}");
            if(issues>0){Stop();yield break;}
            until=Time.realtimeSinceStartup+19;
            while(R197Warp.Busy&&Time.realtimeSinceStartup<until)yield return null;
            yield return Delay(6);
            float station=R196Practice.StartFor(target);
            int grounded=tyres.Count(w=>w&&w.isGrounded);
            Check(menu&&menu.ScreenName=="Off"&&!S.Blocked&&!R197Warp.Failed&&!R197Warp.Busy&&
                  scene==SceneManager.GetActiveScene()&&race==R164Race.Current&&
                  roster.CurrentCar==original&&race.Slot==slot&&R164Race.FieldSize==1&&!R162Rivals.Current,
                  "same scene and vehicle "+target+" hint="+R197Warp.Hint);
            if(issues>0){Stop();yield break;}
            Check(R164Course.PlayerStage==target&&race.Stage==target&&
                  Mathf.Abs(station-R164Course.PlayerMetres)<2&&grounded>=3&&
                  !carBody.isKinematic&&carBody.velocity.magnitude<1.5f&&original.transform.up.y>.7f,
                  $"warp target={target} expected={station:F2} actual={R164Course.PlayerMetres:F2} contacts={grounded} velocity={carBody.velocity.magnitude:F3}");
            Check(race.Started==(step!=0)&&race.CompletedStages==0&&!race.Finished&&
                  !R164Course.ValidRun&&!R196Practice.Active&&!S.Recovered&&R195Recovery.Current.Resets==0,
                  $"warp skips no credit target={target} started={race.Started} splits={race.CompletedStages}");
            if(issues>0){Stop();yield break;}
            if(step==0){
                yield return new WaitForEndOfFrame();Shot("Ocean");
                until=Time.realtimeSinceStartup+5;
                while(Time.realtimeSinceStartup<until&&(!race.Started||race.Elapsed<1.3f)){
                    InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
                    yield return null;
                }
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return Delay(4);
                Check(race.Started&&race.Elapsed>0&&R164Course.PlayerMetres>station+.3f&&
                      !race.GridHeld,"throttle after first warp");
            }else if(step==1){yield return new WaitForEndOfFrame();Shot("Finale");}
            step++;
        }
        // A temporary obstacle denies all three landing candidates. The
        // source road must remain playable and the next valid request must work.
        int destination=2;
        var block=new GameObject("TEST 197 unavailable road");
        block.transform.position=R164Course.Point(R196Practice.StartFor(destination))+Vector3.up;
        block.AddComponent<BoxCollider>().size=new Vector3(16,.6f,16);
        Physics.SyncTransforms();
        yield return Delay(4);
        yield return Tap(Key.Digit3);
        Check(R197Warp.Busy&&R197Warp.Stage==destination,"unavailable destination started");
        until=Time.realtimeSinceStartup+14;
        while(R197Warp.Busy&&Time.realtimeSinceStartup<until)yield return null;
        Destroy(block);yield return Delay(8);
        Check(R197Warp.Failed&&!R197Warp.Busy&&R164Course.PlayerStage==0&&
              carBody&&!carBody.isKinematic&&menu&&menu.ScreenName=="Off"&&!S.Blocked&&
              !race.GridHeld&&R197Warp.CanWarp,"unavailable destination held on source road");
        yield return Tap(Key.Digit3);
        until=Time.realtimeSinceStartup+14;
        while(R197Warp.Busy&&Time.realtimeSinceStartup<until)yield return null;
        yield return Delay(8);
        Check(!R197Warp.Failed&&!R197Warp.Busy&&R164Course.PlayerStage==destination&&
              tyres.Count(w=>w&&w.isGrounded)>=3,"retry unlocked");
        var stats=R196Career.Car(slot);
        Check(stats.Starts==1&&stats.Finishes==0&&stats.Kilometres<.1f&&
              S.Finishes==finishes&&S.Wins==wins&&!R196Career.Won&&R196Career.UnlockedCount==0,
              $"no warp mileage or rewards starts={stats.Starts} km={stats.Kilometres:F4}");
        for(int n=0;n<3;n++)
            Check(records[n]==R195Event.Best(n,slot,S.Weather,S.Field,S.Difficulty,S.Contact),
                  "warp records unchanged "+n);
        if(issues>0){Stop();yield break;}
        yield return TestKey(Key.Escape,"Pause");
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Leave");
        yield return Tap(Key.UpArrow);yield return Tap(Key.Enter);
        until=Time.realtimeSinceStartup+28;
        while(Time.realtimeSinceStartup<until&&!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(30);
        menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&!R197Warp.Busy&&!R197Warp.CanWarp&&
              !R196Practice.Active&&S.Mode==3&&S.Finishes==finishes&&S.Wins==wins,
              "warp returned to hall");
        Stop();
    }


    // Input System virtual PS/PC-style HID layout. No physical device or SDK calls.
    IEnumerator TapWheel197(Joystick js,string name,int ticks=1){
        var button=(UnityEngine.InputSystem.Controls.ButtonControl)js[name];
        using(StateEvent.From(js,out var down)){
            button.WriteValueIntoEvent(1f,down);
            InputSystem.QueueEvent(down);
        }
        yield return Delay(ticks);
        using(StateEvent.From(js,out var up)){
            button.WriteValueIntoEvent(0f,up);
            InputSystem.QueueEvent(up);
        }
        yield return Delay(2);
    }
    IEnumerator Wheel197(){
        if(R197Wheel.Connected){Check(false,"hardware attached, virtual test skipped");Stop();yield break;}
        var ordinary=InputSystem.AddDevice<Joystick>();
        if(!ordinary.enabled)InputSystem.EnableDevice(ordinary);
        yield return Delay(3);
        Check(ordinary.enabled&&!R197Wheel.Connected,"generic joystick ignored");
        InputSystem.RemoveDevice(ordinary);
        string controls="{\"name\":\"hat\",\"layout\":\"Dpad\",\"offset\":12,\"format\":\"BIT\",\"sizeInBits\":4},"+
            "{\"name\":\"z\",\"layout\":\"Axis\",\"offset\":16,\"format\":\"FLT\"},"+
            "{\"name\":\"rz\",\"layout\":\"Axis\",\"offset\":20,\"format\":\"FLT\"}";
        for(int n=2;n<=24;n++)controls+=",{\"name\":\"button"+n+"\",\"layout\":\"Button\",\"offset\":"+(24+n)+",\"bit\":0}";
        string json="{\"name\":\"VirtualG923Test\",\"extend\":\"Joystick\",\"controls\":["+controls+"]}";
        InputSystem.RegisterLayout(json,"VirtualG923Test",
            new UnityEngine.InputSystem.Layouts.InputDeviceMatcher().WithProduct("Virtual G923 QA"));
        var wheel=(Joystick)InputSystem.AddDevice(new UnityEngine.InputSystem.Layouts.InputDeviceDescription{interfaceName="QA197",product="Virtual G923 QA"});
        Debug.Log($"JOURNEY wheel197 added={wheel.added} enabled={wheel.enabled} focused={Application.isFocused} product={wheel.description.product} display={wheel.displayName} layout={wheel.layout}");
        // The hidden batch window can initially disable devices without background
        // support. Only enable the test fixture, never any user's device.
        if(!wheel.enabled)InputSystem.EnableDevice(wheel);
        yield return Delay(4);
        Debug.Log($"JOURNEY wheel197 ready={wheel.enabled} found={R197Wheel.Connected} trigger={wheel.trigger?.name} hat={wheel["hat"]?.name}");
        Check(R197Wheel.Connected&&R197Wheel.Count==16,"wheel attached");
        Check(R197Wheel.Binding(0)==0&&R197Wheel.Binding(1)==2&&R197Wheel.Binding(8)==2,"defaults");
        var hall=FindObjectOfType<R147Showroom>();
        int slot=S.Car;
        yield return TapWheel197(wheel,"trigger");
        Check(menu.ScreenName=="Cars","wheel confirm");
        if(tag.Contains("Tour")){
            yield return TapWheel197(wheel,"trigger");
            Check(menu.ScreenName=="Grid","wheel enter grid");
            yield return TapWheel197(wheel,"hat/down");
            yield return TapWheel197(wheel,"hat/left");
            yield return TapWheel197(wheel,"hat/up");
            Check(S.Mode==3,"wheel choose roam");
            yield return TapWheel197(wheel,"trigger");
            Check(menu.ScreenName=="Guide","wheel first guide");
            yield return TapWheel197(wheel,"hat/down");
            yield return TapWheel197(wheel,"trigger");
            float expiry=Time.realtimeSinceStartup+35;
            while(!R197Warp.CanWarp&&Time.realtimeSinceStartup<expiry)yield return null;
            menu=FindObjectOfType<R195Menu>();
            Check(R197Warp.CanWarp&&menu&&menu.ScreenName=="Off"&&R164Race.Current.EventMode==3,"wheel arrive at grid");
            if(issues>0){Stop();yield break;}
            yield return TapWheel197(wheel,"button10");
            Check(menu.ScreenName=="Pause"&&Time.timeScale==0&&R196Settings.ReleaseWheel,"wheel pauses and releases force");
            yield return TapWheel197(wheel,"hat/up");yield return TapWheel197(wheel,"hat/up");
            yield return TapWheel197(wheel,"trigger");
            Check(menu.ScreenName=="Warp","wheel transfer page");
            yield return TapWheel197(wheel,"hat/down");
            yield return TapWheel197(wheel,"trigger");
            expiry=Time.realtimeSinceStartup+15;
            while(R197Warp.Busy&&Time.realtimeSinceStartup<expiry)yield return null;
            yield return Delay(5);
            Check(R164Course.PlayerStage==1&&menu.ScreenName=="Off"&&!R197Warp.Failed,"wheel teleports to mountains");
            yield return TapWheel197(wheel,"button9");
            Check(!R196Map.Visible,"wheel map off");
            yield return TapWheel197(wheel,"button9");
            Check(R196Map.Visible,"wheel map on");
            yield return TapWheel197(wheel,"button10");
            yield return TapWheel197(wheel,"hat/up");
            yield return TapWheel197(wheel,"trigger");
            Check(menu.ScreenName=="Leave","wheel leave confirmation");
            if(issues>0){Stop();yield break;}
            yield return TapWheel197(wheel,"hat/up");yield return TapWheel197(wheel,"trigger");
            expiry=Time.realtimeSinceStartup+25;
            while(!FindObjectOfType<R147Showroom>()&&Time.realtimeSinceStartup<expiry)yield return null;
            yield return Delay(24);menu=FindObjectOfType<R195Menu>();
            Check(menu&&menu.ScreenName=="Home"&&S.Finishes==0,"wheel-only showroom loop");
            InputSystem.RemoveDevice(wheel);InputSystem.RemoveLayout("VirtualG923Test");
            Stop();yield break;
        }
        yield return TapWheel197(wheel,"button5",6);
        Check(S.Car==(slot+1)%12,"paddle held single step");
        yield return TapWheel197(wheel,"button6");
        Check(S.Car==slot,"opposite paddle");
        yield return TapWheel197(wheel,"button2");
        Check(hall.Garage.Active==slot&&menu.ScreenName=="Off","wheel workshop");
        yield return TapWheel197(wheel,"hat/down");
        Check(hall.Garage.Row==1,"garage dpad");
        yield return TapWheel197(wheel,"button3");
        yield return Delay(4);
        Check(hall.Garage.Active<0&&menu.ScreenName=="Cars","garage cancel and return");
        yield return TapWheel197(wheel,"button3");
        Check(menu.ScreenName=="Home","wheel back");
        if(issues>0){Stop();yield break;}
        for(int i=0;i<4;i++)yield return TapWheel197(wheel,"hat/down");
        yield return TapWheel197(wheel,"trigger");
        Check(menu.ScreenName=="Options","wheel settings");
        yield return TapWheel197(wheel,"hat/left");
        Shot("Wheel");
        yield return TapWheel197(wheel,"hat/left");
        yield return TapWheel197(wheel,"hat/down");
        yield return TapWheel197(wheel,"trigger");
        Check(R196Settings.Capturing,"entered keyboard remap");
        yield return TapWheel197(wheel,"button3");
        Check(!R196Settings.Capturing&&menu.ScreenName=="Options","wheel releases keyboard remap");
        yield return TapWheel197(wheel,"hat/up");
        yield return TapWheel197(wheel,"hat/right");
        yield return TapWheel197(wheel,"hat/down");
        yield return TapWheel197(wheel,"hat/right");
        Shot("WheelDrive");
        yield return TapWheel197(wheel,"hat/left");
        for(int i=0;i<4;i++)yield return TapWheel197(wheel,"hat/down");
        yield return TapWheel197(wheel,"trigger");
        Check(R197Wheel.Capturing,"capture paddle");
        if(issues>0){Stop();yield break;}
        yield return TapWheel197(wheel,"button5");
        Check(!R197Wheel.Capturing&&R197Wheel.Value(3)=="B04"&&R197Wheel.Value(4)=="B05","conflict swapped");
        for(int i=0;i<5;i++)yield return TapWheel197(wheel,"hat/down");
        yield return TapWheel197(wheel,"trigger");
        R197Wheel.Reload();
        Check(R197Wheel.Binding(3)==4&&R197Wheel.Binding(4)==5&&File.Exists(Path.Combine(S.TestDirectory,"g923-v1.json")),"binding saved and reloaded");
        yield return TapWheel197(wheel,"button3");
        Check(menu.ScreenName=="Home","return from wheel setup");
        yield return TapWheel197(wheel,"button5");
        Check(S.Car==(slot+11)%12,"remapped paddle active");
        yield return TapWheel197(wheel,"button6");
        for(int i=0;i<2;i++)yield return TapWheel197(wheel,"hat/up");
        yield return TapWheel197(wheel,"trigger");
        Check(menu.ScreenName=="Off"&&!S.Blocked,"walk with wheel");
        var testObject=new GameObject("Temporary isolated G923 input");
        var input=testObject.AddComponent<G923DriverInput>();
        var cold=input.Read();
        Check(input.IsAvailable&&!input.IsActive&&cold.Throttle==0&&cold.Brake==0,"first pedal packet guarded");
        yield return VirtualAxes198(wheel,.6f,-1,1);
        var guarded=input.Read();
        Check(!input.IsActive&&guarded.Throttle==0&&guarded.Steer==0,"held accelerator at hot plug must stay disarmed");
        yield return VirtualAxes198(wheel,0,1,1);
        var neutral=input.Read();
        Check(input.IsActive&&neutral.Throttle==0&&neutral.Brake==0&&Mathf.Abs(neutral.Steer)<.01f,"released pedals arm mapped inputs");
        using(StateEvent.From(wheel,out var packet)){
            ((UnityEngine.InputSystem.Controls.AxisControl)wheel["z"]).WriteValueIntoEvent(-1f,packet);
            ((UnityEngine.InputSystem.Controls.AxisControl)wheel["rz"]).WriteValueIntoEvent(1f,packet);
            ((UnityEngine.InputSystem.Controls.ButtonControl)wheel["button3"]).WriteValueIntoEvent(1f,packet);
            ((UnityEngine.InputSystem.Controls.ButtonControl)wheel["button4"]).WriteValueIntoEvent(1f,packet);
            InputSystem.QueueEvent(packet);
        }
        yield return Delay(2);
        var hot=input.Read();
        Check(input.IsActive&&hot.Handbrake&&hot.Boost&&hot.Throttle>.95f&&hot.Brake<.01f,"G923 pedals handbrake boost");
        yield return TapWheel197(wheel,"button10");
        Check(menu.ScreenName=="Home"&&S.Blocked&&R196Settings.ReleaseWheel,"options opens menu force guard");
        Check(!input.Read().Handbrake&&!input.Read().Boost&&input.Read().Throttle==0,"menu drive suppression");
        yield return TapWheel197(wheel,"hat/down");
        yield return TapWheel197(wheel,"hat/down");
        yield return TapWheel197(wheel,"trigger");
        yield return Delay(3);
        var continued=input.Read();
        Check(menu.ScreenName=="Off"&&!S.Blocked&&!continued.Handbrake&&!continued.Boost,"menu hold does not start drift");
        using(StateEvent.From(wheel,out var released)){
            ((UnityEngine.InputSystem.Controls.ButtonControl)wheel["button3"]).WriteValueIntoEvent(0f,released);
            ((UnityEngine.InputSystem.Controls.ButtonControl)wheel["button4"]).WriteValueIntoEvent(0f,released);
            InputSystem.QueueEvent(released);
        }
        yield return Delay(2);
        using(StateEvent.From(wheel,out var downAgain)){
            ((UnityEngine.InputSystem.Controls.ButtonControl)wheel["button3"]).WriteValueIntoEvent(1f,downAgain);
            InputSystem.QueueEvent(downAgain);
        }
        yield return Delay(2);
        Check(input.Read().Handbrake&&!input.Read().Boost,"handbrake works on fresh press");
        R197Wheel.Begin();R197Wheel.Capture(8);
        InputSystem.RemoveDevice(wheel);
        yield return Delay(2);
        Check(!R197Wheel.Connected&&!input.IsAvailable&&!R197Wheel.Capturing&&!R197Wheel.Poll(),"unplug cancels capture");
        Destroy(testObject);InputSystem.RemoveLayout("VirtualG923Test");
        Stop();
    }


    IEnumerator Desert198(){
        int index=1;
        if((uint)index>=7||!menu){Check(false,"invalid practice or home");Stop();yield break;}
        int normal=S.Mode,finishes=S.Finishes,wins=S.Wins;
        mode=3;
        yield return Tap(Key.DownArrow);
        yield return TestKey(Key.Enter,"Tracks");
        yield return Tap(Key.UpArrow);
        Shot("Route");yield return TestKey(Key.Enter,"Cars");
        Check(R198Desert.Active&&R196Practice.Active&&R196Practice.Stage==index,"selected segment "+index);
        yield return TestKey(Key.Enter,"Grid");
        if(issues!=0){Stop();yield break;}
        int slot=S.Car,weather=S.Weather;
        var records=new float[3];
        for(int k=0;k<3;k++)records[k]=R195Event.Best(k,slot,weather,S.Field,S.Difficulty,S.Contact);
        bool first=!S.Guided;
        yield return Tap(Key.Enter);
        if(first){
            Check(menu&&menu.ScreenName=="Guide","practice first run guide");
            if(issues!=0){Stop();yield break;}
            yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        }
        string route=Path.Combine(folder,"routeL.csv");
        if(!File.Exists(route)){Check(false,"routeL.csv missing");Stop();yield break;}
        foreach(string row in File.ReadLines(route)){
            var f=row.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        R164Race previous=null;
        for(int attempt=0;attempt<2;attempt++){
            float deadline=Time.realtimeSinceStartup+36;
            while(Time.realtimeSinceStartup<deadline){
                if(R164Race.Current&&R164Race.Current!=previous&&R164Course.Ready&&
                   (R196Practice.Failed||(R196Practice.Ready&&!R148Drive.Starting&&!S.Blocked)))break;
                yield return null;
            }
            yield return Delay(14);
            menu=FindObjectOfType<R195Menu>();
            var race=R164Race.Current;
            var roster=FindObjectOfType<PlayerVehicleSwitcher>();
            Check(menu&&menu.ScreenName=="Off"&&race&&race!=previous&&roster&&roster.CurrentCar&&
                  R196Practice.Ready&&!R196Practice.Failed&&!R196Practice.Completed&&!R148Drive.Starting&&
                  R196Practice.Stage==index&&Time.timeScale>0&&!S.Blocked,
                  $"practice ready stage={index} attempt={attempt} scene={SceneManager.GetActiveScene().name} page={(menu?menu.ScreenName:"missing")} actual={R164Course.PlayerMetres:F2}");
            if(issues!=0){Stop();yield break;}
            car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
            float from=R196Practice.StartFor(index),to=R196Practice.EndFor(index);
            Check(rb&&R164Course.PlayerStage==index&&Mathf.Abs(R164Course.PlayerMetres-from)<2&&
                  Vector3.Distance(car.transform.position,R164Course.Point(from))<5&&to>from+1000,
                  $"practice grid metres={R164Course.PlayerMetres:F2} target={from:F2} end={to:F2}");
            Check(race.Practising&&!race.Started&&!race.Finished&&race.GridHeld&&race.EventMode==3&&
                  race.Elapsed==0&&race.CompletedStages==0&&R164Race.FieldSize==1&&!R162Rivals.Current&&
                  race.Slot==slot&&R170Weather.Mode==weather&&!S.Recovered,
                  $"practice interlock solo car={race.Slot} mode={race.EventMode} slot={slot} weather={R170Weather.Mode}");
            Check(!GameObject.Find("AI Car 1")&&!GameObject.Find("AI Car 2")&&!GameObject.Find("AI Car 3"),
                  "legacy city opponents inactive");
            Check(R198Desert.Active&&SceneManager.GetSceneByName("Desert_Crimson_Track").isLoaded&&to-from==5200,"desert scene and distance");
            for(int q=612;q<3445;q++){line[q]=R164Course.Point(2*q);limit[q]=R164Course.SpeedLimit(2*q);}
            this.index=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);
            bool rescueDesert=false;int nextShot=0;float[] targets={360,1620,3110,4320};
            Check(this.index>=0&&this.index<line.Count&&stages[this.index]==index,"route index="+this.index);
            if(issues!=0){Stop();yield break;}
            best=this.index;bestT=Time.time;j=0;
            Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
            bool closeChart=false,shot=false,relocated=false;
            deadline=Time.realtimeSinceStartup+75;
            while(Time.realtimeSinceStartup<deadline&&race&&!R196Practice.Completed&&!R196Practice.Failed){
                if(race.Started&&R164Course.Relocated)relocated=true;
                if(attempt==1&&!rescueDesert&&race.Started&&R164Course.PlayerMetres>from+750){
                    rescueDesert=true;
                    yield return TestKey(Key.Escape,"Pause");
                    yield return Down(1);yield return TestKey(Key.Enter,"Off");
                    yield return Delay(25);
                    Check(S.Recovered&&R195Recovery.Current.Resets==1&&R198Desert.Active&&R164Course.PlayerMetres>from+500,"reset on desert surface");
                    best=this.index=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);bestT=Time.time;
                }
                if(attempt==0&&nextShot<4&&R164Course.PlayerMetres-from>targets[nextShot]){
                    yield return new WaitForEndOfFrame();Shot("Sector"+nextShot++);
                }
                if(index>=5&&!closeChart&&race.Started&&j%8==0){
                    var forkMap=FindObjectOfType<R196Map>();
                    if(forkMap&&forkMap.Showing&&forkMap.ChartId==index+2){
                        closeChart=true;yield return new WaitForEndOfFrame();Shot("Fork");
                    }
                }
                if(!shot&&attempt==0&&R164Course.PlayerMetres>from+(to-from)*.34f){
                    shot=true;yield return new WaitForEndOfFrame();
                    var minimap=FindObjectOfType<R196Map>();
                    Check(minimap&&minimap.Showing&&minimap.ChartId>=0,"practice map "+(minimap?minimap.ChartId:-1));
                    Shot("Practice");
                }
                if(Time.time-bestT>=21||j>15000)break;
                yield return null;
            }
            driving=false;Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=0;Application.targetFrameRate=90;
            yield return Delay(14);
            Check(race&&race.Started&&R196Practice.Completed&&menu&&menu.ScreenName=="Segment"&&Time.timeScale==0,
                  $"practice result stage={index} metre={R164Course.PlayerMetres:F2} seconds={R196Practice.Elapsed:F3} ticks={j} page={(menu?menu.ScreenName:"missing")}");
            if(issues!=0){Stop();yield break;}
            Check((attempt==0?!relocated:rescueDesert)&&R195Recovery.Current&&R195Recovery.Current.Resets==attempt&& R164Course.PlayerMetres>=to-.01f&&
                  R164Course.PlayerMetres<=to+10&&Mathf.Abs(race.Progress-to)<.02f&&R196Practice.Elapsed>(to-from)/120f,
                  attempt==0?"continuous desert on wheels":"retry with one manual reset");
            Check(race.Practising&&!race.Finished&&!race.NewBest&&race.CompletedStages==1&&
                  race.FinishCues==1&&!R164Course.ValidRun&&(!R164Finish.Current||!R164Finish.Current.Crossed)&&
                  S.Finishes==finishes&&S.Wins==wins,"no full race finish or parking");
            for(int k=0;k<3;k++)
                Check(records[k]==R195Event.Best(k,slot,weather,S.Field,S.Difficulty,S.Contact),"unchanged record mode "+k);
            if(index>=5)Check(closeChart,"local map on split");
            if(attempt==0)Shot("Segment");
            if(issues!=0){Stop();yield break;}
            if(attempt==0){
                previous=race;
                yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
            }
        }
        yield return Tap(Key.Enter);
        float back=Time.realtimeSinceStartup+28;
        while(Time.realtimeSinceStartup<back&&!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(30);
        menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&Time.timeScale==1&&!AudioListener.pause&&
              !R198Desert.Active&&!R196Practice.Active&&!R196Practice.Completed&&!R196Practice.Ready&&S.Mode==normal&&
              S.Car==slot&&S.Finishes==finishes&&S.Wins==wins,"practice returned to regular menu mode="+S.Mode);
        Stop();
    }
    IEnumerator Music198(){
        string dir=Path.Combine(S.TestDirectory,"Music input #198");
        Directory.CreateDirectory(dir);
        foreach(var fn in new[]{"Alpha 1.wav","试音 2.wav"}){
            using(var w=new BinaryWriter(File.Create(Path.Combine(dir,fn)))){
                int n=16000*2*6;
                w.Write(0x46464952);w.Write(36+n);w.Write(0x45564157);
                w.Write(0x20746d66);w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(16000);w.Write(32000);w.Write((short)2);w.Write((short)16);
                w.Write(0x61746164);w.Write(n);w.Write(new byte[n]);
            }
        }
        yield return Down(4);yield return TestKey(Key.Enter,"Options");yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Library");
        Check(!R198Music.ChangeFolder("https://invalid.invalid")&&R198Music.ChangeFolder(dir)&&R198Music.Active&&R198Music.Count==2,"local-only playlist scan");
        yield return Down(3);yield return Tap(Key.Enter);
        Check(R198Music.Count==1,"remove");
        yield return Tap(Key.Enter);yield return Down(1);yield return Tap(Key.RightArrow);yield return Down(1);yield return Tap(Key.LeftArrow);
        Check(R198Music.Mode==1&&R198Music.Gain==75&&R198Music.Count==2,"gain repeat add");
        yield return Tap(Key.UpArrow);yield return Tap(Key.LeftArrow);Shot("Library");
        yield return TestKey(Key.Escape,"Options");yield return TestKey(Key.Escape,"Home");
        yield return Down(3);yield return TestKey(Key.Enter,"Cars");yield return TestKey(Key.Enter,"Grid");
        S.Guided=true;yield return Tap(Key.Enter);
        float until=Time.realtimeSinceStartup+40;
        R09Soundscape deck=null;
        while(Time.realtimeSinceStartup<until){
            deck=FindObjectOfType<R09Soundscape>();
            if(deck&&R198Music.Active&&deck.TrackSeconds>.1f)break;
            yield return null;
        }
        Check(deck&&R198Music.Active&&deck.TrackCount==2&&Mathf.Abs(deck.TrackDuration-6)<.1f&&deck.TrackSeconds>0,"local audio after ignition");
        if(!deck){Stop();yield break;}
        string song=deck.TrackTitle;
        deck.NextTrack();yield return Delay(45);
        Check(R198Music.Active&&deck.TrackTitle!=song&&deck.TrackSeconds>0,"local next "+deck.TrackTitle);
        deck.PreviousTrack();yield return Delay(45);
        Check(deck.TrackTitle==song&&deck.TrackSeconds>0,"local previous");
        yield return new WaitForSecondsRealtime(6.3f);
        Check(R198Music.Active&&deck.TrackTitle!=song,"natural end");
        R198Music.Edit(0,1,0);yield return Delay(25);
        Check(!R198Music.Active&&deck.TrackCount==4&&deck.TrackDuration>0,"restore default deck");
        float end=Time.realtimeSinceStartup+14;
        while(Time.realtimeSinceStartup<end&&(!R164Race.Current.Started||R164Race.Current.Elapsed<.7f)){
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));yield return null;
        }
        InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
        Check(R164Race.Current.Started&&R198History.Count==1,"race on disk before quitting in motion");
        Stop();
    }

    IEnumerator Practice198(){
        int index=tag.Length>8&&char.IsDigit(tag[8])?tag[8]-'0':0;
        if((uint)index>=7||!menu){Check(false,"invalid practice or home");Stop();yield break;}
        int normal=S.Mode,finishes=S.Finishes,wins=S.Wins;
        mode=3;
        yield return Tap(Key.DownArrow);
        yield return TestKey(Key.Enter,"Tracks");
        for(int k=0;k<=index;k++)yield return Tap(Key.DownArrow);
        Shot("Route");yield return TestKey(Key.Enter,"Cars");
        Check(R196Practice.Active&&R196Practice.Stage==index,"selected segment "+index);
        yield return TestKey(Key.Enter,"Grid");
        if(issues!=0){Stop();yield break;}
        int slot=S.Car,weather=S.Weather;
        int alpha=R197Ghost.Opacity;
        yield return Down(2);yield return Tap(Key.LeftArrow);
        Check(!R197Ghost.Enabled,"practice hide");
        yield return Tap(Key.RightArrow);yield return Down(1);
        yield return Tap(Key.LeftArrow);Check(R197Ghost.Enabled&&R197Ghost.Opacity==alpha-10,"practice opacity step");
        yield return Tap(Key.RightArrow);Check(R197Ghost.Opacity==alpha,"practice opacity restored");
        Shot("PracticeGrid");for(int n=0;n<3;n++)yield return Tap(Key.UpArrow);
        if(issues!=0){Stop();yield break;}
        var records=new float[3];
        for(int k=0;k<3;k++)records[k]=R195Event.Best(k,slot,weather,S.Field,S.Difficulty,S.Contact);
        bool first=!S.Guided;
        yield return Tap(Key.Enter);
        if(first){
            Check(menu&&menu.ScreenName=="Guide","practice first run guide");
            if(issues!=0){Stop();yield break;}
            yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        }
        string route=Path.Combine(folder,"routeL.csv");
        if(!File.Exists(route)){Check(false,"routeL.csv missing");Stop();yield break;}
        foreach(string row in File.ReadLines(route)){
            var f=row.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        R164Race previous=null;
        string file=Path.Combine(S.TestDirectory,"Ghosts","slot_"+slot.ToString("D2")+"_weather_"+weather+"_leg_"+index+".bin");
        int runs=index==0?3:2;
        byte[] retained=null;
        float prior=-1;
        for(int attempt=0;attempt<runs;attempt++){
            float deadline=Time.realtimeSinceStartup+36;
            while(Time.realtimeSinceStartup<deadline){
                if(R164Race.Current&&R164Race.Current!=previous&&R164Course.Ready&&
                   (R196Practice.Failed||(R196Practice.Ready&&!R148Drive.Starting&&!S.Blocked)))break;
                yield return null;
            }
            yield return Delay(14);
            menu=FindObjectOfType<R195Menu>();
            var race=R164Race.Current;
            var roster=FindObjectOfType<PlayerVehicleSwitcher>();
            Check(menu&&menu.ScreenName=="Off"&&race&&race!=previous&&roster&&roster.CurrentCar&&
                  R196Practice.Ready&&!R196Practice.Failed&&!R196Practice.Completed&&!R148Drive.Starting&&
                  R196Practice.Stage==index&&Time.timeScale>0&&!S.Blocked,
                  $"practice ready stage={index} attempt={attempt} scene={SceneManager.GetActiveScene().name} page={(menu?menu.ScreenName:"missing")} actual={R164Course.PlayerMetres:F2}");
            if(issues!=0){Stop();yield break;}
            car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
            float from=R196Practice.StartFor(index),to=R196Practice.EndFor(index);
            Check(rb&&R164Course.PlayerStage==index&&Mathf.Abs(R164Course.PlayerMetres-from)<2&&
                  Vector3.Distance(car.transform.position,R164Course.Point(from))<5&&to>from+1000,
                  $"practice grid metres={R164Course.PlayerMetres:F2} target={from:F2} end={to:F2}");
            Check(race.Practising&&!race.Started&&!race.Finished&&race.GridHeld&&race.EventMode==3&&
                  race.Elapsed==0&&race.CompletedStages==0&&R164Race.FieldSize==1&&!R162Rivals.Current&&
                  race.Slot==slot&&R170Weather.Mode==weather&&!S.Recovered,
                  $"practice interlock solo car={race.Slot} mode={race.EventMode} slot={slot} weather={R170Weather.Mode}");
            Check(!GameObject.Find("AI Car 1")&&!GameObject.Find("AI Car 2")&&!GameObject.Find("AI Car 3"),
                  "legacy city opponents inactive");
            this.index=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);
            Check(this.index>=0&&this.index<line.Count&&stages[this.index]==index,"route index="+this.index);
            if(issues!=0){Stop();yield break;}
            Check(R197Ghost.SampleCount==0&&!R197Ghost.Visible&&!R197Ghost.HasDelta&&R197Ghost.HasGhost==(attempt!=0),"reference waits for start");
            if(attempt>0)Check(Mathf.Abs(R197Ghost.BestTime-prior)<.002f,"loaded previous practice reference");
            lag197=attempt==1;
            best=this.index;bestT=Time.time;j=0;
            Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
            int visible=0,compared=0,wrongStage=0;
            bool pause=false,started=false,bodyChecked=false,reset=false;
            bool closeChart=false,shot=false,relocated=false;
            deadline=Time.realtimeSinceStartup+75;
            while(Time.realtimeSinceStartup<deadline&&race&&!R196Practice.Completed&&!R196Practice.Failed){
                if(race.Started&&R164Course.Relocated)relocated=true;
                if(!started&&race.Started){
                    started=true;
                    yield return new WaitForEndOfFrame();
                    Check(race.Elapsed<.06f&&R197Ghost.SampleCount==1,"same frame launch");
                }
                if(attempt==1&&race.Started){
                    if(R197Ghost.HasDelta&&R197Ghost.Delta>.02f)compared++;
                    if(R197Ghost.Visible){
                        visible++;
                        if(R197Ghost.GhostStage!=index)wrongStage++;
                        if(!bodyChecked&&R197Ghost.HasDelta&&R164Course.PlayerMetres>from+8f&&race.Elapsed>2f){
                            bodyChecked=true;yield return new WaitForEndOfFrame();Shot("Follow");
                            R197Ghost.Opacity=0;yield return Delay(3);
                            Check(!R197Ghost.Visible&&R197Ghost.HasGhost&&R197Ghost.HasDelta,$"opacity zero keeps timing t={race.Elapsed} s={R164Course.PlayerMetres} visible={R197Ghost.Visible} compare={R197Ghost.HasDelta}");
                            R197Ghost.Opacity=alpha;yield return Delay(3);
                        }
                    }
                    if(!pause&&bodyChecked&&race.Elapsed>5f){
                        pause=true;yield return TestKey(Key.Escape,"Pause");
                        int held=R197Ghost.SampleCount;float t0=race.Elapsed;
                        yield return Delay(6);
                        Check(t0==race.Elapsed&&!R197Ghost.Visible&&held==R197Ghost.SampleCount,"paused practice clock and capture");
                        yield return TestKey(Key.Escape,"Off");bestT=Time.time;
                    }
                }
                if(attempt==2&&!reset&&race.Started&&race.Elapsed>4){
                    reset=true;
                    yield return TestKey(Key.Escape,"Pause");
                    yield return Down(1);yield return TestKey(Key.Enter,"Off");
                    yield return Delay(25);
                    Check(S.Recovered&&R195Recovery.Current.Resets==1&&!R197Ghost.Visible,"manual rescue disqualifies ghost");
                    best=this.index=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);bestT=Time.time;
                }
                if(index>=5&&!closeChart&&race.Started&&j%8==0){
                    var forkMap=FindObjectOfType<R196Map>();
                    if(forkMap&&forkMap.Showing&&forkMap.ChartId==index+2){
                        closeChart=true;yield return new WaitForEndOfFrame();Shot("Fork");
                    }
                }
                if(!shot&&attempt==0&&R164Course.PlayerMetres>from+(to-from)*.34f){
                    shot=true;yield return new WaitForEndOfFrame();
                    var minimap=FindObjectOfType<R196Map>();
                    Check(minimap&&minimap.Showing&&minimap.ChartId>=0,"practice map "+(minimap?minimap.ChartId:-1));
                    Shot("Practice");
                }
                if(Time.time-bestT>=21||j>15000)break;
                yield return null;
            }
            driving=false;Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=0;Application.targetFrameRate=90;
            yield return Delay(14);
            Check(race&&race.Started&&R196Practice.Completed&&menu&&menu.ScreenName=="Segment"&&Time.timeScale==0,
                  $"practice result stage={index} metre={R164Course.PlayerMetres:F2} seconds={R196Practice.Elapsed:F3} ticks={j} page={(menu?menu.ScreenName:"missing")}");
            if(issues!=0){Stop();yield break;}
            Check((attempt==2||!relocated)&&R195Recovery.Current&&R195Recovery.Current.Resets==(attempt==2?1:0)&&R164Course.PlayerMetres>=to-.01f&&
                  R164Course.PlayerMetres<=to+10&&Mathf.Abs(race.Progress-to)<.02f&&R196Practice.Elapsed>(to-from)/120f,
                  "interpolated practice finish");
            Check(race.Practising&&!race.Finished&&!race.NewBest&&race.CompletedStages==1&&
                  race.FinishCues==1&&!R164Course.ValidRun&&(!R164Finish.Current||!R164Finish.Current.Crossed)&&
                  S.Finishes==finishes&&S.Wins==wins,"no full race finish or parking");
            for(int k=0;k<3;k++)
                Check(records[k]==R195Event.Best(k,slot,weather,S.Field,S.Difficulty,S.Contact),"unchanged record mode "+k);
            if(index>=5)Check(closeChart,"local map on split");
            Check(R197Ghost.Preview(slot,weather)<0&&R197Ghost.Preview(slot,weather,(index+1)%7)<0&&
                R197Ghost.Preview(slot,(weather+1)%5,index)<0&&R197Ghost.Preview((slot+1)%12,weather,index)<0,"isolated trial weather vehicle segment");
            if(attempt==0){
                Shot("Segment");
                Check(R197Ghost.Saved&&R197Ghost.SampleCount>100&&File.Exists(file)&&File.Exists(file+".bak"),"practice trajectory saved "+R197Ghost.Status);
                if(issues!=0){Stop();yield break;}
                retained=File.ReadAllBytes(file);prior=race.Elapsed;
            }else if(attempt==1){
                Shot("Replay");
                Check(visible>20&&compared>20&&wrongStage==0&&pause,$"practice playback visible={visible} compare={compared} wrong={wrongStage}");
                Check(R197Ghost.HasDelta&&Mathf.Abs(R197Ghost.Delta-(race.Elapsed-prior))<.002f,"sector matched delta "+R197Ghost.Delta);
                Check(R197Ghost.Saved==(race.Elapsed<prior),"faster only comparison "+R197Ghost.Status);
                if(!R197Ghost.Saved)Check(retained.SequenceEqual(File.ReadAllBytes(file)),"slower practice keeps original");
                retained=File.ReadAllBytes(file);prior=Mathf.Min(prior,race.Elapsed);
            }else{
                Check(reset&&!R197Ghost.Saved&&retained.SequenceEqual(File.ReadAllBytes(file)),"rescue cannot replace practice best");
            }
            Check(Mathf.Abs(R197Ghost.Preview(slot,weather,index)-prior)<.002f,"segment time on disk");
            if(issues!=0){Stop();yield break;}
            if(attempt<runs-1){
                previous=race;
                yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
            }
        }
        yield return Tap(Key.Enter);
        float back=Time.realtimeSinceStartup+28;
        while(Time.realtimeSinceStartup<back&&!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(30);
        menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&Time.timeScale==1&&!AudioListener.pause&&
              !R196Practice.Active&&!R196Practice.Completed&&!R196Practice.Ready&&S.Mode==normal&&
              S.Car==slot&&S.Finishes==finishes&&S.Wins==wins,"practice returned to regular menu mode="+S.Mode);
        Stop();
    }


    IEnumerator Campaign198(){
        mode=0;
        Check(!R198Campaign.Active&&R198Campaign.Level==1&&R198Campaign.XP==0&&R198Campaign.Available==3&&
            R196Career.TaskCount==12&&R196Career.BadgeCount==16&&R196Career.UnlockedCount==0,"fresh career");
        if(issues!=0){Stop();yield break;}
        yield return TestKey(Key.Enter,"Cars");
        for(int i=0;i<12;i++){
            Check(S.Car==i&&R198Campaign.Allowed(i),"ordinary roster "+i);
            yield return Tap(Key.RightArrow);
        }
        for(int i=0;i<3;i++)yield return Tap(Key.RightArrow);
        Check(S.Car==3,"ordinary hypercar selected");
        yield return TestKey(Key.Escape,"Home");
        yield return Down(3);yield return TestKey(Key.Enter,"Career");
        yield return TestKey(Key.Enter,"Tasks");
        yield return Down(6);Shot("Tasks12");
        yield return TestKey(Key.Enter,"Cars");
        Check(R196Career.Selected==6&&S.Mode==0&&S.Field==8&&R196Career.Fits(6)&&!R198Campaign.Active,"eight-car preset");
        yield return TestKey(Key.Escape,"Home");
        yield return Down(3);yield return TestKey(Key.Enter,"Career");
        yield return TestKey(Key.Enter,"Tasks");
        for(int i=0;i<6;i++)yield return Tap(Key.UpArrow);
        yield return TestKey(Key.Enter,"Cars");
        Check(R196Career.Selected==0&&S.Car==3&&!R198Campaign.Active,"return to first task");
        yield return TestKey(Key.Escape,"Home");
        yield return Down(3);yield return TestKey(Key.Enter,"Career");
        yield return Down(1);yield return TestKey(Key.Enter,"Badges");Shot("Badges1");
        yield return Down(1);yield return Tap(Key.RightArrow);Shot("Badges2");
        Check(FindObjectsOfType<UnityEngine.UI.Text>().Any(t=>t.text==R196Career.BadgeName(15)),"second page visible");
        yield return Tap(Key.LeftArrow);
        Check(FindObjectsOfType<UnityEngine.UI.Text>().Any(t=>t.text==R196Career.BadgeName(0)),"first page restored");
        yield return TestKey(Key.Escape,"Career");yield return Down(3);
        yield return TestKey(Key.Enter,"Campaign");Shot("Garage");
        yield return TestKey(Key.Enter,"Cars");
        Check(S.Car==0&&R198Campaign.Active&&S.Mode==0&&!R198Campaign.Allowed(3),"locked selection falls back to 812");
        foreach(int target in new[]{5,9,0}){
            yield return Tap(Key.RightArrow);
            Check(S.Car==target&&R198Campaign.Active&&R198Campaign.Allowed(target),"filtered slot "+target);
        }
        yield return TestKey(Key.Enter,"Grid");Shot("CampaignGrid");
        yield return Down(1);yield return TestKey(Key.Enter,"Grid");
        Check(S.Mode==0&&R198Campaign.Active,"championship rules cannot be switched to solo");
        yield return TestKey(Key.Escape,"Cars");yield return Tap(Key.LeftArrow);
        Check(R198Campaign.Active&&S.Car==9,"back from grid keeps campaign filter");
        yield return Tap(Key.RightArrow);yield return TestKey(Key.Escape,"Campaign");
        Check(!R198Campaign.Active&&R198Campaign.Allowed(3),"exiting championship clears selection guard");
        Check(File.Exists(Path.Combine(S.TestDirectory,"progress-v2.json"))&&
            File.Exists(Path.Combine(S.TestDirectory,"progress-v2.json.bak"))&&!R196Career.Failed,"atomic task save");
        if(!tag.Contains("Full")||issues!=0){Stop();yield break;}
        int field=tag.Contains("Full4")?4:tag.Contains("Full6")?6:8;
        yield return TestKey(Key.Enter,"Cars");yield return TestKey(Key.Enter,"Grid");
        yield return Pit198();
        Check(S.Mode==0&&S.Field==field&&S.Car==0&&R198Campaign.Active,"championship grid "+field);
        if(issues!=0){Stop();yield break;}
        bool first=!S.Guided;
        yield return Tap(Key.Enter);
        if(first){
            Check(menu&&menu.ScreenName=="Guide","first run guide");
            yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        }
        while(!SceneManager.GetSceneByName(R147Showroom.Race).isLoaded)yield return null;
        while(R148Drive.Starting||!R164Course.Ready||!SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded)yield return null;
        yield return Delay(20);
        menu=FindObjectOfType<R195Menu>();
        var race=R164Race.Current;
        var roster=FindObjectOfType<PlayerVehicleSwitcher>();
        Check(menu&&menu.ScreenName=="Off"&&roster&&race&&race.EventMode==0&&
            R164Race.FieldSize==field&&R162Rivals.Current&&R162Rivals.Current.Count==field-1&&
            R198Campaign.Active&&S.Car==0&&roster.CurrentIndex==0,"race retained championship state and field");
        if(issues!=0){Stop();yield break;}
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
        int prize=100+R164Race.Difficulty*10+(race.Position==1?40:race.Position<=3?20:0);
        Check(menu.ScreenName=="Results"&&race.Finished&&race.CompletedStages==7&&R164Course.ValidRun&&
            S.Finishes==1&&R196Career.Won&&R196Career.TaskWins(0)==1&&R196Career.JustEarned(13),"formal career finish "+R196Career.Summary);
        Check(R198Campaign.XP==prize&&R198Campaign.Level==2&&R198Campaign.Available==5&&
            R198Campaign.Allowed(1)&&!R198Campaign.Allowed(3)&&R196Career.Summary.Contains("XP"),"championship progression "+R198Campaign.Summary);
        Shot("CareerResults");
        yield return Pit198(race);
        yield return Tap(Key.Enter);
        while(!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(30);menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&!R198Campaign.Active&&R198Campaign.XP==prize&&R198Campaign.Allowed(3),"unrestricted return");
        yield return Down(3);yield return TestKey(Key.Enter,"Career");
        yield return Down(1);yield return TestKey(Key.Enter,"Badges");
        yield return Down(1);yield return Tap(Key.RightArrow);Shot("NewBadges");
        Check(R196Career.JustEarned(13),"badge highlight after scene change");
        yield return TestKey(Key.Escape,"Career");yield return Down(3);yield return TestKey(Key.Enter,"Campaign");Shot("Garage2");
        yield return TestKey(Key.Enter,"Cars");yield return Tap(Key.RightArrow);
        Check(S.Car==1&&R198Campaign.Active&&R198Campaign.XP==prize,"newly unlocked V8 selectable");
        Stop();
    }

    IEnumerator Pit198(R164Race run=null){
        // Before the green: check all three grid sizes. CampaignFull4 / 6 / 8
        // then race the requested size through the existing Full route.
        int field=tag.Contains("Pit4")||tag.Contains("Full4")?4:tag.Contains("Pit6")||tag.Contains("Full6")?6:8;
        string Label198(UnityEngine.UI.Text[] all,int x,int y){
            var t=all.FirstOrDefault(v=>v.rectTransform.anchoredPosition==new Vector2(x,-y));
            return t?t.text:"<missing>";
        }
        if(!run){
            Check(menu&&menu.ScreenName=="Grid"&&S.Mode==0,"grid for lineup");
            foreach(int count in new[]{4,6,8}){
                yield return Down(3);
                for(int tries=0;S.Field!=count&&tries<3;tries++)yield return Tap(Key.RightArrow);
                Check(S.Field==count,"lineup count="+count);
                yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
                yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Lineup");
                if(menu.ScreenName!="Lineup")yield break;
                var labels=GameObject.Find("R195 • Race centre").GetComponentsInChildren<UnityEngine.UI.Text>();
                int player=count==8?4:3;
                var rosterNames=new HashSet<string>();
                for(int k=1;k<=count;k++){
                    int id=k==player?-1:k<player?k-1:k-2;
                    int y=250+(k-1)*54;
                    string driver=Label198(labels,246,y);
                    bool identity=id==-1?driver=="你":driver.Contains("#"+R162Rivals.NumberFor(id))&&driver.Contains(R198Drivers.Name(id));
                    Check(Label198(labels,104,y)=="P"+k&&identity&&rosterNames.Add(driver)&&
                        Label198(labels,622,y)==R198Drivers.Car(id)&&Label198(labels,1094,y)==R198Drivers.Approach(id),
                        "lineup "+count+" P"+k+" "+driver);
                }
                Check(Label198(labels,104,250+count*54)=="<missing>","no extra lineup rows "+count);
                Shot("Lineup"+count);yield return TestKey(Key.Escape,"Grid");
            }
            if(S.Field!=field){
                yield return Down(3);
                for(int tries=0;S.Field!=field&&tries<3;tries++)yield return Tap(Key.RightArrow);
                yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
            }
            Check(S.Field==field,"field selected for race "+field);
            yield break;
        }
        Check(run.Finished&&run.EventMode==0&&R164Race.FieldSize==field,"podium field and finish "+field);
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Podium");
        if(menu.ScreenName!="Podium")yield break;
        float until=Time.realtimeSinceStartup+16;
        while(run.Finishers<3&&Time.realtimeSinceStartup<until)yield return null;
        yield return Delay(3);
        var texts=GameObject.Find("R195 • Race centre").GetComponentsInChildren<UnityEngine.UI.Text>();
        var ids=new HashSet<int>();
        int playerPos=0,finishers=0;
        float previous=-1;
        for(int k=1;k<=field;k++){
            int id=run.StandingDriver(k);
            float t=run.StandingTime(k);
            Check(id>=-1&&id<field-1&&ids.Add(id),"valid unique driver "+id+" at P"+k);
            if(id==-1)playerPos=k;
            if(t>=0){
                finishers++;
                Check(k==finishers&&t>=previous,"finishing order "+k+" t="+t);
                previous=t;
            }
            if(k<=3){
                int x=k==1?565:k==2?74:1056,y=k==1?251:k==2?318:354;
                string shown=Label198(texts,x+26,y+128);
                int ms=Mathf.RoundToInt(Mathf.Max(0,t)*1000);
                string stamp=(ms/60000).ToString("00")+":"+((ms/1000)%60).ToString("00")+"."+(ms%1000).ToString("000");
                Check(Label198(texts,x+28,y+28)=="0"+k&&shown==(t<0?"在途":R198Drivers.Name(id))&&
                    Label198(texts,x+25,y+190)==(t<0?"—":R198Drivers.Car(id))&&Label198(texts,x+26,y+231)==(t<0?"":stamp),
                    "podium P"+k+" "+shown+" "+stamp);
            }
        }
        Check(playerPos==run.Position&&playerPos>=1&&Mathf.Abs(run.StandingTime(playerPos)-run.Elapsed)<.001f&&
            finishers==run.Finishers,"rank="+run.Position+" player="+playerPos+" finishers="+finishers);
        Check(run.StandingDriver(field+1)==-2&&run.StandingTime(field+1)<0,"no results outside field");
        var entry=R198History.At(0);
        Check(entry!=null&&entry.career&&entry.outcome==R198History.Outcome.Finish&&entry.field==field&&entry.position==playerPos&&
            entry.parts.All(t=>t>=0)&&Mathf.Abs(entry.parts.Sum()-entry.seconds)<.1f,"history and finish agree");
        Shot("Podium"+field);yield return TestKey(Key.Escape,"Results");
    }



    IEnumerator VirtualAxes198(Joystick wheel,float steer,float throttle,float brake,bool hint=false){
        using(StateEvent.From(wheel,out var packet)){
            wheel.stick.x.WriteValueIntoEvent(steer,packet);
            ((UnityEngine.InputSystem.Controls.AxisControl)wheel["z"]).WriteValueIntoEvent(throttle,packet);
            ((UnityEngine.InputSystem.Controls.AxisControl)wheel["rz"]).WriteValueIntoEvent(brake,packet);
            ((UnityEngine.InputSystem.Controls.ButtonControl)wheel["button16"]).WriteValueIntoEvent(hint?1f:0f,packet);
            InputSystem.QueueEvent(packet);
        }
        yield return Delay(4);
    }
    IEnumerator Device198(){
        if(menu&&menu.ScreenName=="Home"&&R198Devices.Complete){
            Check(R198Devices.Saved.source==1&&R198Devices.Saved.angle==540&&R198Devices.Saved.calibrated&&
                R196Settings.Ride==2&&!R198Devices.First,"saved hardware profile skips setup on restart");
            Stop();yield break;
        }
        Check(menu&&menu.ScreenName=="Setup"&&S.Testing&&S.Blocked&&S.Configured,"first boot device selection");
        if(!menu||menu.ScreenName!="Setup"){Stop();yield break;}
        Shot("Setup");
        if(tag.Contains("Skip")){
            yield return TestKey(Key.Escape,"Home");
            Check(!R198Devices.Complete&&!R198Devices.First,"setup deferred until next launch");
            Stop();yield break;
        }
        if(R197Wheel.Connected){Check(false,"hardware attached, virtual test skipped");Stop();yield break;}
        yield return Tap(Key.RightArrow);
        yield return Down(1);yield return Tap(Key.LeftArrow);yield return Tap(Key.LeftArrow);
        Check(R198Devices.Edit.source==1&&R198Devices.Assist==3,"choose wheel and comfort");
        yield return Down(1);yield return TestKey(Key.Enter,"Calibration");
        yield return Down(1);yield return Tap(Key.Enter);
        Check(!R198Devices.Neutral,"unplugged centre rejected");
        string controls="{\"name\":\"hat\",\"layout\":\"Dpad\",\"offset\":12,\"format\":\"BIT\",\"sizeInBits\":4},"+
            "{\"name\":\"z\",\"layout\":\"Axis\",\"offset\":16,\"format\":\"FLT\"},"+
            "{\"name\":\"rz\",\"layout\":\"Axis\",\"offset\":20,\"format\":\"FLT\"}";
        for(int n=2;n<=24;n++)controls+=",{\"name\":\"button"+n+"\",\"layout\":\"Button\",\"offset\":"+(24+n)+",\"bit\":0}";
        string json="{\"name\":\"VirtualG923Device198\",\"extend\":\"Joystick\",\"controls\":["+controls+"]}";
        InputSystem.RegisterLayout(json,"VirtualG923Device198",
            new UnityEngine.InputSystem.Layouts.InputDeviceMatcher().WithProduct("Virtual G923 QA"));
        var wheel=(Joystick)InputSystem.AddDevice(new UnityEngine.InputSystem.Layouts.InputDeviceDescription{interfaceName="QA197",product="Virtual G923 QA"});
        Debug.Log($"JOURNEY device198 added={wheel.added} enabled={wheel.enabled} focused={Application.isFocused} product={wheel.description.product} display={wheel.displayName} layout={wheel.layout}");
        // The hidden batch window can initially disable devices without background
        // support. Only enable the test fixture, never any user's device.
        if(!wheel.enabled)InputSystem.EnableDevice(wheel);
        yield return Delay(4);
        Debug.Log($"JOURNEY device198 ready={wheel.enabled} found={R197Wheel.Connected} trigger={wheel.trigger?.name} hat={wheel["hat"]?.name}");
        Check(R197Wheel.Connected&&R197Wheel.Count==16,"wheel attached");

        yield return VirtualAxes198(wheel,0,.94f,.90f);
        Check(R198Devices.Activated&&R198Devices.Available,"HID axes activated");
        yield return TapWheel197(wheel,"hat/up");yield return TapWheel197(wheel,"hat/right");
        Check(R198Devices.Edit.angle==540,"D-pad angle 540");
        yield return TapWheel197(wheel,"hat/down");yield return TapWheel197(wheel,"trigger");
        Check(R198Devices.Neutral,"centred and released");
        yield return TapWheel197(wheel,"hat/down");yield return TapWheel197(wheel,"trigger");
        Check(R198Devices.Capturing,"range collection active");
        yield return VirtualAxes198(wheel,-1,-.86f,.90f,true);
        Check(R198Devices.LeftReady&&R198Devices.GasReady&&!R198Devices.RightReady&&
            (R197Wheel.Held198&(1UL<<15))!=0,"left lock, gas travel and held button");
        Shot("Travel");
        yield return Tap(Key.Enter);
        Check(R198Devices.Capturing&&!R198Devices.Edit.calibrated,"partial scan rejected");
        yield return VirtualAxes198(wheel,1,.94f,-.50f);
        Check(R198Devices.RightReady&&R198Devices.BrakeReady,"right lock and brake travel");
        yield return VirtualAxes198(wheel,0,.94f,.90f);
        yield return Tap(Key.Enter);
        Check(!R198Devices.Capturing&&R198Devices.Edit.calibrated,"full scan accepted");
        yield return Down(2);yield return TestKey(Key.Enter,"Setup");
        yield return TestKey(Key.Enter,"Home");
        R196Settings.Reload();R198Devices.Load();
        var profile=R198Devices.Saved;
        Check(R198Devices.Complete&&!R198Devices.First&&profile.angle==540&&R198Devices.RangeOr(360)==540&&
            profile.source==1&&R196Settings.Ride==2&&R196Settings.Shade>1,"calibration and comfort saved");
        Check(Mathf.Abs(profile.Gas(.04f)-.5f)<.02f&&Mathf.Abs(profile.Brake(.20f)-.5f)<.02f&&
            Mathf.Abs(profile.Steer(-1)+1)<.01f&&Mathf.Abs(profile.Steer(1)-1)<.01f,"pedals scale independently");
        var probe=new GameObject("QA198 Controller");
        var driver=probe.AddComponent<G923DriverInput>();
        probe.AddComponent<KeyboardDriverInput>();
        var route=probe.AddComponent<DriverInputRouter>();
        route.Read();
        Check(driver.IsActive&&route.Mode==DriverInputRouter.SourceMode.Wheel,"wheel activated");
        InputSystem.RemoveDevice(wheel);
        yield return Delay(4);
        route.Read();
        Check(!R197Wheel.Connected&&route.Mode==DriverInputRouter.SourceMode.Keyboard&&route.SteeringFromKeys,
            "disconnect falls back to keys");

        wheel=(Joystick)InputSystem.AddDevice(new UnityEngine.InputSystem.Layouts.InputDeviceDescription{interfaceName="QA197",product="Virtual G923 QA"});
        if(!wheel.enabled)InputSystem.EnableDevice(wheel);
        yield return VirtualAxes198(wheel,.9f,-.7f,.9f,true);
        route.Read();Check(!driver.IsActive&&route.SteeringFromKeys,"held throttle and lock ignored after reconnect");
        yield return VirtualAxes198(wheel,0,.94f,.9f);
        route.Read();Check(driver.IsActive&&!route.SteeringFromKeys,"neutral restores calibrated wheel");
        InputSystem.DisableDevice(wheel);yield return Delay(3);route.Read();
        Check(!driver.IsActive&&route.SteeringFromKeys&&!R197Wheel.Connected&&driver.ThrottleRawValue==0,"disabled releases pedals");
        InputSystem.RemoveDevice(wheel);
        Destroy(probe);
        yield return Down(4);yield return TestKey(Key.Enter,"Options");
        yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
        yield return TestKey(Key.Enter,"Setup");yield return Tap(Key.RightArrow);
        yield return Down(2);yield return TestKey(Key.Enter,"Calibration");
        yield return Tap(Key.RightArrow);yield return TestKey(Key.Escape,"Setup");
        Check(R198Devices.Edit.angle==540&&R198Devices.Edit.source==2,"cancel calibration preserves source draft");
        yield return TestKey(Key.Escape,"Options");
        Check(R198Devices.Saved.source==1,"discard setup restores live source");
        Stop();
    }


    IEnumerator History198(){
        if(!S.Testing||!R164Race.Isolated||string.IsNullOrEmpty(S.TestDirectory)){
            Check(false,"history needs isolated profile");Stop();yield break;
        }
        int initial=R198History.Count;
        yield return TestKey(Key.Enter,"Cars");
        yield return Tap(Key.RightArrow);
        int carId=S.Car;
        yield return TestKey(Key.Enter,"Grid");
        yield return Down(1);
        for(int i=0;i<4&&S.Mode!=1;i++)yield return Tap(Key.RightArrow);
        yield return Down(1);yield return Tap(Key.RightArrow);
        int weather=S.Weather;
        Check(S.Mode==1&&carId>0,"history custom car and time trial");
        yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
        bool guide=!S.Guided;
        yield return Tap(Key.Enter);
        if(guide){
            Check(menu.ScreenName=="Guide","history first grid guide");
            yield return Down(1);yield return Tap(Key.Enter);
        }
        R164Race prior=null;
        for(int lap=0;lap<2;lap++){
            while(!SceneManager.GetSceneByName(R147Showroom.Race).isLoaded||
                  R148Drive.Starting||!R164Course.Ready||!R164Race.Current||R164Race.Current==prior||
                  !SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded)yield return null;
            yield return Delay(30);
            menu=FindObjectOfType<R195Menu>();prior=R164Race.Current;
            Check(menu&&prior.EventMode==1&&prior.Slot==carId&&prior.GetComponent<R198History>(),"history observer "+lap);
            float limit=Time.realtimeSinceStartup+14;
            while((!prior.Started||prior.Elapsed<1)&&Time.realtimeSinceStartup<limit){
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));yield return null;
            }
            InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
            Check(prior.Started&&prior.Elapsed>.9f,"history green "+lap);
            yield return TestKey(Key.Escape,"Pause");
            Check(R198History.Count==initial+lap+1&&R198History.At(0).outcome==R198History.Outcome.Interrupted,
                "history interruption checkpoint "+lap);
            if(lap==0){yield return Down(2);yield return TestKey(Key.Enter,"Restart");}
            else{yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Leave");}
            yield return Tap(Key.UpArrow);yield return Tap(Key.Enter);
        }
        while(!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(45);menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&R198History.Count==initial+2&&!R198History.Failed,"history return and count");
        var row=R198History.At(0);
        if(row==null||R198History.At(1)==null){Check(false,"missing history");Stop();yield break;}
        Check(row.car==carId&&row.mode==1&&row.weather==weather&&row.seconds>.9f&&row.outcome==R198History.Outcome.Leave&&
            R198History.At(1).outcome==R198History.Outcome.Retry,"history stored both reasons and settings");
        yield return Down(3);yield return TestKey(Key.Enter,"Career");
        yield return Down(3);yield return TestKey(Key.Enter,"History");Shot("History");
        yield return Down(3);yield return TestKey(Key.Enter,"Detail");Shot("Detail");
        yield return Down(1);yield return TestKey(Key.Enter,"Detail");
        Check(row.favourite,"history favourite");
        yield return Down(1);yield return TestKey(Key.Enter,"History");
        Check(row.archived,"history archive");
        // Leave and re-open so filter and focus start from their known defaults.
        yield return TestKey(Key.Escape,"Career");yield return TestKey(Key.Enter,"History");
        yield return Tap(Key.LeftArrow);yield return Down(3);yield return TestKey(Key.Enter,"Detail");
        yield return Down(2);yield return TestKey(Key.Enter,"History");
        Check(!row.archived&&row.favourite,"history restore and favourite retained");
        yield return TestKey(Key.Escape,"Career");yield return TestKey(Key.Enter,"History");
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
        var key=typeof(R164Race).GetMethod("Record",flags);
        var pref=typeof(R164Race).GetMethod("Pref",flags);
        // Populate only this isolated driver profile.
        for(int i=0;i<8;i++){
            int slot=(int)key.Invoke(null,new object[]{1,carId,weather,8,1,1,i});
            R199Profiles.SetFloat((string)pref.Invoke(null,new object[]{slot}),i==7?301:43);
        }
        yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Records");
        Shot("Records");yield return Down(3);yield return TestKey(Key.Enter,"RecordChange");
        yield return TestKey(Key.Enter,"Records");
        Check(R164Race.Lookup(1,carId,weather,8,1,1,7)==301,"history confirm defaults to cancel");
        yield return TestKey(Key.Enter,"RecordChange");yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Records");
        Check(R164Race.Lookup(1,carId,weather,8,1,1,7)<0&&R164Race.Lookup(1,carId,weather,8,1,1,1)<0&&
            R164Race.OriginalBest(1,carId,weather,8,1,1)==301,"history soft reset protects original");
        yield return TestKey(Key.Enter,"RecordChange");yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Records");
        Check(R164Race.Lookup(1,carId,weather,8,1,1,7)==301&&R164Race.Lookup(1,carId,weather,8,1,1,0)==43,"history PB and split restore");
        yield return TestKey(Key.Escape,"History");
        yield return TestKey(Key.Escape,"Career");yield return TestKey(Key.Enter,"History");
        yield return Down(3);yield return TestKey(Key.Enter,"Detail");
        S.Mode=0;S.Car=0;S.Weather=(weather+1)%5;
        yield return TestKey(Key.Enter,"Grid");
        Check(S.Car==carId&&S.Mode==1&&S.Weather==weather&&!R198Campaign.Active&&!R196Practice.Active&&!R198Desert.Active,"history replay setup");
        Stop();
    }


    IEnumerator Sand199(){
        int size=tag.StartsWith("Sand4")?4:tag.StartsWith("Sand6")?6:tag.StartsWith("Sand8")?8:1;
        int index=1;
        if((uint)index>=7||!menu){Check(false,"invalid practice or home");Stop();yield break;}
        int normal=S.Mode,finishes=S.Finishes,wins=S.Wins;
        mode=3;
        yield return Tap(Key.DownArrow);
        yield return TestKey(Key.Enter,"Tracks");
        yield return Tap(Key.UpArrow);
        Shot("Route");yield return TestKey(Key.Enter,"Cars");
        Check(R198Desert.Active&&R196Practice.Active&&R196Practice.Stage==index,"selected segment "+index);
        yield return TestKey(Key.Enter,"Grid");
        if(issues!=0){Stop();yield break;}
        int slot=S.Car,weather=S.Weather;
        yield return Down(1);
        Check(R199SandRace.Cars==1,"fresh sand defaults to ghost");
        for(int q=0;q<size/2-1;q++)yield return Tap(Key.RightArrow);
        Check(R199SandRace.Cars==size&&R199SandRace.Racing==(size>1),"sand grid size "+size);
        if(size==4||size==8){
            yield return Down(2);
            yield return Tap(size==4?Key.LeftArrow:Key.RightArrow);
            Check(S.Difficulty==(size==4?0:2),"sand difficulty "+S.Difficulty);
            yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
        }
        Shot("SandGrid");
        yield return Tap(Key.UpArrow);
        if(issues!=0){Stop();yield break;}
        string key=Path.Combine(R199Profiles.Root,"Ghosts","slot_"+slot.ToString("D2")+"_weather_"+weather+"_sand.bin");
        float prior=-1;byte[] original=null;
        int attempts=size==1?2:1;
        var records=new float[3];
        for(int k=0;k<3;k++)records[k]=R195Event.Best(k,slot,weather,S.Field,S.Difficulty,S.Contact);
        bool first=!S.Guided;
        yield return Tap(Key.Enter);
        if(first){
            Check(menu&&menu.ScreenName=="Guide","practice first run guide");
            if(issues!=0){Stop();yield break;}
            yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        }
        string route=Path.Combine(folder,"routeL.csv");
        if(!File.Exists(route)){Check(false,"routeL.csv missing");Stop();yield break;}
        foreach(string row in File.ReadLines(route)){
            var f=row.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        R164Race previous=null;
        for(int attempt=0;attempt<attempts;attempt++){
            float deadline=Time.realtimeSinceStartup+36;
            while(Time.realtimeSinceStartup<deadline){
                if(R164Race.Current&&R164Race.Current!=previous&&R164Course.Ready&&
                   (R196Practice.Failed||(R196Practice.Ready&&!R148Drive.Starting&&!S.Blocked)))break;
                yield return null;
            }
            yield return Delay(14);
            menu=FindObjectOfType<R195Menu>();
            var race=R164Race.Current;
            var roster=FindObjectOfType<PlayerVehicleSwitcher>();
            Check(menu&&menu.ScreenName=="Off"&&race&&race!=previous&&roster&&roster.CurrentCar&&
                  R196Practice.Ready&&!R196Practice.Failed&&!R196Practice.Completed&&!R148Drive.Starting&&
                  R196Practice.Stage==index&&Time.timeScale>0&&!S.Blocked,
                  $"practice ready stage={index} attempt={attempt} scene={SceneManager.GetActiveScene().name} page={(menu?menu.ScreenName:"missing")} actual={R164Course.PlayerMetres:F2}");
            if(issues!=0){Stop();yield break;}
            car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
            float from=R196Practice.StartFor(index),to=R196Practice.EndFor(index);
            Check(rb&&R164Course.PlayerStage==index&&Mathf.Abs(R164Course.PlayerMetres-from)<2&&
                  Vector3.Distance(car.transform.position,R164Course.Point(from))<5&&to>from+1000,
                  $"practice grid metres={R164Course.PlayerMetres:F2} target={from:F2} end={to:F2}");
            Check(race.Practising&&!race.Started&&!race.Finished&&race.GridHeld&&race.EventMode==3&&
                  race.Elapsed==0&&race.CompletedStages==0&&R164Race.FieldSize==1&&!R162Rivals.Current&&
                  race.Slot==slot&&R170Weather.Mode==weather&&!S.Recovered,
                  $"sand interlock city AI disabled car={race.Slot} mode={race.EventMode} slot={slot} weather={R170Weather.Mode}");
            Check(!GameObject.Find("AI Car 1")&&!GameObject.Find("AI Car 2")&&!GameObject.Find("AI Car 3"),
                  "legacy city opponents inactive");
            Check(R198Desert.Active&&SceneManager.GetSceneByName("Desert_Crimson_Track").isLoaded&&to-from==5200,"desert scene and distance");
            for(int q=612;q<3445;q++){line[q]=R164Course.Point(2*q);limit[q]=R164Course.SpeedLimit(2*q);}
            this.index=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);
            bool follow=false,started=false,green=false;
            int mapCount=0,visible=0,reference=0,lights=0;
            float smallest=100000;
            var tracking=FindObjectOfType<R196Map>();
            Check(R199SandRace.Models==size-1,"loaded rival models "+R199SandRace.Models);
            Check(G.HasGhost==(attempt==1)&&!G.HasDelta&&!G.Visible&&G.SampleCount==0,"sand ghost isolated before throttle");
            if(size>1){
                Check(R199SandRace.Rank==(size==8?4:3),"sand initial grid P"+R199SandRace.Rank);
                var roots=FindObjectsOfType<R163Models>();
                Check(roots.Length>=size-1,"sand grid visible "+roots.Length);
                yield return new WaitForEndOfFrame();Shot("Stagger");
            }
            int nextShot=0;float[] targets={100,1620,3110,4320};
            lag197=attempt==1;
            Check(this.index>=0&&this.index<line.Count&&stages[this.index]==index,"route index="+this.index);
            if(issues!=0){Stop();yield break;}
            best=this.index;bestT=Time.time;j=0;
            Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
            bool shot=false,relocated=false;
            deadline=Time.realtimeSinceStartup+75;
            while(Time.realtimeSinceStartup<deadline&&race&&!R196Practice.Completed&&!R196Practice.Failed){
                if(race.Started&&R164Course.Relocated)relocated=true;
                if(race.CountingDown&&race.StartSignal>0)lights|=1<<race.StartSignal;
                if(race.StartSignal==4)green=true;
                if(race.Started&&!started){
                    started=true;
                    yield return new WaitForEndOfFrame();
                    Check(race.Elapsed<.06f&&G.SampleCount==(size==1?1:0),"same tick start "+size);
                }
                if(size>1){
                    if(tracking)mapCount=Mathf.Max(mapCount,tracking.VisibleRivals);
                    for(int a=0;a<size-1;a++)for(int b=0;b<a;b++){
                        if(R199SandRace.FinishTime(a)>=0||R199SandRace.FinishTime(b)>=0)continue;
                        smallest=Mathf.Min(smallest,Vector3.Distance(R199SandRace.WorldPosition(a),R199SandRace.WorldPosition(b)));
                    }
                }else if(attempt==1&&race.Started){
                    if(G.Visible)visible++;
                    if(G.HasDelta)reference++;
                    if(!follow&&G.Visible&&G.HasDelta&&race.Elapsed>4){
                        follow=true;yield return new WaitForEndOfFrame();Shot("Follow");
                        int opacity=G.Opacity;G.Opacity=0;yield return Delay(4);
                        Check(!G.Visible&&G.HasDelta,"invisible sand keeps timing");G.Opacity=opacity;
                    }
                }
                if(attempt==0&&nextShot<4&&R164Course.PlayerMetres-from>targets[nextShot]){
                    yield return new WaitForEndOfFrame();Shot("Sector"+nextShot++);
                }
                if(!shot&&attempt==0&&R164Course.PlayerMetres>from+(to-from)*.34f){
                    shot=true;yield return new WaitForEndOfFrame();
                    var minimap=FindObjectOfType<R196Map>();
                    Check(minimap&&minimap.Showing&&minimap.ChartId>=0,"practice map "+(minimap?minimap.ChartId:-1));
                    Shot("Practice");
                }
                if(Time.time-bestT>=21||j>15000)break;
                yield return null;
            }
            driving=false;Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=0;Application.targetFrameRate=90;
            yield return Delay(14);
            Check(race&&race.Started&&R196Practice.Completed&&menu&&menu.ScreenName=="Segment"&&Time.timeScale==0,
                  $"practice result stage={index} metre={R164Course.PlayerMetres:F2} seconds={R196Practice.Elapsed:F3} ticks={j} page={(menu?menu.ScreenName:"missing")}");
            if(issues!=0){Stop();yield break;}
            Check(!relocated&&R195Recovery.Current&&R195Recovery.Current.Resets==0&& R164Course.PlayerMetres>=to-.01f&&
                  R164Course.PlayerMetres<=to+10&&Mathf.Abs(race.Progress-to)<.02f&&R196Practice.Elapsed>(to-from)/120f,
                  "uninterrupted sand run");
            Check(race.Practising&&!race.Finished&&!race.NewBest&&race.CompletedStages==1&&
                  race.FinishCues==1&&!R164Course.ValidRun&&(!R164Finish.Current||!R164Finish.Current.Crossed)&&
                  S.Finishes==finishes&&S.Wins==wins,"no full race finish or parking");
            for(int k=0;k<3;k++)
                Check(records[k]==R195Event.Best(k,slot,weather,S.Field,S.Difficulty,S.Contact),"unchanged record mode "+k);
            var log=R198History.At(0);
            Check(log!=null&&log.course==-2&&log.mode==(size==1?1:0)&&log.outcome==R198History.Outcome.Finish&&
                Mathf.Abs(log.seconds-race.Elapsed)<.01f,"sand time and history agree");
            if(size>1){
                Check(lights==14&&green,"full sand countdown "+lights+" green="+green);
                Check(!G.HasGhost&&!G.Saved&&G.SampleCount==0&&!File.Exists(key),"no multiplayer ghost writes");
                Check(mapCount>0,"sand map competitors "+mapCount);
                Check(log!=null&&log.field==size&&log.position==R199SandRace.Rank,"sand history position "+R199SandRace.Rank);
                int rank=R199SandRace.Rank;
                for(int ticks=0;ticks<240&&R199SandRace.Finishers<size;ticks++)yield return null;
                Check(R199SandRace.Finishers==size&&R199SandRace.Rank==rank,"all sand finishers and player place fixed "+R199SandRace.Finishers);
                var entries=new HashSet<int>();float priorTime=0;
                for(int k=1;k<=size;k++){
                    int id=R199SandRace.DriverAt(k);
                    float seconds=R199SandRace.FinishTime(id);
                    Check(entries.Add(id)&&id>=-1&&id<size-1&&seconds>=priorTime&&seconds>0&&
                       (id==-1?rank==k&&Mathf.Abs(seconds-race.Elapsed)<.002f:rank!=k&&R199SandRace.Station(id)==to),
                       $"sand result P{k} id={id} time={seconds:F3}");
                    priorTime=seconds;
                }
                Debug.Log($"JOURNEY SAND cars={size} rank={rank} passes={R199SandRace.Passes} models={R199SandRace.Models} map={mapCount} minDistance={smallest:F2} time={race.Elapsed:F3}");
                Shot("Results");
            }else{
                Check(G.Preview(slot,weather)<0&&G.Preview(slot,weather,1)<0&&G.PreviewSand(slot,(weather+1)%5)<0&&G.PreviewSand((slot+1)%12,weather)<0,"isolated sand route car and weather");
                if(attempt==0){
                    Check(G.Saved&&G.SampleCount>100&&File.Exists(key)&&File.Exists(key+".bak"),"solo sand ghost saved "+G.Status);
                    if(issues!=0){Stop();yield break;}
                    original=File.ReadAllBytes(key);prior=race.Elapsed;
                }else{
                    Check(follow&&visible>20&&reference>20&&G.HasDelta,"solo sand replay visible="+visible+" compared="+reference);
                    Check(Mathf.Abs(G.Delta-(race.Elapsed-prior))<.002f,"sand matched finish delta "+G.Delta);
                    Check(G.Saved==(race.Elapsed<prior)&& (G.Saved||original.SequenceEqual(File.ReadAllBytes(key))),"faster sand only");
                    prior=Mathf.Min(prior,race.Elapsed);
                }
                Check(Mathf.Abs(G.PreviewSand(slot,weather)-prior)<.002f,"read sand record");
                Shot(attempt==0?"Save":"Replay");
            }
            if(issues!=0){Stop();yield break;}
            if(attempt+1<attempts){
                previous=race;
                yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
            }
        }
        yield return Tap(Key.Enter);
        float back=Time.realtimeSinceStartup+28;
        while(Time.realtimeSinceStartup<back&&!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(30);
        menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&Time.timeScale==1&&!AudioListener.pause&&
              !R198Desert.Active&&!R196Practice.Active&&!R196Practice.Completed&&!R196Practice.Ready&&S.Mode==normal&&
              S.Car==slot&&S.Finishes==finishes&&S.Wins==wins,"practice returned to regular menu mode="+S.Mode);
        Stop();
    }


    IEnumerator Season199(){
        int total=tag.Contains("All")?6:2;
        bool cold=tag.Contains("Cold");
        mode=0;
        Check(S.Testing&&!string.IsNullOrEmpty(R199Profiles.Root)&&R164Race.Isolated,"season isolated test profile");
        if(issues!=0){Stop();yield break;}
        yield return Down(3);yield return TestKey(Key.Enter,"Career");
        yield return Down(4);yield return TestKey(Key.Enter,"Campaign");
        yield return Down(1);yield return TestKey(Key.Enter,"Season");
        Check(!R199Season.Damaged&&!R199Season.Active&&R199Season.Number==1&&R199Season.Done==(cold?total:0),"season menu load "+R199Season.Done);
        if(issues!=0){Stop();yield break;}
        if(cold){
            Check(S.Finishes==total&&R198Campaign.XP>=100*total&&R199Season.Points(0)>0,"cold championship XP + results");
            Check(!R201Bank.Failed&&R201Bank.Earned>0&&R201Bank.Balance==5000+R201Bank.Earned-(total==2?6400:0),"season wallet on disk");
            if(total==2){
                R198Campaign.Active=true;
                Check(S.Car==1&&R198Campaign.Allowed(1)&&R201Bank.Owned(1),"V8 eligible after relaunch");
                R198Campaign.Active=false;
            }
            Shot("Restored");
            yield return Down(1);yield return TestKey(Key.Enter,"SeasonTable");Shot("TableCold");
            yield return TestKey(Key.Escape,"Season");yield return Tap(Key.UpArrow);
            if(total==6){
                int champion=R199Season.Champion,titles=R199Season.Titles;
                Check(champion>=0&&champion<8&&titles==(champion==0?1:0),"champion persisted");
                yield return TestKey(Key.Enter,"SeasonCup");Shot("CupCold");
                yield return TestKey(Key.Enter,"SeasonCup");
                yield return TestKey(Key.Enter,"SeasonCup");
                Check(R199Season.Complete&&R199Season.Number==1,"new season defaults to cancel");
                yield return TestKey(Key.Enter,"SeasonCup");yield return Tap(Key.UpArrow);
                yield return TestKey(Key.Enter,"Season");
                Check(R199Season.Number==2&&R199Season.Done==0&&R199Season.Points(0)==0&&
                    R199Season.PreviousChampion==champion&&R199Season.Titles==titles&&S.Finishes==6&&R198Campaign.XP>=600,"new season preserves titles + profile");
                Shot("NextYear");
            }else{
                yield return TestKey(Key.Enter,"Cars");
                Check(R199Season.Active&&R199Season.Round==2&&S.Weather==2&&S.Difficulty==1,"resume from chapter two");
                yield return TestKey(Key.Escape,"Season");
                Check(!R199Season.Active&&!R198Campaign.Active&&R199Season.Done==2,"exit pregrid keeps score");
            }
            Stop();yield break;
        }
        Shot("Schedule");
        yield return TestKey(Key.Enter,"Cars");string initial=R199Season.Token;
        Check(R199Season.Active&&R198Campaign.Active&&initial.Length>0,"season ticket");
        yield return TestKey(Key.Escape,"Season");
        Check(!R199Season.Active&&!R198Campaign.Active,"abandoned car selection can return to ordinary races");
        yield return TestKey(Key.Enter,"Cars");
        Check(initial==R199Season.Token&&S.Mode==0&&S.Field==8&&!R198Campaign.Allowed(3),"same round on pregrid retry");
        if(issues!=0){Stop();yield break;}
        foreach(string row in File.ReadLines(Path.Combine(folder,"routeL.csv"))){
            var f=row.Split(',').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        int[] expected=new int[8];
        int[] prizes={0,25,18,15,12,10,8,6,4};
        for(int n=0;n<total;n++){
            if(n>0){
                yield return Delay(25);menu=FindObjectOfType<R195Menu>();
                Check(menu&&menu.ScreenName=="Cars"&&R199Season.Active&&R199Season.Round==n&&R199Season.Done==n,
                    "direct next round "+n+" actual="+(menu?menu.ScreenName:"absent"));
                if(issues!=0){Stop();yield break;}
                yield return Tap(Key.RightArrow);
                Check(R198Campaign.Allowed(S.Car)&&S.Car==0&&!R198Campaign.Allowed(1)&&R198Campaign.Level>=R198Campaign.UnlockLevel(1),"V8 available to buy but not owned in this round");
                yield return Tap(Key.LeftArrow);
            }
            yield return TestKey(Key.Enter,"Grid");
            for(int i=0;i<5;i++){yield return Down(1);yield return Tap(Key.RightArrow);}
            Check(S.Mode==0&&S.Car==0&&S.Field==8&&S.Weather==R199Season.Weather(n)&&
                S.Difficulty==R199Season.Difficulty(n)&&S.Contact==R199Season.Contact(n),"season grid locks "+n);
            if(issues!=0){Stop();yield break;}
            yield return TestKey(Key.Escape,"Cars");yield return TestKey(Key.Enter,"Grid");
            if(n==0)Shot("Grid");
            bool first=!S.Guided;
            yield return Tap(Key.Enter);
            if(first){
                Check(menu&&menu.ScreenName=="Guide","season guide");
                yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
            }
            float until=Time.realtimeSinceStartup+45;
            while(Time.realtimeSinceStartup<until&&(!SceneManager.GetSceneByName(R147Showroom.Race).isLoaded||
                R148Drive.Starting||!R164Course.Ready||!SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded))yield return null;
            yield return Delay(20);menu=FindObjectOfType<R195Menu>();
            var race=R164Race.Current;
            var roster=FindObjectOfType<PlayerVehicleSwitcher>();
            Check(menu&&menu.ScreenName=="Off"&&roster&&race&&race.EventMode==0&&R164Race.FieldSize==8&&
                R162Rivals.Current&&R162Rivals.Current.Count==7&&R198Campaign.Active&&R199Season.Active&&
                R170Weather.Mode==R199Season.Weather(n)&&R164Race.Difficulty==R199Season.Difficulty(n)&&
                R164Race.ContactLevel==R199Season.Contact(n),"championship launch "+(n+1));
            if(issues!=0){Stop();yield break;}
            car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
            index=best=4;j=0;bestT=Time.time;
            lag197=false;Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
            until=Time.realtimeSinceStartup+110;
            while(Time.realtimeSinceStartup<until&&!(R164Finish.Current&&R164Finish.Current.Parked))yield return null;
            while(!R199Season.Invalid&&!R199Season.Failed&&!R199Season.Counted&&Time.realtimeSinceStartup<until)yield return null;
            Time.captureDeltaTime=0;Application.targetFrameRate=90;driving=false;
            yield return Delay(20);
            Check(menu&&menu.ScreenName=="Results"&&race&&race.Finished&&race.CompletedStages==7&&!race.Practising&&
                R199Season.Active&&R199Season.Counted&&!R199Season.Invalid&&!R199Season.Failed&&R199Season.Done==n+1&&
                S.Finishes==n+1,"season official result "+n+" done="+R199Season.Done+" invalid="+R199Season.Invalid);
            if(issues!=0){Stop();yield break;}
            Check(R201Bank.RaceBonus>0&&!R201Bank.Failed&&R201Bank.ChapterBonus==((n%2)==1?R201Bank.ChapterReward((n+1)/2):0)&&R201Bank.SeasonBonus==(n==5?R201Bank.SeasonReward(R199Season.Rank(0)):0),"season awards "+n);
            Debug.Log($"JOURNEY BANK round={n+1} race={R201Bank.RaceBonus} level={R201Bank.LevelBonus} chapter={R201Bank.ChapterBonus} season={R201Bank.SeasonBonus} wallet={R201Bank.Balance}");
            int credits201=R201Bank.Balance;
            R201Bank.LevelUp();R201Bank.Series();R201Bank.Settle(R198History.At(0));
            Check(R201Bank.Balance==credits201,"no duplicate settlement");
            Check(!R199Season.Tick(race,true)&&R199Season.Token==""&&R199Season.Done==n+1,"one award for round "+n);
            for(int i=1;i<=8;i++){
                int id=race.StandingDriver(i)+1;
                expected[id]+=race.StandingTime(i)<0?0:prizes[i];
                Check(R199Season.Points(id)==expected[id]&&R199Season.Place(n,id)==(race.StandingTime(i)<0?9:i),
                    "station "+(n+1)+" seat "+id+" total "+R199Season.Points(id));
            }
            int[] order=R199Season.Order();
            Check(order.Distinct().Count()==8&&order.All(v=>v>=0&&v<8)&&
                Enumerable.Range(0,7).All(k=>expected[order[k]]>=expected[order[k+1]])&&
                R199Season.Rank(0)==System.Array.IndexOf(order,0)+1,"season order "+n);
            Check(R199Season.Complete==(n==5)&&R199Season.Champion==(n==5?order[0]:-1)&&
                R199Season.Titles==(n==5&&order[0]==0?1:0),"title "+(n+1)+" winner "+R199Season.Champion);
            if(issues!=0){Stop();yield break;}
            Shot("Round"+(n+1));yield return Down(1);yield return TestKey(Key.Enter,"SeasonTable");
            Shot("Board"+(n+1));yield return TestKey(Key.Escape,"Results");yield return Tap(Key.UpArrow);
            if(n==5){
                yield return TestKey(Key.Enter,"SeasonCup");Shot("Champion");
                yield return Down(1);yield return TestKey(Key.Enter,"SeasonTable");
                yield return TestKey(Key.Escape,"SeasonCup");yield return Tap(Key.UpArrow);
            }else if(n==total-1){yield return Tap(Key.UpArrow);if(R202Tape.ThisRace)yield return Tap(Key.UpArrow);}
            yield return Tap(Key.Enter);
            until=Time.realtimeSinceStartup+36;
            while(Time.realtimeSinceStartup<until&&!FindObjectOfType<R147Showroom>())yield return null;
            yield return Delay(20);
        }
        menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&!R199Season.Active&&!R198Campaign.Active&&
             R199Season.Done==total&&R198Campaign.XP>=100*total&&S.Finishes==total,"chapter state retained after return");
        Check(!R199Season.Restore(initial)&&!R199Season.Active,"expired season ticket not reusable");
        string file=Path.Combine(R199Profiles.Root,"season199.json");
        Check(File.Exists(file)&&File.Exists(file+".bak")&&R198History.Count==total,"saved season, fallback file and race history");
        if(total==2){
            int wallet=R201Bank.Balance;
            yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Garage");
            yield return Tap(Key.RightArrow);Shot("Unlocked");yield return TestKey(Key.Enter,"Workshop");
            yield return TestKey(Key.Enter,"Invoice");Shot("V8Order");
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Workshop");
            Check(R201Bank.Balance==wallet-6400&&R201Bank.Owned(1)&&S.Car==1,"buy V8 with prizes");
            Shot("V8");
        }
        Stop();
    }


    IEnumerator CupResume199(){
        bool returning=tag.Contains("Cold");
        mode=0;
        Check(S.Testing&&R164Race.Isolated&&!string.IsNullOrEmpty(R199Profiles.Root),"isolated mid-race continuation");
        if(issues!=0){Stop();yield break;}
        string priorId="";
        float priorElapsed=0,priorMetres=0,priorSplit=0;
        if(returning){
            var saved=R199Resume.Saved;
            var h=R198History.At(0);
            Check(saved!=null&&saved.stage==1&&saved.station>=2600&&saved.splits[0]>0&&saved.elapsed>saved.splits[0]&&
                saved.mode==0&&saved.field==8&&saved.career&&saved.pack.Length==7&&saved.season.Length>0&&
                R198History.Count==1&&h.outcome==R198History.Outcome.Suspended&&R199Season.Done==0&&S.Finishes==0,
                "restart loads one unscored championship ticket");
            if(issues!=0){Stop();yield break;}
            priorId=h.id;priorElapsed=saved.elapsed;priorMetres=saved.station;priorSplit=saved.splits[0];
            Shot("ContinueHome");
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Continue");Shot("ConfirmResume");
            yield return Tap(Key.Enter);
        }else{
            Check(R199Resume.Saved==null&&R199Season.Done==0&&S.Finishes==0,"new profile has no carried race");
            yield return Down(3);yield return TestKey(Key.Enter,"Career");
            yield return Down(4);yield return TestKey(Key.Enter,"Campaign");
            yield return Down(1);yield return TestKey(Key.Enter,"Season");
            yield return TestKey(Key.Enter,"Cars");yield return TestKey(Key.Enter,"Grid");
            bool guide=!S.Guided;
            yield return Tap(Key.Enter);
            if(guide){
                Check(menu&&menu.ScreenName=="Guide","initial tour");
                yield return Down(1);yield return Tap(Key.Enter);
            }
        }
        if(issues!=0){Stop();yield break;}
        float until=Time.realtimeSinceStartup+45;
        while(Time.realtimeSinceStartup<until&&(!SceneManager.GetSceneByName(R147Showroom.Race).isLoaded||
            R148Drive.Starting||!R164Course.Ready||!SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded||
            (returning&&!(R199Resume.Pending&&R199Resume.Grounded&&!S.Blocked))))yield return null;
        yield return Delay(20);
        menu=FindObjectOfType<R195Menu>();
        var race=R164Race.Current;
        var roster=FindObjectOfType<PlayerVehicleSwitcher>();
        Check(menu&&menu.ScreenName=="Off"&&roster&&roster.CurrentCar&&race&&race.EventMode==0&&
            R164Race.FieldSize==8&&R162Rivals.Current&&R162Rivals.Current.Count==7&&R198Campaign.Active&&
            R199Season.Active&&R199Season.Round==0&&R199Season.Done==0&&!race.Started&&R199Season.Token.Length>0,
            "season held until green page="+(menu?menu.ScreenName:"none"));
        if(returning){
            Check(R199Resume.Pending&&R199Resume.Grounded&&!S.Blocked&&!R199Resume.Resumed&&
                R199Season.Token==R199Resume.Data.season&&Mathf.Abs(R164Course.PlayerMetres-priorMetres)<7,
                "restored in mountains without starting clock station="+R164Course.PlayerMetres);
        }
        if(issues!=0){Stop();yield break;}
        string token=R199Season.Token;
        car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
        foreach(string row in File.ReadLines(Path.Combine(folder,"routeL.csv"))){
            var f=row.Split(',').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        index=best=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);j=0;bestT=Time.time;
        Horizontal=Acceleration=BrakeReverse=0;
        Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
        until=Time.realtimeSinceStartup+35;
        while(Time.realtimeSinceStartup<until&&!race.Started)yield return null;
        Check(race.Started&&(!returning||(R199Resume.Resumed&&R199Resume.Saved==null&&
            Mathf.Abs(race.Elapsed-priorElapsed)<.4f&&Mathf.Abs(race.Split(0)-priorSplit)<.005f&&
            !race.Practising&&race.CompletedStages==1)),"season green elapsed="+race.Elapsed+" prior="+priorElapsed+" split="+race.Split(0));
        if(issues!=0){Stop();yield break;}
        if(!returning){
            until=Time.realtimeSinceStartup+50;
            while(Time.realtimeSinceStartup<until&&race.Progress<2610)yield return null;
            yield return TestKey(Key.Escape,"Pause");
            driving=false;Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=0;Application.targetFrameRate=90;
            Check(race.Stage==1&&race.Progress>=2600&&race.CompletedStages==1&&R199Resume.CanStop(race)&&
                race.Elapsed>race.Split(0)&&race.Split(0)>0&&!race.Practising,"suspend on mountains m="+race.Progress);
            if(issues!=0){Stop();yield break;}
            float elapsed=race.Elapsed,metres=race.Progress;
            Shot("Pause");
            yield return Down(5);yield return TestKey(Key.Enter,"Suspend");Shot("Suspend");
            yield return Tap(Key.UpArrow);yield return Tap(Key.Enter);
            until=Time.realtimeSinceStartup+27;
            while(Time.realtimeSinceStartup<until&&!FindObjectOfType<R147Showroom>())yield return null;
            yield return Delay(25);menu=FindObjectOfType<R195Menu>();
            var h=R198History.At(0);
            var saved=R199Resume.Saved;
            Check(menu&&menu.ScreenName=="Home"&&saved!=null&&saved.season==token&&
                Mathf.Abs(saved.elapsed-elapsed)<.005f&&Mathf.Abs(saved.station-metres)<.05f&&saved.stage==1&&
                saved.pack.Length==7&&saved.career&&saved.mode==0,"resume files wrote one season race");
            Check(h!=null&&h.outcome==R198History.Outcome.Suspended&&R198History.Count==1&&
                R199Season.Done==0&&S.Finishes==0&&R198Campaign.XP==0,"suspended history has no award");
            Stop();yield break;
        }
        yield return Delay(7);yield return new WaitForEndOfFrame();Shot("Ridge");
        until=Time.realtimeSinceStartup+100;
        while(Time.realtimeSinceStartup<until&&!(R164Finish.Current&&R164Finish.Current.Parked))yield return null;
        while(Time.realtimeSinceStartup<until&&!R199Season.Counted&&!R199Season.Invalid&&!R199Season.Failed)yield return null;
        Time.captureDeltaTime=0;Application.targetFrameRate=90;driving=false;yield return Delay(20);
        Check(menu&&menu.ScreenName=="Results"&&race.Finished&&race.CompletedStages==7&&!race.Practising&&
            R199Season.Counted&&R199Season.Done==1&&S.Finishes==1&&R199Season.Points(0)==R199Season.Award(race.Position),
            "resumed championship scored once, score="+R199Season.Points(0));
        Check(!R199Season.Tick(race,true)&&R199Season.Done==1&&R199Season.Token==""&&
            R198Campaign.XP==100+(race.Position==1?40:race.Position<=3?20:0)&&
            R196Career.Car(0).Starts==1&&R196Career.Car(0).Finishes==1,"no duplicated season points, starts or XP");
        var finalRow=R198History.At(0);
        Check(R198History.Count==1&&finalRow!=null&&finalRow.id==priorId&&finalRow.career&&
            finalRow.outcome==R198History.Outcome.Finish&&Mathf.Abs(finalRow.seconds-race.Elapsed)<.005f&&
            Mathf.Abs(finalRow.parts[0]-priorSplit)<.005f&&Mathf.Abs(finalRow.parts.Sum()-race.Elapsed)<.1f,
            "resumed result replaced original suspended entry");
        Shot("Finish");
        if(issues!=0){Stop();yield break;}
        yield return Tap(Key.UpArrow);yield return Tap(Key.Enter);
        until=Time.realtimeSinceStartup+27;
        while(Time.realtimeSinceStartup<until&&!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(25);menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&R199Resume.Saved==null&&R198History.Count==1&&
            !R199Season.Restore(token)&&R199Season.Done==1,"consumed championship ticket cannot score again");
        Stop();
    }


    IEnumerator Profiles199(){
        if(!S.Testing||string.IsNullOrEmpty(S.TestDirectory)||!R164Race.Isolated){
            Check(false,"profiles require isolated test directory");Stop();yield break;
        }
        const string record="VRRacing.R195.Solo.7";
        if(tag.Contains("Cold")){
            Check(R199Profiles.Slot==1&&R199Profiles.Name=="AB"&&R199Profiles.GetFloat(record,-1f)==642,
                "active profile and best on restart");
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Profiles");
            Shot("ColdProfiles");
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Home");
            Check(R199Profiles.Slot==0&&R199Profiles.Name=="ASTRA1"&&R199Profiles.GetFloat(record,-1f)==612,
                "restored primary profile across restart");
            Stop();yield break;
        }
        Check(R199Profiles.Slot==0&&R199Profiles.Persistent&&R199Profiles.Root==S.TestDirectory,
            "legacy data directory retained");
        Check(R199Profiles.GetFloat(record,-1f)<0&&R199Profiles.Clean("  星<海>/3  ")=="星海3",
            "new profile and validated driver input");
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Profiles");
        if(issues!=0){Stop();yield break;}
        yield return Down(3);yield return TestKey(Key.Enter,"DriverName");
        yield return Tap(Key.Delete);
        foreach(var key in new[]{Key.A,Key.S,Key.T,Key.R,Key.A,Key.Digit1})yield return Tap(key);
        Shot("Name");
        yield return Down(6);yield return TestKey(Key.Enter,"Profiles");
        Check(R199Profiles.Name=="ASTRA1","direct keyboard name including movement keys "+R199Profiles.Name);
        if(issues!=0){Stop();yield break;}
        R199Profiles.SetFloat(record,612);
        Check(R199Profiles.Save()&&File.Exists(Path.Combine(S.TestDirectory,"records199.json"))&&
            R164Race.Lookup(1,0,0,8,1,1,7)==612,"personal best linked to primary profile");
        yield return Down(1);yield return TestKey(Key.Enter,"BackupConfirm");
        yield return TestKey(Key.Enter,"Profiles");
        Check(!R199Profiles.HasBackup(false),"backup defaults to cancel");
        yield return TestKey(Key.Enter,"BackupConfirm");
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Profiles");
        Check(R199Profiles.HasBackup(false)&&!R199Profiles.HasBackup(true),"manual snapshot created");
        Check(R199Profiles.Rename("SEABIRD"),"name change after snapshot");
        R199Profiles.SetFloat(record,588);Check(R199Profiles.Save(),"updated primary best");
        yield return Down(1);yield return TestKey(Key.Enter,"BackupConfirm");Shot("Restore");
        yield return TestKey(Key.Enter,"Profiles");
        Check(R199Profiles.Name=="SEABIRD"&&R199Profiles.GetFloat(record,-1f)==588,
            "cancel restore leaves data unchanged");
        yield return TestKey(Key.Enter,"BackupConfirm");yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Home");
        Check(R199Profiles.Name=="ASTRA1"&&R199Profiles.HasBackup(true)&&R199Profiles.GetFloat(record,-1f)==612,
            "restore includes name scores and rollback");
        if(issues!=0){Stop();yield break;}
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Profiles");
        yield return Down(6);yield return TestKey(Key.Enter,"BackupConfirm");
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Home");
        Check(R199Profiles.Name=="SEABIRD"&&R199Profiles.GetFloat(record,-1f)==588,
            "restore previous data");
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Profiles");
        yield return Down(5);yield return TestKey(Key.Enter,"BackupConfirm");
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Home");
        Check(R199Profiles.Name=="ASTRA1","manual snapshot unchanged after undo");
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Profiles");
        yield return Down(1);yield return TestKey(Key.Enter,"Home");
        Check(R199Profiles.Slot==1&&R199Profiles.Root!=S.TestDirectory&&R199Profiles.GetFloat(record,-1f)<0&&
             R164Race.Lookup(1,0,0,8,1,1,7)<0&&!R199Profiles.HasBackup(false)&&R198History.Count==0&&S.Finishes==0,
             "second slot independent");
        if(issues!=0){Stop();yield break;}
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Profiles");
        yield return Down(2);yield return TestKey(Key.Enter,"DriverName");
        yield return Down(4);yield return Tap(Key.Enter);
        yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);yield return Tap(Key.Enter);
        yield return Tap(Key.UpArrow);yield return Tap(Key.RightArrow);yield return Down(1);yield return Tap(Key.Enter);
        yield return Down(4);yield return TestKey(Key.Enter,"Profiles");
        Check(R199Profiles.Name=="AB","name via directional controls");
        R199Profiles.SetFloat(record,642);Check(R199Profiles.Save(),"secondary records");
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Home");
        Check(R199Profiles.Slot==2&&R199Profiles.GetFloat(record,-1f)<0&&!R199Profiles.HasBackup(false),
            "third slot independent");
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Profiles");
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Home");
        Check(R199Profiles.Slot==1&&R199Profiles.GetFloat(record,-1f)==642&&R199Profiles.Name=="AB",
            "second slot retained");
        yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Profiles");
        Shot("Slots");yield return TestKey(Key.Escape,"Home");
        Stop();
    }



    IEnumerator SandKeep199(){
        bool cold=tag.Contains("Cold"),solo=tag.Contains("Solo");
        int size=solo?1:8;
        mode=3;
        float station=0,seconds=0;
        string history="",snapshot="";
        Check(S.Testing&&R164Race.Isolated&&!string.IsNullOrWhiteSpace(R199Profiles.Root),"isolated sand resume");
        if(!cold){
            Check(R199Resume.Saved==null&&R198History.Count==0,"clean desert storage");
            yield return Down(1);yield return TestKey(Key.Enter,"Tracks");yield return Tap(Key.UpArrow);
            yield return TestKey(Key.Enter,"Cars");yield return TestKey(Key.Enter,"Grid");
            if(!solo){yield return Down(1);yield return Tap(Key.LeftArrow);yield return Tap(Key.UpArrow);}
            Check(R198Desert.Active&&R199SandRace.Cars==size,"resume grid size "+size);
            bool guide=!S.Guided;
            yield return Tap(Key.Enter);
            if(guide){yield return Down(1);yield return Tap(Key.Enter);}
        }else{
            var ticket=R199Resume.Saved;
            var a=R198History.At(0);
            Check(ticket!=null&&ticket.field==size&&ticket.course==-2&&ticket.stage==1&&ticket.mode==3&&
                  ticket.station>=3100&&ticket.elapsed>10&&ticket.sand.Length>0&&
                  R198History.Count==1&&a.outcome==R198History.Outcome.Suspended&&a.mode==(solo?1:0),
                  "desert ticket on restart "+size);
            if(issues!=0){Stop();yield break;}
            station=ticket.station;seconds=ticket.elapsed;snapshot=ticket.sand;history=a.id;
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Continue");Shot("Resume");
            yield return Tap(Key.Enter);
        }
        if(issues!=0){Stop();yield break;}
        float until=Time.realtimeSinceStartup+42;
        while(Time.realtimeSinceStartup<until&&(!R164Race.Current||!R164Course.Ready||
            R148Drive.Starting||!R196Practice.Ready||S.Blocked||cold&&!R199Resume.Grounded))yield return null;
        yield return Delay(18);
        menu=FindObjectOfType<R195Menu>();var race=R164Race.Current;var roster=FindObjectOfType<PlayerVehicleSwitcher>();
        Check(race&&roster&&roster.CurrentCar&&menu&&menu.ScreenName=="Off"&&R198Desert.Active&&
              R199SandRace.Models==size-1&&R199SandRace.Cars==size&&R196Practice.Ready&&!race.Started,
              "staged solo or grid with correct field "+R199SandRace.Cars);
        if(cold){
            Check(R199Resume.Pending&&Mathf.Abs(R164Course.PlayerMetres-station)<7&&
                  Mathf.Abs(race.Elapsed-seconds)<.01f&&snapshot==R199SandRace.Snapshot(),
                  "vehicle projection and all saved sand AI states unchanged");
            yield return new WaitForEndOfFrame();Shot("Frozen");
        }
        if(issues!=0){Stop();yield break;}
        car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
        foreach(string row in File.ReadLines(Path.Combine(folder,"routeL.csv"))){
            var f=row.Split(',').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        for(int q=612;q<3445;q++){line[q]=R164Course.Point(2*q);limit[q]=R164Course.SpeedLimit(2*q);}
        index=best=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);j=0;bestT=Time.time;
        Horizontal=Acceleration=BrakeReverse=0;Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
        until=Time.realtimeSinceStartup+20;
        while(Time.realtimeSinceStartup<until&&!race.Started)yield return null;
        Check(race.Started&&(!cold||R199Resume.Resumed&&R199Resume.Saved==null&&Mathf.Abs(race.Elapsed-seconds)<.4f),
              "resume clock "+race.Elapsed+" previous "+seconds);
        if(issues!=0){Stop();yield break;}
        until=Time.realtimeSinceStartup+72;
        while(Time.realtimeSinceStartup<until&&!R196Practice.Completed&&(cold||race.Progress<3110))yield return null;
        if(!cold)yield return TestKey(Key.Escape,"Pause");
        driving=false;Horizontal=Acceleration=BrakeReverse=0;Time.captureDeltaTime=0;Application.targetFrameRate=90;
        if(!cold){
            seconds=race.Elapsed;station=race.Progress;snapshot=R199SandRace.Snapshot();
            Check(race.Stage==1&&station>=3100&&R199Resume.CanStop(race)&&snapshot.Length>0,"desert suspend station "+station);
            if(issues!=0){Stop();yield break;}
            yield return Down(5);yield return TestKey(Key.Enter,"Suspend");Shot("Suspend");
            yield return Tap(Key.UpArrow);yield return Tap(Key.Enter);
            until=Time.realtimeSinceStartup+28;
            while(Time.realtimeSinceStartup<until&&!FindObjectOfType<R147Showroom>())yield return null;
            yield return Delay(30);menu=FindObjectOfType<R195Menu>();
            var ticket=R199Resume.Saved;
            Check(menu&&menu.ScreenName=="Home"&&ticket!=null&&ticket.course==-2&&ticket.field==size&&
                  ticket.sand==snapshot&&Mathf.Abs(ticket.station-station)<.02f&&Mathf.Abs(ticket.elapsed-seconds)<.01f&&
                  R198History.Count==1&&R198History.At(0).outcome==R198History.Outcome.Suspended,
                  "saved once and returned to showroom");
        }else{
            yield return Delay(15);
            for(int t=0;t<200&&!solo&&R199SandRace.Finishers<size;t++)yield return null;
            var a=R198History.At(0);
            Check(R196Practice.Completed&&menu&&menu.ScreenName=="Segment"&&race.Elapsed>seconds&&
                  Mathf.Abs(race.Progress-R198Desert.FinishAt)<.02f&&
                  R198History.Count==1&&a.id==history&&a.outcome==R198History.Outcome.Finish&&
                  Mathf.Abs(a.seconds-race.Elapsed)<.01f&&R199Resume.Saved==null,
                  "one restored history entry, finish "+race.Elapsed);
            Check(solo?(!G.Saved&&G.SampleCount==0&&G.PreviewSand(S.Car,S.Weather)<0):
                  (R199SandRace.Finishers==size&&R199SandRace.DriverAt(R199SandRace.Rank)==-1&&a.position==R199SandRace.Rank),
                  "no partial ghost and all restored competitors finish");
            Shot("Finish");
        }
        Stop();
    }


    IEnumerator Lap200(){
        int laps=tag.StartsWith("Lap2")?2:3;
        if(tag.Contains("Tune")){
            for(int p=0;p<3;p++)Check(R201Bank.Equip(0,p,1),"812 kit "+p);
        }
        mode=3;
        Check(menu&&S.Testing&&R164Race.Isolated,"isolated lap QA");
        if(issues!=0){Stop();yield break;}
        int oldMode=S.Mode,oldFinishes=S.Finishes;
        yield return Down(1);yield return TestKey(Key.Enter,"Tracks");
        yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
        yield return TestKey(Key.Enter,"Events");Shot("Events");
        yield return TestKey(Key.Enter,"Cars");yield return TestKey(Key.Enter,"Grid");
        if(laps==2){
            yield return Down(4);yield return Tap(Key.RightArrow);
            for(int n=0;n<4;n++)yield return Tap(Key.UpArrow);
        }
        if(tag.Contains("Tune")){
            yield return Down(5);yield return Tap(Key.RightArrow);
            Check(S.Contact==2,"aggressive contact via UI");
            for(int control=0;control<5;control++)yield return Tap(Key.UpArrow);
        }
        int size=R199SandRace.Cars;
        Check(R198Desert.Active&&R200Event.Circuit&&R200Event.Laps==laps&&R196Practice.Stage==1&&size==4,
              $"circuit grid size={size} laps={R200Event.Laps} kind={R200Event.Kind}");
        if(issues!=0){Stop();yield break;}
        Shot("Grid");bool tutorial=!S.Guided;
        yield return Tap(Key.Enter);
        if(tutorial){
            Check(menu&&menu.ScreenName=="Guide","lap first-run tutorial");
            yield return Down(1);yield return Tap(Key.Enter);
        }
        float until=Time.realtimeSinceStartup+40;
        while(Time.realtimeSinceStartup<until&&(!R164Race.Current||!R164Course.Ready||
              !R196Practice.Ready||R148Drive.Starting||S.Blocked)&&!R196Practice.Failed)yield return null;
        yield return Delay(14);
        menu=FindObjectOfType<R195Menu>();
        var race=R164Race.Current;
        var roster=FindObjectOfType<PlayerVehicleSwitcher>();
        Check(menu&&menu.ScreenName=="Off"&&roster&&roster.CurrentCar&&race&&R196Practice.Ready&&race.GridHeld&&
            !race.Started&&!race.Finished&&!S.Blocked&&R200Event.Checks==0&&R199SandRace.Models==size-1,
            "circuit grounded on grid "+(menu?menu.ScreenName:"missing"));
        if(issues!=0){Stop();yield break;}
        car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
        float from=R196Practice.StartMetres,to=R196Practice.EndMetres;
        Check(rb&&R164Course.PlayerStage==1&&Mathf.Abs(R164Course.PlayerMetres-from)<2&&from==1240&&to-from==1700*laps,
            $"circuit metre range {from} to {to}");
        var desert=FindObjectOfType<R198Desert>();
        Check(desert&&desert.GetComponentsInChildren<MeshCollider>().Length==8,"one physical circuit with eight road meshes");
        if(tag.Contains("Tune")){
           var installed=R201Tune.Resolve(race.Slot);
           Check(installed.Power>1&&installed.Brake>1&&installed.Grip>1&&R164Race.ContactLevel==2,"tuned live player");
        }
        float length=0,worst=0,seam=0;
        for(int k=0;k<850;k++){
            float at=from+2*k;
            var pt=R164Course.Point(at);
            length+=Vector3.Distance(pt,R164Course.Point(at+2));
            worst=Mathf.Max(worst,Vector3.Distance(pt,R164Course.Point(at+1700)));
            if(laps==3)worst=Mathf.Max(worst,Vector3.Distance(pt,R164Course.Point(at+3400)));
        }
        seam=Vector3.Angle(R164Course.Point(from)-R164Course.Point(from-2),R164Course.Point(from+2)-R164Course.Point(from));
        Check(worst<.001f&&Mathf.Abs(length-1700)<.08f&&seam<1,
            $"circuit actual length={length:F3} mismatch={worst:F4} angle={seam:F3}");
        // Exercise the real projection with a reverse trace while still held on
        // the starting grid. No vehicle transform or physics state is changed.
        bool reverse=true;
        for(int k=1;k<=6;k++){
            R164Course.Sample(R164Course.Point(from-2*k));
            reverse&=Mathf.Abs(R164Course.PlayerMetres-(from-2*k))<.03f;
        }
        for(int k=5;k>=0;k--)R164Course.Sample(R164Course.Point(from-2*k));
        R164Course.Sample(car.transform.position);
        Check(reverse&&Mathf.Abs(R164Course.PlayerMetres-from)<2&&R200Event.Checks==0,
            "synthetic reverse trace never projects to a later lap");
        if(issues!=0){Stop();yield break;}
        foreach(string row in File.ReadLines(Path.Combine(folder,"routeL.csv"))){
            var f=row.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        for(int k=612;k<3445;k++){line[k]=R164Course.Point(2*k);limit[k]=R164Course.SpeedLimit(2*k);}
        var track=FindObjectOfType<R196Map>();
        int maps=0,lights=0,gates=0,shots=0;
        bool green=false,reset=false,jump=false,wrong=false;
        float previous=from;var prior=rb.position;
        index=best=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);j=0;bestT=Time.time;
        Horizontal=Acceleration=BrakeReverse=0;
        Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
        until=Time.realtimeSinceStartup+75;
        while(Time.realtimeSinceStartup<until&&race&&!R196Practice.Completed&&!R196Practice.Failed){
            if(race.CountingDown&&race.StartSignal>0)lights|=1<<race.StartSignal;
            if(race.StartSignal==4)green=true;
            float at=R164Course.PlayerMetres;
            if(track&&track.Showing)maps=Mathf.Max(maps,track.VisibleRivals);
            if(race.Started){
                jump|=Mathf.Abs(previous-at)>12||Vector3.Distance(prior,rb.position)>12;
                wrong|=R164Course.PlayerStage!=1||R200Event.Checks<gates||
                       R200Event.Checks>gates+1||at>from+(R200Event.Checks+1)*1700+10;
                if(R200Event.Checks>gates){
                    gates=R200Event.Checks;
                    Check(Mathf.Abs(at-(from+1700*gates))<10&&R200Event.Split(gates-1)>15,
                        $"lap gate {gates} at={at:F2} split={R200Event.Split(gates-1):F3}");
                }
                if(shots<laps&&at>from+1700*shots+138){
                    yield return new WaitForEndOfFrame();Shot("Lap"+(++shots));
                }
                if(laps==2&&!reset&&at>from+2040){
                    reset=true;
                    yield return TestKey(Key.Escape,"Pause");
                    yield return Down(1);yield return TestKey(Key.Enter,"Off");
                    yield return Delay(25);
                    at=R164Course.PlayerMetres;
                    Check(S.Recovered&&R195Recovery.Current.Resets==1&&R200Event.Checks==1&&
                        R200Circuit.LapAt(at)==2&&at>from+1850,"respawn on second lap m="+at);
                    best=index=Mathf.RoundToInt(at*.5f);bestT=Time.time;
                }
            }
            previous=at;prior=rb.position;
            if(Time.time-bestT>=21||j>15000)break;
            yield return null;
        }
        driving=false;Horizontal=Acceleration=BrakeReverse=0;
        Time.captureDeltaTime=0;Application.targetFrameRate=90;
        yield return Delay(15);
        Check(race&&R196Practice.Completed&&menu&&menu.ScreenName=="Segment"&&Time.timeScale==0&&
            Mathf.Abs(race.Progress-to)<.02f&&R200Event.Checks==laps&&!jump&&!wrong&&shots==laps,
            $"circuit finish laps={R200Event.Checks} at={R164Course.PlayerMetres:F2} time={R196Practice.Elapsed:F3} jump={jump} invalid={wrong} shots={shots}");
        if(issues!=0){Stop();yield break;}
        float total=0;
        for(int n=0;n<laps;n++){
            float split=R200Event.Split(n);
            Check(split>15&&split<200,$"circuit lap {n+1} seconds={split:F3}");
            total+=split;
        }
        Check(Mathf.Abs(total-race.Elapsed)<.01f&&R200Event.Split(laps)==-1&&race.FinishCues==1,
              "split sum matches race clock "+total);
        Check(maps>0&&lights==14&&green&&R195Recovery.Current.Resets==(laps==2?1:0),"lap map, countdown, recovery");
        int rank=R199SandRace.Rank;
        for(int n=0;n<240&&R199SandRace.Finishers<size;n++)yield return null;
        Check(R199SandRace.Finishers==size&&R199SandRace.Rank==rank&&R199SandRace.DriverAt(rank)==-1,
            "all circuit opponents finished "+R199SandRace.Finishers);
        Check(!G.Saved&&S.Finishes==oldFinishes,"independent circuit no full-route PB/ghost");
        Debug.Log($"JOURNEY LAP laps={laps} length={length:F3} total={total:F3} seconds={race.Elapsed:F3} rank={rank} field={size} resets={R195Recovery.Current.Resets} markers={maps} seam={seam:F4}");
        Shot("Result");if(tag.StartsWith("Lap")&&tag.Contains("Film")){yield return Film202("Segment",R199SandRace.Cars);yield return Tap(Key.DownArrow);}yield return Tap(Key.Enter);
        until=Time.realtimeSinceStartup+30;
        while(Time.realtimeSinceStartup<until&&!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(30);menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&Time.timeScale==1&&S.Blocked&&
              !R198Desert.Active&&!R200Event.Circuit&&!R196Practice.Active&&S.Mode==oldMode,"circuit returned to showroom");
        Stop();
    }
    IEnumerator Keep200(){
        bool cold=tag.Contains("Cold");
        const int size=4;
        mode=3;
        float station=0,seconds=0,split=0;
        string history="",snapshot="";
        Check(S.Testing&&R164Race.Isolated&&!string.IsNullOrWhiteSpace(R199Profiles.Root),"isolated circuit resume");
        if(!cold){
            Check(R199Resume.Saved==null&&R198History.Count==0,"clean circuit storage");
            yield return Down(1);yield return TestKey(Key.Enter,"Tracks");yield return Tap(Key.UpArrow);
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Events");
            yield return TestKey(Key.Enter,"Cars");yield return TestKey(Key.Enter,"Grid");
            Check(R198Desert.Active&&R199SandRace.Cars==size,"resume grid size "+size);
            bool guide=!S.Guided;
            yield return Tap(Key.Enter);
            if(guide){yield return Down(1);yield return Tap(Key.Enter);}
        }else{
            var ticket=R199Resume.Saved;
            var a=R198History.At(0);
            Check(ticket!=null&&ticket.field==size&&ticket.course==-2&&ticket.stage==1&&ticket.mode==3&&
                  ticket.kind==1&&ticket.laps==3&&ticket.marks!=null&&ticket.marks.Length==1&&ticket.marks[0]>0&&
                  ticket.station>=3350&&ticket.station<4600&&ticket.elapsed>10&&ticket.sand.Length>0&&
                  R198History.Count==1&&a.outcome==R198History.Outcome.Suspended&&a.kind==1&&a.laps==3&&a.mode==0,
                  "circuit ticket on restart "+size);
            if(issues!=0){Stop();yield break;}
            split=ticket.marks[0];station=ticket.station;seconds=ticket.elapsed;snapshot=ticket.sand;history=a.id;
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Continue");Shot("Resume");
            yield return Tap(Key.Enter);
        }
        if(issues!=0){Stop();yield break;}
        float until=Time.realtimeSinceStartup+42;
        while(Time.realtimeSinceStartup<until&&(!R164Race.Current||!R164Course.Ready||
            R148Drive.Starting||!R196Practice.Ready||S.Blocked||cold&&!R199Resume.Grounded))yield return null;
        yield return Delay(18);
        menu=FindObjectOfType<R195Menu>();var race=R164Race.Current;var roster=FindObjectOfType<PlayerVehicleSwitcher>();
        Check(race&&roster&&roster.CurrentCar&&menu&&menu.ScreenName=="Off"&&R198Desert.Active&&
              R200Event.Circuit&&R200Event.Laps==3&&R199SandRace.Models==size-1&&R199SandRace.Cars==size&&R196Practice.Ready&&!race.Started,
              "staged circuit with correct field "+R199SandRace.Cars);
        if(cold){
            Check(R199Resume.Pending&&R200Event.Checks==1&&R200Event.LapNumber==2&&
                  Mathf.Abs(R200Event.Split(0)-split)<.002f&&Mathf.Abs(R164Course.PlayerMetres-station)<7&&
                  Mathf.Abs(race.Elapsed-seconds)<.01f&&snapshot==R199SandRace.Snapshot(),
                  "vehicle projection and all saved sand AI states unchanged");
            yield return new WaitForEndOfFrame();Shot("Frozen");
        }
        if(issues!=0){Stop();yield break;}
        car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
        foreach(string row in File.ReadLines(Path.Combine(folder,"routeL.csv"))){
            var f=row.Split(',').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        for(int q=612;q<3445;q++){line[q]=R164Course.Point(2*q);limit[q]=R164Course.SpeedLimit(2*q);}
        index=best=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);j=0;bestT=Time.time;
        Horizontal=Acceleration=BrakeReverse=0;Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
        until=Time.realtimeSinceStartup+20;
        while(Time.realtimeSinceStartup<until&&!race.Started)yield return null;
        Check(race.Started&&(!cold||R199Resume.Resumed&&R199Resume.Saved==null&&Mathf.Abs(race.Elapsed-seconds)<.4f),
              "resume clock "+race.Elapsed+" previous "+seconds);
        if(issues!=0){Stop();yield break;}
        until=Time.realtimeSinceStartup+72;
        bool third=false,dropped=false;
        while(Time.realtimeSinceStartup<until&&!R196Practice.Completed&&(cold||race.Progress<3360)){
            if(cold){
                dropped|=R200Event.Checks<1||R164Course.PlayerMetres<2940||Mathf.Abs(R200Event.Split(0)-split)>.002f;
                if(!third&&race.Progress>4780&&R200Event.Checks==2){
                    third=true;yield return new WaitForEndOfFrame();Shot("Third");
                }
            }
            yield return null;
        }
        if(!cold)yield return TestKey(Key.Escape,"Pause");
        driving=false;Horizontal=Acceleration=BrakeReverse=0;Time.captureDeltaTime=0;Application.targetFrameRate=90;
        if(!cold){
            seconds=race.Elapsed;station=race.Progress;snapshot=R199SandRace.Snapshot();
            Check(race.Stage==1&&station>=3350&&station<4600&&R200Event.Checks==1&&R200Event.LapNumber==2&&R199Resume.CanStop(race)&&snapshot.Length>0,"circuit suspend station "+station);
            if(issues!=0){Stop();yield break;}
            yield return Down(5);yield return TestKey(Key.Enter,"Suspend");Shot("Suspend");
            yield return Tap(Key.UpArrow);yield return Tap(Key.Enter);
            until=Time.realtimeSinceStartup+28;
            while(Time.realtimeSinceStartup<until&&!FindObjectOfType<R147Showroom>())yield return null;
            yield return Delay(30);menu=FindObjectOfType<R195Menu>();
            var ticket=R199Resume.Saved;
            Check(menu&&menu.ScreenName=="Home"&&ticket!=null&&ticket.course==-2&&ticket.field==size&&
                  ticket.kind==1&&ticket.laps==3&&ticket.marks.Length==1&&ticket.sand==snapshot&&Mathf.Abs(ticket.station-station)<.02f&&Mathf.Abs(ticket.elapsed-seconds)<.01f&&
                  R198History.Count==1&&R198History.At(0).outcome==R198History.Outcome.Suspended,
                  "saved once and returned to showroom");
        }else{
            yield return Delay(15);
            for(int t=0;t<240&&R199SandRace.Finishers<size;t++)yield return null;
            var a=R198History.At(0);
            Check(R196Practice.Completed&&menu&&menu.ScreenName=="Segment"&&race.Elapsed>seconds&&
                  Mathf.Abs(race.Progress-6340)<.02f&&R200Event.Checks==3&&third&&!dropped&&
                  Mathf.Abs(R200Event.Split(0)-split)<.002f&&a!=null&&a.marks.Length==3&&
                  Mathf.Abs(a.marks[0]-split)<.002f&&Mathf.Abs(a.marks[2]-race.Elapsed)<.005f&&
                  R198History.Count==1&&a.id==history&&a.outcome==R198History.Outcome.Finish&&
                  Mathf.Abs(a.seconds-race.Elapsed)<.01f&&R199Resume.Saved==null,
                  "one restored history entry, finish "+race.Elapsed);
            Check(R199SandRace.Finishers==size&&R199SandRace.DriverAt(R199SandRace.Rank)==-1&&
                a!=null&&a.position==R199SandRace.Rank&&!G.Saved,"resumed lap countdown, standings and history");
            var drivers=new HashSet<int>();float previous=0;
            for(int p=1;p<=size;p++){
                int id=R199SandRace.DriverAt(p);float clock=R199SandRace.FinishTime(id);
                Check(drivers.Add(id)&&id>=-1&&id<size-1&&clock>=previous&&clock>0&&
                    (id>=0||Mathf.Abs(clock-race.Elapsed)<.002f),"lap restart order "+p+" / "+id+" / "+clock);
                previous=clock;
            }
            Debug.Log($"JOURNEY KEEP laps={R200Event.Checks} first={split:F3} kept={R200Event.Split(0):F3} saved={seconds:F3} resumedAt={station:F2} total={race.Elapsed:F3} place={R199SandRace.Rank}");
            Shot("Finish");
        }
        Stop();
    }
    IEnumerator Duel200(){
        bool cut=tag.StartsWith("DuelCut");
        int size=tag.StartsWith(cut?"DuelCut4":"DuelChase4")?4:tag.StartsWith(cut?"DuelCut6":"DuelChase6")?6:8;
        int kind=cut?2:3;
        int index=1;
        Check(S.Testing&&R164Race.Isolated&&!string.IsNullOrWhiteSpace(R199Profiles.Root),"isolated duel");
        if(issues!=0){Stop();yield break;}
        int normal=S.Mode,finishes=S.Finishes,wins=S.Wins;
        mode=3;
        yield return Down(1);yield return TestKey(Key.Enter,"Tracks");
        yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
        yield return TestKey(Key.Enter,"Events");
        yield return Down(kind-1);Shot("Events");
        yield return TestKey(Key.Enter,"Cars");
        Check(R198Desert.Active&&R200Event.Kind==kind&&R196Practice.Active&&R196Practice.Stage==index,"duel "+kind);
        yield return TestKey(Key.Enter,"Grid");
        if(issues!=0){Stop();yield break;}
        int slot=S.Car,weather=S.Weather;
        yield return Down(1);
        Check(R199SandRace.Cars==4,"default competitive grid");
        for(int q=4;q<size;q+=2)yield return Tap(Key.RightArrow);
        Check(R199SandRace.Cars==size&&R199SandRace.Racing,"duel field "+size);
        if(size!=6){
            yield return Down(2);yield return Tap(size==4?Key.LeftArrow:Key.RightArrow);
            Check(S.Difficulty==(size==4?0:2),"difficulty "+S.Difficulty);
            yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
        }
        Shot("Grid");
        yield return Tap(Key.UpArrow);
        if(issues!=0){Stop();yield break;}
        var records=new float[3];
        for(int k=0;k<3;k++)records[k]=R195Event.Best(k,slot,weather,S.Field,S.Difficulty,S.Contact);
        bool first=!S.Guided;
        yield return Tap(Key.Enter);
        if(first){
            Check(menu&&menu.ScreenName=="Guide","practice first run guide");
            if(issues!=0){Stop();yield break;}
            yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        }
        string route=Path.Combine(folder,"routeL.csv");
        if(!File.Exists(route)){Check(false,"routeL.csv missing");Stop();yield break;}
        foreach(string row in File.ReadLines(route)){
            var f=row.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        {
            float deadline=Time.realtimeSinceStartup+42;
            while(Time.realtimeSinceStartup<deadline){
                if(R164Race.Current&&R164Course.Ready&&(R196Practice.Failed||(R196Practice.Ready&&!R148Drive.Starting&&!S.Blocked)))break;
                yield return null;
            }
            yield return Delay(14);
            menu=FindObjectOfType<R195Menu>();
            var race=R164Race.Current;
            var roster=FindObjectOfType<PlayerVehicleSwitcher>();
            Check(menu&&menu.ScreenName=="Off"&&race&&roster&&roster.CurrentCar&&
                  R196Practice.Ready&&!R196Practice.Failed&&!R196Practice.Completed&&!R148Drive.Starting&&
                  R196Practice.Stage==index&&Time.timeScale>0&&!S.Blocked,"race ready");
            if(issues!=0){Stop();yield break;}
            car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
            float from=R196Practice.StartFor(index),to=R196Practice.EndFor(index);
            Check(rb&&R164Course.PlayerStage==index&&Mathf.Abs(R164Course.PlayerMetres-from)<2&&
                  Vector3.Distance(car.transform.position,R164Course.Point(from))<5&&to>from+1000,
                  $"practice grid metres={R164Course.PlayerMetres:F2} target={from:F2} end={to:F2}");
            Check(race.Practising&&!race.Started&&!race.Finished&&race.GridHeld&&race.EventMode==3&&
                  race.Elapsed==0&&race.CompletedStages==0&&R164Race.FieldSize==1&&!R162Rivals.Current&&
                  race.Slot==slot&&R170Weather.Mode==weather&&!S.Recovered,
                  $"sand interlock city AI disabled car={race.Slot} mode={race.EventMode} slot={slot} weather={R170Weather.Mode}");
            Check(!GameObject.Find("AI Car 1")&&!GameObject.Find("AI Car 2")&&!GameObject.Find("AI Car 3"),
                  "legacy city opponents inactive");
            Check(R198Desert.Active&&SceneManager.GetSceneByName("Desert_Crimson_Track").isLoaded&&to-from==5200,"desert scene and distance");
            for(int q=612;q<3445;q++){line[q]=R164Course.Point(2*q);limit[q]=R164Course.SpeedLimit(2*q);}
            this.index=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);
            bool started=false,green=false,contact=false,gateShot=false;
            int mapCount=0,lights=0,lastGate=0;
            var tracking=FindObjectOfType<R196Map>();
            Check(R199SandRace.Models==size-1,"loaded rival models "+R199SandRace.Models);
            Check(!G.HasGhost&&!G.HasDelta&&!G.Visible&&G.SampleCount==0,"ghost isolated");
            Check(R199SandRace.Rank==(size==8?4:3),"grid P"+R199SandRace.Rank);
            if(cut)Check(R199SandRace.Remaining==size&&R199SandRace.NextGate>from+600&&R199SandRace.NextGate<to,"first threshold");
            else Check(R199SandRace.Target==0&&Mathf.Abs(R199SandRace.TargetGap-42)<2,"quarry 42 m lead");
            yield return new WaitForEndOfFrame();Shot("Stagger");
            int nextShot=0;float[] targets={120,570,1600,3800};
            if(issues!=0){Stop();yield break;}
            best=this.index;bestT=Time.time;j=0;
            Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
            bool relocated=false;
            deadline=Time.realtimeSinceStartup+90;
            while(Time.realtimeSinceStartup<deadline&&race&&!R196Practice.Completed&&!R196Practice.Failed){
                if(race.Started&&R164Course.Relocated)relocated=true;
                if(race.CountingDown&&race.StartSignal>0)lights|=1<<race.StartSignal;
                if(race.StartSignal==4)green=true;
                if(race.Started&&!started){
                    started=true;
                    yield return new WaitForEndOfFrame();
                    Check(race.Elapsed<.06f&&G.SampleCount==0,"green lock");
                }
                if(tracking)mapCount=Mathf.Max(mapCount,tracking.VisibleRivals);
                if(cut){
                    if(!gateShot&&R199SandRace.GateGap<130){
                        gateShot=true;yield return new WaitForEndOfFrame();Shot("CutSoon");
                    }
                    if(lastGate!=R199SandRace.GateIndex){
                        Check(lastGate+1==R199SandRace.GateIndex&&R199SandRace.Remaining==size-lastGate-1,"one cut per gate "+lastGate);
                        lastGate=R199SandRace.GateIndex;
                        if(!contact){contact=true;yield return new WaitForEndOfFrame();Shot("Reduced");}
                    }
                }else if(!contact&&R199SandRace.ChaseCaught){
                    contact=true;yield return new WaitForEndOfFrame();Shot("Overtake");
                }
                if(nextShot<targets.Length&&race.Progress-from>targets[nextShot]){
                    yield return new WaitForEndOfFrame();Shot("Sector"+nextShot++);
                }
                if(Time.time-bestT>=21||j>15000)break;
                yield return null;
            }
            driving=false;Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=0;Application.targetFrameRate=90;
            yield return Delay(14);
            bool outNow=R199SandRace.PlayerOut;
            Check(race&&race.Started&&R196Practice.Completed&&menu&&menu.ScreenName=="Segment"&&Time.timeScale==0,
                  $"duel result metre={R164Course.PlayerMetres:F2} seconds={R196Practice.Elapsed:F3} ticks={j} page={(menu?menu.ScreenName:"missing")}");
            if(issues!=0){Stop();yield break;}
            Check(!relocated&&R195Recovery.Current&&R195Recovery.Current.Resets==0&&
                  (outNow?cut&&race.Progress<to:Mathf.Abs(race.Progress-to)<.03f),"uninterrupted heat or player cut");
            Check(race.Practising&&!race.Finished&&!race.NewBest&&race.CompletedStages==1&&
                  !R164Course.ValidRun&&S.Finishes==finishes&&S.Wins==wins,"no overwrite of main finish");
            for(int k=0;k<3;k++)Check(records[k]==R195Event.Best(k,slot,weather,S.Field,S.Difficulty,S.Contact),"unchanged race bank "+k);
            var log=R198History.At(0);
            Check(race.FinishCues==1&&log!=null&&log.course==-2&&log.mode==0&&log.outcome==R198History.Outcome.Finish&&log.kind==kind&&log.field==size&&log.position==R199SandRace.Rank&&Mathf.Abs(log.seconds-race.Elapsed)<.02f,"history clock and position");
            Check(lights==14&&green,"all countdown lamps "+lights);
            Check(!G.HasGhost&&!G.Saved&&G.SampleCount==0,"no multiplayer ghost");
            Check(mapCount>0,"map competitors "+mapCount);
            int rank=R199SandRace.Rank;
            for(int ticks=0;ticks<240&&R199SandRace.Finishers<size;ticks++)yield return null;
            Check(R199SandRace.Finishers==size&&R199SandRace.Rank==rank,"fixed final place "+rank+" resolved "+R199SandRace.Finishers);
            var entries=new HashSet<int>();float priorTime=0,cutTime=999999;
            for(int k=1;k<=size;k++){
                int id=R199SandRace.DriverAt(k);
                float seconds=R199SandRace.FinishTime(id),stamp=R199SandRace.CutAt(id);
                bool outByGate=cut&&k>2;
                Check(entries.Add(id)&&id>=-1&&id<size-1&&outByGate==R199SandRace.Eliminated(id)&&
                      (outByGate?seconds<0&&stamp>0&&stamp<cutTime:seconds>=priorTime&&seconds>0&&stamp<0)&&
                      (id!=-1||rank==k&&(outByGate?Mathf.Abs(race.Elapsed-stamp)<.2f:Mathf.Abs(seconds-race.Elapsed)<.002f)),
                    $"duel P{k} id={id} finish={seconds:F3} cut={stamp:F3}");
                if(outByGate)cutTime=stamp;else priorTime=seconds;
            }
            if(cut){
                Check(R199SandRace.Remaining==2&&R199SandRace.GateIndex==size-2&&outNow==(rank>2),"two finalists");
                if(size==4)Check(!outNow,"easy survived");
                if(size==8)Check(outNow,"expert player eliminated");
            }else{
                bool ahead=R199SandRace.FinishTime(-1)<=R199SandRace.FinishTime(0);
                Check(R199SandRace.ChaseWon==ahead&&!outNow&&(!ahead||R199SandRace.ChaseCaught),"target race result");
                if(size==4)Check(ahead,"easy overtake");
                if(size==8)Check(!ahead,"expert target escaped");
            }
            Debug.Log($"JOURNEY DUEL kind={kind} field={size} rank={rank} passes={R199SandRace.Passes} map={mapCount} out={outNow} gates={R199SandRace.GateIndex} won={R199SandRace.ChaseWon} caught={R199SandRace.ChaseCaught} time={race.Elapsed:F3}");
            Shot("Results");
            if(issues!=0){Stop();yield break;}
        }
        yield return Tap(Key.Enter);
        float back=Time.realtimeSinceStartup+28;
        while(Time.realtimeSinceStartup<back&&!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(30);
        menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&Time.timeScale==1&&!AudioListener.pause&&
              !R198Desert.Active&&!R196Practice.Active&&!R196Practice.Completed&&!R196Practice.Ready&&S.Mode==normal&&
              S.Car==slot&&S.Finishes==finishes&&S.Wins==wins,"practice returned to regular menu mode="+S.Mode);
        Stop();
    }
    IEnumerator SeriesLegacy200(){
        var root=R199Profiles.Root;
        if(!S.Testing||!R164Race.Isolated||string.IsNullOrEmpty(root)||root!=S.TestDirectory||
           !Path.GetFileName(root).StartsWith("Profile_SeriesLegacy")){
            Check(false,"legacy tests require an isolated driver");Stop();yield break;
        }
        var path=Path.Combine(root,"season199.json");
        if(File.Exists(path)||File.Exists(path+".bak")){Check(false,"fresh directory for old seasons");Stop();yield break;}
        Directory.CreateDirectory(root);
        // Both fixtures are the previous revision's automated race results.
        const string pair="{\"version\":1,\"season\":1,\"done\":2,\"titles\":0,\"previousChampion\":-1,\"uid\":\"45e6181b00774530b5b869b84a508957\",\"end\":\"finish\",\"places\":[1,3,2,6,4,7,5,8,1,3,2,7,4,6,5,8,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],\"cars\":[0,0,0,0,0,0],\"seconds\":[632.14404296875,632.7005004882813,0.0,0.0,0.0,0.0]}";
        const string finals="{\"version\":1,\"season\":1,\"done\":6,\"titles\":0,\"previousChampion\":-1,\"uid\":\"3fe12e624bd049aab45ae8bad6c5903b\",\"end\":\"finish\",\"places\":[1,3,2,6,4,7,5,8,1,3,2,7,4,6,5,8,3,2,1,7,4,5,6,8,3,2,1,7,4,5,6,8,8,3,2,6,1,5,4,7,8,6,4,2,1,5,7,3],\"cars\":[0,0,0,0,0,0],\"seconds\":[632.1480102539063,632.7029418945313,633.2954711914063,633.296630859375,632.8530883789063,632.2041015625]}";
        File.WriteAllText(path,pair);
        R199Season.Reset();R199Season.Hall();
        Check(R199Season.Legacy&&R199Season.Done==2&&R199Season.Points(0)==50&&R199Season.Kind(2)==-1&&
            R199Season.Weather(2)==2&&R199Season.Weather(3)==4&&R199Season.ValidTicket("45e6181b00774530b5b869b84a508957-2"),
            "legacy unfinished season retains scores weather and ticket");
        yield return Down(3);yield return TestKey(Key.Enter,"Career");
        yield return Down(4);yield return TestKey(Key.Enter,"Campaign");
        yield return Down(1);yield return TestKey(Key.Enter,"Season");Shot("Classic");
        yield return TestKey(Key.Enter,"Cars");
        Check(R199Season.Round==2&&R199Season.Active&&S.Weather==2&&S.Mode==0&&!R196Practice.Active&&!R198Desert.Active,
            "saved classic stage three is still a full race");
        yield return TestKey(Key.Escape,"Season");
        Check(File.ReadAllText(path)==pair,"classic season not rewritten by preview");
        yield return TestKey(Key.Escape,"Campaign");
        File.WriteAllText(path,finals);
        R199Season.Reset();R199Season.Hall();
        Check(R199Season.Legacy&&R199Season.Complete&&R199Season.Champion==2&&R199Season.Points(2)==116&&
             R199Season.Points(0)==88,"legacy champion and six complete entries");
        yield return TestKey(Key.Enter,"Season");yield return TestKey(Key.Enter,"SeasonCup");Shot("ClassicPodium");
        yield return TestKey(Key.Enter,"SeasonCup");yield return TestKey(Key.Enter,"SeasonCup");
        Check(File.ReadAllText(path)==finals,"cancel leaves old season identical");
        yield return TestKey(Key.Enter,"SeasonCup");yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Season");
        Check(!R199Season.Legacy&&R199Season.Number==2&&R199Season.Done==0&&R199Season.PreviousChampion==2&&
              R199Season.Kind(2)==1&&R199Season.Laps(2)==2&&File.ReadAllText(path+".bak")==finals,
              "new season switches to mixed calendar and backs up the old six results");
        Shot("Migrated");
        Stop();
    }

    IEnumerator Series200(){
        if(tag.Contains("Legacy")){yield return SeriesLegacy200();yield break;}
        int total=tag.Contains("All")?6:2;
        bool cold=tag.Contains("Cold");
        mode=0;
        Check(S.Testing&&!string.IsNullOrEmpty(R199Profiles.Root)&&R164Race.Isolated,"season isolated test profile");
        if(issues!=0){Stop();yield break;}
        yield return Down(3);yield return TestKey(Key.Enter,"Career");
        yield return Down(4);yield return TestKey(Key.Enter,"Campaign");
        yield return Down(1);yield return TestKey(Key.Enter,"Season");
        Check(!R199Season.Legacy&&!R199Season.Damaged&&!R199Season.Active&&R199Season.Number==1&&R199Season.Done==(cold?total:0),"season menu load "+R199Season.Done);
        if(issues!=0){Stop();yield break;}
        if(cold){
            Check(S.Finishes==total&&R198Campaign.XP>=100*total&&R199Season.Points(0)>0,"cold championship XP + results");
            Check(!R201Bank.Failed&&R201Bank.Earned>0&&R201Bank.Balance==5000+R201Bank.Earned-(total==2?6400:0),"season wallet on disk");
            if(total==2){
                R198Campaign.Active=true;
                Check(S.Car==1&&R198Campaign.Allowed(1)&&R201Bank.Owned(1),"V8 eligible after relaunch");
                R198Campaign.Active=false;
            }
            Shot("Restored");
            yield return Down(1);yield return TestKey(Key.Enter,"SeasonTable");Shot("TableCold");
            yield return TestKey(Key.Escape,"Season");yield return Tap(Key.UpArrow);
            if(total==6){
                int champion=R199Season.Champion,titles=R199Season.Titles;
                Check(champion>=0&&champion<8&&titles==(champion==0?1:0),"champion persisted");
                yield return TestKey(Key.Enter,"SeasonCup");Shot("CupCold");
                yield return TestKey(Key.Enter,"SeasonCup");
                yield return TestKey(Key.Enter,"SeasonCup");
                Check(R199Season.Complete&&R199Season.Number==1,"new season defaults to cancel");
                yield return TestKey(Key.Enter,"SeasonCup");yield return Tap(Key.UpArrow);
                yield return TestKey(Key.Enter,"Season");
                Check(R199Season.Number==2&&R199Season.Done==0&&R199Season.Points(0)==0&&
                    R199Season.PreviousChampion==champion&&R199Season.Titles==titles&&S.Finishes==6&&R198Campaign.XP>=600,"new season preserves titles + profile");
                Shot("NextYear");
            }else{
                yield return TestKey(Key.Enter,"Cars");
                Check(R199Season.Active&&R199Season.Round==2&&S.Weather==0&&S.Difficulty==1&&R199Season.Sand&&R200Event.Circuit&&R200Event.Laps==2,"resume in chapter two at circuit");
                yield return TestKey(Key.Escape,"Season");
                Check(!R199Season.Active&&!R198Campaign.Active&&!R196Practice.Active&&!R198Desert.Active&&R199Season.Done==2,"exit pregrid keeps score");
            }
            Stop();yield break;
        }
        Shot("Schedule");
        yield return TestKey(Key.Enter,"Cars");string initial=R199Season.Token;
        Check(R199Season.Active&&R198Campaign.Active&&initial.Length>0,"season ticket");
        yield return TestKey(Key.Escape,"Season");
        Check(!R199Season.Active&&!R198Campaign.Active,"abandoned car selection can return to ordinary races");
        yield return TestKey(Key.Enter,"Cars");
        Check(initial==R199Season.Token&&S.Mode==0&&S.Field==8&&!R198Campaign.Allowed(3),"same round on pregrid retry");
        if(issues!=0){Stop();yield break;}
        foreach(string row in File.ReadLines(Path.Combine(folder,"routeL.csv"))){
            var f=row.Split(',').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        var baseRoad=line.ToArray();var baseSpeed=limit.ToArray();
        int[] modes={-1,0,1,3,2,-1};
        int[] weather={0,1,0,0,3,0};
        int[] expected=new int[8];
        int[] prizes={0,25,18,15,12,10,8,6,4};
        for(int n=0;n<total;n++){
            bool sand=modes[n]>=0;
            mode=sand?3:0;
            if(n>0){
                yield return Delay(25);menu=FindObjectOfType<R195Menu>();
                Check(menu&&menu.ScreenName=="Cars"&&R199Season.Active&&R199Season.Round==n&&R199Season.Done==n,
                    "direct next round "+n+" actual="+(menu?menu.ScreenName:"absent"));
                if(issues!=0){Stop();yield break;}
                yield return Tap(Key.RightArrow);
                Check(R198Campaign.Allowed(S.Car)&&S.Car==0&&!R198Campaign.Allowed(1)&&R198Campaign.Level>=R198Campaign.UnlockLevel(1),"V8 available to buy but not owned in this round");
                yield return Tap(Key.LeftArrow);
            }
            Check(R199Season.Sand==sand&&R198Desert.Active==sand&&R196Practice.Active==sand&&
                (!sand||R200Event.Kind==modes[n]&&R199SandRace.Cars==8&&R200Event.Circuit==(n==2)&&
                (n!=2||R200Event.Laps==2))&&S.Mode==mode&&S.Weather==weather[n],"correct route and rules station "+(n+1));
            yield return TestKey(Key.Enter,"Grid");
            for(int i=0;i<5;i++){yield return Down(1);yield return Tap(Key.RightArrow);}
            Check(S.Mode==mode&&S.Car==0&&S.Field==8&&S.Weather==R199Season.Weather(n)&&
                S.Difficulty==R199Season.Difficulty(n)&&S.Contact==R199Season.Contact(n),"season grid locks "+n);
            if(issues!=0){Stop();yield break;}
            yield return TestKey(Key.Escape,"Cars");yield return TestKey(Key.Enter,"Grid");
            if(n==0)Shot("Grid");else if(sand)Shot("Grid"+(n+1));
            bool first=!S.Guided;
            yield return Tap(Key.Enter);
            if(first){
                Check(menu&&menu.ScreenName=="Guide","season guide");
                yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
            }
            float until=Time.realtimeSinceStartup+45;
            while(Time.realtimeSinceStartup<until&&(!SceneManager.GetSceneByName(R147Showroom.Race).isLoaded||
                R148Drive.Starting||!R164Course.Ready||!SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded||
                (sand&&(!R196Practice.Ready||S.Blocked))))yield return null;
            yield return Delay(20);menu=FindObjectOfType<R195Menu>();
            var race=R164Race.Current;
            var roster=FindObjectOfType<PlayerVehicleSwitcher>();
            Check(menu&&menu.ScreenName=="Off"&&roster&&race&&race.EventMode==mode&&
                (sand?R199SandRace.Racing&&R199SandRace.Models==7&&R164Race.FieldSize==1&&!R162Rivals.Current:
                    R164Race.FieldSize==8&&R162Rivals.Current&&R162Rivals.Current.Count==7)&&
                R198Campaign.Active&&R199Season.Active&&
                R170Weather.Mode==R199Season.Weather(n)&&R164Race.Difficulty==R199Season.Difficulty(n)&&
                R164Race.ContactLevel==R199Season.Contact(n),"championship launch "+(n+1));
            if(issues!=0){Stop();yield break;}
            car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
            for(int q=612;q<3445;q++){
                line[q]=sand?R164Course.Point(2*q):baseRoad[q];
                limit[q]=sand?R164Course.SpeedLimit(2*q):baseSpeed[q];
            }
            index=best=sand?Mathf.RoundToInt(R164Course.PlayerMetres*.5f):4;j=0;bestT=Time.time;
            lag197=false;Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
            until=Time.realtimeSinceStartup+110;
            bool photo=false;
            while(Time.realtimeSinceStartup<until&&!(sand?R196Practice.Completed:R164Finish.Current&&R164Finish.Current.Parked)){
                if(!photo&&sand&&race.Started&&race.Elapsed>13){
                    photo=true;yield return new WaitForEndOfFrame();Shot("View"+(n+1));
                }
                yield return null;
            }
            driving=false;Horizontal=Acceleration=BrakeReverse=0;
            while(!R199Season.Invalid&&!R199Season.Failed&&!R199Season.Counted&&Time.realtimeSinceStartup<until)yield return null;
            Time.captureDeltaTime=0;Application.targetFrameRate=90;driving=false;
            yield return Delay(20);
            Check(menu&&menu.ScreenName=="Results"&&race&&!S.Recovered&&(sand?R196Practice.Completed&&R199SandRace.Finishers==8:
                race.Finished&&race.CompletedStages==7&&!race.Practising)&&
                R199Season.Active&&R199Season.Counted&&!R199Season.Invalid&&!R199Season.Failed&&R199Season.Done==n+1&&
                S.Finishes==n+1,"season official result "+n+" done="+R199Season.Done+" invalid="+R199Season.Invalid);
            if(issues!=0){Stop();yield break;}
            Check(R201Bank.RaceBonus>0&&!R201Bank.Failed&&R201Bank.ChapterBonus==((n%2)==1?R201Bank.ChapterReward((n+1)/2):0)&&R201Bank.SeasonBonus==(n==5?R201Bank.SeasonReward(R199Season.Rank(0)):0),"season awards "+n);
            Debug.Log($"JOURNEY BANK round={n+1} race={R201Bank.RaceBonus} level={R201Bank.LevelBonus} chapter={R201Bank.ChapterBonus} season={R201Bank.SeasonBonus} wallet={R201Bank.Balance}");
            int credits201=R201Bank.Balance;
            R201Bank.LevelUp();R201Bank.Series();R201Bank.Settle(R198History.At(0));
            Check(R201Bank.Balance==credits201,"no duplicate settlement");
            Check(!R199Season.Tick(race,true)&&R199Season.Token==""&&R199Season.Done==n+1,"one award for round "+n);
            for(int i=1;i<=8;i++){
                int id=(sand?R199SandRace.DriverAt(i):race.StandingDriver(i))+1;
                if((uint)id>=8){Check(false,"invalid competitor "+id);Stop();yield break;}
                bool cut=sand&&modes[n]==2&&R199SandRace.Eliminated(id-1);
                bool ranked=cut||(sand?R199SandRace.FinishTime(id-1):race.StandingTime(i))>=0;
                expected[id]+=ranked?prizes[i]:0;
                Check(R199Season.Points(id)==expected[id]&&R199Season.Place(n,id)==(ranked?i:9),
                    "station "+(n+1)+" seat "+id+" total "+R199Season.Points(id));
            }
            int[] order=R199Season.Order();
            Check(order.Distinct().Count()==8&&order.All(v=>v>=0&&v<8)&&
                Enumerable.Range(0,7).All(k=>expected[order[k]]>=expected[order[k+1]])&&
                R199Season.Rank(0)==System.Array.IndexOf(order,0)+1,"season order "+n);
            Check(R199Season.Complete==(n==5)&&R199Season.Champion==(n==5?order[0]:-1)&&
                R199Season.Titles==(n==5&&order[0]==0?1:0),"title "+(n+1)+" winner "+R199Season.Champion);
            if(issues!=0){Stop();yield break;}
            if(sand){
                yield return Down(2);yield return TestKey(Key.Enter,"Results");Shot("Medals"+(n+1));
                yield return TestKey(Key.Enter,"Results");yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
            }
            Shot("Round"+(n+1));yield return Down(1);yield return TestKey(Key.Enter,"SeasonTable");
            Shot("Board"+(n+1));yield return TestKey(Key.Escape,"Results");yield return Tap(Key.UpArrow);
            if(n==5){
                yield return TestKey(Key.Enter,"SeasonCup");Shot("Champion");
                yield return Down(1);yield return TestKey(Key.Enter,"SeasonTable");
                yield return TestKey(Key.Escape,"SeasonCup");yield return Tap(Key.UpArrow);
            }else if(n==total-1){yield return Tap(Key.UpArrow);if(R202Tape.ThisRace)yield return Tap(Key.UpArrow);}
            yield return Tap(Key.Enter);
            until=Time.realtimeSinceStartup+36;
            while(Time.realtimeSinceStartup<until&&!FindObjectOfType<R147Showroom>())yield return null;
            yield return Delay(20);
        }
        menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&!R199Season.Active&&!R198Campaign.Active&&
             R199Season.Done==total&&R198Campaign.XP>=100*total&&S.Finishes==total,"chapter state retained after return");
        Check(!R199Season.Restore(initial)&&!R199Season.Active,"expired season ticket not reusable");
        string file=Path.Combine(R199Profiles.Root,"season199.json");
        Check(File.Exists(file)&&File.Exists(file+".bak")&&R198History.Count==total,"saved season, fallback file and race history");
        if(total==2){
            int wallet=R201Bank.Balance;
            yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Garage");
            yield return Tap(Key.RightArrow);Shot("Unlocked");yield return TestKey(Key.Enter,"Workshop");
            yield return TestKey(Key.Enter,"Invoice");Shot("V8Order");
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Workshop");
            Check(R201Bank.Balance==wallet-6400&&R201Bank.Owned(1)&&S.Car==1,"buy V8 with prizes");
            Shot("V8");
        }
        Stop();
    }
    IEnumerator Timed200(){
        bool late=tag.Contains("Late");
        mode=3;
        yield return Down(1);yield return TestKey(Key.Enter,"Tracks");
        yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Events");
        yield return Down(3);Shot("Card");yield return TestKey(Key.Enter,"Cars");yield return TestKey(Key.Enter,"Grid");
        Check(R200Event.Timed&&R198Desert.Active&&R199SandRace.Cars==1,"solo countdown configured");
        if(late){
            yield return Down(1);yield return Tap(Key.RightArrow);yield return Tap(Key.UpArrow);
            Check(S.Difficulty==2,"challenge clock");
        }
        Shot("Briefing");bool tutorial=!S.Guided;
        yield return Tap(Key.Enter);
        if(tutorial){yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);}
        float until=Time.realtimeSinceStartup+44;
        while(Time.realtimeSinceStartup<until&&(!R164Race.Current||!R164Course.Ready||R148Drive.Starting||
            !R196Practice.Ready||S.Blocked))yield return null;
        yield return Delay(20);
        var race=R164Race.Current;menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Off"&&race&&!race.Started&&race.GridHeld&&R200Event.Checks==0&&
             R200Event.Remaining==R200Event.Budget(0,S.Difficulty)&&!G.HasGhost,"timed hold");
        if(issues!=0){Stop();yield break;}
        car=FindObjectOfType<PlayerVehicleSwitcher>().CurrentCar;rb=car.GetComponent<Rigidbody>();
        for(int i=0;i<3445;i++){
            line.Add(R164Course.Point(2*i));limit.Add(R164Course.SpeedLimit(2*i));stages.Add(1);
        }
        begins[1]=612;index=best=620;bestT=Time.time;j=0;
        Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
        bool pause=false;int last=0;
        until=Time.realtimeSinceStartup+65;
        while(!R196Practice.Completed&&Time.realtimeSinceStartup<until){
            if(!pause&&race.Started&&race.Elapsed>7){
                pause=true;yield return TestKey(Key.Escape,"Pause");
                float held=R200Event.Remaining;
                yield return Delay(6);Check(held==R200Event.Remaining&&Time.timeScale==0,"deadline paused");
                yield return TestKey(Key.Escape,"Off");
                yield return new WaitForEndOfFrame();Shot("Driving");
                if(late){driving=false;Acceleration=Horizontal=0;BrakeReverse=.25f;}
            }
            if(R200Event.Checks!=last){
                Check(R200Event.Checks==last+1&&R200Event.Split(last)>0,"credit once "+last);
                last=R200Event.Checks;
                if(last==1){yield return new WaitForEndOfFrame();Shot("Credit");}
            }
            yield return null;
        }
        driving=false;Horizontal=Acceleration=BrakeReverse=0;
        Time.captureDeltaTime=0;Application.targetFrameRate=90;yield return Delay(20);
        Check(pause&&R196Practice.Completed&&menu.ScreenName=="Segment"&&R200Event.Expired==late&&race.FinishCues==1,
            "timed terminal "+R200Event.Outcome);
        var entry=R198History.At(0);
        Check(entry!=null&&entry.kind==4&&entry.outOfTime==late&&entry.field==1&&entry.marks.Length==R200Event.Checks&&
              Mathf.Abs(entry.seconds-race.Elapsed)<.01f&&!G.Saved&&G.PreviewSand(S.Car,S.Weather)<0&&S.Finishes==0,"clock history isolated");
        if(late)Check(R200Event.Checks==0&&Mathf.Abs(race.Elapsed-R200Event.Budget(0,2))<.001f&&race.Progress<R200Event.Next,"timeout before next gate");
        else Check(R200Event.Checks==5&&Mathf.Abs(Enumerable.Range(0,5).Sum(x=>R200Event.Split(x))-race.Elapsed)<.005f&&
                   R200Event.Remaining>0,"all timed gates");
        Shot("Result");
        yield return Tap(Key.Enter);
        until=Time.realtimeSinceStartup+30;
        while(!FindObjectOfType<R147Showroom>()&&Time.realtimeSinceStartup<until)yield return null;
        yield return Delay(34);menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&R200Event.Kind==0&&Time.timeScale==1,"time trial back");
        if(issues!=0){Stop();yield break;}
        yield return Down(3);yield return TestKey(Key.Enter,"Career");yield return Down(3);yield return TestKey(Key.Enter,"History");
        yield return Down(3);yield return TestKey(Key.Enter,"Detail");Shot("Detail");
        yield return TestKey(Key.Enter,"Grid");
        Check(R200Event.Timed&&R199SandRace.Cars==1&&S.Difficulty==(late?2:1),"history restored clock rule");
        Stop();
    }
    IEnumerator KeepClock200(){
        bool cold=tag.Contains("Cold");
        const int size=1;
        mode=3;
        float station=0,seconds=0,split=0;
        string history="",snapshot="";
        Check(S.Testing&&R164Race.Isolated&&!string.IsNullOrWhiteSpace(R199Profiles.Root),"isolated clock resume");
        if(!cold){
            Check(R199Resume.Saved==null&&R198History.Count==0,"clean clock storage");
            yield return Down(1);yield return TestKey(Key.Enter,"Tracks");yield return Tap(Key.UpArrow);
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Events");
            yield return Down(3);yield return TestKey(Key.Enter,"Cars");yield return TestKey(Key.Enter,"Grid");
            Check(R198Desert.Active&&R199SandRace.Cars==size,"resume grid size "+size);
            bool guide=!S.Guided;
            yield return Tap(Key.Enter);
            if(guide){yield return Down(1);yield return Tap(Key.Enter);}
        }else{
            var ticket=R199Resume.Saved;
            var a=R198History.At(0);
            Check(ticket!=null&&ticket.field==size&&ticket.course==-2&&ticket.stage==1&&ticket.mode==3&&
                  ticket.kind==4&&ticket.laps==3&&ticket.marks!=null&&ticket.marks.Length==1&&ticket.marks[0]>0&&
                  ticket.station>=2550&&ticket.station<2950&&ticket.elapsed>10&&ticket.sand.Length>0&&
                  R198History.Count==1&&a.outcome==R198History.Outcome.Suspended&&a.kind==4&&a.mode==1,
                  "clock ticket on restart "+size);
            if(issues!=0){Stop();yield break;}
            split=ticket.marks[0];station=ticket.station;seconds=ticket.elapsed;snapshot=ticket.sand;history=a.id;
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Continue");Shot("Resume");
            yield return Tap(Key.Enter);
        }
        if(issues!=0){Stop();yield break;}
        float until=Time.realtimeSinceStartup+42;
        while(Time.realtimeSinceStartup<until&&(!R164Race.Current||!R164Course.Ready||
            R148Drive.Starting||!R196Practice.Ready||S.Blocked||cold&&!R199Resume.Grounded))yield return null;
        yield return Delay(18);
        menu=FindObjectOfType<R195Menu>();var race=R164Race.Current;var roster=FindObjectOfType<PlayerVehicleSwitcher>();
        Check(race&&roster&&roster.CurrentCar&&menu&&menu.ScreenName=="Off"&&R198Desert.Active&&
              R200Event.Timed&&R200Event.Laps==3&&R199SandRace.Models==size-1&&R199SandRace.Cars==size&&R196Practice.Ready&&!race.Started,
              "staged clock with correct field "+R199SandRace.Cars);
        if(cold){
            Check(R199Resume.Pending&&R200Event.Checks==1&&R200Event.Remaining>0&&
                  Mathf.Abs(R200Event.Split(0)-split)<.002f&&Mathf.Abs(R164Course.PlayerMetres-station)<7&&
                  Mathf.Abs(race.Elapsed-seconds)<.01f&&snapshot==R199SandRace.Snapshot(),
                  "vehicle projection and all saved sand AI states unchanged");
            yield return new WaitForEndOfFrame();Shot("Frozen");
        }
        if(issues!=0){Stop();yield break;}
        car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
        foreach(string row in File.ReadLines(Path.Combine(folder,"routeL.csv"))){
            var f=row.Split(',').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        for(int q=612;q<3445;q++){line[q]=R164Course.Point(2*q);limit[q]=R164Course.SpeedLimit(2*q);}
        index=best=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);j=0;bestT=Time.time;
        Horizontal=Acceleration=BrakeReverse=0;Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
        until=Time.realtimeSinceStartup+20;
        while(Time.realtimeSinceStartup<until&&!race.Started)yield return null;
        Check(race.Started&&(!cold||R199Resume.Resumed&&R199Resume.Saved==null&&Mathf.Abs(race.Elapsed-seconds)<.4f),
              "resume clock "+race.Elapsed+" previous "+seconds);
        if(issues!=0){Stop();yield break;}
        until=Time.realtimeSinceStartup+72;
        bool third=false,dropped=false;
        while(Time.realtimeSinceStartup<until&&!R196Practice.Completed&&(cold||race.Progress<2600)){
            if(cold){
                dropped|=R200Event.Checks<1||R164Course.PlayerMetres<2240||Mathf.Abs(R200Event.Split(0)-split)>.002f;
                if(!third&&race.Progress>3300&&R200Event.Checks==2){
                    third=true;yield return new WaitForEndOfFrame();Shot("Third");
                }
            }
            yield return null;
        }
        if(!cold)yield return TestKey(Key.Escape,"Pause");
        driving=false;Horizontal=Acceleration=BrakeReverse=0;Time.captureDeltaTime=0;Application.targetFrameRate=90;
        if(!cold){
            seconds=race.Elapsed;station=race.Progress;snapshot=R199SandRace.Snapshot();
            Check(race.Stage==1&&station>=2550&&station<2950&&R200Event.Checks==1&&R200Event.Remaining>0&&R199Resume.CanStop(race)&&snapshot.Length>0,"clock suspend station "+station);
            if(issues!=0){Stop();yield break;}
            yield return Down(5);yield return TestKey(Key.Enter,"Suspend");Shot("Suspend");
            yield return Tap(Key.UpArrow);yield return Tap(Key.Enter);
            until=Time.realtimeSinceStartup+28;
            while(Time.realtimeSinceStartup<until&&!FindObjectOfType<R147Showroom>())yield return null;
            yield return Delay(30);menu=FindObjectOfType<R195Menu>();
            var ticket=R199Resume.Saved;
            Check(menu&&menu.ScreenName=="Home"&&ticket!=null&&ticket.course==-2&&ticket.field==size&&
                  ticket.kind==4&&ticket.laps==3&&ticket.marks.Length==1&&ticket.sand==snapshot&&Mathf.Abs(ticket.station-station)<.02f&&Mathf.Abs(ticket.elapsed-seconds)<.01f&&
                  R198History.Count==1&&R198History.At(0).outcome==R198History.Outcome.Suspended,
                  "saved once and returned to showroom");
        }else{
            yield return Delay(15);
            for(int t=0;t<240&&R199SandRace.Finishers<size;t++)yield return null;
            var a=R198History.At(0);
            Check(R196Practice.Completed&&menu&&menu.ScreenName=="Segment"&&race.Elapsed>seconds&&
                  Mathf.Abs(race.Progress-6440)<.02f&&R200Event.Checks==5&&!R200Event.Expired&&third&&!dropped&&
                  Mathf.Abs(R200Event.Split(0)-split)<.002f&&a!=null&&a.marks.Length==5&&
                  Mathf.Abs(a.marks[0]-split)<.002f&&Mathf.Abs(a.marks[4]-race.Elapsed)<.005f&&
                  R198History.Count==1&&a.id==history&&a.outcome==R198History.Outcome.Finish&&
                  Mathf.Abs(a.seconds-race.Elapsed)<.01f&&R199Resume.Saved==null,
                  "one restored history entry, finish "+race.Elapsed);
            Check(!G.Saved&&G.SampleCount==0&&!R199SandRace.Racing,"no partial ghost");
            Debug.Log($"JOURNEY KEEPTIME laps={R200Event.Checks} first={split:F3} kept={R200Event.Split(0):F3} saved={seconds:F3} resumedAt={station:F2} total={race.Elapsed:F3} place={R199SandRace.Rank}");
            Shot("Finish");
        }
        Stop();
    }
    IEnumerator KeepDuel200(){
        bool cold=tag.Contains("Cold"),cut=tag.Contains("Cut");
        int size=4,kind=cut?2:3;
        mode=3;
        float station=0,seconds=0;
        string history="",snapshot="";
        Check(S.Testing&&R164Race.Isolated&&!string.IsNullOrWhiteSpace(R199Profiles.Root),"isolated sand resume");
        if(!cold){
            Check(R199Resume.Saved==null&&R198History.Count==0,"clean desert storage");
            yield return Down(1);yield return TestKey(Key.Enter,"Tracks");yield return Tap(Key.UpArrow);
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Events");yield return Down(kind-1);
            yield return TestKey(Key.Enter,"Cars");yield return TestKey(Key.Enter,"Grid");
            yield return Down(3);yield return Tap(Key.LeftArrow);
            yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
            Check(R200Event.Kind==kind&&S.Difficulty==0,"preset selected on new save");
            Check(R198Desert.Active&&R199SandRace.Cars==size,"resume grid size "+size);
            bool guide=!S.Guided;
            yield return Tap(Key.Enter);
            if(guide){yield return Down(1);yield return Tap(Key.Enter);}
        }else{
            var ticket=R199Resume.Saved;
            var a=R198History.At(0);
            Check(ticket!=null&&ticket.field==size&&ticket.course==-2&&ticket.stage==1&&ticket.mode==3&&
                  ticket.station>=3700&&ticket.elapsed>10&&ticket.sand.Length>0&&
                  R198History.Count==1&&a.outcome==R198History.Outcome.Suspended&&a.mode==0&&a.kind==kind,
                  "desert ticket on restart "+size);
            if(issues!=0){Stop();yield break;}
            station=ticket.station;seconds=ticket.elapsed;snapshot=ticket.sand;history=a.id;
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Continue");Shot("Resume");
            yield return Tap(Key.Enter);
        }
        if(issues!=0){Stop();yield break;}
        float until=Time.realtimeSinceStartup+42;
        while(Time.realtimeSinceStartup<until&&(!R164Race.Current||!R164Course.Ready||
            R148Drive.Starting||!R196Practice.Ready||S.Blocked||cold&&!R199Resume.Grounded))yield return null;
        yield return Delay(18);
        menu=FindObjectOfType<R195Menu>();var race=R164Race.Current;var roster=FindObjectOfType<PlayerVehicleSwitcher>();
        Check(race&&roster&&roster.CurrentCar&&menu&&menu.ScreenName=="Off"&&R198Desert.Active&&
              R199SandRace.Models==size-1&&R199SandRace.Cars==size&&R196Practice.Ready&&!race.Started,
              "staged solo or grid with correct field "+R199SandRace.Cars);
        if(cold){
            Check(R200Event.Kind==kind&&(cut?R199SandRace.GateIndex==1:R199SandRace.ChaseCaught)&&R199Resume.Pending&&Mathf.Abs(R164Course.PlayerMetres-station)<7&&
                  Mathf.Abs(race.Elapsed-seconds)<.01f&&snapshot==R199SandRace.Snapshot(),
                  "vehicle projection and all saved sand AI states unchanged");
            yield return new WaitForEndOfFrame();Shot("Frozen");
        }
        if(issues!=0){Stop();yield break;}
        car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
        foreach(string row in File.ReadLines(Path.Combine(folder,"routeL.csv"))){
            var f=row.Split(',').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        for(int q=612;q<3445;q++){line[q]=R164Course.Point(2*q);limit[q]=R164Course.SpeedLimit(2*q);}
        index=best=Mathf.RoundToInt(R164Course.PlayerMetres*.5f);j=0;bestT=Time.time;
        Horizontal=Acceleration=BrakeReverse=0;Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
        until=Time.realtimeSinceStartup+20;
        while(Time.realtimeSinceStartup<until&&!race.Started)yield return null;
        Check(race.Started&&(!cold||R199Resume.Resumed&&R199Resume.Saved==null&&Mathf.Abs(race.Elapsed-seconds)<.4f),
              "resume clock "+race.Elapsed+" previous "+seconds);
        if(issues!=0){Stop();yield break;}
        until=Time.realtimeSinceStartup+72;
        while(Time.realtimeSinceStartup<until&&!R196Practice.Completed&&(cold||race.Progress<3710))yield return null;
        if(!cold)yield return TestKey(Key.Escape,"Pause");
        driving=false;Horizontal=Acceleration=BrakeReverse=0;Time.captureDeltaTime=0;Application.targetFrameRate=90;
        if(!cold){
            seconds=race.Elapsed;station=race.Progress;snapshot=R199SandRace.Snapshot();
            Check(cut?R199SandRace.GateIndex==1:R199SandRace.ChaseCaught,"mid-event state was earned");
            Check(race.Stage==1&&station>=3700&&R199Resume.CanStop(race)&&snapshot.Length>0,"desert suspend station "+station);
            if(issues!=0){Stop();yield break;}
            yield return Down(5);yield return TestKey(Key.Enter,"Suspend");Shot("Suspend");
            yield return Tap(Key.UpArrow);yield return Tap(Key.Enter);
            until=Time.realtimeSinceStartup+28;
            while(Time.realtimeSinceStartup<until&&!FindObjectOfType<R147Showroom>())yield return null;
            yield return Delay(30);menu=FindObjectOfType<R195Menu>();
            var ticket=R199Resume.Saved;
            Check(menu&&menu.ScreenName=="Home"&&ticket!=null&&ticket.course==-2&&ticket.field==size&&
                  ticket.sand==snapshot&&Mathf.Abs(ticket.station-station)<.02f&&Mathf.Abs(ticket.elapsed-seconds)<.01f&&
                  R198History.Count==1&&R198History.At(0).outcome==R198History.Outcome.Suspended,
                  "saved once and returned to showroom");
        }else{
            yield return Delay(15);
            for(int t=0;t<240&&R199SandRace.Finishers<size;t++)yield return null;
            var a=R198History.At(0);
            Check(R196Practice.Completed&&menu&&menu.ScreenName=="Segment"&&race.Elapsed>seconds&&
                  Mathf.Abs(race.Progress-R198Desert.FinishAt)<.02f&&
                  R198History.Count==1&&a.id==history&&a.outcome==R198History.Outcome.Finish&&
                  Mathf.Abs(a.seconds-race.Elapsed)<.01f&&R199Resume.Saved==null,
                  "one restored history entry, finish "+race.Elapsed);
            Check((cut?R199SandRace.GateIndex==2:R199SandRace.ChaseWon)&&
                  (R199SandRace.Finishers==size&&R199SandRace.DriverAt(R199SandRace.Rank)==-1&&a.position==R199SandRace.Rank),
                  "restored event flags and unique order");
            Shot("Finish");
        }
        Stop();
    }
    IEnumerator Shop201(){
        bool cold=tag.EndsWith("Cold");
        Check(S.Testing&&R164Race.Isolated&&R199Profiles.Root==S.TestDirectory,"isolated shop");
        Debug.Log("JOURNEY BANK start car="+S.Car+" wallet="+R201Bank.Balance+" count="+R201Bank.Count);
        Check(!R201Bank.Failed&&R201Bank.Owned(0)&&R201Bank.Count==(cold?2:1)&&R201Bank.Balance==(cold?800:5000),"garage wallet on disk");
        if(issues!=0){Stop();yield break;}
        Shot("Lobby");
        yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Garage");Shot("Garage");
        if(cold){
            Check(S.Car==9&&R201Bank.Owned(9),"bought PG86 stored");
            for(int p=0;p<3;p++)Check(R201Bank.Equipped(9,p)==1&&R201Bank.Tier(9,p)==1,"tune stored "+p);
            yield return TestKey(Key.Enter,"Workshop");Shot("ColdStart");
            yield return TestKey(Key.Enter,"Parts");yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Parts");
            Check(R201Bank.Balance==800&&R201Bank.Equipped(9,0)==0&&R201Bank.Tier(9,0)==1,"free stock");
            yield return Down(1);yield return TestKey(Key.Enter,"Parts");
            Check(R201Bank.Balance==800&&R201Bank.Equipped(9,0)==1,"free refit");
            yield return Down(1);yield return TestKey(Key.Enter,"Parts");
            Check(R201Bank.Balance==800&&R201Bank.Tier(9,0)==1,"not enough money");Shot("Short");
            R198Campaign.Active=true;
            Check(R198Campaign.Allowed(9)&&!R198Campaign.Allowed(5),"career only owned");
            R198Campaign.Active=false;
            Check(R198Campaign.Allowed(5),"all casual cars available");
            Stop();yield break;
        }
        yield return Tap(Key.RightArrow);yield return TestKey(Key.Enter,"Workshop");Shot("Locked");
        yield return TestKey(Key.Enter,"Workshop");
        Check(!R201Bank.Owned(1)&&R201Bank.Balance==5000,"level locked");
        yield return TestKey(Key.Escape,"Garage");
        yield return Tap(Key.LeftArrow);yield return Down(3);
        yield return TestKey(Key.Enter,"Workshop");Shot("PG86");
        Check(S.Car==9,"chosen PG86");
        yield return TestKey(Key.Enter,"Invoice");Shot("Confirm");
        yield return TestKey(Key.Enter,"Workshop");
        Check(!R201Bank.Owned(9)&&R201Bank.Balance==5000,"cancel selected by default");
        yield return TestKey(Key.Enter,"Invoice");yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Workshop");
        Check(R201Bank.Owned(9)&&R201Bank.Balance==2200,"paid 2800");
        if(issues!=0){Stop();yield break;}
        for(int p=0;p<3;p++){
            if(p>0)yield return Down(1);
            yield return TestKey(Key.Enter,"Parts");Shot("Tune"+p);
            yield return Down(1);yield return TestKey(Key.Enter,"Invoice");
            if(p==0)Shot("Bill");
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Parts");
            Check(R201Bank.Equipped(9,p)==1&&R201Bank.Tier(9,p)==1,"installs "+p);
            yield return TestKey(Key.Escape,"Workshop");
        }
        var kit=R201Tune.Resolve(9);
        Check(kit.Power>1&&kit.Grip>1&&kit.Brake>1&&R201Bank.Balance==800,"power brake grip active");
        Shot("Fitted");
        yield return TestKey(Key.Escape,"Garage");Shot("TwoCars");
        yield return Down(1);yield return TestKey(Key.Enter,"Prize");Shot("Prizes");
        yield return TestKey(Key.Escape,"Garage");yield return TestKey(Key.Escape,"Home");
        S.Mode=1;Check(R201Tune.Resolve(9).Power==1&&R201Tune.Resolve(9).Brake==1&&R201Tune.Resolve(9).Grip==1,"stock ghost");
        S.Mode=0;Check(R201Tune.Resolve(9).Power==kit.Power,"tune back");
        Debug.Log($"JOURNEY BANK final credits={R201Bank.Balance} first={kit.Power} brake={kit.Brake} tyre={kit.Grip}");
        Stop();
    }

    IEnumerator EnterHonours202(){
        yield return Down(3);yield return TestKey(Key.Enter,"Career");yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Honours");
    }
    IEnumerator Fresh203(){
        Check(S.Testing&&R164Race.Isolated&&S.TestDirectory==R199Profiles.Root,"fresh isolated run");
        if(issues!=0){Stop();yield break;}
        if(tag.EndsWith("Cold")){
            Check(menu.ScreenName=="Home"&&R198Devices.Complete&&R199Season.Titles==1&&R199Season.Done==6&&S.Finishes==7&&R198History.Count==7&&R201Bank.Owned(9)&&R201Bank.Balance==800+R201Bank.Earned,"cold title ledger 7 races");
            Check(R202Finale.Cleared&&R202Finale.Champion&&R201Bank.Owned(3)&&R202Finale.Streak>=1,"medal and reward survive restart");
            yield return EnterHonours202();Shot("Champion");
            yield return Down(1);yield return TestKey(Key.Enter,"Goals");Shot("Goals");yield return TestKey(Key.Escape,"Honours");
            yield return Down(1);yield return TestKey(Key.Enter,"Trophies");Shot("Trophies");yield return TestKey(Key.Escape,"Honours");
            yield return Down(1);yield return TestKey(Key.Enter,"Credits");Shot("Credits");yield return TestKey(Key.Escape,"Honours");
            yield return TestKey(Key.Escape,"Career");yield return TestKey(Key.Escape,"Home");
            for(int z=0;z<3;z++)yield return Tap(Key.UpArrow);
            yield return HallFilm202();Stop();yield break;
        }
        Check(menu.ScreenName=="Setup"&&S.Finishes==0&&!S.Guided&&R201Bank.Balance==5000&&R201Bank.Count==1&&R199Season.Titles==0&&R198History.Count==0&&!R202Finale.Champion,"empty archive and setup");
        if(issues>0){Stop();yield break;}
        yield return Down(1);yield return Tap(Key.RightArrow);Shot("Device");
        yield return Down(2);yield return TestKey(Key.Enter,"Home");
        Check(R198Devices.Complete&&R198Devices.Saved.source==0,"auto devices");
        if(issues!=0){Stop();yield break;}
        Shot("Lobby");
        yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Garage");Shot("Garage");
        yield return Tap(Key.RightArrow);yield return TestKey(Key.Enter,"Workshop");Shot("Locked");
        yield return TestKey(Key.Enter,"Workshop");
        Check(!R201Bank.Owned(1)&&R201Bank.Balance==5000,"level locked");
        yield return TestKey(Key.Escape,"Garage");
        yield return Tap(Key.LeftArrow);yield return Down(3);
        yield return TestKey(Key.Enter,"Workshop");Shot("PG86");
        Check(S.Car==9,"chosen PG86");
        yield return TestKey(Key.Enter,"Invoice");Shot("Confirm");
        yield return TestKey(Key.Enter,"Workshop");
        Check(!R201Bank.Owned(9)&&R201Bank.Balance==5000,"cancel selected by default");
        yield return TestKey(Key.Enter,"Invoice");yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Workshop");
        Check(R201Bank.Owned(9)&&R201Bank.Balance==2200,"paid 2800");
        if(issues!=0){Stop();yield break;}
        for(int p=0;p<3;p++){
            if(p>0)yield return Down(1);
            yield return TestKey(Key.Enter,"Parts");Shot("Tune"+p);
            yield return Down(1);yield return TestKey(Key.Enter,"Invoice");
            if(p==0)Shot("Bill");
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Parts");
            Check(R201Bank.Equipped(9,p)==1&&R201Bank.Tier(9,p)==1,"installs "+p);
            yield return TestKey(Key.Escape,"Workshop");
        }
        var kit=R201Tune.Resolve(9);
        Check(kit.Power>1&&kit.Grip>1&&kit.Brake>1&&R201Bank.Balance==800,"power brake grip active");
        Shot("Fitted");
        yield return TestKey(Key.Escape,"Garage");Shot("TwoCars");
        yield return Down(1);yield return TestKey(Key.Enter,"Prize");Shot("Prizes");
        yield return TestKey(Key.Escape,"Garage");yield return TestKey(Key.Escape,"Home");
        yield return Down(2);
        for(int i=0;i<3;i++)yield return Tap(Key.RightArrow);
        Check(S.Car==0,"return to 812");
        if(issues>0){Stop();yield break;}
        int total=6;bool cold=false;
        mode=0;
        Check(S.Testing&&!string.IsNullOrEmpty(R199Profiles.Root)&&R164Race.Isolated,"season isolated test profile");
        if(issues!=0){Stop();yield break;}
        yield return Down(3);yield return TestKey(Key.Enter,"Career");
        yield return Down(4);yield return TestKey(Key.Enter,"Campaign");
        yield return Down(1);yield return TestKey(Key.Enter,"Season");
        Check(!R199Season.Legacy&&!R199Season.Damaged&&!R199Season.Active&&R199Season.Number==1&&R199Season.Done==(cold?total:0),"season menu load "+R199Season.Done);
        if(issues!=0){Stop();yield break;}
        yield return Tap(Key.UpArrow);yield return Tap(Key.RightArrow);
        Check(R199Season.Difficulty(3)==1&&R199Season.Difficulty(5)==2,"classic progressive");
        yield return Tap(Key.RightArrow);Check(R199Season.Difficulty(0)==2,"expert pace");
        yield return Tap(Key.RightArrow);yield return Down(1);Check(R199Season.Difficulty(5)==0,"gentle pace");
        Shot("Schedule");
        yield return TestKey(Key.Enter,"Cars");string initial=R199Season.Token;
        Check(R199Season.Active&&R198Campaign.Active&&initial.Length>0,"season ticket");
        yield return TestKey(Key.Escape,"Season");
        Check(!R199Season.Active&&!R198Campaign.Active,"abandoned car selection can return to ordinary races");
        yield return TestKey(Key.Enter,"Cars");
        Check(initial==R199Season.Token&&S.Mode==0&&S.Field==8&&!R198Campaign.Allowed(3),"same round on pregrid retry");
        if(issues!=0){Stop();yield break;}
        foreach(string row in File.ReadLines(Path.Combine(folder,"routeL.csv"))){
            var f=row.Split(',').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        var baseRoad=line.ToArray();var baseSpeed=limit.ToArray();
        int[] modes={-1,0,1,3,2,-1};
        int[] weather={0,1,0,0,3,0};
        int[] expected=new int[8];
        int[] prizes={0,25,18,15,12,10,8,6,4};
        for(int n=0;n<total;n++){
            bool sand=modes[n]>=0;
            mode=sand?3:0;
            if(n>0){
                yield return Delay(25);menu=FindObjectOfType<R195Menu>();
                Check(menu&&menu.ScreenName=="Cars"&&R199Season.Active&&R199Season.Round==n&&R199Season.Done==n,
                    "direct next round "+n+" actual="+(menu?menu.ScreenName:"absent"));
                if(issues!=0){Stop();yield break;}
                yield return Tap(Key.RightArrow);
                Check(R198Campaign.Allowed(S.Car)&&S.Car==9&&!R198Campaign.Allowed(1)&&R198Campaign.Level>=R198Campaign.UnlockLevel(1),"V8 available to buy but not owned in this round");
                yield return Tap(Key.LeftArrow);
            }
            Check(R199Season.Sand==sand&&R198Desert.Active==sand&&R196Practice.Active==sand&&
                (!sand||R200Event.Kind==modes[n]&&R199SandRace.Cars==8&&R200Event.Circuit==(n==2)&&
                (n!=2||R200Event.Laps==2))&&S.Mode==mode&&S.Weather==weather[n],"correct route and rules station "+(n+1));
            yield return TestKey(Key.Enter,"Grid");
            for(int i=0;i<5;i++){yield return Down(1);yield return Tap(Key.RightArrow);}
            Check(S.Mode==mode&&S.Car==0&&S.Field==8&&S.Weather==R199Season.Weather(n)&&
                S.Difficulty==R199Season.Difficulty(n)&&S.Contact==R199Season.Contact(n),"season grid locks "+n);
            if(issues!=0){Stop();yield break;}
            yield return TestKey(Key.Escape,"Cars");yield return TestKey(Key.Enter,"Grid");
            if(n==0)Shot("FirstGrid");else if(sand)Shot("Grid"+(n+1));
            bool first=!S.Guided;
            yield return Tap(Key.Enter);
            if(first){
                Check(menu&&menu.ScreenName=="Guide","season guide");
                for(int i=0;i<3;i++){Shot("Guide"+i);yield return Tap(Key.Enter);}
            }
            float until=Time.realtimeSinceStartup+45;
            while(Time.realtimeSinceStartup<until&&(!SceneManager.GetSceneByName(R147Showroom.Race).isLoaded||
                R148Drive.Starting||!R164Course.Ready||!SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded||
                (sand&&(!R196Practice.Ready||S.Blocked))))yield return null;
            yield return Delay(20);menu=FindObjectOfType<R195Menu>();
            var race=R164Race.Current;
            var roster=FindObjectOfType<PlayerVehicleSwitcher>();
            Check(menu&&menu.ScreenName=="Off"&&roster&&race&&race.EventMode==mode&&
                (sand?R199SandRace.Racing&&R199SandRace.Models==7&&R164Race.FieldSize==1&&!R162Rivals.Current:
                    R164Race.FieldSize==8&&R162Rivals.Current&&R162Rivals.Current.Count==7)&&
                R198Campaign.Active&&R199Season.Active&&
                R170Weather.Mode==R199Season.Weather(n)&&R164Race.Difficulty==R199Season.Difficulty(n)&&
                R164Race.ContactLevel==R199Season.Contact(n),"championship launch "+(n+1));
            if(issues!=0){Stop();yield break;}
            car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
            for(int q=612;q<3445;q++){
                line[q]=sand?R164Course.Point(2*q):baseRoad[q];
                limit[q]=sand?R164Course.SpeedLimit(2*q):baseSpeed[q];
            }
            index=best=sand?Mathf.RoundToInt(R164Course.PlayerMetres*.5f):4;j=0;bestT=Time.time;
            lag197=false;Horizontal=Acceleration=BrakeReverse=0;
            Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
            until=Time.realtimeSinceStartup+110;
            bool photo=false;
            while(Time.realtimeSinceStartup<until&&!(sand?R196Practice.Completed:R164Finish.Current&&R164Finish.Current.Parked)){
                if(!photo&&sand&&race.Started&&race.Elapsed>13){
                    photo=true;yield return new WaitForEndOfFrame();Shot("View"+(n+1));
                }
                yield return null;
            }
            driving=false;Horizontal=Acceleration=BrakeReverse=0;
            while(!R199Season.Invalid&&!R199Season.Failed&&!R199Season.Counted&&Time.realtimeSinceStartup<until)yield return null;
            Time.captureDeltaTime=0;Application.targetFrameRate=90;driving=false;
            yield return Delay(20);
            Check(menu&&menu.ScreenName=="Results"&&race&&!S.Recovered&&(sand?R196Practice.Completed&&R199SandRace.Finishers==8:
                race.Finished&&race.CompletedStages==7&&!race.Practising)&&
                R199Season.Active&&R199Season.Counted&&!R199Season.Invalid&&!R199Season.Failed&&R199Season.Done==n+1&&
                S.Finishes==n+1,"season official result "+n+" done="+R199Season.Done+" invalid="+R199Season.Invalid);
            if(issues!=0){Stop();yield break;}
            Check(R201Bank.RaceBonus>0&&!R201Bank.Failed&&R201Bank.ChapterBonus==((n%2)==1?R201Bank.ChapterReward((n+1)/2):0)&&R201Bank.SeasonBonus==(n==5?R201Bank.SeasonReward(R199Season.Rank(0)):0),"season awards "+n);
            Debug.Log($"JOURNEY BANK round={n+1} race={R201Bank.RaceBonus} level={R201Bank.LevelBonus} chapter={R201Bank.ChapterBonus} season={R201Bank.SeasonBonus} wallet={R201Bank.Balance}");
            int credits201=R201Bank.Balance;
            R201Bank.LevelUp();R201Bank.Series();R201Bank.Settle(R198History.At(0));
            Check(R201Bank.Balance==credits201,"no duplicate settlement");
            Check(!R199Season.Tick(race,true)&&R199Season.Token==""&&R199Season.Done==n+1,"one award for round "+n);
            for(int i=1;i<=8;i++){
                int id=(sand?R199SandRace.DriverAt(i):race.StandingDriver(i))+1;
                if((uint)id>=8){Check(false,"invalid competitor "+id);Stop();yield break;}
                bool cut=sand&&modes[n]==2&&R199SandRace.Eliminated(id-1);
                bool ranked=cut||(sand?R199SandRace.FinishTime(id-1):race.StandingTime(i))>=0;
                expected[id]+=ranked?prizes[i]:0;
                Check(R199Season.Points(id)==expected[id]&&R199Season.Place(n,id)==(ranked?i:9),
                    "station "+(n+1)+" seat "+id+" total "+R199Season.Points(id));
            }
            int[] order=R199Season.Order();
            Check(order.Distinct().Count()==8&&order.All(v=>v>=0&&v<8)&&
                Enumerable.Range(0,7).All(k=>expected[order[k]]>=expected[order[k+1]])&&
                R199Season.Rank(0)==System.Array.IndexOf(order,0)+1,"season order "+n);
            Check(R199Season.Complete==(n==5)&&R199Season.Champion==(n==5?order[0]:-1)&&
                R199Season.Titles==(n==5&&order[0]==0?1:0),"title "+(n+1)+" winner "+R199Season.Champion);
            if(issues!=0){Stop();yield break;}
            if(sand){
                yield return Down(2);yield return TestKey(Key.Enter,"Results");Shot("Medals"+(n+1));
                yield return TestKey(Key.Enter,"Results");yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
            }
            Shot("Round"+(n+1));yield return Down(1);yield return TestKey(Key.Enter,"SeasonTable");
            Shot("Board"+(n+1));yield return TestKey(Key.Escape,"Results");yield return Tap(Key.UpArrow);
            if(n==5){
                yield return TestKey(Key.Enter,"SeasonCup");Shot("Champion");
                yield return Down(1);yield return TestKey(Key.Enter,"SeasonTable");
                yield return TestKey(Key.Escape,"SeasonCup");yield return Tap(Key.UpArrow);
            }else if(n==total-1){yield return Tap(Key.UpArrow);if(R202Tape.ThisRace)yield return Tap(Key.UpArrow);}
            yield return Tap(Key.Enter);
            until=Time.realtimeSinceStartup+36;
            while(Time.realtimeSinceStartup<until&&!FindObjectOfType<R147Showroom>())yield return null;
            yield return Delay(20);
        }
        menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&!R199Season.Active&&!R198Campaign.Active&&
             R199Season.Done==total&&R198Campaign.XP>=100*total&&S.Finishes==total,"chapter state retained after return");
        Check(!R199Season.Restore(initial)&&!R199Season.Active,"expired season ticket not reusable");
        string file=Path.Combine(R199Profiles.Root,"season199.json");
        Check(File.Exists(file)&&File.Exists(file+".bak")&&R198History.Count==total,"saved season, fallback file and race history");
        Check(R199Season.Champion==0&&R199Season.Titles==1&&R202Finale.Champion&&!R202Finale.Cleared,"six races earned the invitation");
        if(issues>0){Stop();yield break;}
        line.Clear();limit.Clear();stages.Clear();turnIndex=0;
        yield return FreshFinal203();
    }
    IEnumerator FreshFinal203(){
        yield return EnterHonours202();Shot("Unlocked");
        yield return TestKey(Key.Enter,"FinalBrief");yield return Down(1);yield return Tap(Key.RightArrow);yield return Tap(Key.UpArrow);Shot("Final");
        yield return TestKey(Key.Enter,"Cars");yield return TestKey(Key.Enter,"Grid");Shot("Grid");
        yield return Down(2);yield return Tap(Key.RightArrow);yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
        Check(S.Difficulty==0&&S.Contact==1&&S.Field==8&&S.Mode==0&&R202Finale.Engaged,"fixed challenge on grid");
        if(issues>0){Stop();yield break;}
        foreach(string row in File.ReadLines(Path.Combine(folder,"routeL.csv"))){
            var f=row.Split(',').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        mode=0;bool first=!S.Guided;
        yield return Tap(Key.Enter);
        if(first){Check(menu.ScreenName=="Guide","final tutorial");yield return Down(1);yield return Tap(Key.Enter);}
        float until=Time.realtimeSinceStartup+45;
        while(Time.realtimeSinceStartup<until&&(!R164Race.Current||R148Drive.Starting||!R164Course.Ready||!SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded))yield return null;
        yield return Delay(20);menu=FindObjectOfType<R195Menu>();
        var race=R164Race.Current;
        var roster=FindObjectOfType<PlayerVehicleSwitcher>();
        Check(menu&&race&&roster&&roster.CurrentCar&&R164Race.FieldSize==8&&R162Rivals.Current&&R162Rivals.Current.Count==7,"eight on challenge grid");
        if(issues>0){Stop();yield break;}
        car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();index=best=4;j=0;bestT=Time.time;
        Horizontal=Acceleration=BrakeReverse=0;Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
        until=Time.realtimeSinceStartup+115;
        while(Time.realtimeSinceStartup<until&&!(R164Finish.Current&&R164Finish.Current.Parked))yield return null;
        driving=false;Horizontal=Acceleration=BrakeReverse=0;Time.captureDeltaTime=0;Application.targetFrameRate=90;
        yield return Delay(20);
        Debug.Log($"JOURNEY FINAL place={race.Position} page={menu.ScreenName} cleared={R202Finale.Cleared} currency={R201Bank.Balance} streak={R202Finale.Streak} title={R202Finale.Title} frames={R202Tape.Frames}");
        Shot("Ceremony");
        Check(race.Finished&&race.CompletedStages==7&&!S.Recovered&&race.Position==1&&R202Finale.Cleared&&R202Finale.FinishedNow&&menu.ScreenName=="Credits","first win ceremony");
        Check(R198History.At(0).finale&&R201Bank.Owned(3)&&R198Campaign.Allowed(3)&&R202Finale.BestLevel==0,"free hypercar");
        if(issues>0){Stop();yield break;}
        yield return TestKey(Key.Enter,"Results");Shot("Result");
        Check(S.Finishes==7&&R198History.Count==7&&R201Bank.Balance==800+R201Bank.Earned,"seven official finishes and balance");
        yield return Film202("Results",8);
        Stop();
    }
    IEnumerator HallFilm202(){
        Check(R202Tape.Ready&&R202Tape.MarkCount>0,"cold tape available");
        int old=R201Bank.Balance;int finished=S.Finishes;int prev=R198History.Count;
        yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
        yield return TestKey(Key.Enter,"Reel");Shot("Reel");
        if(issues>0)yield break;
        yield return Tap(Key.Enter);
        float until=Time.realtimeSinceStartup+55;
        while(Time.realtimeSinceStartup<until&&!R202Replay.Active)yield return null;
        yield return Delay(14);menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Film"&&R202Replay.Active&&R202Replay.Pending&&R164Race.Current&&!R164Race.Current.Started,"playback in road scene");
        if(issues>0)yield break;
        yield return Film202("Home",R202Tape.Count);
        until=Time.realtimeSinceStartup+40;
        while(Time.realtimeSinceStartup<until&&!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(30);menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&R201Bank.Balance==old&&S.Finishes==finished&&R198History.Count==prev&&!R202Replay.Pending&&R202Tape.Ready,"replay exits without new history or earnings");
    }
    IEnumerator Film202(string origin,int expected){
        bool cold=origin=="Home";
        int credits=R201Bank.Balance,starts=S.Finishes,old=R198History.Count;
        Check(R202Tape.Ready&&R202Tape.Count==expected&&R202Tape.MarkCount>0,"tape ready field "+expected);
        if(issues!=0)yield break;
        if(!cold){
            yield return Tap(Key.UpArrow);yield return TestKey(Key.Enter,"Film");
        }
        if(issues!=0)yield break;
        yield return Delay(15);
        yield return TestKey(Key.Space,"Film");
        float clock=menu.ReplayTime202;
        yield return Delay(10);
        Check(Time.timeScale==0&&menu.ReplayPaused202&&menu.ReplayTime202==clock&&R202View.Eye&&R202View.Visible>=1,"pause freezes world and recording");
        Shot("Chase");
        yield return Tap(Key.RightArrow);
        Check(Mathf.Abs(menu.ReplayTime202-clock-5)<.05f,"5s seek");
        yield return Tap(Key.V);yield return Delay(5);Shot("Cockpit");Shot("CleanCockpit");
        var liveDials=R202Tape.Dials(menu.ReplayTime202);
        Debug.Log($"JOURNEY DIAL kmh={liveDials.x:F2} rpm={liveDials.y:F3} gear={liveDials.z} t={menu.ReplayTime202:F3}");
        Check(liveDials.x>5&&liveDials.y>=0&&liveDials.y<=1,"instruments moving");
        yield return Tap(Key.Tab);yield return Delay(5);Shot("Opponent");
        Check(menu.ReplayView202==1&&menu.ReplayCar202==1,"switch driver");
        for(int k=1;k<expected;k++)yield return Tap(Key.Tab);
        Check(menu.ReplayCar202==0,"all seats wrap");
        yield return Tap(Key.V);yield return Delay(4);Shot("Roadside");
        yield return Tap(Key.V);yield return Delay(4);Shot("Orbit");
        yield return Tap(Key.V);yield return Delay(4);Shot("Director");
        yield return Tap(Key.V);yield return Tap(Key.DownArrow);
        yield return Tap(Key.LeftArrow);
        yield return Tap(Key.Space);yield return Delay(12);
        Check(menu.ReplayTime202>clock+5&&!menu.ReplayPaused202,"slow motion plays");
        yield return Tap(Key.Space);
        yield return Tap(Key.RightArrow);yield return Tap(Key.RightArrow);
        yield return Tap(Key.Period);yield return Delay(5);
        Check(menu.ReplayTime202<1,"highlight restart");
        yield return Tap(Key.Space);
        var seek=typeof(R195Menu).GetMethod("Slide202",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        int seen=0;
        for(int stage=0;stage<7;stage++){
            if(R202Tape.Sand&&stage!=1)continue;
            float t=-1;
            for(float at=1;at<R202Tape.Duration;at+=1){
                if(R202Tape.Pose(at,0,out _,out _,out int step,out _)&&step==stage){t=at;break;}
            }
            if(t<0)continue;
            t=Mathf.Min(R202Tape.Duration-.3f,t+(stage==0?8:stage==5?32:stage==6?29:12));
            seek.Invoke(menu,new object[]{72+1456*t/R202Tape.Duration});
            yield return Delay(20);
            bool match=R202View.Stage==stage&&Mathf.Abs(menu.ReplayTime202-t)<.02f;
            Check(match,"stage camera "+stage+" actual "+R202View.Stage+" t="+menu.ReplayTime202);
            seen|=1<<R202View.Stage;
            Shot("Track"+stage);
            if(!cold&&(stage==0||stage>=4))Shot("Clean"+stage);
        }
        Check(seen==(R202Tape.Sand?2:127),"all recorded stages "+seen);
        if(tag.Contains("Jump202")){
            int flight=-1;
            for(int n=0;n<R202Tape.MarkCount;n++)if(R202Tape.MarkName(n)=="飞跃"){flight=n;break;}
            Check(flight>=0,"flight highlight from actual ramp");
            if(flight>=0){
                seek.Invoke(menu,new object[]{72+1456*(R202Tape.MarkTime(flight)+.35f)/R202Tape.Duration});
                yield return Delay(12); Shot("Flight");
            }
        }
        seek.Invoke(menu,new object[]{1528f});yield return Delay(4);
        Check(menu.ReplayPaused202&&Mathf.Abs(menu.ReplayTime202-R202Tape.Duration)<.005f,"clamp end");
        Shot("Flag");
        yield return Tap(Key.Space);yield return Delay(4);
        Check(!menu.ReplayPaused202&&menu.ReplayTime202<1,"play again");
        yield return Tap(Key.Escape);yield return Delay(3);
        if(!cold)Check(menu.ScreenName==origin&&Time.timeScale==(origin=="Segment"?0:1),"correct return "+origin);
        Check(!R202Replay.Active&&!R202View.Eye&&R201Bank.Balance==credits&&S.Finishes==starts&&R198History.Count==old,"view released no duplicate results");
        if(!cold&&tag.Contains("Lap")){
            R202Replay.Active=true;
            Check(R202View.Open(R164Race.Current,true)&&R202View.Screen,"XR dedicated target");
            if(R202View.Screen){
                R202View.Draw(12,0,0,Vector2.zero,8);yield return Delay(10);
                var saveRT=RenderTexture.active;
                var monitor=R202View.Screen;
                RenderTexture.active=monitor;
                var shot=new Texture2D(monitor.width,monitor.height,TextureFormat.RGB24,false);
                shot.ReadPixels(new Rect(0,0,shot.width,shot.height),0,0);shot.Apply();
                RenderTexture.active=saveRT;
                var pixels=shot.GetPixels32();
                Check(shot.width==1280&&shot.height==720&&pixels.Max(v=>v.r)-pixels.Min(v=>v.r)>65&&R202View.Eye.stereoTargetEye==StereoTargetEyeMask.None,"XR offscreen monitor");
                File.WriteAllBytes(Path.Combine(folder,tag+"_Monitor.jpg"),shot.EncodeToJPG(94));
                Destroy(shot);
            }
            R202View.Close();R202Replay.Active=false;
            Check(!R202View.Screen&&!R202View.Eye,"XR monitor released");
        }
        Debug.Log($"JOURNEY CINEMA origin={origin} seats={expected} stages={seen} wallet={credits} records={old}");
    }

    IEnumerator Start(){
        start=Time.realtimeSinceStartup;
        Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=90;
        keys=InputSystem.AddDevice<Keyboard>();if(!keys.enabled)InputSystem.EnableDevice(keys);
        yield return new WaitForSecondsRealtime(.9f);
        menu=FindObjectOfType<R195Menu>();

        if(tag.StartsWith("Repair203")){
            Check(S.Testing&&R164Race.Isolated&&R199Profiles.Root==S.TestDirectory&&Path.GetFileName(S.TestDirectory).StartsWith("Profile_Repair203"),"faults isolated");
            if(issues!=0){Stop();yield break;}
            string file=Path.Combine(S.TestDirectory,"career-v1.json");
            if(tag.EndsWith("Cold")){
                Check(!S.Failed&&!S.Restored&&S.Car==9&&S.Guided&&R201Bank.Balance==5000,"two repaired files survive relaunch");
                Stop();yield break;
            }
            Directory.CreateDirectory(S.TestDirectory);
            S.Car=9;S.Guided=true;S.Save();S.Car=1;S.Save();
            File.WriteAllText(file,"{truncated");
            S.SwitchSlot199();
            Check(S.Restored&&!S.Failed&&S.Car==9&&S.Guided,"invalid primary falls back");
            S.Save();
            Check(File.ReadAllText(file+".bak").Contains("finish"),"good backup kept after recovery");
            File.WriteAllText(file,"{broken203");File.WriteAllText(file+".bak","{lost203");
            S.SwitchSlot199();Check(S.Failed&&!S.Restored,"double fault visible");
            S.Car=9;S.Guided=true;S.Save();
            var blobs=Directory.GetFiles(S.TestDirectory,"career-v1.json*.invalid-*").Select(x=>File.ReadAllText(x)).ToList();
            Check(!S.Failed&&blobs.Count==2&&blobs.Contains("{broken203")&&blobs.Contains("{lost203")&&File.ReadAllText(file)==File.ReadAllText(file+".bak"),"two damaged copies retained and pair repaired");
            Stop();yield break;
        }

        if(tag.StartsWith("SetupFresh")){yield return Fresh203();yield break;}
        if(tag.StartsWith("Setup")){yield return Device198();yield break;}
        Check(menu&&menu.ScreenName=="Home"&&S.Blocked&&S.Testing&&S.Configured,"initial menu");
        if(!menu){Stop();yield break;}

        if(tag.Contains("Film")&&tag.EndsWith("Cold")){yield return HallFilm202();Stop();yield break;}
        if(tag.StartsWith("Shop")){yield return Shop201();yield break;} if(tag.StartsWith("KeepClock")){yield return KeepClock200();yield break;}
        if(tag.StartsWith("KeepDuel")){yield return KeepDuel200();yield break;}
        if(tag.StartsWith("Series")){yield return Series200();yield break;}
        if(tag.StartsWith("Timed")){yield return Timed200();yield break;}
        if(tag.StartsWith("Duel")){yield return Duel200();yield break;}
        if(tag.StartsWith("Lap")){yield return Lap200();yield break;}
        if(tag.StartsWith("Keep200")){yield return Keep200();yield break;}
        if(tag.StartsWith("Season")){yield return Season199();yield break;}
        if(tag.StartsWith("SandKeep")){yield return SandKeep199();yield break;}
        if(tag.StartsWith("Sand")){yield return Sand199();yield break;}
        if(tag.StartsWith("Profiles")){yield return Profiles199();yield break;}
        if(tag.StartsWith("CupResume")){yield return CupResume199();yield break;}
        if(tag.Contains("Cold")){
            if(tag.StartsWith("Campaign")){
                Check(R198Campaign.XP>=100&&!R198Campaign.Active&&R198Campaign.Level>=2&&R198Campaign.Available>=5&&R198History.Count==1&&R198History.At(0).outcome==R198History.Outcome.Finish,"career reloaded from storage");
                yield return Down(3);yield return TestKey(Key.Enter,"Career");yield return Down(4);yield return TestKey(Key.Enter,"Campaign");Shot("Unlock");
            }else if(tag.StartsWith("Music")){
                R198Music.Load();R198Music.Scan();
                Check(R198Music.Gain==75&&R198Music.Mode==0&&!R198Music.Active&&R198Music.Files==2,"playlist & volume restored on restart");
                Check(R198History.Count==1&&R198History.At(0).outcome==R198History.Outcome.Interrupted,"running session reloaded as interrupted");
            }else if(tag.StartsWith("History")){
                Check(R198History.Count==2&&R198History.At(0).outcome==R198History.Outcome.Leave&&R198History.At(1).outcome==R198History.Outcome.Retry,"history restored");
            }
            Stop();yield break;
        }
        if(tag.StartsWith("Campaign")){yield return Campaign198();yield break;}
        if(tag.StartsWith("Practice")){yield return Practice198();yield break;}
        if(tag.StartsWith("History")){yield return History198();yield break;}
        if(tag.StartsWith("Music")){yield return Music198();yield break;}
        if(tag.StartsWith("Desert")){yield return Desert198();yield break;}
        if(tag.StartsWith("Wheel")){yield return Wheel197();yield break;}
        if(tag.StartsWith("Warp")){yield return Warp197();yield break;}
        if(tag.StartsWith("Leg")){yield return Leg196(tag[3]-'0');yield break;}
        if(tag.StartsWith("Options")){yield return Options196();Stop();yield break;}
        if(tag.StartsWith("LoadOptions")){
            Check(R196Settings.Binding(4)==Key.Q&&R196Career.Selected==3&&S.Weather==4,"disk restart settings + task");
            Stop();yield break;
        }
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
            yield return Down(2);yield return TestKey(Key.Enter,"Off");
            Check(!S.Blocked&&FindObjectOfType<R147Showroom>().Eye,"walk");
            yield return TestKey(Key.Tab,"Home");
            yield return Down(5);yield return TestKey(Key.Enter,"Guide");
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
        }else if(tour&&(mode==1||mode==2)){
            yield return Down(3);yield return TestKey(Key.Enter,"Career");yield return TestKey(Key.Enter,"Tasks");
            yield return Down(mode+3);yield return TestKey(Key.Enter,"Cars");
            Check(R196Career.Selected==mode+3&&S.Mode==mode,"challenge preset");
        }else yield return TestKey(Key.Enter,"Cars");
        yield return TestKey(Key.Enter,"Grid");
        yield return Tap(Key.DownArrow);
        for(int i=S.Mode;i<mode;i++)yield return Tap(Key.RightArrow);
        Check(mode==S.Mode,"mode="+S.Mode);
        if(press){
            yield return Tap(Key.DownArrow);yield return Tap(Key.LeftArrow);
            yield return Tap(Key.DownArrow);yield return Tap(Key.RightArrow);
            yield return Tap(Key.DownArrow);yield return Tap(Key.RightArrow);
            yield return Tap(Key.DownArrow);yield return Tap(Key.LeftArrow);
            Check(S.Weather==4&&S.Field==4&&S.Difficulty==2&&S.Contact==0,"setup edits");
            Shot("Grid");
            yield return Down(3);
        }else{
            yield return Tap(Key.UpArrow);
            if(mode==1){
                Shot("Grid");yield return Down(3);yield return Tap(Key.RightArrow);Check(!G.Enabled,"hide in grid");
                yield return Tap(Key.LeftArrow);Check(G.Enabled,"show in grid");yield return Tap(Key.DownArrow);
                yield return TestKey(Key.Enter,"Times");yield return TestKey(Key.Escape,"Grid");
            }
        }
        bool first=!S.Guided;
        yield return Tap(Key.Enter);
        if(first){
            Check(menu.ScreenName=="Guide","first run guide");
            yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        }
        bool snap=false;
        while(!SceneManager.GetSceneByName(R147Showroom.Race).isLoaded){
            if(!snap&&GameObject.Find("Loading")&&GameObject.Find("Loading").transform.parent.name=="Board"){snap=true;Shot("Loading");}
            yield return null;
        }
        if(tag.Contains("Stall203")){
            float stopAt=Time.realtimeSinceStartup+12;
            while(Time.realtimeSinceStartup<stopAt&&(!R148Drive.Starting||R148Drive.Clock<.18f))yield return null;
            float t=R148Drive.Clock,oldTime=Time.timeScale;
            Time.timeScale=0;
            yield return new WaitForSecondsRealtime(.38f);
            Time.timeScale=oldTime;
            Check(t>.1f&&R148Drive.Clock>t+.04f,"unscaled ignition clock at zero physics rate");
        }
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
            yield return Down(4);yield return TestKey(Key.Enter,"Options");
            Check(Time.timeScale==0&&AudioListener.pause&&S.Blocked,"settings while paused");
            var radio=FindObjectOfType<R09Soundscape>();
            yield return Tap(Key.RightArrow);yield return Down(6);
            int song=radio?radio.TrackIndex:-1;
            yield return Tap(Key.RightArrow);
            Check(radio&&radio.MusicOn&&radio.TrackIndex!=song,"paused channel changed");
            Shot("Radio");
            yield return Tap(Key.LeftArrow);
            Check(radio&&radio.TrackIndex==song,"paused channel restored");
            yield return TestKey(Key.Escape,"Pause");yield return Down(1);yield return Tap(Key.Enter);
            Check(!R196Map.Visible,"map off");yield return Tap(Key.LeftArrow);
            Check(R196Map.Visible,"map restored");
            yield return Down(2);
            yield return TestKey(Key.Enter,"Off");
            Check(Time.timeScale==1&&!AudioListener.pause,"resume");
            for(int i=0;i<540&&(!race.Started||race.Elapsed<1.8f);i++){
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));yield return null;
            }
            InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
            Check(race.Started&&race.GreenCues==1&&race.CountdownCues==3,"launch");
            if(tag.Contains("Stall203")){
                var fix=R195Recovery.Current;
                Check(fix.ResetCar(),"begin reset");
                Time.timeScale=0;
                yield return Delay(3);
                Time.timeScale=1;
                Check(!fix.Busy&&fix.Resets==0&&!S.Recovered,"reset cover dropped on pause without a teleport");
                yield return new WaitForSecondsRealtime(1.65f);
            }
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
        if(mode!=3)Check(!R197Warp.CanWarp&&!R197Warp.Go(1),"formal warp locked");
        if(!tour){Stop();yield break;}
        lag197=tag.Contains("Faster");
        car=roster.CurrentCar;rb=car.GetComponent<Rigidbody>();
        foreach(string row in File.ReadLines(Path.Combine(folder,"routeL.csv"))){
            var f=row.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            int k=(int)f[0];if(stages.Count==0||stages.Last()!=k)begins[k]=line.Count;
            stages.Add(k);line.Add(new Vector3(f[1],f[2],f[3]));limit.Add(f[4]);
        }
        bestT=Time.time;
        if(tag.Contains("Jump202")){
            var fork=R161Flight.Current;
            if(fork&&fork.Frame){
                fork.Choose(0,false);
                var rig=fork.Frame;
                for(int i=begins[6];i<line.Count;i++){
                    float z=rig.InverseTransformPoint(line[i]).z;
                    if(z>R161Isles.StartZ&&z<R161Isles.EndZ)line[i]=rig.TransformPoint(R161Isles.Path(1,z));
                }
            }
        }
        if(tag.Contains("Cadence")){
            QualitySettings.vSyncCount=0;Application.targetFrameRate=90;
            driving=true;
            float gate=Time.realtimeSinceStartup+18;
            while((!race.Started||race.Elapsed<1)&&Time.realtimeSinceStartup<gate)yield return null;
            Check(race.Started&&R164Race.FieldSize==8&&R196Map.Visible&&Time.captureDeltaTime==0,"normal timebase and field");
            double startAt=Time.realtimeSinceStartupAsDouble;
            float from=race.Progress;
            var data=new List<string>{ "frame,metres,ms" };
            for(int i=0;i<900;i++){
                yield return null;
                double now=Time.realtimeSinceStartupAsDouble;
                data.Add(string.Format(CultureInfo.InvariantCulture,"{0},{1:F2},{2:F4}",i,race.Progress,1000*(now-startAt)));
                startAt=now;
            }
            File.WriteAllLines(Path.Combine(folder,tag+"_times.csv"),data);
            Check(race.Progress>from+40&&race.Stage==0,"normal pace "+from+" to "+race.Progress+" size "+Screen.width+"x"+Screen.height);
            Stop();yield break;
        }
        Time.captureDeltaTime=.05f;Application.targetFrameRate=-1;driving=true;
        bool nav=false;
        while(!R164Finish.Current.Parked){
            if(!nav&&race.Progress>402&&race.Progress<680){nav=true;yield return new WaitForEndOfFrame();
                var minimap=FindObjectOfType<R196Map>();
                Check(minimap&&minimap.Showing&&minimap.ChartId==0,"city map active");
                Shot("Navigation");}
            yield return null;
        }
        Time.captureDeltaTime=0;Application.targetFrameRate=90;
        yield return Delay(25);
        Check(menu.ScreenName=="Results"&&race.Finished&&race.CompletedStages==7&&R164Course.ValidRun,"seven finish locked");
        Check(race.GreenCues==(mode==3?0:1)&&race.FinishCues==(mode==3?0:1),"start finish cues");
        Check(mode==3?S.Finishes==0:S.Finishes==1,"saved finishes="+S.Finishes+" practice="+race.Practising+" points="+race.DriftScore);
        if(tag.Contains("Slide"))Check(race.DriftScore>0&&race.CleanDrifts>0&&race.NewBest&&
            R195Event.Best(mode,0,S.Weather,S.Field,S.Difficulty,S.Contact)==race.DriftScore&&S.LastPoints==race.DriftScore,
            "banked drift, best and career match "+race.DriftScore);
        var stats=R196Career.Car(S.Car);
        Check(stats.Starts==1&&stats.Kilometres>17&&stats.Seconds>120&&stats.TopKmh>80,"car stats "+stats.Starts+" "+stats.Kilometres+" km "+stats.TopKmh+" kmh");
        Check(mode==3?stats.Finishes==0&&!R196Career.Won:stats.Finishes==1&&R196Career.Won&&R196Career.Unlocked(0),"career and badge "+R196Career.Summary);
        Shot("Results");
        if(mode==0){yield return Down(1);yield return TestKey(Key.Enter,"Times");Shot("RaceCompare");yield return TestKey(Key.Escape,"Results");}
        if(tag.Contains("Jump202")){
            Check(R161Flight.Current&&R161Flight.Current.Flights>0,"right ramp jump");
            yield return Film202("Results",8);
            yield return Down(1);
        }
        if(mode==1&&tag.Contains("Duel")){yield return Replay197(race);yield break;}
        Debug.Log($"JOURNEY RESULT mode={race.EventMode} slot={race.Slot} time={race.Elapsed:F2} field={R164Race.FieldSize} position={race.Position} valid={R164Course.ValidRun} practiced={race.Practising} best={race.NewBest} points={race.DriftScore}");
        yield return Tap(Key.Enter);
        while(!FindObjectOfType<R147Showroom>())yield return null;
        yield return Delay(30);
        menu=FindObjectOfType<R195Menu>();
        Check(menu&&menu.ScreenName=="Home"&&S.Mode==mode,"returned to menu");
        yield return Tap(Key.DownArrow);yield return Tap(Key.DownArrow);yield return Tap(Key.DownArrow);yield return TestKey(Key.Enter,"Career");
        Shot("Career");yield return Down(1);yield return TestKey(Key.Enter,"Badges");Shot("Badges");
        yield return TestKey(Key.Escape,"Career");yield return Down(1);yield return TestKey(Key.Enter,"Stats");Shot("Stats");
        Stop();
    }
    int seek201=-1;float lateral201;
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
        // Input-only pressure scenario, no repositioning or direct force on any live car.
        if(tag.Contains("Bump")&&R199SandRace.Racing&&R164Race.Current.Started){
            float where=R164Race.Current.Progress;
            if(R199SandRace.PlayerHits==0&&R164Race.Current.Elapsed>1&&m<1460){
                float ahead=R199SandRace.Station(seek201)-where;
                if(seek201<0||ahead< -4||ahead>100){
                    seek201=-1;float cost201=95;
                    for(int driver201=0;driver201<R199SandRace.Cars-1;driver201++){
                        float d201=R199SandRace.Station(driver201)-where;
                        if(d201>2&&d201<cost201&&Mathf.Abs(R199SandRace.Offset(driver201))<6.7f){
                            cost201=d201;seek201=driver201;
                        }
                    }
                }
                if(seek201>=0){
                    lateral201=Mathf.MoveTowards(lateral201,R199SandRace.Offset(seek201),4.5f*Time.deltaTime);
                    if(desired>32)desired+=6;
                }
            }else lateral201=Mathf.MoveTowards(lateral201,0,3.4f*Time.deltaTime);
            if(Mathf.Abs(lateral201)>.001f){
                float target201=where+Mathf.Clamp(v*.39f+4,7,24);
                look=tr.InverseTransformPoint(R164Course.Point(target201)+R164Course.Right(target201)*lateral201);
            }
        }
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
        if(lag197&&R164Race.Current.Started&&R164Race.Current.Elapsed<.83f){Acceleration=0;BrakeReverse=.2f;}
        var ride=R161Flight.Current;
        if(ride&&ride.InAir){Acceleration=.83f;Horizontal=BrakeReverse=0;}
        if(mode==2&&index<580&&R168Drift.Current)Debug.Log($"DRIFT195 index={index} v={v:F1} held={HandBrake} enabled={R168Drift.Current.CanScore} entries={R168Drift.Current.Entries} active={R168Drift.Current.Active} slip={Mathf.Atan2(tr.InverseTransformDirection(rb.velocity).x,v)*57.3f:F1} earned={R164Race.Current.DriftScore}");
        if(j%1500==0)Debug.Log($"JOURNEY ROAD stage={stage} at={m} v={v:F1} step={j} practice={R164Race.Current.Practising}");
        if(Time.time-bestT>22){Debug.LogError("FAIL journey stuck "+index+" pos="+p);Application.Quit(12);}
        j++;
    }
}
#endif
