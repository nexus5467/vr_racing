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
        // R14.37. Streamer and culler share the exact authored visibility
        // table. No camera-dependent decisions or per-eye visibility changes.
        Dictionary<int,int> _targets;
        bool[] _deferred;
        OceanTunnelStreamer _owner;
        bool _allGated,_seen;
        Vector3 _lastCheck;
        internal int Deferred {get;private set;}
        internal int Reached {get;private set;}
        internal int FastChecks {get;private set;}
        internal int HiddenChecks {get;private set;}
        internal int Suppressed {get;private set;}
        internal int RemainingNear {get;private set;}

        internal void Attach(OceanTunnelStreamer owner,Transform driver,List<GameObject> roots){
            _owner=owner;
            if(driver)_player=driver;
            _nextCheckTime=0;_seen=false;
            int n=entries.Count;
            _targets=new Dictionary<int,int>(n);
            _deferred=new bool[n];
            _allGated=n>0;
            for(int i=0;i<n;i++){
                var g=entries[i].target;
                if(!g)continue;
                var parent=g.transform.parent;
                if(!parent||!roots.Contains(parent.gameObject))_allGated=false;
                int id=g.GetInstanceID();
                if(_targets.ContainsKey(id))_targets[id]=-1;
                else _targets.Add(id,i);
            }
        }

        // Resolve immutable scene membership while planning the approach.
        // Keep the live driver, anchor, radius and active-state decisions
        // on the actual wake frame. Never cache a player's pose across ticks.
        internal int PlanIndex(GameObject g){
            if(_targets==null||!_targets.TryGetValue(g.GetInstanceID(),out int idx)||idx<0||
               g.TryGetComponent<OceanLeviathanEncounter>(out _))return -1;
            return idx;
        }

        internal bool HoldFar(GameObject g,Transform driver,int idx){
            if(idx<0||!isActiveAndEnabled||!driver||driver!=_player||
               _deferred==null||entries.Count!=_deferred.Length||idx>=entries.Count||checkInterval>.3f)return false;
            var e=entries[idx];
            if(e.target!=g||!(e.activateDistSq>0))return false;
            // Leave a 64 m buffer beyond the existing radius. Keep the encounter
            // controller on its own timeline even when starting midway through.
            float far=Mathf.Sqrt(e.activateDistSq)+64f;
            if((e.anchorPos-driver.position).sqrMagnitude<=far*far)return false;
            _deferred[idx]=true;Deferred++;
            return true;
        }

        internal void ResetQueue(){
            if(_deferred!=null)System.Array.Clear(_deferred,0,_deferred.Length);
            _seen=false;_nextCheckTime=0;
        }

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
            _seen=false;_nextCheckTime=0;
        }

        void FindPlayer()
        {
            if (_player != null) return;
            var go = GameObject.Find("Player Car");
            if (go != null) _player = go.transform;
        }

        void Update()
        {
            // All five roots are closed during the preceding stages. Avoid
            // traversing hundreds of dormant Transforms on every 4 Hz tick.
            if(_allGated && _owner && _owner.isActiveAndEnabled && !_owner.BatchesOpen){
                _seen=false;return;
            }
            FindPlayer();
            if(!_player)return;
            Vector3 pPos=_player.position;
            if(_seen && Time.time<_nextCheckTime){
                if((pPos-_lastCheck).sqrMagnitude<24f*24f)return;
                FastChecks++;
            }
            Tick(pPos);
        }

        internal void CheckSeek(Transform driver){
            if(!isActiveAndEnabled || !driver || driver!=_player)return;
            Vector3 p=driver.position;
            if(!_seen || (p-_lastCheck).sqrMagnitude>=24f*24f){
                FastChecks++;Tick(p);
            }
        }

        void Tick(Vector3 pPos){
            _lastCheck=pPos;_seen=true;
            _nextCheckTime=Time.time+checkInterval;
            int count=entries.Count;
            bool track=_deferred!=null&&_deferred.Length==count;
            int missed=0;
            for(int i=0;i<count;i++){
                var e=entries[i];
                var target=e.target;
                if(!target)continue;
                bool want=(e.anchorPos-pPos).sqrMagnitude<=e.activateDistSq;
                bool active=target.activeSelf;
                // Avoid fetching the transform, parent and hierarchy state for
                // the large majority whose active state is already correct.
                if(!want&&!active){Suppressed++;continue;}
                if(want&&active){
                    if(track&&_deferred[i]){_deferred[i]=false;Reached++;}
                    continue;
                }
                var parent=target.transform.parent;
                if(parent && !parent.gameObject.activeInHierarchy)continue;
                target.SetActive(want);
                if(want&&track&&_deferred[i]){
                    _deferred[i]=false;Reached++;
                    if(!target.activeSelf)missed++;
                }
            }
            RemainingNear+=missed;
            HiddenChecks++;
        }
    }
}
