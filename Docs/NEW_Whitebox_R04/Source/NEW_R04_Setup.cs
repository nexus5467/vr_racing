// Optional editor-only placement for the original vr_racing scene. No changes on import.
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using U = UnityEngine.Object;

public static class NEW_R04_Setup
{
    const string Prefix = "NEW_R04_";
    const string Menu = "Tools/VR Racing/NEW R04/";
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
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NEW_R04/Prefabs/" + name + ".prefab");
        if (!asset) throw new InvalidOperationException("Missing prefab " + name);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, SceneManager.GetActiveScene());
        instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
        Undo.RegisterCreatedObjectUndo(instance, "Place " + name);
        return instance;
    }

    [MenuItem(Menu + "1 - Place finale after ocean")]
    public static void PlaceFinale() => InUndoGroup("Place NEW finale", () =>
    {
        var old3 = Root("NEW_R03_Finale");
        if (old3 && old3.activeSelf) throw new InvalidOperationException("Disable the R03 finale first.");
        var old = Root("NEW_R02_Finale");
        if (old && old.activeSelf) throw new InvalidOperationException("Disable the earlier R02 finale before placing R04.");
        Place("Finale", new Vector3(-8674.4978f, -98f, -787.0023f), -95.021377f);
    });

    // Look up the two original behaviours without adding compile-time dependencies on PG or XR.
    static MonoBehaviour Require(GameObject portal, string typeName)
    {
        var component = portal.GetComponents<MonoBehaviour>().FirstOrDefault(c => c && c.GetType().Name == typeName);
        if (!component) throw new InvalidOperationException("Missing " + typeName + " on " + portal.name);
        return component;
    }

    [MenuItem(Menu + "2 - Reuse original HollowRift with road speed")]
    public static void AddPortal() => InUndoGroup("Place NEW ocean portal", () =>
    {
        string name = Prefix + "HollowRift_Ocean";
        if (Root(name)) throw new InvalidOperationException("Ocean portal already present.");
        var previous3 = Root("NEW_R03_HollowRift_Ocean");
        if (previous3 && previous3.activeSelf) throw new InvalidOperationException("Disable the R03 ocean gate first.");
        var previous = Root("NEW_R02_HollowRift_Ocean");
        if (previous && previous.activeSelf) throw new InvalidOperationException("Disable the R02 ocean gate first.");
        var original = Root("HollowRift_VFX");
        var finale = Root(Prefix + "Finale");
        if (!original || !finale || !original.activeInHierarchy)
            throw new InvalidOperationException("Open RaceTest_NewTrack_2500 with the active city HollowRift_VFX and place the R04 finale first.");
        var arrival = finale.transform.Find("R04_Arrival_96m");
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
        var speed = portal.FindProperty("preserveRoadSpeed");
        if (speed == null)
            throw new InvalidOperationException("Install the R03 or R04 HollowRift script changes from the Git branch first.");
        speed.boolValue = true;
        portal.FindProperty("transitionDuration").floatValue = .35f;
        portal.FindProperty("blackHoldDuration").floatValue = .10f;
        portal.FindProperty("fadeOutDuration").floatValue = .33f;
        portal.ApplyModifiedProperties();
        var box = new SerializedObject(trigger);
        box.FindProperty("rift").objectReferenceValue = effect;
        box.FindProperty("halfWidth").floatValue = 13f;
        box.FindProperty("halfHeight").floatValue = 8f;
        box.FindProperty("halfDepth").floatValue = 3.5f;
        box.ApplyModifiedProperties();
        Debug.Log("NEW R04 | City gate untouched. Ocean copy keeps road speed and aligns to the 96 m marker.", gate);
    });
}
