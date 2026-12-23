using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using VRRacing;
using U=UnityEngine.Object;

public static class R10Inventory
{
 const string directory="../VRwork/R14/ScenicFilm/";
 static string[] names={"RaceTest_NewTrack_2500","Bridge_Standalone","Ocean_Tunnel_Track"};
 static string PathFor(string s)=>"Assets/Scenes/"+s+".unity";
 static string Safe(string s)=>s.Replace(","," ").Replace("\n"," ").Replace("\r"," ");
 static int Tris(Mesh m){if(!m)return 0;int t=0;for(int i=0;i<m.subMeshCount;i++)if(m.GetTopology(i)==MeshTopology.Triangles)t+=(int)m.GetIndexCount(i)/3;return t;}
 static bool Enabled(Renderer r,GameObject root){if(!r.enabled)return false; for(var t=r.transform;t;t=t.parent){if(!t.gameObject.activeSelf && (t!=root.transform||!EditorUtility.IsPersistent(root))) return false; if(t==root.transform)break;}return true;}
 static void Group(GameObject g,string scene,StreamWriter w){
  foreach(var r in g.GetComponentsInChildren<Renderer>(true)){
   Mesh m=null;if(r is MeshRenderer)m=r.GetComponent<MeshFilter>()?.sharedMesh;else if(r is SkinnedMeshRenderer skin)m=skin.sharedMesh;else continue;
   string mat=string.Join(";",r.sharedMaterials.Select(x=>x?x.name:"-"));
   string shading=string.Join(";",r.sharedMaterials.Where(x=>x).Select(x=>x.shader?x.shader.name:"-").Distinct());
   w.WriteLine($"{scene},{Safe(g.name)},{Safe(r.name)},{Enabled(r,g)},{(m?Safe(m.name):"-")},{Tris(m)},{(m?m.subMeshCount:0)},{r.sharedMaterials.Length},{(r.GetComponentInParent<LODGroup>(true)?1:0)},{r.shadowCastingMode},{r.bounds.size.magnitude:F2},{Safe(mat)},{Safe(shading)},{(m?Safe(AssetDatabase.GetAssetPath(m)):"-")}");
  }
 }
 public static void Scan(){
   string[] scenes=names.Select(PathFor).ToArray();
   var dependencies=new HashSet<string>(AssetDatabase.GetDependencies(scenes.Concat(new[]{"Assets/NEW_R09/Resources/R09Mix.asset"}).ToArray(),true));
   using(var w=new StreamWriter(directory+"renderers.csv")){
    w.WriteLine("scene,root,object,enabled,mesh,triangles,submeshes,materials,lod,cast,size,coats,shaders,path");
    foreach(string tag in names){
     var s=EditorSceneManager.OpenScene(PathFor(tag));
     foreach(var o in s.GetRootGameObjects())Group(o,tag,w);
     if(tag==names[0]){
       var sw=U.FindObjectOfType<PlayerVehicleSwitcher>();
       var list=new SerializedObject(sw).FindProperty("carPrefabs");
       Debug.Log("R09 CARS "+list.arraySize);
       for(int i=0;i<list.arraySize;i++){
         var g=(GameObject)list.GetArrayElementAtIndex(i).objectReferenceValue;
         if(!g)throw new Exception("car "+i);
         Group(g,"Car"+i,w);
         Debug.Log("R09 CAR "+i+" "+g.name+" sfx="+(g.GetComponentInChildren<PG.CarSFX>(true)!=null));
       }
     }
    }
   }
   EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   var files=AssetDatabase.FindAssets("t:Mesh t:Model",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(x=>x);
   int count=0,used=0;
   using(var w=new StreamWriter(directory+"meshes.csv")){
    w.WriteLine("in_dependencies,path,mesh,verts,triangles,submeshes,normals,uv0,uv1,cpu_copy,blend_shapes");
    foreach(string file in files){
      foreach(var m in AssetDatabase.LoadAllAssetsAtPath(file).OfType<Mesh>()){
       bool Has(UnityEngine.Rendering.VertexAttribute a)=>m.HasVertexAttribute(a);
       bool dep=dependencies.Contains(file);if(dep)used++;count++;
       w.WriteLine($"{dep},{Safe(file)},{Safe(m.name)},{m.vertexCount},{Tris(m)},{m.subMeshCount},{Has(UnityEngine.Rendering.VertexAttribute.Normal)},{Has(UnityEngine.Rendering.VertexAttribute.TexCoord0)},{Has(UnityEngine.Rendering.VertexAttribute.TexCoord1)},{m.isReadable},{m.blendShapeCount}");
      }
    }
   }
   Debug.Log($"R09 MESHES {count} dep={used}");
   using(var w=new StreamWriter(directory+"media.csv")){
    w.WriteLine("type,scene_dependency,path,streaming,readable,size,compression");
    foreach(var f in AssetDatabase.FindAssets("t:Texture t:AudioClip",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath).Distinct()){
     var a=AssetImporter.GetAtPath(f);
     if(a is TextureImporter t)w.WriteLine($"Texture,{dependencies.Contains(f)},{Safe(f)},{t.streamingMipmaps},{t.isReadable},{t.maxTextureSize},{t.textureCompression}");
     else if(a is AudioImporter x)w.WriteLine($"Audio,{dependencies.Contains(f)},{Safe(f)},{x.defaultSampleSettings.loadType},-,{x.defaultSampleSettings.sampleRateOverride},{x.defaultSampleSettings.compressionFormat}");
    }
   }
   Debug.Log("R09 INVENTORY done");
 }
 static void Run(string key){
    if(!Application.isBatchMode)throw new InvalidOperationException();
    EditorSceneManager.OpenScene(PathFor(names[0]));
    SessionState.SetString("R10study",key);
    EditorApplication.EnterPlaymode();
 }
 public static void Mix(){R09Bake.Build();Scan();}
 public static void Survey(){Run("survey");}
 public static void Studio(){Run("studio");}
 public static void Orbit(){Run("studioOrbit");}
 public static void NewStudio(){Run("studio10");}
 public static void Before(){Run("before");}
 public static void After(){Run("after");}
 public static void Sea(){Run("sea");}
 public static void Right(){Run("right");}
 public static void Left(){Run("left");}
 public static void Controls(){Run("controls");}
 public static void Look(){Run("look");}
 public static void Layout(){Run("layout");}
 public static void Review(){VRRacing.Desktop.R14CabinSurface.Prepare(); Run("review");}
 public static void Garage(){Run("garage");}
 public static void Baseline(){Scan();Before();}
}
