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
    const string folder="../VRwork/R14/Glass148/";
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
        const int id=2;
        const bool film=false;
        int frame=0;
        bool capture=film&&AudioRenderer.Start();
        FileStream audio=capture?File.Create(folder+"native.f32"):null;
        if(film)Debug.Log("EXPO AUDIO "+capture+" "+AudioSettings.outputSampleRate+" "+AudioSettings.speakerMode);
        void Record(){
            if(!film)return;
            Shot("Take"+frame.ToString("D4"));
            if(capture){
                int samples=AudioRenderer.GetSampleCountForCaptureFrame();
                if(samples>0){
                    using(var block=new Unity.Collections.NativeArray<float>(samples*2,Unity.Collections.Allocator.Temp)){
                        AudioRenderer.Render(block);
                        byte[] raw=new byte[samples*8];
                        Buffer.BlockCopy(block.ToArray(),0,raw,0,raw.Length);
                        audio.Write(raw,0,raw.Length);
                    }
                }
            }
            frame++;
        }
        for(int i=0;i<12&&!film;i++){
            var entry=hall.Book.cars[i];
            int side=i%2==0?-1:1;
            var point=entry.root.position-new Vector3(side*2.5f,0,3.35f);
            Set(point,side*35,12);
            for(int j=0;j<39;j++)yield return null;
            Check(hall.Nearby==i&&hall.Arrival.Focused==i&&hall.Arrival.Brightness(i)>.89f,"bay "+i+" focus="+hall.Arrival.Focused);
            Shot("Car"+i.ToString("D2"));
            if(i!=id){
                var door=hall.gameObject.AddComponent<R148Door>();
                door.Rig(entry,i);
                var before=door.Handle;
                door.Open(1);
                var pos=cam.transform.position;var rot=cam.transform.rotation;
                cam.transform.position=door.Waiting;
                cam.transform.LookAt(Vector3.Lerp(door.Seat,door.Handle,.43f));
                Check(Vector3.Distance(before,door.Handle)>.6f,"opens "+i);
                Shot("Door"+i.ToString("D2"));
                door.Open(0);
                cam.transform.SetPositionAndRotation(pos,rot);
            }
        }
        Set(new Vector3(0,0,-5.55f),0,6);
        for(int j=0;j<42;j++){yield return null;Record();}
        if(id<2){
            control=new[]{Key.W,id==0?Key.A:Key.D};
            for(int j=0;j<44;j++){yield return null;Record();}
            control=new[]{id==0?Key.LeftArrow:Key.RightArrow};
            for(int j=0;j<13;j++){yield return null;Record();}
            control=Array.Empty<Key>();
        }else{
            var car=hall.Book.cars[id];
            int side=id%2==0?-1:1;
            Set(car.root.position-new Vector3(side*2.5f,0,3.35f),side*35,12);
        }
        for(int j=0;j<44;j++){yield return null;Record();if(j==11)Shot("Unlock");}
        Check(hall.Nearby==id&&hall.Arrival.Unlocked==id,"walk and unlock "+id+" selected="+hall.Nearby);
        Shot("Walk");
        control=new[]{Key.E};yield return null;control=Array.Empty<Key>();yield return null;
        Check(hall.Loading,"E to board");
        if(!hall.Loading){Finish(errors);yield break;}
        float[] points={-.8f,.02f,.46f,.99f,1.48f,1.9f,2.34f,2.72f,3.08f,3.56f};
        int sample=0;
        while(hall&&hall.Arrival.ActionTime<4.12f){
            float t=hall.Arrival.ActionTime;
            if(sample<points.Length&&t>=points[sample]){
                Debug.Log($"EXPO action {sample} t={t:F3} angle={hall.Arrival.Door.Angle:F2} at={cam.transform.position}");
                Shot("Move"+sample.ToString("D2"));
                if(sample==3)Check(hall.Arrival.Door.Angle>55,"fully open");
                if(sample==9)Check(hall.Arrival.Door.Angle<.1f,"fully closed");
                sample++;
            }
            Record();yield return null;
        }
        Debug.Log("EXPO cut frame="+frame);
        while(!FindObjectOfType<R10Fleet>())yield return null;
        yield return null;yield return null;
        var director=FindObjectOfType<XrViewDirector>();
        var sw=FindObjectOfType<PlayerVehicleSwitcher>();
        var radio=FindObjectOfType<R09Soundscape>();
        var panel=FindObjectOfType<R147Panel>();
        cam=director.ActiveCamera;
        Check(director.DesktopCockpit&&sw.CurrentCar,"driver "+radio.Timbre);
        Check(Array.FindAll(FindObjectsOfType<AudioListener>(),a=>a.isActiveAndEnabled).Length==1,"single listener");
        points=new[]{.56f,1.05f,1.65f,2.23f,2.84f,3.28f,3.92f};
        sample=0;
        for(int f=0;f<183;f++){
            if(panel.Visible&&panel.Display.renderMode==RenderMode.ScreenSpaceOverlay){
                var c=panel.Display;c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=cam;c.planeDistance=cam.nearClipPlane+.04f;
            }
            float t=R148Drive.Clock;
            if(sample<points.Length&&t>=points[sample]){
                Debug.Log($"EXPO dash {sample} t={t:F3} engine={sw.CurrentCar.EngineIsOn} rpm={sw.CurrentCar.EngineRPM:F0} angle={R148Drive.Sweep:F2} level={R148Drive.DashLevel:F2} audio={R148Drive.RadioLevel:F2} pause={AudioListener.pause} ui={panel.Visible} music={radio.TrackSeconds:F3}");
                if(sample==0)Check(AudioListener.pause&&!sw.CurrentCar.EngineIsOn&&R148Drive.DashLevel==0&&radio.TrackSeconds<.01,"silent before ignition");
                if(sample==3)Check(R148Drive.Sweep>.98&&R148Drive.RadioLevel==0,"sweep");
                if(sample==6)Check(R148Drive.RadioLevel>.99&&!AudioListener.pause&&sw.CurrentCar.EngineIsOn,"power");
                Shot("Dash"+sample.ToString("D2"));sample++;
            }
            Record();yield return null;
        }
        Check(sample==points.Length&&!R148Drive.Starting,"startup finished "+frame);
        Shot("Stereo");
        if(capture){AudioRenderer.Stop();audio.Dispose();}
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
