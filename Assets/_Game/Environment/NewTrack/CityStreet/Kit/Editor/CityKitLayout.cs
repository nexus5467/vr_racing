// 六分街工具：备份 / 删除 / 一键复原 原城市，以及用 Kit 摆回原始布局。
//
// 安全设计：
//  · 原城市（CityGroups）的 24 个网格与 1151 个材质都是磁盘资产，因此可完整存成 Prefab 备份。
//    => 即使把 CityGroups 从场景里删掉，也能一键原样重建（同一批资产 + 同一批变换，不是近似）。
//  · 每次删除前都会自动刷新一次备份，避免"备份比现状旧"。
//  · 复原时优先用 Prefab 备份；备份丢了就退化为用 Kit 的 4047 件摆回原始布局。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CityKitLayout
{
    const string KIT = "Assets/_Game/Environment/NewTrack/CityStreet/Kit";
    const string LAYOUT = KIT + "/kit_layout.csv";
    const string BACKUP_DIR = KIT + "/Backup";
    const string BACKUP = BACKUP_DIR + "/CityGroups_Original.prefab";
    // 根节点变换单独存一份：SaveAsPrefabAsset 会把 prefab 根的位移归零，
    // 不额外记录的话复原出来会整体挪到原点（实测差 1312.8 / 20.5 / 11.3）。
    const string BACKUP_TR = BACKUP_DIR + "/CityGroups_Original.root.txt";
    const string CITY_ROOT = "CityGroups";
    const string KIT_ROOT = "CityKit_Layout";

    // kit_layout.csv 是 GLB 本地坐标（城市打包在原点附近）。
    // 摆回主场景加这份偏移即落在现有 CityGroups 的位置（实测包围盒误差 2cm）。
    static readonly Vector3 OFFSET = new Vector3(1377.30f, 31.23f, 19.59f);

    static readonly CultureInfo CI = CultureInfo.InvariantCulture;

    // ---------------- ① 备份 ----------------
    [MenuItem("Tools/六分街/① 备份原城市（生成 Prefab）", false, 1)]
    static void Backup()
    {
        var groups = GameObject.Find(CITY_ROOT);
        if (groups == null) { EditorUtility.DisplayDialog("六分街", "场景里找不到 " + CITY_ROOT, "好"); return; }
        var path = DoBackup(groups);
        EditorUtility.DisplayDialog("六分街",
            "已备份到：\n" + path + "\n\n子对象 " + groups.transform.childCount + " 个。",
            "好");
    }

    static string DoBackup(GameObject groups)
    {
        Directory.CreateDirectory(BACKUP_DIR);
        var path = BACKUP;
        PrefabUtility.SaveAsPrefabAsset(groups, path);   // 不连接场景对象，仅落盘
        // 根变换单独落盘（prefab 会丢位移）
        var p = groups.transform.position;
        var q = groups.transform.rotation;
        var s = groups.transform.localScale;
        File.WriteAllText(BACKUP_TR, string.Join(",",
            p.x.ToString("R", CI), p.y.ToString("R", CI), p.z.ToString("R", CI),
            q.x.ToString("R", CI), q.y.ToString("R", CI), q.z.ToString("R", CI), q.w.ToString("R", CI),
            s.x.ToString("R", CI), s.y.ToString("R", CI), s.z.ToString("R", CI)));
        // 注意：这里不要调 AssetDatabase.SaveAssets()。本引擎下它会把"脏场景"一并写盘，
        // 会在用户没打算保存时改变场景文件。SaveAsPrefabAsset 已经把 prefab 落盘了。
        Debug.Log($"[六分街] 已备份 {CITY_ROOT} -> {path}  根位置 {p}");
        return path;
    }

    /// 把备份里的根变换套回重建出来的对象
    static void ApplyBackupTransform(GameObject go)
    {
        if (!File.Exists(BACKUP_TR)) return;
        var a = File.ReadAllText(BACKUP_TR).Split(',');
        if (a.Length < 10) return;
        go.transform.position = new Vector3(F(a[0]), F(a[1]), F(a[2]));
        go.transform.rotation = new Quaternion(F(a[3]), F(a[4]), F(a[5]), F(a[6]));
        go.transform.localScale = new Vector3(F(a[7]), F(a[8]), F(a[9]));
    }

    // ---------------- ② 删除（可复原）----------------
    [MenuItem("Tools/六分街/② 删除原城市（可一键复原）", false, 2)]
    static void DeleteOriginal()
    {
        var groups = GameObject.Find(CITY_ROOT);
        if (groups == null) { EditorUtility.DisplayDialog("六分街", "场景里没有 " + CITY_ROOT, "好"); return; }
        if (!EditorUtility.DisplayDialog("六分街",
            "将从场景删除 " + CITY_ROOT + "（24 个渲染体）。\n\n会先自动备份成 Prefab，随时可用「③ 一键复原」找回。",
            "备份并删除", "取消")) return;

        DoBackup(groups);
        var scene = groups.scene;
        Undo.DestroyObjectImmediate(groups);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[六分街] 已删除 " + CITY_ROOT + "，备份在 " + BACKUP);
    }

    // ---------------- ③ 一键复原 ----------------
    [MenuItem("Tools/六分街/③ 一键复原原城市", false, 3)]
    static void RestoreOriginal()
    {
        var existing = GameObject.Find(CITY_ROOT);

        // 情况 A：原城市还在，只是被隐藏 -> 直接启用（最无损）
        if (existing != null)
        {
            if (!existing.activeSelf)
            {
                existing.SetActive(true);
                EditorSceneManager.MarkSceneDirty(existing.scene);
                Debug.Log("[六分街] " + CITY_ROOT + " 已重新启用");
                EditorUtility.DisplayDialog("六分街", "原城市只是被隐藏，已重新启用。", "好");
            }
            else
            {
                EditorUtility.DisplayDialog("六分街", "原城市就在场景里且已启用，无需复原。", "好");
            }
            return;
        }

        // 情况 B：从 Prefab 备份重建
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BACKUP);
        if (prefab != null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = CITY_ROOT;
            ApplyBackupTransform(go);
            Undo.RegisterCreatedObjectUndo(go, "Restore CityGroups");
            EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log("[六分街] 已从备份重建 " + CITY_ROOT + "  位置 " + go.transform.position);
            EditorUtility.DisplayDialog("六分街",
                "已从 Prefab 备份重建原城市（" + go.transform.childCount + " 个子对象）。\n位置 " + go.transform.position
                + (File.Exists(BACKUP_TR) ? "" : "\n\n注意：缺少根变换文件，位置可能不对，请手动核对。"), "好");
            return;
        }

        // 情况 C：备份也没了 -> 用 Kit 摆回原始布局（同一份布局数据）
        if (EditorUtility.DisplayDialog("六分街",
            "找不到原城市，也没有 Prefab 备份。\n\n改用 Kit 的 4047 件按 kit_layout.csv 摆回原始布局？",
            "用 Kit 摆回", "取消"))
            Restore();
    }

    // ---------------- 想先藏起来、不想删 ----------------
    [MenuItem("Tools/六分街/显示·隐藏原城市（切换）", false, 4)]
    static void ToggleHide()
    {
        var groups = GameObject.Find(CITY_ROOT);
        if (groups == null) { EditorUtility.DisplayDialog("六分街", "场景里没有 " + CITY_ROOT, "好"); return; }
        groups.SetActive(!groups.activeSelf);
        EditorSceneManager.MarkSceneDirty(groups.scene);
        Debug.Log("[六分街] " + CITY_ROOT + " active=" + groups.activeSelf);
    }

    // ---------------- 状态 ----------------
    [MenuItem("Tools/六分街/查看状态", false, 20)]
    static void Status()
    {
        var groups = GameObject.Find(CITY_ROOT);
        var kit = GameObject.Find(KIT_ROOT);
        long tris = 0;
        if (groups != null)
            foreach (var mf in groups.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;

        bool hasBackup = AssetDatabase.LoadAssetAtPath<GameObject>(BACKUP) != null;
        EditorUtility.DisplayDialog("六分街 状态",
            CITY_ROOT + "：" + (groups == null ? "不在场景" : (groups.activeSelf ? "在场景 · 已启用" : "在场景 · 已隐藏")) + "\n" +
            "　子对象 " + (groups == null ? 0 : groups.transform.childCount) + "，" + tris.ToString("N0") + " 三角\n\n" +
            KIT_ROOT + "：" + (kit == null ? "不在场景" : "在场景 · " + kit.transform.childCount + " 件") + "\n\n" +
            "Prefab 备份：" + (hasBackup ? "有  " + BACKUP : "无"),
            "好");
    }

    // ---------------- Kit 摆回原始布局（保留原菜单路径，供脚本调用）----------------
    [MenuItem("Tools/City Kit/还原原始布局（4047 件）", false, 1)]
    static void Restore()
    {
        if (!File.Exists(LAYOUT))
        {
            EditorUtility.DisplayDialog("City Kit", "找不到 " + LAYOUT, "好");
            return;
        }
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path))
        {
            if (!EditorUtility.DisplayDialog("City Kit", "当前场景未保存，继续会把对象加进这个临时场景。", "继续", "取消"))
                return;
        }
        var old = GameObject.Find(KIT_ROOT);
        if (old != null)
        {
            if (!EditorUtility.DisplayDialog("City Kit", "场景里已有 " + KIT_ROOT + "，先删掉再还原？", "删掉并还原", "取消"))
                return;
            UnityEngine.Object.DestroyImmediate(old);
        }

        string[] lines = File.ReadAllLines(LAYOUT);
        var cache = new Dictionary<string, GameObject>();
        var root = new GameObject(KIT_ROOT);
        Undo.RegisterCreatedObjectUndo(root, "City Kit Layout");

        int bad = 0, n = 0;
        try
        {
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var a = lines[i].Split(',');
                if (a.Length < 12) { bad++; continue; }
                string path = KIT + "/Prefabs/" + a[0] + "/" + a[1] + ".prefab";
                if (!cache.TryGetValue(path, out var prefab))
                {
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    cache[path] = prefab;
                }
                if (prefab == null) { bad++; continue; }
                if ((n & 255) == 0)
                    EditorUtility.DisplayProgressBar("City Kit", "摆放中 " + n + " / " + (lines.Length - 1), n / (float)(lines.Length - 1));
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                go.transform.position = new Vector3(F(a[2]), F(a[3]), F(a[4])) + OFFSET;
                go.transform.rotation = new Quaternion(F(a[5]), F(a[6]), F(a[7]), F(a[8]));
                go.transform.localScale = new Vector3(F(a[9]), F(a[10]), F(a[11]));
                go.name = a[1];
                n++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        Debug.Log($"[CityKit] 还原 {n} 个实例，跳过 {bad} 个。根节点：{KIT_ROOT}");
        EditorSceneManager.MarkSceneDirty(scene);
    }

    [MenuItem("Tools/City Kit/删除还原出来的根节点", false, 2)]
    static void Clear()
    {
        var old = GameObject.Find(KIT_ROOT);
        if (old == null) { Debug.Log("[CityKit] 场景里没有 " + KIT_ROOT); return; }
        Undo.DestroyObjectImmediate(old);
        Debug.Log("[CityKit] 已删除 " + KIT_ROOT);
    }

    static float F(string s) => float.Parse(s, CI);
}
