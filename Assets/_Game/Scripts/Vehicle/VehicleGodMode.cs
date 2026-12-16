using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace VRRacing
{
    /// <summary>
    /// TEMPORARY dev switch: makes the car immune to collision damage.
    ///
    /// It does NOT touch vehicle physics, input, FFB, HUD or any existing script/prefab.
    /// At runtime it forces <see cref="PG.VehicleDamageController"/>'s serialized field
    /// "DamageFactor" to 0, which makes OnCollision() bail out before anything is queued:
    /// no body deformation, no DamageableObject health loss, no detachable/moveable parts
    /// knocked off. Collision *physics* still runs, so the car still bumps off walls - it
    /// just never gets dented.
    ///
    /// HOW TO REMOVE (either is enough, nothing else needs undoing):
    ///   - delete the "VehicleGodMode" GameObject in the scene, or
    ///   - delete this file.
    /// Values it changed are restored automatically when this component is destroyed /
    /// the object is disabled, so the car goes back to factory damage the moment it is gone.
    /// </summary>
    [DisallowMultipleComponent]
    public class VehicleGodMode : MonoBehaviour
    {
        [Tooltip("ON = 无敌，撞路边不产生任何车损；OFF = 立刻还原原厂损伤。")]
        [SerializeField] bool godMode = true;

        [Tooltip("重新扫描车辆的间隔（秒）。按 C 切车后新车的损坏控制器也会被自动接管。")]
        [SerializeField] float rescanInterval = 0.5f;

        [Tooltip("关掉这个就没有任何日志刷屏。只在状态切换时各打一条。")]
        [SerializeField] bool logChanges = true;

        const string FactorFieldName = "DamageFactor";

        static FieldInfo s_FactorField;

        readonly Dictionary<PG.VehicleDamageController, float> originals =
            new Dictionary<PG.VehicleDamageController, float>();
        readonly List<PG.VehicleDamageController> staleKeys = new List<PG.VehicleDamageController>();

        float nextScanTime;

        public bool GodMode
        {
            get => godMode;
            set => godMode = value;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void Awake()
        {
            if (s_FactorField == null)
            {
                s_FactorField = typeof(PG.VehicleDamageController).GetField(
                    FactorFieldName,
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            }

            if (s_FactorField == null)
            {
                Debug.LogError("[VehicleGodMode] 找不到 VehicleDamageController." + FactorFieldName +
                               "，无敌未生效（可能是插件版本变了，改一下字段名即可）。");
            }
        }

        void Update()
        {
            if (s_FactorField == null)
                return;

            if (Time.unscaledTime < nextScanTime)
                return;

            nextScanTime = Time.unscaledTime + Mathf.Max(0.05f, rescanInterval);
            Apply();
        }

        void OnDestroy()
        {
            RestoreAll();
        }

        void OnDisable()
        {
            RestoreAll();
        }

        void OnEnable()
        {
            nextScanTime = 0f;
        }

        void Apply()
        {
            if (originals.Count > 0)
            {
                staleKeys.Clear();
                foreach (var kv in originals)
                {
                    if (kv.Key == null)
                        staleKeys.Add(kv.Key);
                }
                for (int i = 0; i < staleKeys.Count; i++)
                    originals.Remove(staleKeys[i]);
            }

            PG.VehicleDamageController[] controllers =
                FindObjectsOfType<PG.VehicleDamageController>();

            for (int i = 0; i < controllers.Length; i++)
            {
                PG.VehicleDamageController vc = controllers[i];
                if (vc == null)
                    continue;

                if (!originals.TryGetValue(vc, out float original))
                {
                    original = (float)s_FactorField.GetValue(vc);
                    originals[vc] = original;
                }

                float target = godMode ? 0f : original;
                float current = (float)s_FactorField.GetValue(vc);

                if (Mathf.Approximately(current, target))
                    continue;

                s_FactorField.SetValue(vc, target);

                if (logChanges)
                {
                    Debug.Log(godMode
                        ? $"[VehicleGodMode] 无敌开启：{vc.name} 的 DamageFactor {current} → 0，碰撞不再产生车损。"
                        : $"[VehicleGodMode] 无敌关闭：{vc.name} 的 DamageFactor 还原为 {original}。");
                }
            }
        }

        void RestoreAll()
        {
            if (s_FactorField == null || originals.Count == 0)
                return;

            foreach (KeyValuePair<PG.VehicleDamageController, float> pair in originals)
            {
                if (pair.Key == null)
                    continue;

                s_FactorField.SetValue(pair.Key, pair.Value);
            }

            originals.Clear();
        }
#endif
    }
}
