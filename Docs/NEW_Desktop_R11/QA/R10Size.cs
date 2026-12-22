using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using VRRacing;
public static class R10Size
{
    const string work="../VRwork/R11/shape/";
    public static void Export(){
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/RaceTest_NewTrack_2500.unity");
        var car=GameObject.Find("Player Car").transform;
        using(var report=new StreamWriter(work+"sizes.txt")){
            foreach(var w in car.GetComponentsInChildren<WheelCollider>())report.WriteLine($"Hub {w.name} {car.InverseTransformPoint(w.transform.position):F4} r{w.radius}");
            foreach(var a in UnityEngine.Object.FindObjectsOfType<RearViewMirror>(true))
               report.WriteLine($"Mirror {a.name} on={a.isActiveAndEnabled} mode={(a.Settings?a.Settings.MirrorMode.ToString():"null")} place={car.InverseTransformPoint(a.transform.position):F3} {a.transform.lossyScale:F3}");
            foreach(var t in car.GetComponentsInChildren<Transform>(true))if(t.name.ToLower().Contains("mirror")||t.name=="Player Target")report.WriteLine($"Mount {t.name} {car.InverseTransformPoint(t.position):F3}");
            int index=0;
            foreach(var f in car.GetComponentsInChildren<MeshFilter>(true)){
                if(!f.sharedMesh||!f.TryGetComponent<MeshRenderer>(out var r)||!r.enabled||!r.gameObject.activeInHierarchy)continue;
                var m=f.sharedMesh;
                var label=index++.ToString("D3");
                var mat=string.Join(";",r.sharedMaterials.Select(x=>x?x.name:"none"));
                var a=car.worldToLocalMatrix*f.transform.localToWorldMatrix;
                report.WriteLine($"{label} {f.name} {m.name} {m.vertexCount} {a.MultiplyPoint3x4(m.bounds.center):F4} {mat}");
                using(var w=new BinaryWriter(File.Create(work+label+".dat"))){
                    w.Write(m.vertexCount);w.Write(m.subMeshCount);
                    foreach(var p in m.vertices){var q=a.MultiplyPoint3x4(p);w.Write(q.x);w.Write(q.y);w.Write(q.z);}
                    for(int i=0;i<m.subMeshCount;i++){var ts=m.GetTriangles(i);w.Write(ts.Length);foreach(int v in ts)w.Write(v);}
                }
            }
        }
        using(var output=new StreamWriter(work+"blocks.csv")){
            output.WriteLine("root,object,x,y,z,sx,sy,sz");
            foreach(var root in scene.GetRootGameObjects()){
                if(!(root.name.Contains("City")||root.name.Contains("street")||root.name.Contains("Mountain")||root.name.Contains("Forest")))continue;
                foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)){
                    if(!r.enabled)continue;
                    var c=r.bounds.center;var s=r.bounds.size;
                    output.WriteLine($"{root.name},{r.name.Replace(',','_')},{c.x:F2},{c.y:F2},{c.z:F2},{s.x:F2},{s.y:F2},{s.z:F2}");
                }
            }
        }
        Debug.Log("R10 geometry exported");
    }
}
