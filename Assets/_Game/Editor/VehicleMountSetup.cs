using UnityEditor;
using UnityEngine;
using VRRacing;

namespace VRRacing.EditorTools
{
    /// <summary>
    /// Adds the cockpit mount points to the drivable car prefabs. The mounts live inside the
    /// car so they follow it; positions are defaults that can be tuned per prefab afterwards.
    /// </summary>
    public static class VehicleMountSetup
    {
        static readonly Vector3 PlayerTargetLocalPosition = new Vector3(0f, 0f, 0.15f);
        static readonly Vector3 HudMountLocalPosition = new Vector3(-0.28f, -0.06f, 0.52f);
        static readonly Vector3 MirrorMountLocalPosition = new Vector3(0f, 0.18f, 0.62f);

        static readonly Color PlayerTargetColor = new Color(0.2f, 0.9f, 1f);
        static readonly Color HudMountColor = new Color(1f, 0.85f, 0.2f);
        static readonly Color MirrorMountColor = new Color(1f, 0.35f, 0.8f);

        [MenuItem("VR Racing/Add Cockpit Mounts To Car Prefabs")]
        public static void AddToAllCarPrefabs()
        {
            foreach (string path in RacingTestSceneBuilder.DrivableCarPaths)
                AddToPrefab(path);

            AssetDatabase.SaveAssets();
            Debug.Log("[VehicleMountSetup] cockpit mounts added to car prefabs");
        }

        static void AddToPrefab(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null)
            {
                Debug.LogError($"[VehicleMountSetup] missing prefab: {path}");
                return;
            }

            var car = root.GetComponent<PG.CarController>();
            Transform seat = car != null && car.FirstPersonCameraPos != null
                ? car.FirstPersonCameraPos
                : root.transform;

            EnsureMount(seat, CockpitMounts.PlayerTargetName, PlayerTargetLocalPosition, PlayerTargetColor);
            EnsureMount(seat, CockpitMounts.HudMountName, HudMountLocalPosition, HudMountColor);
            EnsureMount(seat, CockpitMounts.MirrorMountName, MirrorMountLocalPosition, MirrorMountColor);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static void EnsureMount(Transform seat, string name, Vector3 localPosition, Color color)
        {
            if (seat.Find(name) != null)
                return;

            var mount = new GameObject(name).transform;
            mount.SetParent(seat, false);
            mount.localPosition = localPosition;
            mount.localRotation = Quaternion.identity;

            var gizmo = mount.gameObject.AddComponent<MountPointGizmo>();
            var serialized = new SerializedObject(gizmo);
            serialized.FindProperty("color").colorValue = color;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
