// Optional editor-only placement for the original vr_racing scene. No changes on import.
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using U = UnityEngine.Object;

public static class NEW_R02_Setup
{
    const string Prefix = "NEW_R02_";
    const string Menu = "Tools/VR Racing/NEW R02/";
    static GameObject Root(string name) =>
        SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == name);

    static void InUndoGroup(string label, Action action)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Use Edit Mode.");
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(label);
        try { action(); Undo.CollapseUndoOperations(group); }
        catch { Undo.RevertAllDownToGroup(group); throw; }
    }

    static GameObject Place(string part, Vector3 position, float yaw)
    {
        string name = Prefix + part;
        if (Root(name)) throw new InvalidOperationException(name + " is already in the active scene.");
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NEW_R02/Prefabs/" + name + ".prefab");
        if (!asset) throw new InvalidOperationException("Missing prefab " + name);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, SceneManager.GetActiveScene());
        instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
        Undo.RegisterCreatedObjectUndo(instance, "Place " + name);
        return instance;
    }

    [MenuItem(Menu + "1 - Place City and Forest layers")]
    public static void PlaceLandscapes() => InUndoGroup("Place NEW city and forest", () =>
    {
        Place("City", Vector3.zero, 0);
        Place("Forest", Vector3.zero, 0);
    });

    [MenuItem(Menu + "2 - Place continuous finale after ocean")]
    public static void PlaceFinale() => InUndoGroup("Place NEW finale", () =>
    {
        Place("Finale", new Vector3(-8674.4978f, -98f, -787.0023f), -95.021377f);
    });

    // Look up the two original behaviours without adding compile-time dependencies on PG or XR.
    static MonoBehaviour Require(GameObject portal, string typeName)
    {
        var component = portal.GetComponents<MonoBehaviour>().FirstOrDefault(c => c && c.GetType().Name == typeName);
        if (!component) throw new InvalidOperationException("Missing " + typeName + " on " + portal.name);
        return component;
    }

    [MenuItem(Menu + "3 - Optional HollowRift from ocean to finale")]
    public static void AddPortal() => InUndoGroup("Place NEW ocean portal", () =>
    {
        string name = Prefix + "HollowRift_Ocean";
        if (Root(name)) throw new InvalidOperationException("Ocean portal already present.");
        var original = Root("HollowRift_VFX");
        var finale = Root(Prefix + "Finale");
        if (!original || !finale || !original.activeInHierarchy)
            throw new InvalidOperationException("Open RaceTest_NewTrack_2500 with the active city HollowRift_VFX and place the R02 finale first.");
        var arrival = finale.transform.Find("R02_Arrival_96m");
        if (!arrival || !finale.activeInHierarchy || Vector3.Distance(arrival.position, new Vector3(-8770.129f,-97.65f,-795.405f)) > .2f)
            throw new InvalidOperationException("Finale must be active at its original seam.");
        Require(original, "HollowRiftTeleportVR");
        Require(original, "PortalBoxTrigger");
        var gate = U.Instantiate(original);
        gate.name = name;
        Undo.RegisterCreatedObjectUndo(gate, "Duplicate city HollowRift");
        // trunk_out at station 1843.421 m, centered 3.09 m above the road like the city gate.
        gate.transform.SetPositionAndRotation(new Vector3(-8642.6521f, -94.8889f, -783.9705f),
            Quaternion.LookRotation(new Vector3(-1.9894f, 0, -.1998f)));
        var effect = Require(gate, "HollowRiftTeleportVR");
        var trigger = Require(gate, "PortalBoxTrigger");
        var portal = new SerializedObject(effect);
        portal.FindProperty("teleportDestination").objectReferenceValue = arrival;
        portal.FindProperty("targetSceneName").stringValue = "";
        portal.FindProperty("testHotkey").intValue = (int)KeyCode.None;
        portal.FindProperty("triggerDistance").floatValue = -1f;
        portal.ApplyModifiedProperties();
        var box = new SerializedObject(trigger);
        box.FindProperty("rift").objectReferenceValue = effect;
        box.FindProperty("halfWidth").floatValue = 13f;
        box.FindProperty("halfHeight").floatValue = 8f;
        box.FindProperty("halfDepth").floatValue = 3.5f;
        box.ApplyModifiedProperties();
        Debug.Log("NEW R02 | City gate untouched. Ocean copy uses the original zero-velocity teleport to the 96 m marker.", gate);
    });
}
