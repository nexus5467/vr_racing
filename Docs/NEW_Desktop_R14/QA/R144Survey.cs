#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Collections;
using System.IO;
using System;
using System.Collections.Generic;
public static class R144Survey {
  public static void Save(){
    const string dest="../VRwork/R14/LightBase/";
    var scene=EditorSceneManager.OpenScene("Assets/Scenes/RaceTest_NewTrack_2500.unity");
    var sun=RenderSettings.sun;
    if(!sun)foreach(var l in UnityEngine.Object.FindObjectsOfType<Light>())if(l.type==LightType.Directional){sun=l;break;}
    var roots=new HashSet<string>{"CitySite_Buildings_Random","Sixpercentstreet","MountainWhitebox","StoneForest_Pillars","NEW_R06_Finale","Track_2500_Greybox","NEW_R05_City","ExitApproach_1300m","EntryApproach_550m","StoneForest_Track"};
    using(var b=new BinaryWriter(File.Create(dest+"survey.dat"))){
      var light=sun?-sun.transform.forward:new Vector3(.45f,.86f,.23f);
      b.Write(light.x);b.Write(light.y);b.Write(light.z);
      Debug.Log("R144 sun "+light.ToString("F4"));
      foreach(var root in scene.GetRootGameObjects()){
        if(!roots.Contains(root.name))continue;
        int faces=0;
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)){
          if(!r.enabled||!r.gameObject.activeInHierarchy||!r.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)continue;
          var bounds=r.bounds;
          var mesh=filter.sharedMesh;
          if(bounds.size.y<1.6f||r.name=="Far"||r.name.Contains("Shaft")||r.name.Contains("Mist")||r.name.Contains("Cloud")||r.name.Contains("Beam"))continue;
          // Window detail is immaterial for distant sky occlusion. Use the measured building envelopes.
          if(root.name.StartsWith("CitySite_")||root.name=="Sixpercentstreet"){
            var p=bounds.min;var q=bounds.max;b.Write(-1);b.Write(p.x);b.Write(p.y);b.Write(p.z);b.Write(q.x);b.Write(q.y);b.Write(q.z);continue;
          }
          if(root.name=="NEW_R05_City"||root.name=="NEW_R06_Finale")continue;
          using(var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh)){
            var m=data[0];
            using(var verts=new NativeArray<Vector3>(m.vertexCount,Allocator.Temp)){
              m.GetVertices(verts);
              var matrix=r.localToWorldMatrix;
              b.Write(m.vertexCount);
              foreach(var v in verts){
                var w=matrix.MultiplyPoint3x4(v);b.Write(w.x);b.Write(w.y);b.Write(w.z);
              }
              b.Write(m.subMeshCount);
              for(int j=0;j<m.subMeshCount;j++){
                var n=m.GetSubMesh(j).indexCount;
                using(var ids=new NativeArray<int>(n,Allocator.Temp)){
                  m.GetIndices(ids,j,true);b.Write(n);
                  foreach(int x in ids)b.Write(x);
                  faces+=n/3;
                }
              }
            }
          }
        }
        Debug.Log("R144 geometry "+root.name+" "+faces);
      }
      b.Write(0);
    }
  }
}
#endif
