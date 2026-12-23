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
    const string folder="../VRwork/R14/ExpoRoute/";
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
        control=new[]{Key.Enter};
        yield return null;yield return null;control=Array.Empty<Key>();
        Check(hall.Selected==0&&hall.Loading,"Enter quick");
        if(errors!=0){Finish(errors);yield break;}
        while(!FindObjectOfType<R10Fleet>())yield return null;
        for(int j=0;j<10;j++)yield return null;
        Check(FindObjectOfType<R10Fleet>().Equipped,"812 active");
        if(errors!=0){Finish(errors);yield break;}
        InputSystem.RemoveDevice(keys);InputSystem.RemoveDevice(mouse);
        enabled=false;R10Probe.FromDeck();Destroy(gameObject);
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
