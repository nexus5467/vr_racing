#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

// Runs on the build's transient scene only. Never saves meshes, scenes or imports.
internal sealed class R162OceanBuild : IProcessSceneWithReport
{
    public int callbackOrder=>10000;
    public void OnProcessScene(Scene scene,BuildReport report)
    {
        if(report==null||!BuildPipeline.isBuildingPlayer||
           report.summary.platform!=BuildTarget.StandaloneWindows64)return;
        if(scene.path=="Assets/Scenes/Bridge_Standalone.unity"){
            foreach(var root in scene.GetRootGameObjects()){
                if(root.name!="NEW_R05_Bridge")continue;
                var pieces=new List<GameObject>();
                foreach(Transform child in root.transform){
                    if(!child.gameObject.activeSelf||!child.TryGetComponent<LODGroup>(out _)||
                       child.GetComponentInChildren<Collider>(true)||child.GetComponentInChildren<MonoBehaviour>(true))continue;
                    pieces.Add(child.gameObject);
                    child.gameObject.SetActive(false);
                }
                if(pieces.Count>0)root.AddComponent<VRRacing.Desktop.R164Span>().pieces=pieces.ToArray();
                Debug.Log("R164 buffered span visuals "+pieces.Count);
            }
            return;
        }
        if(scene.path=="Assets/Scenes/RaceTest_NewTrack_2500.unity"){
            // Share streaming textures between the two scene dependency tables.
            // Only the coarse texture pages need to exist during the approach.
            var pages=new List<Texture2D>();
            foreach(var path in AssetDatabase.GetDependencies("Assets/Scenes/Ocean_Tunnel_Track.unity",true)){
                if(!path.StartsWith("Assets/Davis3D/OceanEnvironmentPack/Textures/",StringComparison.Ordinal)&&
                   !path.StartsWith("Assets/LeartesStudios/UnderwaterShip/Art/Textures/",StringComparison.Ordinal))continue;
                var t=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if(t&&t.streamingMipmaps&&t.mipmapCount>1&&Mathf.Max(t.width,t.height)>=2048)pages.Add(t);
            }
            if(pages.Count>0){
                var go=new GameObject("R163 shared ocean mip chains");
                SceneManager.MoveGameObjectToScene(go,scene);
                go.AddComponent<VRRacing.Desktop.R163ReefPages>().pages=pages.ToArray();
            }
            Debug.Log("R163 shared ocean textures "+pages.Count);
            return;
        }
        if(scene.path!="Assets/Scenes/Ocean_Tunnel_Track.unity")return;
        var protectedMeshes=new HashSet<Mesh>();
        var roots=scene.GetRootGameObjects();
        foreach(var root in roots)
            foreach(var c in root.GetComponentsInChildren<MeshCollider>(true))
                if(c.sharedMesh)protectedMeshes.Add(c.sharedMesh);
        var copies=new Dictionary<Mesh,Mesh>();
        int count=0,changed=0,already=0,skipped=0;
        long vertices=0;
        foreach(var root in roots)
        foreach(var f in root.GetComponentsInChildren<MeshFilter>(true)){
            string key=f.name;
            if(!key.StartsWith("Corals_Merged_",StringComparison.Ordinal)&&
               !key.StartsWith("Rocks_Merged_",StringComparison.Ordinal))continue;
            ++count;
            Mesh source=f.sharedMesh;
            if(!source||protectedMeshes.Contains(source)||source.blendShapeCount!=0||
               !f.TryGetComponent<MeshRenderer>(out var renderer)||EditorUtility.IsPersistent(f)){++skipped;continue;}
            if(!source.isReadable){++already;continue;}
            if(!copies.TryGetValue(source,out var copy)){
                string path=AssetDatabase.GetAssetPath(source);
                if(!path.StartsWith("Assets/_Game/Environment/OceanTunnel/Meshes/MergedChunks/",StringComparison.Ordinal)){
                    ++skipped;continue;
                }
                copy=Object.Instantiate(source);
                if(!copy||copy==source||EditorUtility.IsPersistent(copy))
                    throw new BuildFailedException("R162 failed to isolate static mesh "+key);
                copy.name=source.name;
                // Change only the serialized player-readback flag. Never call
                // UploadMeshData(true) on an in-memory mesh before serialization.
                using(var data=new SerializedObject(copy)){
                    var flag=data.FindProperty("m_IsReadable");
                    if(flag==null||flag.propertyType!=SerializedPropertyType.Boolean){
                        Object.DestroyImmediate(copy);++skipped;continue;
                    }
                    flag.boolValue=false;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    data.Update();
                    if(data.FindProperty("m_IsReadable").boolValue){
                        Object.DestroyImmediate(copy);++skipped;continue;
                    }
                }
                if(copy.vertexCount!=source.vertexCount||copy.subMeshCount!=source.subMeshCount||
                   copy.bounds!=source.bounds||!source.isReadable)
                    throw new BuildFailedException("R162 geometry mismatch "+key);
                for(int j=0;j<source.subMeshCount;j++)
                    if(copy.GetIndexCount(j)!=source.GetIndexCount(j))
                        throw new BuildFailedException("R162 index mismatch "+key);
                copies.Add(source,copy);vertices+=copy.vertexCount;
            }
            f.sharedMesh=copy;
            ++changed;
        }
        Debug.Log($"R162 reef export total={count} replacements={changed} copies={copies.Count} verts={vertices} already={already} skipped={skipped}");
    }
}
#endif
