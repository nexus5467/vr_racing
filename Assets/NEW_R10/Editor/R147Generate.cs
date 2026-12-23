#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using System.Linq;
using System.Collections.Generic;

namespace VRRacing.Desktop
{
    public static class R147Generate
    {
        const string path="Assets/Scenes/NEW_R147_Showroom.unity";
        // Intended for a clean batch editor. Never close a user's unsaved scene.
        public static void Bake(){
            if(!Application.isBatchMode)throw new InvalidOperationException("Use batch mode for the catalogue bake.");
            EditorSceneManager.OpenScene("Assets/Scenes/RaceTest_NewTrack_2500.unity");
            var sw=UnityEngine.Object.FindObjectOfType<PlayerVehicleSwitcher>();
            var list=new SerializedObject(sw).FindProperty("carPrefabs");
            GameObject[] models=new GameObject[list.arraySize];
            for(int k=0;k<models.Length;k++)models[k]=(GameObject)list.GetArrayElementAtIndex(k).objectReferenceValue;
            if(models.Length!=12)throw new InvalidOperationException("Refresh the display names before changing the roster.");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var cat=new GameObject("NEW R14.7 Gallery").AddComponent<R147Catalogue>();
            cat.cars=new R147Catalogue.Entry[models.Length];
            for(int k=0;k<models.Length;k++){
                GameObject model=models[k];
                var root=new GameObject("Exhibit "+k.ToString("D2")).transform;
                root.SetParent(cat.transform,false);
                var source=model.transform;
                int count=0,faces=0;
                var modelCopy=new GameObject("Chassis").transform;
                modelCopy.SetParent(root,false);modelCopy.localScale=source.localScale;
                var lookup=new Dictionary<Transform,Transform>{{source,modelCopy}};
                Transform Copy(Transform t){
                    if(lookup.TryGetValue(t,out var a))return a;
                    var copy=new GameObject(t.name).transform;
                    copy.SetParent(Copy(t.parent),false);
                    copy.localPosition=t.localPosition;copy.localRotation=t.localRotation;copy.localScale=t.localScale;
                    lookup.Add(t,copy);
                    return copy;
                }
                Bounds b=new Bounds();
                var hubs=new List<Vector3>();
                foreach(var wh in model.GetComponentsInChildren<WheelCollider>()){
                    if(!wh.enabled)continue;
                    hubs.Add(Quaternion.Inverse(source.rotation)*(wh.transform.position-source.position));
                }
                foreach(var r in model.GetComponentsInChildren<MeshRenderer>(true)){
                    bool active=r.enabled;
                    for(var t=r.transform;t&&t!=source;t=t.parent)active&=t.gameObject.activeSelf;
                    if(!active||!r.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)continue;
                    if(k==0&&(r.name=="View"||r.name.StartsWith("front_discs")||r.name.StartsWith("rear_brakes")))continue;
                    var t2=Copy(r.transform);
                    var m=filter.sharedMesh;
                    t2.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
                    var copy=t2.gameObject.AddComponent<MeshRenderer>();
                    copy.sharedMaterials=r.sharedMaterials;
                    copy.shadowCastingMode=ShadowCastingMode.Off;
                    copy.lightProbeUsage=LightProbeUsage.Off;copy.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    if(count++==0)b=copy.bounds;else b.Encapsulate(copy.bounds);
                    for(int sub=0;sub<m.subMeshCount;sub++)faces+=(int)m.GetIndexCount(sub)/3;
                    if(m.vertexCount>4000)Debug.Log("R147 mesh "+k+" "+m.name+" "+copy.bounds+" "+string.Join(",",r.sharedMaterials.Select(x=>x?x.name:"?")));
                }
                if(count==0||b.size.z<2)throw new InvalidOperationException(model.name);
                var seat=model.GetComponent<PG.CarController>().FirstPersonCameraPos;
                var driver=seat?Quaternion.Inverse(source.rotation)*(seat.position-source.position):new Vector3(-.35f,1.05f,0);
                float floor=b.min.y;
                if(k==0&&hubs.Count==4)floor=hubs.Min(h=>h.y)-.36f;
                var half=new Vector3(b.extents.x,b.max.y-floor,b.extents.z);
                modelCopy.localPosition=new Vector3(-b.center.x,.015f-floor,-b.center.z);
                cat.cars[k]=new R147Catalogue.Entry{root=root,prefab=model.name,seat=driver+modelCopy.localPosition,wheels=hubs.ToArray(),half=half};
                int side=k%2==0?-1:1;
                root.localPosition=new Vector3(side*5.2f,0,k/2*6);
                root.localRotation=Quaternion.Euler(0,-side*112,0);
                Debug.Log($"R147 exhibit {k} {model.name} pieces={count} triangles={faces} bounds={b} floor={floor:F3} seat={driver} wheels={string.Join(" ",hubs)}");
            }
            if(!EditorSceneManager.SaveScene(scene,path))throw new InvalidOperationException(path);
            var order=EditorBuildSettings.scenes.Where(s=>s.path!=path).ToList();
            order.Insert(0,new EditorBuildSettingsScene(path,true));
            EditorBuildSettings.scenes=order.ToArray();
            Debug.Log("R147 scene saved");
        }
    }
}
#endif
