#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using VRRacing;
using VRRacing.Desktop;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[DefaultExecutionOrder(-9800)]
public sealed class R147Runner:MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run(){
        if(!SessionState.GetBool("R147QA",false))return;
        SessionState.EraseBool("R147QA");
        var g=new GameObject("R147 test");DontDestroyOnLoad(g);g.AddComponent<R147Runner>();
    }
    const string folder="../VRwork/R14/Expo147D/";
    Camera cam;
    Keyboard keys;
    Mouse mouse;
    Key[] control=Array.Empty<Key>();
    MouseState state;
    float start;
    bool finish;
    int errors;
    void Check(bool ok,string label){
        Debug.Log("EXPO "+label+" "+ok);if(!ok)errors++;
    }
    void Update(){
        if(!keys.added||finish)return;
        if(Time.realtimeSinceStartup-start>200){Finish(1);return;}
        if(!keys.enabled)InputSystem.EnableDevice(keys);
        if(!mouse.enabled)InputSystem.EnableDevice(mouse);
        keys.MakeCurrent();mouse.MakeCurrent();
        InputState.Change(keys,new KeyboardState(control));
        InputState.Change(mouse,state);
        if(control.Length>0&&Time.frameCount%10==0)Debug.Log("EXPO keys "+Time.frameCount+" "+keys.deviceId+" "+keys.enabled+" "+Keyboard.current.wKey.isPressed+" "+control[0]);
    }
    void Finish(int failed){
        finish=true;
        InputSystem.RemoveDevice(keys);InputSystem.RemoveDevice(mouse);
        Debug.Log("EXPO DONE errors="+failed);EditorApplication.Exit(failed>0?3:0);
    }
    IEnumerator Start(){
        Time.captureDeltaTime=1f/30;
        start=Time.realtimeSinceStartup;
        InputSystem.settings=Instantiate(InputSystem.settings);
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keys=InputSystem.AddDevice<Keyboard>();InputSystem.EnableDevice(keys);keys.MakeCurrent();
        mouse=InputSystem.AddDevice<Mouse>();InputSystem.EnableDevice(mouse);mouse.MakeCurrent();
        Directory.CreateDirectory(folder);
        for(int i=0;i<15;i++)yield return null;
        var hall=FindObjectOfType<R147Showroom>();
        cam=hall.Eye;
        Check(hall.Book.cars.Length==12&&hall.Nearby<0&&FindObjectsOfType<PG.CarController>().Length==0,"hall roster");
        Shot("Entrance");
        var type=typeof(R147Showroom);
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        void Set(Vector3 p,float yaw,float pitch){
            type.GetField("feet",flags).SetValue(hall,p);
            type.GetField("yaw",flags).SetValue(hall,yaw);
            type.GetField("pitch",flags).SetValue(hall,pitch);
        }
        control=new[]{Key.E};yield return null;control=Array.Empty<Key>();yield return null;
        Check(!hall.Loading,"ignore distant E");
        for(int i=0;i<12;i++){
            var entry=hall.Book.cars[i];
            int side=i%2==0?-1:1;
            Vector3 point=entry.root.position-new Vector3(side*2.5f,0,3.35f);
            Set(point,side*35,12);
            for(int f=0;f<9;f++)yield return null;
            Check(hall.Nearby==i,"bay "+i+" pick="+hall.Nearby);
            Shot("Car"+i.ToString("D2"));
            var blocked=entry.root.InverseTransformPoint(hall.Constrain(entry.root.position));
            Check(Mathf.Abs(blocked.x)>entry.half.x||Mathf.Abs(blocked.z)>entry.half.z,"solid "+i);
        }
        Set(new Vector3(0,0,11),-60,5);yield return null;yield return null;Shot("Centre");
        Set(new Vector3(0,0,-5.55f),0,6);
        for(int i=0;i<12;i++)yield return null;
        control=new[]{Key.W,Key.D};
        for(int j=0;j<44;j++)yield return null;
        control=new[]{Key.RightArrow};
        for(int j=0;j<13;j++)yield return null;
        control=Array.Empty<Key>();yield return null;yield return null;
        Check(hall.Nearby==1,"walk to V8 "+cam.transform.position+" selected="+hall.Nearby);
        Shot("Walk");
        control=new[]{Key.E};yield return null;yield return null;control=Array.Empty<Key>();
        Check(hall.Loading,"E to board");
        if(!hall.Loading){Finish(errors);yield break;}
        for(int f=0;f<15;f++)yield return null;
        if(cam)Shot("Board");
        while(!FindObjectOfType<R10Fleet>())yield return null;
        for(int i=0;i<42;i++)yield return null;
        var director=FindObjectOfType<XrViewDirector>();
        var sw=FindObjectOfType<PlayerVehicleSwitcher>();
        var radio=FindObjectOfType<R09Soundscape>();
        var panel=FindObjectOfType<R147Panel>();
        cam=director.ActiveCamera;
        Check(director.DesktopCockpit&&sw.CurrentCar&&radio.Timbre=="Hammer8","actual driver "+radio.Timbre);
        Check(FindObjectOfType<R147Showroom>()==null&&Array.FindAll(FindObjectsOfType<AudioListener>(),a=>a.isActiveAndEnabled).Length==1,"single listener");
        Shot("Start");
        int old=radio.TrackIndex;bool on=radio.MusicOn;
        radio.SelectTrack(0);
        IEnumerator Press(Key key){
            control=new[]{key};yield return null;control=Array.Empty<Key>();for(int i=0;i<6;i++)yield return null;
        }
        yield return Press(Key.F5);
        Check(panel.Visible,"open panel");
        if(panel.Visible){
            var c=panel.Display;
            c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=cam;c.planeDistance=cam.nearClipPlane+.04f;
            cam.cullingMask|=1<<c.gameObject.layer;
            for(int f=0;f<10;f++)yield return null;
            Shot("Automatic");
            yield return Press(Key.RightBracket);
            for(int i=0;i<26;i++)yield return null;
            Check(radio.TrackIndex==1&&radio.MusicOn&&radio.TrackDuration>75,"next "+radio.TrackTitle+" "+radio.TrackSeconds);
            Shot("Stereo");
            c.renderMode=RenderMode.ScreenSpaceOverlay;c.worldCamera=null;
            for(int t=0;t<8;t++)yield return null;
            Canvas.ForceUpdateCanvases();
            var centre=panel.ControlCenter(2);
            state=new MouseState{position=centre}.WithButton(MouseButton.Left);
            yield return null;yield return null;
            Debug.Log("EXPO mouse down "+type+" "+Mouse.current.position.ReadValue()+" target="+panel.ControlCenter(2)+" hover="+typeof(R147Panel).GetField("hover",flags).GetValue(panel)+" down="+typeof(R147Panel).GetField("down",flags).GetValue(panel));
            state=new MouseState{position=centre};for(int i=0;i<15;i++)yield return null;
            c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=cam;c.planeDistance=cam.nearClipPlane+.04f;
            yield return null;yield return null;
            Check(radio.TrackIndex==2,"mouse next "+radio.TrackTitle+" "+centre);
            Shot("Clicked");
            yield return Press(Key.RightBracket);Check(radio.TrackIndex==3,"track 3 "+radio.TrackTitle);Shot("LowTide");
            yield return Press(Key.RightBracket);Check(radio.TrackIndex==0,"wrap");
            yield return Press(Key.LeftBracket);Check(radio.TrackIndex==3,"previous");
            yield return Press(Key.M);Check(!radio.MusicOn,"power off");
            yield return Press(Key.M);Check(radio.MusicOn,"power on");
            yield return Press(Key.F5);Check(!panel.Visible,"close panel");
        }
        yield return Press(Key.V);
        for(int i=0;i<19;i++)yield return null;
        var filters=radio.GetComponentsInChildren<AudioLowPassFilter>();
        Check(!radio.Cabin&&Array.FindAll(filters,f=>f.enabled&&Mathf.Abs(f.cutoffFrequency-3150)<2).Length>=6,"exterior music occluded");
        yield return Press(Key.V);
        for(int i=0;i<19;i++)yield return null;
        Check(radio.Cabin&&Array.FindAll(filters,f=>!f.enabled).Length>=6,"cabin stereo");
        radio.SelectTrack(old);radio.SetMusic(on);
        yield return Press(Key.C);
        for(int i=0;i<21;i++)yield return null;
        Check(radio.Timbre=="ArcMotor","next car "+radio.Timbre);
        Finish(errors);
    }
    void Shot(string name){
        var rt=RenderTexture.GetTemporary(1440,810,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var prev=cam.targetTexture;var active=RenderTexture.active;
        cam.targetTexture=rt;Canvas.ForceUpdateCanvases();cam.Render();
        RenderTexture.active=rt;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
        File.WriteAllBytes(folder+name+".jpg",tex.EncodeToJPG(95));Destroy(tex);
        cam.targetTexture=prev;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);
    }
}
#endif
