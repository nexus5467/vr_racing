using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Globalization;
using System.Collections.Generic;
using U=UnityEngine.Object;
using Timer=System.Diagnostics.Stopwatch;
using VRRacing.Whitebox;
public static class R04ReturnBench {
 const string report="../../VR_Art/R04_NEW/Reports/";
 static GameObject Load(string version,string label) {
  string n="NEW_"+version;
  return U.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/"+n+"/Prefabs/"+n+"_"+label+".prefab"));
 }
 static int Triangles(Renderer r){
  var mesh=r.GetComponent<MeshFilter>().sharedMesh;int count=0;
  for(int k=0;k<mesh.subMeshCount;k++)count+=(int)mesh.GetIndexCount(k)/3;
  return count;
 }
 static string Estimate(GameObject root,Camera cam){
  var planes=GeometryUtility.CalculateFrustumPlanes(cam);
  var visible=new HashSet<Renderer>(root.GetComponentsInChildren<MeshRenderer>());
  var markers=root.GetComponentsInChildren<LODGroup>();
  foreach(var group in markers){
   var p=group.transform.TransformPoint(group.localReferencePoint);
   var s=group.transform.lossyScale;
   float size=group.size*Mathf.Max(s.x,Mathf.Max(s.y,s.z));
   float f=size/(2*Mathf.Max(.001f,(cam.transform.position-p).magnitude)*Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad));
   bool chosen=false;
   foreach(var level in group.GetLODs()){
    if(!chosen && f>=level.screenRelativeTransitionHeight){chosen=true;continue;}
    foreach(var r in level.renderers)visible.Remove(r);
   }
  }
  visible.RemoveWhere(r=>!GeometryUtility.TestPlanesAABB(planes,r.bounds));
  return visible.Count+","+visible.Sum(r=>Triangles(r));
 }
 public static void RepeatR04(){
  CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var pipeline=UniversalRenderPipelineAsset.Create();pipeline.msaaSampleCount=4;
  GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
  float oldBias=QualitySettings.lodBias;QualitySettings.lodBias=1;
  var rt=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32);rt.antiAliasing=4;rt.Create();
  var pixel=new Texture2D(1,1,TextureFormat.RGB24,false);
  var cam=new GameObject("Sample").AddComponent<Camera>();
  cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.28f,.35f,.5f);cam.useOcclusionCulling=false;
  cam.nearClipPlane=.035f;cam.farClipPlane=5700;cam.fieldOfView=72;cam.allowMSAA=true;cam.allowHDR=false;cam.targetTexture=rt;
  RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.gray;
  var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(43,50,0);sun.shadows=LightShadows.None;
  var road=File.ReadAllLines("stations.csv").Skip(1).Select(line=>line.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray()).ToArray();
  var versions=new[]{"R03","R04"};
  var tracks=versions.Select(x=>Load(x,"Finale")).ToArray();
  var cars=versions.Select(x=>Load(x,"Car_RallyHatchback")).ToArray();
  foreach(var t in tracks.Concat(cars))t.SetActive(false);
  var rows=new List<string>{"version,station_m,block,sample,wall_ms,frustum_renderers_est,frustum_track_tris_est"};
  var stopwatch=new Timer();
  void draw(){cam.Render();RenderTexture.active=rt;pixel.ReadPixels(new Rect(0,0,1,1),0,0,false);RenderTexture.active=null;}
  foreach(int station in new[]{4300,4030,3904,3780,3500,2240}){
   int block=0;
   foreach(int ver in new[]{1,0,0,1}){
    var t=tracks[ver];var c=cars[ver];t.SetActive(true);c.SetActive(true);
    var a=road[station/2];c.transform.position=new Vector3(a[2],a[3]+.005f,a[4]);c.transform.rotation=Quaternion.Euler(-Mathf.Atan(a[9]/100f)*Mathf.Rad2Deg,a[8],0);
    var marker=c.transform.Find("DriverEye");cam.transform.SetPositionAndRotation(marker.position,marker.rotation*Quaternion.Euler(3,0,0));
    foreach(var r in t.GetComponentsInChildren<R04CloudRoute>())r.PoseAt(6.5f);
    string est=Estimate(t,cam);
    for(int w=0;w<8;w++)draw();
    for(int j=0;j<18;j++){
     stopwatch.Restart();draw();stopwatch.Stop();
     rows.Add($"{versions[ver]},{station},{block},{j},{stopwatch.Elapsed.TotalMilliseconds:F4},{est}");
    }
    t.SetActive(false);c.SetActive(false);block++;
   }
  }
  File.WriteAllLines(report+"render_repeat.csv",rows);
  File.WriteAllText(report+"render_repeat_setup.txt",$"Tuanjie {Application.unityVersion}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}. URP, 1600x900, 4x MSAA, vertical FOV 72, LOD bias 1, one directional light, shadows off. One eye, no headset. R04/R03/R03/R04 blocks per pose. Each block warms up 8 times then times 18 Camera.Render + synchronous one-pixel readback calls. Estimates count whole track meshes after an AABB/frustum test with approximate screen-height LOD. Vehicle included in render times only. Not GPU profiling or game FPS.");
  QualitySettings.lodBias=oldBias;cam.targetTexture=null;rt.Release();
  GraphicsSettings.defaultRenderPipeline=null;QualitySettings.renderPipeline=null;
  Debug.Log("R04 BENCH DONE "+(rows.Count-1));
 }
}
