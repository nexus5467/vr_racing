from pathlib import Path
import sys,hashlib,json
root=Path(sys.argv[1])
P=Path('Assets/_Game/Environment/OceanTunnel')
d=Path(__file__).resolve().parents[1]
hashes={}
def open_src(name):
    global file,raw,s
    file=P/name
    raw=(root/file).read_bytes()
    s=raw.decode('utf8').replace('\r\n','\n')
def edit(a,b):
    global s
    assert s.count(a)==1,a
    s=s.replace(a,b)
def save():
    assert s.count('{')==s.count('}')
    payload=s.replace('\n','\r\n' if b'\r\n' in raw else '\n').encode()
    assert raw!=payload
    (d/file).parent.mkdir(parents=True,exist_ok=True)
    (d/file).write_bytes(payload)
    hashes[file.as_posix()]={'before':hashlib.sha256(raw).hexdigest(),'after':hashlib.sha256(payload).hexdigest()}
    print(file)
open_src('Scripts/OceanProximityCuller.cs')
edit('''        bool _initialized;''','''        // R14.37. Streamer and culler share the exact authored visibility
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

        internal bool HoldFar(GameObject g,Transform driver){
            if(!isActiveAndEnabled||!driver||!g||driver!=_player||g.activeSelf||
               _targets==null||entries.Count!=_deferred.Length||checkInterval>.3f)return false;
            if(!_targets.TryGetValue(g.GetInstanceID(),out int idx)||idx<0)return false;
            var e=entries[idx];
            if(e.target!=g||!(e.activateDistSq>0))return false;
            // Leave a 64 m buffer beyond the existing radius. Keep the encounter
            // controller on its own timeline even when starting midway through.
            float far=Mathf.Sqrt(e.activateDistSq)+64f;
            if((e.anchorPos-driver.position).sqrMagnitude<=far*far||
               g.TryGetComponent<OceanLeviathanEncounter>(out _))return false;
            _deferred[idx]=true;Deferred++;
            return true;
        }

        internal void ResetQueue(){
            if(_deferred!=null)System.Array.Clear(_deferred,0,_deferred.Length);
            _seen=false;_nextCheckTime=0;
        }''')
edit('''            if (car != null) _player = car.transform;''','''            if (car != null) _player = car.transform;
            _seen=false;_nextCheckTime=0;''')
s=s[:s.index('        void Update()')]+'''        void Update()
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
'''
save()
open_src('Scripts/OceanTunnelStreamer.cs')
edit('''        void CacheOceanSceneObjects()
        {''','''        OceanProximityCuller _proximity;
        internal bool BatchesOpen=>_staggerStarted;
        bool _reefReport;
        int _handled,_enabledHere;
        void WakeEntry(GameObject g){
            if(!g)return;
            _handled++;
            if(g.activeSelf)return;
            if(_proximity && _proximity.HoldFar(g,player))return;
            g.SetActive(true);_enabledHere++;
        }
        void ReportReef(){
            if(_reefReport||!_proximity||VRRacing.Desktop.R161Trace.Now<=0)return;
            _reefReport=true;
            var c=_proximity;
            Debug.Log(System.FormattableString.Invariant($"R177 REEF handled={_handled} enabled={_enabledHere} deferred={c.Deferred} reached={c.Reached} checks={c.HiddenChecks} seeks={c.FastChecks} hidden={c.Suppressed} unresolved={c.RemainingNear}"));
        }

        void CacheOceanSceneObjects()
        {''')
edit('''            VRRacing.Desktop.R161Trace.End("ocean.roots",trace,_underwaterBatches.Count);''','''            var cullRoot=FindInOceanScene("Ocean_TunnelCore");
            if(cullRoot && cullRoot.TryGetComponent<OceanProximityCuller>(out _proximity))
                _proximity.Attach(this,player,_underwaterBatches);
            VRRacing.Desktop.R161Trace.End("ocean.roots",trace,_underwaterBatches.Count);''')
edit('''            if(_inBiosphere || _scanHeld)StreamWork();''','''            if(_inBiosphere || _scanHeld)StreamWork();
            if(_staggerStarted && _proximity)_proximity.CheckSeek(player);''')
edit('''                        g.SetActive(true);taken++;early++;''','''                        WakeEntry(g);taken++;early++;''')
edit('''                    var g=_pending[at].go;_pending[at++]=default;
                    if(g)g.SetActive(true);''','''                    var g=_pending[at].go;_pending[at++]=default;
                    WakeEntry(g);''')
edit('''                ++_dive;
                RestoreWave();''','''                ++_dive;
                if(_proximity)_proximity.ResetQueue();
                RestoreWave();''')
edit('''            ReportScan();
            if(_hasSnapshot)''','''            ReportScan();
            ReportReef();
            if(_hasSnapshot)''')
edit('''            ReportScan();
            ExitBiosphereRestore();''','''            ReportScan();
            ReportReef();
            ExitBiosphereRestore();''')
save()
open_src('Shaders/OceanGodRay.shader')
edit('''                float3 n = normalize(i.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);''','''                // R14.37. The exposure is exactly zero outside the original
                // smoothstep support. Resolve the eye before this early out.
                float3 delta = _WorldSpaceCameraPos - i.positionWS;
                float dist2 = dot(delta,delta);
                UNITY_BRANCH if(dist2 <= 196.0 || dist2 >= 144400.0)
                    return half4(0.0,0.0,0.0,0.0);
                float3 n = normalize(i.normalWS);
                float3 v = normalize(delta);''')
edit('''                float dist = length(_WorldSpaceCameraPos - i.positionWS);''','''                float dist = sqrt(dist2);''')
save()
open_src('Shaders/OceanTunnelGlass.shader')
a=s.index('                    // 轻微 RGB')
b=s.index('                    // 浅层顶部',a)
s=s[:a]+'''                    // R14.37. Identical secondary wave for all channels.
                    // At the vertical sides the mask is exactly zero. Keep the
                    // star reflection outside this branch, including at grazing.
                    UNITY_BRANCH if(topMask>0.0){
                        float second = causticPattern(cp * 1.65 + 4.2,-t * 0.82)*0.55;
                        float3 first = float3(
                            causticPattern(cp + float2(0.05,0.02),t),
                            causticPattern(cp,t),
                            causticPattern(cp - float2(0.05,0.03),t));
                        caustRGB=(first + second)*topMask*caustMask;
                    }

''' + s[b:]
edit('''                if (caustMask > 0.001)''','''                UNITY_BRANCH if (caustMask > 0.001)''')
save()
open_src('Shaders/OceanSeabedCaustics.shader')
edit('''                float2 sandUV = i.positionWS.xz * 0.065;''','''                // R14.37. In the exact zero-transmittance limit MixFog returns
                // the fog colour alone. Keep all depth writes and scene layers.
                #if defined(FOG_EXP2)
                    UNITY_BRANCH if (IsFogEnabled() && (float)i.fogFactor >= 13.0)
                        return half4(unity_FogColor.rgb, 1.0);
                #endif
                float2 sandUV = i.positionWS.xz * 0.065;''')
save()
(d/'Source'/'InputHashes.json').write_text(json.dumps(hashes,indent=2)+'\n','utf8')
