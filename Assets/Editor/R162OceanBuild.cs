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
    // Only condense the repeated decorative hierarchy from NEW_R05.
    // Encode every child transform, renderer setting, mesh/material
    // binding and LOD threshold. Leave never-matched objects intact.
    static string DeckKey(GameObject go){
        var lod=go.GetComponent<LODGroup>();
        var b=new System.Text.StringBuilder(go.name.Split('_')[0]);
        b.Append('|').Append(go.layer).Append('|').Append((int)GameObjectUtility.GetStaticEditorFlags(go));
        b.Append('|').Append(lod.localReferencePoint.ToString("R")).Append('|').Append(lod.size.ToString("R"))
          .Append('|').Append(lod.enabled).Append('|').Append((int)lod.fadeMode).Append('|').Append(lod.animateCrossFading);
        foreach(var level in lod.GetLODs()){
            b.Append('|').Append(level.screenRelativeTransitionHeight.ToString("R")).Append('|').Append(level.fadeTransitionWidth.ToString("R"));
            foreach(var r in level.renderers){
                if(!r || r.transform.parent!=go.transform)return null;
                b.Append(':').Append(r.transform.GetSiblingIndex());
            }
        }
        if(go.GetComponents<Component>().Length!=2)return null;
        foreach(Transform child in go.transform){
            var g=child.gameObject;
            if(child.childCount!=0 || g.GetComponents<Component>().Length!=3 ||
               !g.TryGetComponent<MeshFilter>(out var filter) || !g.TryGetComponent<MeshRenderer>(out var m) ||
               !filter.sharedMesh || m.lightmapIndex>=0 || m.probeAnchor || m.additionalVertexStreams)return null;
            b.Append('|').Append(g.name).Append('|').Append(g.layer).Append('|').Append(g.activeSelf).Append('|').Append((int)GameObjectUtility.GetStaticEditorFlags(g));
            b.Append('|').Append(child.localPosition.ToString("R")).Append(child.localRotation.ToString("R")).Append(child.localScale.ToString("R"));
            b.Append('|').Append(filter.sharedMesh.GetInstanceID()).Append('|').Append(m.enabled).Append('|').Append((int)m.shadowCastingMode)
              .Append('|').Append(m.receiveShadows).Append('|').Append((int)m.lightProbeUsage).Append('|').Append((int)m.reflectionProbeUsage)
              .Append('|').Append((int)m.motionVectorGenerationMode).Append('|').Append(m.renderingLayerMask).Append('|').Append(m.sortingOrder)
              .Append('|').Append(m.sortingLayerID).Append('|').Append(m.allowOcclusionWhenDynamic);
            foreach(var mat in m.sharedMaterials)b.Append(':').Append(mat?mat.GetInstanceID():0);
        }
        return b.ToString();
    }
    static void PackSpan(GameObject root){
        var prototypes=new Dictionary<string,GameObject>();
        var repeated=new List<GameObject>();
        var items=new List<VRRacing.Desktop.R164Span.Placement>();
        var originals=new List<VRRacing.Desktop.R164Span.Placement>();
        foreach(Transform child in root.transform){
            var go=child.gameObject;
            if(!go.activeSelf||!go.TryGetComponent<LODGroup>(out _)||
                child.GetComponentInChildren<Collider>(true)||child.GetComponentInChildren<MonoBehaviour>(true))continue;
            string key=DeckKey(go);
            GameObject source=null;
            bool reuse=key==null||!prototypes.TryGetValue(key,out source);
            var p=new VRRacing.Desktop.R164Span.Placement{source=reuse?go:source,label=go.name,
                position=child.localPosition,rotation=child.localRotation,scale=child.localScale,reuse=reuse};
            if(reuse){
                if(key!=null)prototypes.Add(key,go);
                originals.Add(p);go.SetActive(false);
            }else{repeated.Add(go);items.Add(p);}
        }
        foreach(var go in repeated)Object.DestroyImmediate(go);
        items.AddRange(originals); // never activate a source before the last clone
        if(items.Count>0)root.AddComponent<VRRacing.Desktop.R164Span>().pieces=items.ToArray();
        Debug.Log("R165 bridge templates="+originals.Count+" repeated="+repeated.Count+" total="+items.Count);
    }
    public void OnProcessScene(Scene scene,BuildReport report)
    {
        if(report==null||!BuildPipeline.isBuildingPlayer||
           report.summary.platform!=BuildTarget.StandaloneWindows64)return;
        if(scene.path=="Assets/Scenes/Bridge_Standalone.unity"){
            foreach(var root in scene.GetRootGameObjects()){
                if(root.name!="NEW_R05_Bridge")continue;
                PackSpan(root);
            }
            return;
        }
        if(scene.path=="Assets/Scenes/RaceTest_NewTrack_2500.unity"){
            // Share streaming textures between the two scene dependency tables.
            // Only the coarse texture pages need to exist during the approach.
            var pages=new List<Texture2D>();
            var palette=new List<Material>();
            foreach(var path in AssetDatabase.GetDependencies("Assets/Scenes/Ocean_Tunnel_Track.unity",true)){
                if(path.EndsWith(".mat",StringComparison.OrdinalIgnoreCase)){
                    var paint=AssetDatabase.LoadAssetAtPath<Material>(path);
                    if(paint&&paint.shader&&paint.shader.isSupported){
                        bool share=true;
                        foreach(var slot in paint.GetTexturePropertyNameIDs()){
                            var map=paint.GetTexture(slot);
                            if(!map||Mathf.Max(map.width,map.height)<=512)continue;
                            if(!(map is Texture2D tile)||!tile.streamingMipmaps||tile.mipmapCount<=1){share=false;break;}
                        }
                        if(share)palette.Add(paint);
                    }
                }
                if(!path.StartsWith("Assets/Davis3D/OceanEnvironmentPack/Textures/",StringComparison.Ordinal)&&
                   !path.StartsWith("Assets/LeartesStudios/UnderwaterShip/Art/Textures/",StringComparison.Ordinal))continue;
                var t=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if(t&&t.streamingMipmaps&&t.mipmapCount>1&&Mathf.Max(t.width,t.height)>=2048)pages.Add(t);
            }
            if(pages.Count>0){
                var go=new GameObject("R163 shared ocean mip chains");
                SceneManager.MoveGameObjectToScene(go,scene);
                var cached=go.AddComponent<VRRacing.Desktop.R163ReefPages>();
                cached.pages=pages.ToArray();
                cached.palette=palette.ToArray();
                Debug.Log("R165 shared reef materials "+palette.Count);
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
