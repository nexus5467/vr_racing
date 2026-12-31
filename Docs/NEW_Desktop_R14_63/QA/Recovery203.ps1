# Run once per fresh PowerShell 7 process. The synthetic Career root is unique.
param([string]$Runtime = (Split-Path $PSScriptRoot), [string]$Output = $PSScriptRoot)
$ErrorActionPreference = "Stop"
$root = Join-Path $Output ("QA_" + [Guid]::NewGuid().ToString("N"))
[void][System.IO.Directory]::CreateDirectory($root)
$shims = @'
namespace UnityEngine {
    public static class Application { public static string persistentDataPath; public static bool isBatchMode=false; }
    public static class Debug { public static void Log(string s){} public static void LogWarning(string s){System.Console.WriteLine(s);} }
    public static class Time { public static int frameCount; public static float deltaTime,unscaledDeltaTime; }
    public static class AudioListener { public static bool pause; }
    public enum RuntimeInitializeLoadType {SubsystemRegistration}
    public class RuntimeInitializeOnLoadMethodAttribute:System.Attribute {public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t){}}
    public class DefaultExecutionOrderAttribute:System.Attribute {public DefaultExecutionOrderAttribute(int n){}}
    public static class JsonUtility {
        static System.Text.Json.JsonSerializerOptions o=new System.Text.Json.JsonSerializerOptions{IncludeFields=true};
        public static string ToJson<T>(T obj)=>System.Text.Json.JsonSerializer.Serialize(obj,o);
        public static T FromJson<T>(string text)=>System.Text.Json.JsonSerializer.Deserialize<T>(text,o);
    }
    public static class PlayerPrefs { public static float GetFloat(string k,float v)=>v; public static int GetInt(string k,int v)=>v; }
    public class Object { public static implicit operator bool(Object x)=>x!=null; }
    public class MonoBehaviour:Object {
        public bool enabled=true;
        public GameObject gameObject=new GameObject();
        public Transform transform=>new Transform();
        public T GetComponentInChildren<T>() where T:class=>null;
        public T[] GetComponentsInChildren<T>()=>System.Array.Empty<T>();
        public static void Destroy(GameObject o){}
        public static T FindObjectOfType<T>() where T:new()=>new T();
    }
    public class GameObject {
        public GameObject(){}
        public GameObject(string s,params System.Type[] t){}
        public T AddComponent<T>() where T:new()=>new T();
        public T GetComponent<T>() where T:new()=>new T();
    }
    public struct Vector2 {public static Vector2 zero,one;}
    public struct Vector3 {}
    public class Transform {public void SetParent(Transform t,bool b){} public Transform parent=>new Transform();public GameObject gameObject=>new GameObject(); public Vector3 position;}
    public class RectTransform:Transform {public Vector2 anchorMin,anchorMax,offsetMin,offsetMax;}
    public enum RenderMode{ScreenSpaceCamera}
    public class Camera:MonoBehaviour {public float nearClipPlane=.01f;}
    public class Canvas:MonoBehaviour {public Camera worldCamera;public RenderMode renderMode;public float planeDistance;public int sortingOrder;}
    public struct Color {public static Color black;public Color(float r,float g,float b,float a){}}
    public class AudioSource {public string name;public bool loop;public void Stop(){}}
    public static class Mathf {
        public static float Min(float a,float b)=>System.Math.Min(a,b);
        public static float InverseLerp(float a,float b,float x)=>System.Math.Clamp((x-a)/(b-a),0,1);
        public static float SmoothStep(float a,float b,float x)=>a+(b-a)*x*x*(3-2*x);
    }
}
namespace UnityEngine.UI {
    public class Image:UnityEngine.MonoBehaviour {public bool raycastTarget;public UnityEngine.Color color; public UnityEngine.RectTransform rectTransform=new UnityEngine.RectTransform();}
}
namespace PG {
    public class CarController:UnityEngine.MonoBehaviour { public bool EngineIsOn;public int EngineRPM;public void StartEngine(){EngineIsOn=true;} }
    public class CarSFX:UnityEngine.MonoBehaviour {}
}
namespace VRRacing.Desktop {
    public class R148Foley:UnityEngine.MonoBehaviour {public void Play(string cue,int slot,UnityEngine.Vector3 pos){}}
    public class PlayerVehicleSwitcher:UnityEngine.MonoBehaviour { public PG.CarController CurrentCar=new PG.CarController(); }
    public class XrViewDirector:UnityEngine.MonoBehaviour {public UnityEngine.Camera ActiveCamera=new UnityEngine.Camera();public static bool XR; public bool XrActive=>XR;}
    public class VrCockpitRig:UnityEngine.MonoBehaviour { public bool EyeReady=false; }
    public class R149Comfort:UnityEngine.MonoBehaviour { public static R149Comfort Create(UnityEngine.Camera c)=>new R149Comfort();public void Cover(float alpha){}}
    public static class R170Transit { public static bool HoldCover=false; }
    public static class R201Bank { public const string FileName="bank.json";public static void Reset(){} public static bool Flush()=>true; }
    public static class R196Practice { public static bool Active=>Stage>=0;public static int Stage=-1;public static bool Completed; }
    public static class R198Desert {public static bool Active;}
    public static class R170Weather {public static int Mode;}
    public static class R199Season {public static bool Sand;}
    public static class R199SandRace {public static int Rank;}
    public class R164Race:UnityEngine.Object {
        public static int FieldSize=8,Difficulty=1,ContactLevel=1;
        public bool Finished,Practising; public float Elapsed; public int CompletedStages,Position,DriftChain,DriftScore;
    }
}
'@
$tests = @'
namespace VRRacing.Desktop {
    using System;
    using System.IO;
    using System.Reflection;
    using UnityEngine;
    public static class Recovery203 {
        static int count;
        static void Require(bool ok,string message){
            if(!ok)throw new Exception(message);
            Console.WriteLine("OK "+message);
            count++;
        }
        static void Call(Type t,string name,object owner=null){
            t.GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance).Invoke(owner,null);
        }
        static void Boot(){
            Call(typeof(R199Profiles),"Reset");
            Call(typeof(R195Session),"Boot");
            R195Session.Load();
        }
        static void Ignition(bool xr,bool disable,bool muted){
            XrViewDirector.XR=xr;
            Time.unscaledDeltaTime=.02f;Time.deltaTime=0;
            AudioListener.pause=muted;
            var t=typeof(R148Drive);
            R148Drive.Arm(0);
            var drive=new R148Drive();
            Call(t,"Awake",drive);Call(t,"Start",drive);
            Require(R148Drive.Starting&&AudioListener.pause,"ignition owns curtain and mute");
            for(int i=0;i<(disable?15:400);i++)Call(t,"Update",drive);
            if(disable)Call(t,"OnDisable",drive);
            Require(!R148Drive.Starting&&AudioListener.pause==muted&&R148Drive.RadioLevel==1&&R148Drive.DashLevel==1&&
                R148Drive.Sweep==0&&(disable||R148Drive.Clock>=3.94f),"ignition released XR="+xr+" stop="+disable+" priorMute="+muted);
        }
        public static int Test(string root){
            Application.persistentDataPath=root;Boot();
            var dir=R199Profiles.Root;
            Require(dir==Path.Combine(root,"Career")&&R199Profiles.Slot==0&&!R195Session.Failed,"new local profile");
            string f=Path.Combine(dir,"career-v1.json");
            R195Session.Finishes=13;R195Session.Wins=4;R195Session.Save();
            Require(File.Exists(f)&&File.Exists(f+".bak")&&!R195Session.Failed,"pair written");
            var good=File.ReadAllText(f);
            File.WriteAllText(f,"{");Boot();
            Require(R195Session.Restored&&R195Session.Finishes==13,"truncated primary falls back");
            R195Session.Finishes=14;R195Session.Save();
            Require(File.ReadAllText(f+".bak")==good,"healthy backup survives repair");
            File.WriteAllText(f,good.Replace("\"wins\":4","\"wins\":200"));Boot();
            Require(R195Session.Restored&&R195Session.Wins==4,"inconsistent counters rejected");
            File.WriteAllText(f,new string('x',16385));Boot();
            Require(R195Session.Restored,"oversize primary rejected");
            File.WriteAllText(f,"broken-main");File.WriteAllText(f+".bak","broken-bak");Boot();
            Require(R195Session.Failed&&!R195Session.Restored&&R195Session.Finishes==0,"damaged pair reported");
            R195Session.Save();
            Require(!R195Session.Failed&&Directory.GetFiles(dir,"*.invalid-*").Length==2,"both damaged files retained on first save");
            Require(File.ReadAllText(f)==File.ReadAllText(f+".bak"),"after double corruption both new copies agree");
            Require(R199Profiles.Rename("A")&&R199Profiles.Backup(),"manual backup");
            Require(R199Profiles.Rename("B")&&R199Profiles.Restore(false)&&R199Profiles.Name=="A","manual restore");
            Require(R199Profiles.Restore(true)&&R199Profiles.Name=="B","undo restore");
            string snapshot=R199Profiles.Archive(false);
            var pending=Path.Combine(dir,"Profiles199","driver1.rollback.sav");
            File.Copy(snapshot,pending);Boot();
            Require(!File.Exists(pending)&&R199Profiles.Name=="A","interrupted restore journal replay");
            File.WriteAllText(snapshot,"corrupted");
            Require(!R199Profiles.Restore(false)&&R199Profiles.Name=="A","invalid manual snapshot rejected without mutation");
            Require(R199Profiles.Select(1)&&R199Profiles.Rename("C"),"second driver");
            string selector=Path.Combine(dir,"Profiles199","active.txt");
            File.WriteAllText(selector,"bad");Boot();
            Require(R199Profiles.Slot==1&&R199Profiles.Name=="C","selector fallback");
            Require(R199Profiles.Select(2)&&File.ReadAllText(selector+".bak")=="1","preserve known-good selector");
            Require(R199Profiles.Select(1)&&R199Profiles.Name=="C","driver isolation");
            string driver=Path.Combine(R199Profiles.Root,"driver199.json");
            string known=File.ReadAllText(driver+".bak");
            File.WriteAllText(driver,"{");Boot();
            Require(R199Profiles.Rename("Z")&&File.ReadAllText(driver+".bak")==known,"rename preserves fallback");
            Ignition(false,false,false);Ignition(true,false,false);Ignition(false,true,false);Ignition(true,true,true);
            return count;
        }
    }
}
'@
$files = foreach ($name in 'R195Session','R199Profiles','R148Drive') {
    [IO.File]::ReadAllText((Join-Path $Runtime ($name + '.cs')))
}
$headers = ($files -split '\r?\n' | Where-Object { $_ -match '^using ' } | Sort-Object -Unique) -join [Environment]::NewLine
$body = (($files -replace '(?m)^using [^\r\n]*','') -join [Environment]::NewLine)
$source = "#pragma warning disable 0649`n$headers`n$body`n$shims`n$tests"
Add-Type -TypeDefinition $source
$passed = [VRRacing.Desktop.Recovery203]::Test($root)
Write-Output "PASS=$passed root=$root"
