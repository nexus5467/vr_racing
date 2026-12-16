using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VRRacing.EditorTools
{
    public static class FerrariInteriorSurgery
    {
        const string PartsDir = "Assets/_Import/Ferrari812/Parts";
        const string OutDir = "Assets/_Game/Vehicles/Ferrari812/Extracted";
        const string FerrariPrefabPath = "Assets/_Import/Ferrari812/Ferrari812_Race.prefab";

        [MenuItem("VR Racing/Deprecated (Do Not Run)/Ferrari Extract Wheel+Dash")]
        public static void Extract()
        {
            if (EditorUtility.DisplayDialog("已废弃工具警告",
                "FERRARI_HANDOFF.md 已标注该脚本的切件逻辑有误且已被新版替换。是否取消执行？",
                "取消（推荐）", "仍要执行"))
                return;
            var interior = AssetDatabase.LoadAssetAtPath<Mesh>($"{PartsDir}/interior_car.asset");
            if (interior == null) { Debug.LogError("[Ferrari] interior_car.asset not found"); return; }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var parts = FindLooseParts(interior);
            sw.Stop();
            Debug.Log($"[Ferrari] Union-Find: {parts.Count} parts in {sw.ElapsedMilliseconds}ms");

            var wheelTris = new HashSet<int>();
            var dashTris = new HashSet<int>();
            var seatTris = new HashSet<int>();

            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                if (part.Count < 3) continue;
                var cbs = ComputeBounds(interior, part);
                Vector3 center = cbs.Item1;
                Vector3 size = cbs.Item2;

                bool isWheelZone = center.x > -0.55f && center.x < 0.00f &&
                                   center.y > 0.65f && center.y < 0.95f &&
                                   center.z > -0.25f && center.z < 0.20f &&
                                   size.x < 0.60f && size.y < 0.60f;

                bool isDashZone = center.y > 0.88f && center.y < 1.18f &&
                                  center.z > -0.30f && center.z < 0.40f &&
                                  Mathf.Abs(center.x) < 0.90f && size.y < 0.35f;

                bool isSeatZone = center.y > 0.30f && center.y < 0.68f &&
                                  Mathf.Abs(center.x) < 0.65f &&
                                  center.z > -0.30f && center.z < 0.30f;

                if (isWheelZone && !isDashZone) foreach (int t in part) wheelTris.Add(t);
                if (isDashZone && !isWheelZone) foreach (int t in part) dashTris.Add(t);
                if (isSeatZone && !isWheelZone && !isDashZone) foreach (int t in part) seatTris.Add(t);
            }

            Debug.Log($"[Ferrari] Steering Wheel: {wheelTris.Count} tris | Dashboard: {dashTris.Count} tris | Seats: {seatTris.Count} tris");

            if (!Directory.Exists(OutDir)) Directory.CreateDirectory(OutDir);
            SaveZone(interior, wheelTris.ToList(), $"{OutDir}/Ferrari_SteeringWheel.asset");
            SaveZone(interior, dashTris.ToList(), $"{OutDir}/Ferrari_Dashboard.asset");
            SaveZone(interior, seatTris.ToList(), $"{OutDir}/Ferrari_Seats.asset");
            AssetDatabase.Refresh();
        }

        [MenuItem("VR Racing/Deprecated (Do Not Run)/Ferrari Apply SteeringWheel To Prefab")]
        public static void ApplySteeringWheel()
        {
            if (EditorUtility.DisplayDialog("已废弃工具警告",
                "FERRARI_HANDOFF.md 已标注不要执行该菜单，否则会覆盖已修好的法拉利方向盘与坐姿。是否取消执行？",
                "取消（推荐）", "仍要执行"))
                return;
            var wheelMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{OutDir}/Ferrari_SteeringWheel.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FerrariPrefabPath);
            if (wheelMesh == null) { Debug.LogError("[Ferrari] Extract first!"); return; }
            if (prefab == null) { Debug.LogError("[Ferrari] Prefab not found"); return; }

            var root = PrefabUtility.LoadPrefabContents(FerrariPrefabPath);

            // 1. Find and DELETE G34_SteerWheel
            var oldSteer = FindInHierarchy(root, "G34_SteerWheel");
            if (oldSteer != null)
            {
                Debug.Log($"[Ferrari] Found G34_SteerWheel at: {GetPath(root, oldSteer.transform)}");
                Object.DestroyImmediate(oldSteer);
                Debug.Log("[Ferrari] Deleted old G34_SteerWheel");
            }

            // 2. Find CarController
            var carController = root.GetComponentInChildren<MonoBehaviour>(true);
            MonoBehaviour uvcpController = null;
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb.GetType().Name.Contains("CarController") || mb.GetType().Name.Contains("VehicleController"))
                {
                    uvcpController = mb;
                    Debug.Log($"[Ferrari] Found controller: {mb.GetType().FullName}");
                    break;
                }
            }

            // 3. Create NEW steering wheel object
            var wheelGO = new GameObject("Ferrari_SteerWheel");

            // Position: near old wheel position (S34 had it at ~0.4, 0.85, 0.39)
            // Ferrari wheel should be lower and left (driver side)
            wheelGO.transform.SetParent(root.transform, false);
            wheelGO.transform.localPosition = new Vector3(-0.35f, 0.78f, 0.05f);
            wheelGO.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f); // tilt like real wheel
            wheelGO.transform.localScale = Vector3.one;

            var mf = wheelGO.AddComponent<MeshFilter>();
            mf.sharedMesh = wheelMesh;
            var mr = wheelGO.AddComponent<MeshRenderer>();

            // Copy interior material
            var interiorMr = root.GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(m => m.gameObject.name.Contains("interior"));
            if (interiorMr != null) mr.sharedMaterials = interiorMr.sharedMaterials;
            else Debug.LogWarning("[Ferrari] No interior material found on Ferrari wheel");

            // 4. Also find FirstPerson_CameraPos and set correct position
            var cameraPos = FindInHierarchy(root, "FirstPerson_CameraPos");
            if (cameraPos != null)
            {
                Debug.Log($"[Ferrari] FirstPerson_CameraPos before: {cameraPos.transform.localPosition}");
                cameraPos.transform.localPosition = new Vector3(-0.30f, 1.10f, -0.10f);
                Debug.Log($"[Ferrari] FirstPerson_CameraPos AFTER: {cameraPos.transform.localPosition}");
            }

            // 5. Try to set controller's SteerWheel field
            if (uvcpController != null)
            {
                var flags = System.Reflection.BindingFlags.Public |
                            System.Reflection.BindingFlags.Instance |
                            System.Reflection.BindingFlags.NonPublic;
                var field = uvcpController.GetType().GetField("SteerWheel", flags);
                if (field != null)
                {
                    field.SetValue(uvcpController, wheelGO.transform);
                    Debug.Log($"[Ferrari] Controller.SteerWheel = wheelGO");
                }
                else Debug.LogWarning("[Ferrari] Controller has no SteerWheel field — set manually in Inspector");
            }

            PrefabUtility.SaveAsPrefabAsset(root, FerrariPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log("[Ferrari] Prefab saved! Open scene to check.");
        }

        [MenuItem("VR Racing/Deprecated (Do Not Run)/Ferrari Delete S34 Colliders")]
        public static void DeleteS34Colliders()
        {
            if (EditorUtility.DisplayDialog("已废弃工具警告",
                "FERRARI_HANDOFF.md 已标注碰撞体改造已完成。是否取消执行？",
                "取消（推荐）", "仍要执行"))
                return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FerrariPrefabPath);
            if (prefab == null) { Debug.LogError("Prefab not found"); return; }

            var root = PrefabUtility.LoadPrefabContents(FerrariPrefabPath);
            int deleted = 0;
            var all = root.GetComponentsInChildren<Collider>(true);
            foreach (var col in all)
            {
                var go = col.gameObject;
                if (go.name.Contains("G34") || go.name.Contains("S34"))
                {
                    Debug.Log($"[Ferrari] Delete collider: {GetPath(root, go.transform)}");
                    Object.DestroyImmediate(go);
                    deleted++;
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, FerrariPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log($"[Ferrari] Deleted {deleted} S34 collider objects");
        }

        [MenuItem("VR Racing/Deprecated (Do Not Run)/Ferrari Measure Seat")]
        public static void MeasureSeat()
        {
            var interior = AssetDatabase.LoadAssetAtPath<Mesh>($"{PartsDir}/interior_car.asset");
            var body = AssetDatabase.LoadAssetAtPath<Mesh>($"{PartsDir}/body_car.asset");
            if (interior == null || body == null) { Debug.LogError("[Ferrari] Missing meshes"); return; }

            var v = interior.vertices;
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (var vert in v)
            {
                if (vert.y > 0.55f && vert.y < 0.80f && Mathf.Abs(vert.x) < 0.6f &&
                    vert.z > -0.3f && vert.z < 0.2f)
                {
                    sum += vert;
                    count++;
                }
            }
            if (count > 0)
            {
                Vector3 seat = sum / count;
                Debug.Log($"\n=== DRIVING SEAT ===");
                Debug.Log($"Ferrari eye level: ({seat.x:F3}, {seat.y + 0.45f:F3}, {seat.z:F3})");
                Debug.Log($"S34 (WRONG):        (0.408, 1.082, -0.184)");
            }
            var b = body.bounds;
            Debug.Log($"\n=== BODY ===");
            Debug.Log($"Size: L={b.size.z:F2} W={b.size.x:F2} H={b.size.y:F2} Center={b.center:F3}");
        }

        // ── Helpers ────────────────────────────────────────────────

        static GameObject FindInHierarchy(GameObject root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
            return null;
        }

        static string GetPath(GameObject root, Transform target)
        {
            var path = new List<string>();
            while (target != null && target.gameObject != root)
            {
                path.Add(target.name);
                target = target.parent;
            }
            path.Reverse();
            return string.Join("/", path);
        }

        static List<List<int>> FindLooseParts(Mesh mesh)
        {
            int[] tri = mesh.triangles;
            int n = tri.Length / 3;
            var edgeTris = new Dictionary<long, List<int>>(n * 3);
            long Key(int a, int b) { int lo = a < b ? a : b, hi = a < b ? b : a; return ((long)lo << 32) | (uint)hi; }
            for (int t = 0; t < n; t++)
            {
                int v0 = tri[t * 3], v1 = tri[t * 3 + 1], v2 = tri[t * 3 + 2];
                long e1 = Key(v0, v1), e2 = Key(v1, v2), e3 = Key(v2, v0);
                if (!edgeTris.ContainsKey(e1)) edgeTris[e1] = new List<int>();
                if (!edgeTris.ContainsKey(e2)) edgeTris[e2] = new List<int>();
                if (!edgeTris.ContainsKey(e3)) edgeTris[e3] = new List<int>();
                edgeTris[e1].Add(t); edgeTris[e2].Add(t); edgeTris[e3].Add(t);
            }
            int[] parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            void Union(int a, int b) { int ra = Find(a), rb = Find(b); if (ra != rb) parent[ra] = rb; }
            foreach (var kv in edgeTris)
                for (int i = 1; i < kv.Value.Count; i++) Union(kv.Value[0], kv.Value[i]);
            var comps = new Dictionary<int, List<int>>();
            for (int t = 0; t < n; t++)
            {
                int r = Find(t);
                if (!comps.ContainsKey(r)) comps[r] = new List<int>();
                comps[r].Add(t);
            }
            return comps.Values.OrderByDescending(l => l.Count).ToList();
        }

        static System.Tuple<Vector3, Vector3> ComputeBounds(Mesh mesh, List<int> tris)
        {
            var verts = mesh.vertices;
            var indices = mesh.triangles;
            Vector3 min = verts[indices[tris[0] * 3]];
            Vector3 max = min;
            Vector3 sum = Vector3.zero;
            int vcount = 0;
            foreach (int t in tris)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 v = verts[indices[t * 3 + k]];
                    if (v.x < min.x) min.x = v.x;
                    if (v.y < min.y) min.y = v.y;
                    if (v.z < min.z) min.z = v.z;
                    if (v.x > max.x) max.x = v.x;
                    if (v.y > max.y) max.y = v.y;
                    if (v.z > max.z) max.z = v.z;
                    sum.x += v.x; sum.y += v.y; sum.z += v.z; vcount++;
                }
            return System.Tuple.Create(new Vector3(sum.x / vcount, sum.y / vcount, sum.z / vcount), max - min);
        }

        static void SaveZone(Mesh source, List<int> trisToKeep, string path)
        {
            if (trisToKeep.Count < 5) { Debug.LogWarning($"  Skip {Path.GetFileName(path)} — too few tris"); return; }
            var allTris = source.triangles;
            var allVerts = source.vertices;
            var allNorms = source.normals;
            var allUVs = source.uv;
            var used = new HashSet<int>();
            var newTris = new List<int>(trisToKeep.Count * 3);
            foreach (int t in trisToKeep)
            {
                newTris.Add(allTris[t * 3]); newTris.Add(allTris[t * 3 + 1]); newTris.Add(allTris[t * 3 + 2]);
                used.Add(allTris[t * 3]); used.Add(allTris[t * 3 + 1]); used.Add(allTris[t * 3 + 2]);
            }
            var remap = new Dictionary<int, int>();
            int idx = 0;
            foreach (int v in used.OrderBy(v => v)) remap[v] = idx++;
            var nv = new Vector3[idx];
            var nn = allNorms.Length > 0 ? new Vector3[idx] : null;
            var nu = allUVs.Length > 0 ? new Vector2[idx] : null;
            foreach (var kv in remap)
            {
                nv[kv.Value] = allVerts[kv.Key];
                if (nn != null) nn[kv.Value] = allNorms[kv.Key];
                if (nu != null) nu[kv.Value] = allUVs[kv.Key];
            }
            for (int i = 0; i < newTris.Count; i++) newTris[i] = remap[newTris[i]];
            var mesh = new Mesh
            {
                name = Path.GetFileNameWithoutExtension(path),
                vertices = nv,
                triangles = newTris.ToArray(),
                normals = nn,
                uv = nu
            };
            mesh.RecalculateBounds();
            if (nn == null || nn.Length == 0) mesh.RecalculateNormals();
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); existing.name = mesh.name; EditorUtility.SetDirty(existing); }
            else AssetDatabase.CreateAsset(mesh, path);
            var b = mesh.bounds;
            Debug.Log($"  Saved {Path.GetFileName(path)}: {mesh.vertexCount}v/{trisToKeep.Count}t c=({b.center.x:F2},{b.center.y:F2},{b.center.z:F2}) s=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2})");
        }
    }
}
