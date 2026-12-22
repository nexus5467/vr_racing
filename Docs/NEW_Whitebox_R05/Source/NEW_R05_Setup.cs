// Editor-only placement helpers. Import does not edit the project scenes.
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class NEW_R05_Setup
{
    const string Menu = "Tools/VR Racing/NEW R05/";
    const string Prefix = "NEW_R05_";
    static Scene Active => SceneManager.GetActiveScene();

    static void Step(string name, Action action)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Use Edit Mode.");
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(name);
        try
        {
            action();
            Undo.CollapseUndoOperations(group);
        }
        catch
        {
            Undo.RevertAllDownToGroup(group);
            throw;
        }
    }

    static GameObject FindRoot(string name) =>
        Active.GetRootGameObjects().FirstOrDefault(o => o.name == name);

    static void Place(string part, Transform parent = null)
    {
        string id = Prefix + part;
        if (parent ? parent.Find(id) != null : FindRoot(id) != null)
            throw new InvalidOperationException(id + " is already installed.");
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NEW_R05/Prefabs/" + id + ".prefab");
        if (!asset) throw new InvalidOperationException("Missing " + id);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent ? parent.gameObject.scene : Active);
        Undo.RegisterCreatedObjectUndo(instance, "Place " + id);
        if (parent) Undo.SetTransformParent(instance.transform, parent, "Attach " + id);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;
        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
    }

    static void DisablePrevious(GameObject old)
    {
        if (!old || !old.activeSelf) return;
        Undo.RecordObject(old, "Hide previous whitebox layer");
        old.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(old);
    }

    [MenuItem(Menu + "1 - Place City and Forest (hide R02 overlays)")]
    public static void Landscapes() => Step("NEW R05 - City and Forest", () =>
    {
        foreach (string key in new[] { "City", "Forest" })
        {
            Place(key);
            DisablePrevious(FindRoot("NEW_R02_" + key));
        }
    });

    [MenuItem(Menu + "2 - Attach to selected 812 (hide older wheel add-ons)")]
    public static void Attach() => Step("NEW R05 - 812 interior", () =>
    {
        var selection = Selection.activeTransform;
        if (!selection || EditorUtility.IsPersistent(selection) || !selection.gameObject.scene.isLoaded)
            throw new InvalidOperationException("Select a single 812 in the scene hierarchy.");
        var body = selection;
        while (body && body.name != "Fer_Visual" && !body.Find("Fer_Visual")) body = body.parent;
        if (body && body.name != "Fer_Visual") body = body.Find("Fer_Visual");
        var wheel = body ? body.Find("Fer_SteerWheel") : null;
        if (!body || !wheel || !body.Find("interior_car"))
            throw new InvalidOperationException("Select the original Ferrari812_Race instance or one of its children.");
        Place("812_Fixed", body);
        Place("812_Rotating", wheel);
        foreach (var n in new[] { "NEW_R02_F812_AddOn", "NEW_R03_F812_AddOn", "NEW_R04_F812_AddOn" })
        {
            var old = wheel.Find(n);
            if (old) DisablePrevious(old.gameObject);
        }
    });

    [MenuItem(Menu + "3 - Place Bridge in active bridge scene")]
    public static void Bridge() => Step("NEW R05 - Bridge", () =>
    {
        if (!FindRoot("Bridge_CableStayed") && !FindRoot("BridgeScenePreview"))
            throw new InvalidOperationException("Activate the scene containing Bridge_CableStayed or BridgeScenePreview first.");
        Place("Bridge");
    });
}
