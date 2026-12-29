using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing.EditorTools
{
    /// <summary>
    /// 在 Ocean_Tunnel_Track 场景的珊瑚礁周围撒上海藻、海带、海绵、海葵、水母。
    /// 用法：菜单 VRRacing > Ocean > Scatter Ecosystem
    /// </summary>
    public class OceanEcosystemScatterer : EditorWindow
    {
        const string ScenePath = "Assets/Scenes/Ocean_Tunnel_Track.unity";
        const string BatchParentName = "Ocean_Batch_CoralsAndShip";

        // —— Prefab 路径 ——
        static readonly string[] SeaweedPrefabs = {
            "Assets/Davis3D/OceanEnvironmentPack/Prefabs/Prefab_SeaWeed_Single.prefab",
            "Assets/Davis3D/OceanEnvironmentPack/Prefabs/Prefab_SeaWeed_Multi.prefab",
        };
        static readonly string[] KelpPrefabs = {
            "Assets/Davis3D/OceanEnvironmentPack/Prefabs/Prefab_Kelp_A.prefab",
            "Assets/Davis3D/OceanEnvironmentPack/Prefabs/Prefab_Kelp_B.prefab",
        };
        static readonly string[] SpongePrefabs = {
            "Assets/Davis3D/OceanEnvironmentPack/Prefabs/SeaSponge/Prefab_SeaSponge_Group_Large_A.prefab",
            "Assets/Davis3D/OceanEnvironmentPack/Prefabs/SeaSponge/Prefab_SeaSponge_Group_Large_B.prefab",
            "Assets/Davis3D/OceanEnvironmentPack/Prefabs/SeaSponge/Prefab_SeaSponge_Group_Small.prefab",
        };
        static readonly string[] AnemonePrefabs = {
            "Assets/Davis3D/OceanEnvironmentPack/Prefabs/Prefab_Anemone.prefab",
        };
        static readonly string[] JellyfishPrefabs = {
            "Assets/Davis3D/OceanEnvironmentPack/Prefabs/Creatures/SM_Jellyfish.prefab",
        };
        static readonly string[] FishPrefabs = {
            "Assets/Davis3D/OceanEnvironmentPack/Prefabs/PS_Bluetang.prefab",
            "Assets/Davis3D/OceanEnvironmentPack/Prefabs/PS_Medaka.prefab",
        };

        // —— 散布参数 ——
        int seaweedCount  = 200;
        int kelpCount     = 80;
        int spongeCount   = 60;
        int anemoneCount  = 50;
        int jellyfishCount = 25;
        int fishCount     = 15;

        float scatterRadius = 12f;   // 围绕每个珊瑚锚点的散布半径（米）
        float yFloor = -48f;         // 海床基准深度
        float yCeiling = -20f;       // 水柱/水母最高高度

        Vector2 scaleSeaweed = new Vector2(0.6f, 1.8f);
        Vector2 scaleKelp    = new Vector2(0.7f, 1.6f);
        Vector2 scaleSponge  = new Vector2(0.5f, 1.4f);
        Vector2 scaleAnemone = new Vector2(0.7f, 1.5f);
        Vector2 scaleJelly   = new Vector2(0.8f, 1.4f);

        bool groupUnderBatch = true;

        [MenuItem("VRRacing/Ocean/Scatter Ecosystem")]
        static void Open()
        {
            var w = GetWindow<OceanEcosystemScatterer>("Ocean Ecosystem");
            w.minSize = new Vector2(320, 460);
            w.Show();
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("Prefab Counts", EditorStyles.boldLabel);
            seaweedCount  = EditorGUILayout.IntField("Seaweed  海藻", seaweedCount);
            kelpCount     = EditorGUILayout.IntField("Kelp     海带", kelpCount);
            spongeCount   = EditorGUILayout.IntField("Sponge   海绵", spongeCount);
            anemoneCount  = EditorGUILayout.IntField("Anemone  海葵", anemoneCount);
            jellyfishCount = EditorGUILayout.IntField("Jellyfish 水母", jellyfishCount);
            fishCount     = EditorGUILayout.IntField("Fish     鱼群", fishCount);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Placement", EditorStyles.boldLabel);
            scatterRadius = EditorGUILayout.FloatField("Scatter Radius (m)", scatterRadius);
            yFloor        = EditorGUILayout.FloatField("Y Floor (seabed)", yFloor);
            yCeiling      = EditorGUILayout.FloatField("Y Ceiling (water)", yCeiling);
            groupUnderBatch = EditorGUILayout.ToggleLeft("Group under Ocean_Batch_CoralsAndShip", groupUnderBatch);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Scale Ranges (min, max)", EditorStyles.boldLabel);
            scaleSeaweed = EditorGUILayout.Vector2Field("Seaweed", scaleSeaweed);
            scaleKelp    = EditorGUILayout.Vector2Field("Kelp", scaleKelp);
            scaleSponge  = EditorGUILayout.Vector2Field("Sponge", scaleSponge);
            scaleAnemone = EditorGUILayout.Vector2Field("Anemone", scaleAnemone);
            scaleJelly   = EditorGUILayout.Vector2Field("Jellyfish", scaleJelly);

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                $"Total will create ~{seaweedCount + kelpCount + spongeCount + anemoneCount + jellyfishCount + fishCount} instances.\n" +
                $"Existing children under '{BatchParentName}' matching these names will be removed first.",
                MessageType.Info);

            if (GUILayout.Button("Clear Existing + Scatter", GUILayout.Height(32)))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    DoClearAndScatter();
            }
            if (GUILayout.Button("Clear Only"))
                DoClearOnly();
        }

        // ————————————————————————————————————
        // 核心逻辑
        // ————————————————————————————————————
        void DoClearAndScatter()
        {
            var scene = OpenOceanScene();
            if (!scene.IsValid()) return;

            var batch = FindOrCreateBatchRoot(scene);

            // 先清理旧的散布
            ClearExistingEcosystem(batch);

            // 收集散布锚点（珊瑚的位置）
            var anchors = CollectCoralAnchors(scene);
            if (anchors.Count == 0)
            {
                Debug.LogWarning("[OceanEcosystem] No coral anchors found — scattering across entire seabed area instead.");
                anchors.Add(new Vector3(0, yFloor, 0));
            }

            int total = 0;
            total += Scatter("Seaweed",   SeaweedPrefabs,   seaweedCount,   anchors, batch, false, scaleSeaweed);
            total += Scatter("Kelp",      KelpPrefabs,      kelpCount,      anchors, batch, false, scaleKelp);
            total += Scatter("Sponge",    SpongePrefabs,    spongeCount,    anchors, batch, false, scaleSponge);
            total += Scatter("Anemone",   AnemonePrefabs,   anemoneCount,   anchors, batch, false, scaleAnemone);
            total += Scatter("Jellyfish", JellyfishPrefabs, jellyfishCount, anchors, batch, true,  scaleJelly);
            total += Scatter("Fish",      FishPrefabs,      fishCount,      anchors, batch, true,  new Vector2(0.8f, 1.4f));

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[OceanEcosystem] Placed {total} instances under '{batch.name}'.");
        }

        void DoClearOnly()
        {
            var scene = OpenOceanScene();
            if (!scene.IsValid()) return;
            var batch = FindOrCreateBatchRoot(scene);
            ClearExistingEcosystem(batch);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[OceanEcosystem] Cleared existing ecosystem.");
        }

        Scene OpenOceanScene()
        {
            var scene = EditorSceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid())
            {
                Debug.LogError($"[OceanEcosystem] Scene not found: {ScenePath}");
                return scene;
            }
            if (!scene.isLoaded)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                scene = EditorSceneManager.GetSceneByPath(ScenePath);
            }
            return scene;
        }

        GameObject FindOrCreateBatchRoot(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            foreach (var r in roots)
                if (r.name == BatchParentName) return r;

            var go = new GameObject(BatchParentName);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go;
        }

        // 收集场景里现有珊瑚的位置作为散布锚点
        List<Vector3> CollectCoralAnchors(Scene scene)
        {
            var anchors = new List<Vector3>();
            var batch = FindObjectOfTypeInScene<GameObject>(scene, BatchParentName);
            if (batch == null) return anchors;

            // 找 Coral_ 开头的子节点 MeshRenderer bounds 中心
            var renderers = batch.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in renderers)
            {
                if (r.name.StartsWith("Coral", System.StringComparison.OrdinalIgnoreCase) ||
                    r.transform.name.StartsWith("Coral", System.StringComparison.OrdinalIgnoreCase))
                {
                    // 用 bounds 中心作为锚点，加一点 Y 偏移让植物站在底部
                    var b = r.bounds;
                    var p = b.center;
                    p.y = b.min.y; // 贴到底部
                    anchors.Add(p);
                }
            }
            return anchors;
        }

        static T FindObjectOfTypeInScene<T>(Scene scene, string name) where T : UnityEngine.Object
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name && root is T t) return t;
                var found = root.GetComponentsInChildren<T>(true);
                foreach (var f in found)
                {
                    if (f is GameObject go && go.name == name) return f;
                    if (f is Component c && c.gameObject.name == name) return f;
                }
            }
            return null;
        }

        void ClearExistingEcosystem(GameObject batch)
        {
            var toRemove = new List<GameObject>();
            foreach (Transform child in batch.transform)
            {
                if (child.name.StartsWith("Eco_"))
                    toRemove.Add(child.gameObject);
            }
            foreach (var g in toRemove)
                DestroyImmediate(g);
        }

        int Scatter(string category, string[] prefabs, int count, List<Vector3> anchors, GameObject parent, bool floatInWater, Vector2 scaleRange)
        {
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                var prefabPath = prefabs[Random.Range(0, prefabs.Length)];
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null) { Debug.LogWarning($"[OceanEcosystem] Prefab not found: {prefabPath}"); continue; }

                // 从锚点列表随机挑一个，在附近随机偏移
                var anchor = anchors[Random.Range(0, anchors.Count)];
                var offset = Random.insideUnitSphere * scatterRadius;
                offset.y = 0;
                var pos = anchor + offset;

                // Y：贴地植物站在锚点海底，浮游生物用水柱
                if (floatInWater)
                    pos.y = Random.Range(yFloor, Mathf.Max(yCeiling, anchor.y + 10f));
                else
                    pos.y = anchor.y + Random.Range(-0.5f, 0.5f);

                var rot = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                var uniformS = Random.Range(scaleRange.x, scaleRange.y);

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.name = $"Eco_{category}_{i:000}";
                instance.transform.position = pos;
                instance.transform.rotation = rot;
                instance.transform.localScale = Vector3.one * uniformS;
                if (groupUnderBatch)
                    instance.transform.SetParent(parent.transform, true);

                placed++;
            }
            return placed;
        }
    }
}
