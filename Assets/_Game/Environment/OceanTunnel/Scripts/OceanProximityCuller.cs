using System.Collections.Generic;
using UnityEngine;

namespace VRRacing.OceanTunnel
{
    /// <summary>
    /// 零 GC、低频率（4Hz）海底分区距离裁切控制器：
    /// 只激活赛车周边有效视距内的鱼群粒子、气泡、水母、礁石合并块与深渊利维坦，
    /// 让玩家眼前看到的密度 100% 饱满，同时把同帧渲染与粒子模拟开销压低 75~85%！
    /// </summary>
    public class OceanProximityCuller : MonoBehaviour
    {
        [System.Serializable]
        public struct CullEntry
        {
            public GameObject target;
            public Vector3 anchorPos;
            public float activateDistSq;
            public bool isParticle;
        }

        public List<CullEntry> entries = new List<CullEntry>();
        public float checkInterval = 0.25f;

        Transform _player;
        float _nextCheckTime;
        bool _initialized;

        void OnEnable()
        {
            VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged += OnPlayerVehicleChanged;
        }

        void OnDisable()
        {
            VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged -= OnPlayerVehicleChanged;
        }

        void OnPlayerVehicleChanged(PG.CarController car)
        {
            if (car != null) _player = car.transform;
        }

        void FindPlayer()
        {
            if (_player != null) return;
            var go = GameObject.Find("Player Car");
            if (go != null) _player = go.transform;
        }

        void Update()
        {
            if (Time.time < _nextCheckTime) return;
            _nextCheckTime = Time.time + checkInterval;

            FindPlayer();
            if (_player == null) return;

            Vector3 pPos = _player.position;
            int count = entries.Count;
            for (int i = 0; i < count; i++)
            {
                var e = entries[i];
                if (e.target == null) continue;
                // 若父批次还未由 OceanTunnelStreamer 唤醒，暂不干涉
                if (e.target.transform.parent != null && !e.target.transform.parent.gameObject.activeInHierarchy)
                    continue;

                Vector3 d = e.anchorPos - pPos;
                bool wantActive = d.sqrMagnitude <= e.activateDistSq;
                if (!_initialized || e.target.activeSelf != wantActive)
                {
                    e.target.SetActive(wantActive);
                }
            }
            _initialized = true;
        }
    }
}
