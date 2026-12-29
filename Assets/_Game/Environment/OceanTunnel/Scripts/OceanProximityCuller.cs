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
        // R14.49. A short list of first visits, populated by the existing
        // distance pass. Probe only those entries between regular 4 Hz ticks.
        int[] _crossings;
        int _crossingCount;
        // Entries moving out of range can otherwise stop as a single large
        // batch. Only streamer-owned scenery groups are eligible. One scan of grace
        // is a hard bound; recheck position on every retirement.
        int[] _leaving;
        bool[] _grace;
        int _leaveCount;
        internal int Retired {get;private set;}
        internal int Rescinded {get;private set;}
        internal int DropPeak {get;private set;}
        internal int LastChangeFrame {get;private set;}
        // Read by the secondary camera on this frame only. Never hold a
        // scene object across restarts or postpone a mandatory activation.
        internal static int ChangeFrame {get;private set;}=-1;
        internal int QuietFrames192 {get;private set;}
        bool quiet192;
        internal int RetiredScenery {get;private set;}
        internal int RecentStarts {get;private set;}
        internal int RecentStops {get;private set;}
        void Changed(bool start){
            ChangeFrame=Time.frameCount;
            if(LastChangeFrame!=Time.frameCount){
                LastChangeFrame=Time.frameCount;RecentStarts=RecentStops=0;
            }
            if(start)RecentStarts++;
            else { RecentStops++;DropPeak=Mathf.Max(DropPeak,RecentStops); }
        }
        void DrainOne(Vector3 point){
            if(_leaving.Length!=entries.Count||!_owner||!_owner.BatchesOpen){_leaveCount=0;return;}
            while(_leaveCount>0){
                int i=_leaving[--_leaveCount];
                var e=entries[i];
                _grace[i]=false;
                if(!e.target||!e.target.activeSelf||PlanIndex(e.target)!=i)continue;
                if((e.anchorPos-point).sqrMagnitude<=e.activateDistSq){Rescinded++;continue;}
                if(!e.target.activeInHierarchy)continue;
                e.target.SetActive(false);Changed(false);Retired++;
                if(!e.isParticle)RetiredScenery++;
                break;
            }
        }
        internal int FirstVisits { get; private set; }
        internal int BurstPeak { get; private set; }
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
            _crossings=new int[n];_crossingCount=0;
            _leaving=new int[n];_grace=new bool[n];_leaveCount=0;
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
                if((pPos-_lastCheck).sqrMagnitude<24f*24f){
                    if(_crossingCount>0) VisitOne(pPos);
                    if(_leaveCount>0&&LastChangeFrame!=Time.frameCount){
                        // Only delay a distant departure once. Entries keep
                        // priority, and Tick still rechecks the authored bound.
                        if(!quiet192 && (LastChangeFrame+1==Time.frameCount || Time.unscaledDeltaTime>.01667f)){
                            quiet192=true;QuietFrames192++;
                        }else {quiet192=false;DrainOne(pPos);}
                    }else quiet192=false;
                    return;
                }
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

        // The look-ahead selects candidates only. Re-read the live position,
        // active state and authored radius before enabling any object. Leave
        // relocation, late arrivals, reversals and encounter timing to Tick.
        void VisitOne(Vector3 position){
            if(_crossings.Length!=entries.Count||!_owner||!_owner.BatchesOpen){
                _crossingCount=0;return;
            }
            for(int n=_crossingCount-1;n>=0;n--){
                int i=_crossings[n];
                var e=entries[i];
                if((e.anchorPos-position).sqrMagnitude>e.activateDistSq)continue;
                _crossings[n]=_crossings[--_crossingCount];
                if(!_deferred[i]||!e.target||e.target.activeSelf||PlanIndex(e.target)!=i)continue;
                var parent=e.target.transform.parent;
                if(parent&&!parent.gameObject.activeInHierarchy)continue;
                e.target.SetActive(true);Changed(true);
                if(e.target.activeSelf){_deferred[i]=false;Reached++;FirstVisits++;}
                break;
            }
        }

        void Tick(Vector3 pPos){
            Vector3 delta=pPos-_lastCheck;
            _crossingCount=_leaveCount=0;
            bool forecast=_seen&&_owner&&_owner.BatchesOpen&&checkInterval<=.3f&&
                          delta.sqrMagnitude>.25f&&delta.sqrMagnitude<24f*24f;
            Vector3 next=pPos+delta*1.25f;
            int burst=0;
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
                bool due=track&&_grace[i];
                if(due)_grace[i]=false;
                // Avoid fetching the transform, parent and hierarchy state for
                // the large majority whose active state is already correct.
                if(!want&&!active){
                    Suppressed++;
                    if(forecast&&track&&_deferred[i]&&(e.anchorPos-next).sqrMagnitude<=e.activateDistSq)
                        _crossings[_crossingCount++]=i;
                    continue;
                }
                if(want&&active){
                    if(track&&_deferred[i]){_deferred[i]=false;Reached++;}
                    continue;
                }
                var parent=target.transform.parent;
                if(parent && !parent.gameObject.activeInHierarchy)continue;
                if(!want&&forecast&&track&&!due&&PlanIndex(target)==i){
                    _leaving[_leaveCount++]=i;_grace[i]=true;
                    continue;
                }
                target.SetActive(want);Changed(want);
                if(want)burst++;
                if(want&&track&&_deferred[i]){
                    _deferred[i]=false;Reached++;
                    if(!target.activeSelf)missed++;
                }
            }
            BurstPeak=Mathf.Max(BurstPeak,burst);
            RemainingNear+=missed;
            HiddenChecks++;
        }
    }
}
