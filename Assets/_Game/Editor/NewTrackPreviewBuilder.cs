using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace VRRacing.EditorTools
{
    /// <summary>
    /// Builds a non-destructive preview scene for the 2,500 m greybox track.
    /// The original RaceTest scene is copied, never modified.
    /// </summary>
    public static class NewTrackPreviewBuilder
    {
        const string SourceScene = "Assets/Scenes/RaceTest.unity";
        const string PreviewScene = "Assets/Scenes/RaceTest_NewTrack_2500.unity";
        const string FbxSource = "Docs/Feasibility/TrackCenterline/Greybox/track_centerline_greybox.fbx";
        const string FbxAsset = "Assets/_Game/Environment/NewTrack/track_2500_greybox.fbx";
        const string MaterialDir = "Assets/_Game/Environment/NewTrack";
        const string BackupDir = "Docs/Backup_20261127";
        const string CaptureDir = "Docs/Preview_20261127";

        // PORT_A in the track JSON, converted from Blender Z-up to Unity Y-up
        // with the 180-degree Y rotation baked into the FBX: (x, y, z) -> (-x, z, -y).
        static readonly Vector3 PortA = new Vector3(-302.939f, 10.736f, -34.571f);
        static readonly Vector3 PortATangent = new Vector3(-0.500246f, -0.075731f, -0.862565f);
        static readonly Vector3 PortAUp = new Vector3(0.230511f, 0.948573f, -0.216968f);

        [MenuItem("VR Racing/Preview/1. Build 2500m Track Preview")]
        public static void BuildPreview()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log("[NewTrackPreview] cancelled by user.");
                return;
            }

            Backup();

            Directory.CreateDirectory(Path.GetDirectoryName(FbxAsset) ?? MaterialDir);
            if (!File.Exists(FbxAsset) || new FileInfo(FbxSource).Length != new FileInfo(FbxAsset).Length)
                File.Copy(FbxSource, FbxAsset, true);

            AssetDatabase.ImportAsset(FbxAsset, ImportAssetOptions.ForceUpdate);
            ConfigureImporter();

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PreviewScene) != null)
                AssetDatabase.DeleteAsset(PreviewScene);

            if (!AssetDatabase.CopyAsset(SourceScene, PreviewScene))
            {
                Debug.LogError("[NewTrackPreview] failed to copy scene.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(PreviewScene, OpenSceneMode.Single);
            RemoveOldWorld(scene);
            GameObject track = SpawnTrack();
            AddColliders(track);
            AddPreviewGround(track);
            AddLighting();
            PlacePlayer(track);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, PreviewScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[NewTrackPreview] built {PreviewScene}");
            Debug.Log($"[NewTrackPreview] track bounds: {GetBounds(track)}");
        }

        [MenuItem("VR Racing/Preview/2. Capture Preview Images")]
        public static void CapturePreview()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PreviewScene) == null)
            {
                Debug.LogError($"[NewTrackPreview] missing {PreviewScene}; run Build first.");
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (active.path != PreviewScene)
                active = EditorSceneManager.OpenScene(PreviewScene, OpenSceneMode.Single);

            GameObject car = FindInScene("Player Car");
            GameObject track = FindInScene("Track_2500_Greybox");
            if (track == null)
            {
                Debug.LogError("[NewTrackPreview] track root not found in preview scene.");
                return;
            }

            Directory.CreateDirectory(CaptureDir);
            Bounds bounds = GetBounds(track);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0004f;
            RenderSettings.fogColor = new Color(0.66f, 0.71f, 0.72f);

            Capture("01_overview.png", OverviewPosition(bounds), bounds.center + Vector3.up * 5f, 60f, false);
            if (car != null)
            {
                Vector3 look = car.transform.position + car.transform.forward * 24f + Vector3.up * 1.2f;
                Capture("02_chase_port_a.png", car.transform.position - car.transform.forward * 13f + Vector3.up * 5.5f, look, 58f, true);
                Capture("03_rear_port_a.png", car.transform.position + car.transform.forward * 9f + Vector3.up * 4f, car.transform.position, 55f, true);

                Transform seat = null;
                var controller = car.GetComponent<PG.CarController>();
                if (controller != null) seat = controller.FirstPersonCameraPos;
                if (seat != null)
                    Capture("04_cockpit.png", seat.position, seat.position + seat.forward * 30f, 68f, true);
            }
            else
            {
                Vector3 look = PortA + PortATangent * 30f + Vector3.up * 2f;
                Capture("02_chase_port_a.png", PortA - PortATangent * 11f + Vector3.up * 3.5f, look, 58f, true);
            }

            // 额外：路肩 / 防撞墙的低视角检查图（不是游戏内机位，纯检查横截面）
            Vector3 fwdH = new Vector3(PortATangent.x, 0f, PortATangent.z).normalized;
            Vector3 rightH = new Vector3(fwdH.z, 0f, -fwdH.x);

            Capture("06_edge_low.png",
                    PortA - rightH * 6.5f + Vector3.up * 1.15f,
                    PortA + fwdH * 45f - rightH * 6.5f + Vector3.up * 0.2f, 52f, true);

            Capture("07_section.png",
                    PortA + rightH * 5.5f + Vector3.up * 0.55f,
                    PortA + rightH * 12f + Vector3.up * 0.5f, 62f, true);

            Capture("08_wall_outside.png",
                    PortA + rightH * 20f + Vector3.up * 1.3f,
                    PortA + rightH * 9f + Vector3.up * 0.9f, 55f, true);

            Debug.Log($"[NewTrackPreview] captures written to {CaptureDir}");
        }

        [MenuItem("VR Racing/Preview/3. Build + Capture")]
        public static void BuildAndCapture()
        {
            BuildPreview();
            CapturePreview();
        }

        static void Backup()
        {
            Directory.CreateDirectory(BackupDir);
            string sceneBackup = Path.Combine(BackupDir, "RaceTest.unity");
            if (!File.Exists(sceneBackup))
                File.Copy(SourceScene, sceneBackup, true);

            string settings = "ProjectSettings/EditorBuildSettings.asset";
            string settingsBackup = Path.Combine(BackupDir, "EditorBuildSettings.asset");
            if (File.Exists(settings) && !File.Exists(settingsBackup))
                File.Copy(settings, settingsBackup, true);

            Debug.Log($"[NewTrackPreview] backup at {BackupDir}");
        }

        static void ConfigureImporter()
        {
            var importer = AssetImporter.GetAtPath(FbxAsset) as ModelImporter;
            if (importer == null) return;

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.SaveAndReimport();
        }

        static void RemoveOldWorld(Scene scene)
        {
            foreach (string name in new[] { "World", "AIPath", "Cars" })
            {
                GameObject go = FindInScene(name);
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }

            foreach (string name in new[] { "AI Car 1", "AI Car 2", "AI Car 3", "Reflection Probe" })
            {
                GameObject go = FindInScene(name);
                if (go != null) go.SetActive(false);
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("AIZoneTrigger", StringComparison.Ordinal))
                    root.SetActive(false);
            }
        }

        static GameObject SpawnTrack()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxAsset);
            if (fbx == null)
            {
                Debug.LogError($"[NewTrackPreview] FBX not found: {FbxAsset}");
                return null;
            }

            var track = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            track.name = "Track_2500_Greybox";
            track.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            Bounds b = GetBounds(track);
            if (b.size.y > b.size.z * 0.8f)
            {
                // The model is still Z-up; rotate it into Unity's Y-up.
                track.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                Debug.Log("[NewTrackPreview] applied -90 X because FBX came in Z-up.");
            }

            Material road = CreateMaterial("M_TrackRoad_Preview", new Color(0.58f, 0.61f, 0.62f), 0.18f);
            Material rail = CreateMaterial("M_TrackRail_Preview", new Color(0.76f, 0.79f, 0.79f), 0.22f);
            Material body = CreateMaterial("M_TrackBody_Preview", new Color(0.34f, 0.37f, 0.38f), 0.12f);

            foreach (var r in track.GetComponentsInChildren<Renderer>(true))
            {
                bool isRail = r.name.StartsWith("Guardrail", StringComparison.Ordinal) ||
                              r.name.StartsWith("PORT_", StringComparison.Ordinal);
                bool isBody = r.name.StartsWith("Ring_Body", StringComparison.Ordinal);
                r.sharedMaterial = isRail ? rail : (isBody ? body : road);
            }

            return track;
        }

        static Material CreateMaterial(string name, Color color, float smoothness)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static void AddColliders(GameObject track)
        {
            foreach (var meshFilter in track.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = meshFilter.name;
                bool road = n.StartsWith("Road_Deck", StringComparison.Ordinal);
                bool rail = n.StartsWith("Guardrail", StringComparison.Ordinal);
                if (!road && !rail) continue;

                var collider = meshFilter.gameObject.GetComponent<MeshCollider>();
                if (collider == null) collider = meshFilter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = meshFilter.sharedMesh;
                collider.convex = false;
                meshFilter.gameObject.layer = road ? 9 : 12; // Ground / CrashObject
            }
            Physics.SyncTransforms();
        }

        static void AddPreviewGround(GameObject track)
        {
            Bounds b = GetBounds(track);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Preview_Ground";
            ground.transform.SetPositionAndRotation(
                new Vector3(b.center.x, b.min.y - 8f, b.center.z),
                Quaternion.identity);
            ground.transform.localScale = new Vector3(3200f, 1f, 3200f);

            var mat = CreateMaterial("M_PreviewGround", new Color(0.30f, 0.33f, 0.34f), 0.05f);
            ground.GetComponent<Renderer>().sharedMaterial = mat;

            var box = ground.GetComponent<BoxCollider>();
            if (box != null) UnityEngine.Object.DestroyImmediate(box);
        }

        static void AddLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.65f, 0.67f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0004f;
            RenderSettings.fogColor = new Color(0.66f, 0.71f, 0.72f);

            foreach (var light in UnityEngine.Object.FindObjectsOfType<Light>())
            {
                if (light.type == LightType.Directional) return;
            }

            var go = new GameObject("Preview_Sun");
            var sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.4f;
            sun.shadows = LightShadows.Soft;
            go.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
        }

        static void PlacePlayer(GameObject track)
        {
            GameObject car = FindInScene("Player Car");
            if (car == null)
            {
                Debug.LogWarning("[NewTrackPreview] Player Car not found; preview will be camera-only.");
                return;
            }

            car.SetActive(true);
            Vector3 up = PortAUp.normalized;
            Quaternion rot = Quaternion.LookRotation(PortATangent.normalized, up);

            // Start a little inside the track so the chase camera is not hanging
            // off the open PORT_A end.
            Vector3 spawn = PortA + PortATangent.normalized * 25f;
            Vector3 rayStart = new Vector3(spawn.x, PortA.y + 120f, spawn.z);
            Vector3 pos = spawn;
            if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 400f, 1 << 9))
                pos = hit.point + up * 0.35f;

            car.transform.SetPositionAndRotation(pos, rot);
            var rb = car.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = pos;
                rb.rotation = rot;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            GameObject xrOrigin = FindInScene("XR Origin");
            if (xrOrigin != null)
                xrOrigin.transform.position = pos + Vector3.up * 1.2f;

            Debug.Log($"[NewTrackPreview] player placed at {pos}, forward={rot * Vector3.forward}");
        }

        static Vector3 OverviewPosition(Bounds b)
        {
            return b.center + new Vector3(b.extents.x * 0.55f, 290f, -b.extents.z * 1.15f);
        }

        static void Capture(string fileName, Vector3 position, Vector3 target, float fov, bool fog)
        {
            var cameras = UnityEngine.Object.FindObjectsOfType<Camera>(true);
            var states = new List<(Camera cam, bool enabled)>();
            foreach (var c in cameras)
            {
                states.Add((c, c.enabled));
                c.enabled = false;
            }

            bool oldFog = RenderSettings.fog;
            RenderSettings.fog = fog;

            var go = new GameObject("Preview_CaptureCamera");
            var cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation((target - position).normalized, Vector3.up));
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 5000f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.68f, 0.70f);

            const int w = 1600;
            const int h = 900;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(CaptureDir, fileName), tex.EncodeToPNG());

            cam.targetTexture = null;
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(go);

            RenderSettings.fog = oldFog;
            foreach (var (c, enabled) in states) c.enabled = enabled;

            Debug.Log($"[NewTrackPreview] wrote {Path.Combine(CaptureDir, fileName)}");
        }

        static Bounds GetBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one);

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        static GameObject FindInScene(string name)
        {
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == name) return t.gameObject;
                }
            }
            return null;
        }
    }
}
