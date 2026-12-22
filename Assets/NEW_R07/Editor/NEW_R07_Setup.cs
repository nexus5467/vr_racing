using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class NEW_R07_Setup
{
    const string Menu="Tools/VR Racing/NEW R07/";
    static GameObject Root(string name)=>SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(o=>o.name==name && o.activeSelf);

    static void Step(string title,Action action)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Use Edit Mode.");
        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(title);
        try {action();Undo.CollapseUndoOperations(group);}
        catch {Undo.RevertAllDownToGroup(group);throw;}
    }

    // Save locally generated meshes separately. Never overwrite the artist's source assets.
    public static void Store(Mesh mesh)
    {
        const string path="Assets/NEW_R07_Generated";
        if(!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder("Assets","NEW_R07_Generated");
        var file=AssetDatabase.GenerateUniqueAssetPath(path+"/"+mesh.name+".asset");
        AssetDatabase.CreateAsset(mesh,file);
        if(!AssetDatabase.Contains(mesh)) throw new InvalidOperationException("Unable to save "+file);
    }

    static void Add(string id,Transform parent)
    {
        string name="NEW_R07_"+id;
        if(parent.Find(name))throw new InvalidOperationException(name+" is already installed.");
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NEW_R07/Prefabs/"+name+".prefab");
        if(!asset)throw new InvalidOperationException("Missing "+name);
        var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset,parent);
        Undo.RegisterCreatedObjectUndo(instance,"R07 add "+id);
        instance.transform.localPosition=Vector3.zero;
        instance.transform.localRotation=Quaternion.identity;
        instance.transform.localScale=Vector3.one;
        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
    }

    static Transform Selected()
    {
        var t=Selection.activeTransform;
        if(!t || EditorUtility.IsPersistent(t) || !t.gameObject.scene.isLoaded)
            throw new InvalidOperationException("Select one instance in Hierarchy.");
        return t;
    }

    [MenuItem(Menu+"1 - Add market and tram to the R06 finale")]
    public static void Harbour()=>Step("R07 Harbour",()=>{
        var p=Root("NEW_R06_Finale");
        if(!p)
        {
            p=Root("NEW_R04_Finale");
            if(!p || !p.transform.Find("NEW_R06_SkyDistricts"))
                throw new InvalidOperationException("Install the R06 finale or R06 sky district upgrade first.");
        }
        Add("Harbour",p.transform);
    });

    [MenuItem(Menu+"2 - Fit armour to selected Leviathan")]
    public static void Creature()=>Step("R07 Leviathan",()=>{
        var t=Selected();
        while(t)
        {
            var names=t.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(m=>m.sharedMesh).Select(m=>m.sharedMesh.name).ToArray();
            if(names.Count(n=>n=="Body_low")==1 && names.Contains("Head_top_low") && names.Contains("Head_bottom_low"))break;
            t=t.parent;
        }
        if(!t)throw new InvalidOperationException("Select just the main MoonHarvest Leviathan in the ocean scene.");
        R07Reef.Fit(t);
    });

    [MenuItem(Menu+"3 - Round the selected 812 original cabin")]
    public static void Cabin()=>Step("R07 812 curves",()=>{
        var t=Selected();
        while(t && t.name!="Fer_Visual" && !t.Find("Fer_Visual"))t=t.parent;
        if(t && t.name!="Fer_Visual")t=t.Find("Fer_Visual");
        var inside=t?t.Find("interior_car"):null;
        var mf=inside?inside.GetComponent<MeshFilter>():null;
        if(!mf||!mf.sharedMesh)throw new InvalidOperationException("Select a Ferrari812_Race instance.");
        var replacement=R07Curves.Refine(mf.sharedMesh);
        Store(replacement);
        Undo.RecordObject(mf,"R07 curved cabin");
        mf.sharedMesh=replacement;
        PrefabUtility.RecordPrefabInstancePropertyModifications(mf);
    });

    [MenuItem(Menu+"4 - Grow natural details on R06 forest")]
    public static void Wilds()=>Step("R07 Wilds",()=>{
        var p=Root("NEW_R06_Forest");
        if(!p)throw new InvalidOperationException("Install R06 Forest first.");
        Add("Wilds",p.transform);
    });

    [MenuItem(Menu+"5 - Place the ocean gardens in the active ocean scene")]
    public static void Ocean()=>Step("R07 coral gardens",()=>{
        var scene=SceneManager.GetActiveScene();
        if(scene.GetRootGameObjects().Any(g=>g.name=="NEW_R07_Reef"))
            throw new InvalidOperationException("Reef already installed.");
        if (!scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshFilter>(true))
             .Any(m=>m.sharedMesh && m.sharedMesh.name=="Ocean_SeabedTerrain"))
            throw new InvalidOperationException("Activate Ocean_Tunnel_Track with the original seabed first.");
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NEW_R07/Prefabs/NEW_R07_Reef.prefab");
        if(!asset) throw new InvalidOperationException("Missing NEW_R07_Reef.");
        var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,scene);
        Undo.RegisterCreatedObjectUndo(go,"R07 reef");
    });
}
