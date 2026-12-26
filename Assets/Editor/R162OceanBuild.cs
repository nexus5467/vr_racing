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
           report.summary.platform!=BuildTarget.StandaloneWindows64||
           scene.path!="Assets/Scenes/Ocean_Tunnel_Track.unity")return;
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
