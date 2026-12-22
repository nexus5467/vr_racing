// Editor-only placement helpers. Import does not edit the project scenes.
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class NEW_R06_Setup
{
    const string Menu = "Tools/VR Racing/NEW R06/";
    const string Prefix = "NEW_R06_";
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
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NEW_R06/Prefabs/" + id + ".prefab");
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


    [MenuItem(Menu + "1 - Install Stone Forest (hide old forest layers)")]
    public static void Landscapes() => Step("NEW R06 - Forest", () =>
    {
        Place("Forest");
        DisablePrevious(FindRoot("NEW_R02_Forest"));
        DisablePrevious(FindRoot("NEW_R05_Forest"));
    });

    [MenuItem(Menu + "2 - Attach to selected 812 (hide older wheel add-ons)")]
    public static void Attach() => Step("NEW R06 - 812 interior", () =>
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
        var priorCabin = body.Find("NEW_R05_812_Fixed");
        if (priorCabin) DisablePrevious(priorCabin.gameObject);
        Place("812_Rotating", wheel);
        foreach (var n in new[] { "NEW_R02_F812_AddOn", "NEW_R03_F812_AddOn", "NEW_R04_F812_AddOn", "NEW_R05_812_Rotating" })
        {
            var old = wheel.Find(n);
            if (old) DisablePrevious(old.gameObject);
        }
    });

    [MenuItem(Menu + "3 - Upgrade R04 sky districts or place a new finale")]
    public static void Sky() => Step("NEW R06 - Sky city", () =>
    {
        if (FindRoot("NEW_R06_Finale")) throw new InvalidOperationException("The R06 finale is already installed.");
        foreach (var key in new[] { "NEW_R02_Finale", "NEW_R03_Finale" })
        {
            var older = FindRoot(key);
            if (older && older.activeSelf) throw new InvalidOperationException("Disable " + key + " before installing.");
        }
        var prev = FindRoot("NEW_R04_Finale");
        if (prev && prev.activeSelf)
        {
            // Existing R04 routes, player arrival marker and portal references stay alive.
            Transform p = prev.transform;
            string[] names = {
                "District_02_Terrace", "District_05_Terrace", "District_06_Orchard",
                "District_07_Terrace", "District_08_Windport", "District_10_TideMemorial"
            };
            if (names.Any(n => !p.Find(n)))
                throw new InvalidOperationException("R04 district names have changed. Restore the default names before upgrading.");
            Place("SkyDistricts", p);
            foreach (string n in names) DisablePrevious(p.Find(n).gameObject);
            return;
        }
        Place("Finale");
        Transform t = FindRoot("NEW_R06_Finale").transform;
        t.SetPositionAndRotation(new Vector3(-8674.4978f, -98f, -787.0023f), Quaternion.Euler(0,-95.021377f,0));
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
    });

    // Look up the two original behaviours without adding compile-time dependencies on PG or XR.
    static MonoBehaviour Require(GameObject portal, string typeName)
    {
        var component = portal.GetComponents<MonoBehaviour>().FirstOrDefault(c => c && c.GetType().Name == typeName);
        if (!component) throw new InvalidOperationException("Missing " + typeName + " on " + portal.name);
        return component;
    }

    [MenuItem(Menu + "4 - Optional fresh finale only - reuse original HollowRift with road speed")]
    public static void AddPortal() => Step("Place NEW ocean portal", () =>
    {
        string name = Prefix + "HollowRift_Ocean";
        if (FindRoot(name)) throw new InvalidOperationException("Ocean portal already present.");
        var previous4 = FindRoot("NEW_R04_HollowRift_Ocean");
        if (previous4 && previous4.activeSelf) throw new InvalidOperationException("Keep the existing R04 portal when upgrading.");
        var previous3 = FindRoot("NEW_R03_HollowRift_Ocean");
        if (previous3 && previous3.activeSelf) throw new InvalidOperationException("Disable the R03 ocean gate first.");
        var previous = FindRoot("NEW_R02_HollowRift_Ocean");
        if (previous && previous.activeSelf) throw new InvalidOperationException("Disable the R02 ocean gate first.");
        var original = FindRoot("HollowRift_VFX");
        var finale = FindRoot(Prefix + "Finale");
        if (!original || !finale || !original.activeInHierarchy)
            throw new InvalidOperationException("Open RaceTest_NewTrack_2500 with the active city HollowRift_VFX and place the standalone R06 finale first. For an upgraded R04, keep using the R04 portal menu.");
        var arrival = finale.transform.Find("R06_Arrival_96m");
        if (!arrival || !finale.activeInHierarchy || Vector3.Distance(arrival.position, new Vector3(-8770.129f,-97.65f,-795.405f)) > .2f)
            throw new InvalidOperationException("Finale must be active at its original seam.");
        Require(original, "HollowRiftTeleportVR");
        Require(original, "PortalBoxTrigger");
        var gate = UnityEngine.Object.Instantiate(original);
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
        Debug.Log("NEW R06 | City gate untouched. Ocean copy keeps road speed and aligns to the 96 m marker.", gate);
    });
}
