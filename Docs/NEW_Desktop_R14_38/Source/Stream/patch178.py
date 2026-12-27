from pathlib import Path
import hashlib,sys,json
out=Path(__file__).resolve().parents[1]
root=Path(sys.argv[1]).resolve()
hashes={}
def job(rel):
 global key,s,original
 key='Assets/'+rel
 original=(root/key).read_bytes()
 s=original.decode('utf8').replace('\r\n','\n')
def change(old,new):
 global s
 assert s.count(old)==(2 if "ReportScan();" in old else 1),(key,old,s.count(old))
 s=s.replace(old,new)
def finish():
 p=out/key
 p.parent.mkdir(exist_ok=True,parents=True)
 p.write_bytes((s.replace('\n','\r\n') if b'\r\n' in original else s).encode())
 hashes[key]=dict(before=hashlib.sha256(original).hexdigest(),after=hashlib.sha256(p.read_bytes()).hexdigest())
job('NEW_R09/Runtime/R09Detail.cs')
change('''        const int Block = 32;
        struct Cluster { public Bounds extent; public int sleeping; }
        readonly List<Cluster> clusters=new List<Cluster>(336);''','''        // R14.38. Shorter contiguous blocks keep far groups asleep even if
        // one adjacent street or coral cluster is visible. No reordering.
        const int Block = 8;
        struct Cluster { public Bounds extent; public int sleeping,count; }
        readonly List<Cluster> clusters=new List<Cluster>(1320);''')
change('''            if(at==clusters.Count)clusters.Add(new Cluster{extent=bounds});
            else {var c=clusters[at];c.extent.Encapsulate(bounds);clusters[at]=c;}''','''            if(at==clusters.Count)clusters.Add(new Cluster{extent=bounds,count=1});
            else {var c=clusters[at];c.count++;c.extent.Encapsulate(bounds);clusters[at]=c;}''')
change('''            for(int k=0;k<steps;k++){
                if(startIndex>=n)startIndex=0;
                int cell=startIndex/Block;
                var cluster=clusters[cell];
                if(cluster.sleeping==Block && !cluster.extent.Contains(p)){
                    int skip=Mathf.Min(steps-k,Block-startIndex%Block);
                    k+=skip-1;startIndex+=skip;continue;
                }
                var it=parts[startIndex++];

                float d=(p-it.center).sqrMagnitude;
                if(it.hidden?d>=it.back*rangeSq:d<=it.away*rangeSq)continue;
                if(!it.renderer)continue;
                if(!it.hidden&&it.renderer.forceRenderingOff)continue;
                it.hidden=!it.hidden;it.renderer.forceRenderingOff=it.hidden;
                cluster.sleeping+=it.hidden?1:-1;clusters[cell]=cluster;
                Hidden+=it.hidden?1:-1;parts[startIndex-1]=it;
            }''','''            // Read each block once, including partially registered tails
            // and portal half-passes. The cursor still visits precisely the
            // same pieces in the same frame at every PC and stereo tier.
            while(steps>0){
                if(startIndex>=n)startIndex=0;
                int cell=startIndex/Block;
                var cluster=clusters[cell];
                int end=Mathf.Min(startIndex+steps,cell*Block+cluster.count);
                steps-=end-startIndex;
                int asleep=cluster.sleeping;
                if(asleep==cluster.count && !cluster.extent.Contains(p)){
                    startIndex=end;continue;
                }
                while(startIndex<end){
                    var it=parts[startIndex++];
                    float d=(p-it.center).sqrMagnitude;
                    if(it.hidden?d>=it.back*rangeSq:d<=it.away*rangeSq)continue;
                    if(!it.renderer)continue;
                    if(!it.hidden&&it.renderer.forceRenderingOff)continue;
                    it.hidden=!it.hidden;it.renderer.forceRenderingOff=it.hidden;
                    cluster.sleeping+=it.hidden?1:-1;
                    parts[startIndex-1]=it;
                }
                if(asleep!=cluster.sleeping){
                    Hidden+=cluster.sleeping-asleep;
                    clusters[cell]=cluster;
                }
            }''')
finish()
job('_Game/Environment/OceanTunnel/Scripts/OceanProximityCuller.cs')
change('''        internal bool HoldFar(GameObject g,Transform driver){
            if(!isActiveAndEnabled||!driver||!g||driver!=_player||g.activeSelf||
               _targets==null||entries.Count!=_deferred.Length||checkInterval>.3f)return false;
            if(!_targets.TryGetValue(g.GetInstanceID(),out int idx)||idx<0)return false;''','''        // Resolve immutable scene membership while planning the approach.
        // Keep the live driver, anchor, radius and active-state decisions
        // on the actual wake frame. Never cache a player's pose across ticks.
        internal int PlanIndex(GameObject g){
            if(_targets==null||!_targets.TryGetValue(g.GetInstanceID(),out int idx)||idx<0||
               g.TryGetComponent<OceanLeviathanEncounter>(out _))return -1;
            return idx;
        }

        internal bool HoldFar(GameObject g,Transform driver,int idx){
            if(idx<0||!isActiveAndEnabled||!driver||driver!=_player||
               _deferred==null||entries.Count!=_deferred.Length||idx>=entries.Count||checkInterval>.3f)return false;''')
change('''            if((e.anchorPos-driver.position).sqrMagnitude<=far*far||
               g.TryGetComponent<OceanLeviathanEncounter>(out _))return false;''','''            if((e.anchorPos-driver.position).sqrMagnitude<=far*far)return false;''')
finish()
job('_Game/Environment/OceanTunnel/Scripts/OceanTunnelStreamer.cs')
change('''        void WakeEntry(GameObject g){''','''        void WakeEntry(Pending item){
            var g=item.go;''')
change('_proximity.HoldFar(g,player)','_proximity.HoldFar(g,player,item.index)')
change('''            public GameObject go;
            public float distance;''','''            public GameObject go;
            public float distance;
            public int index;''')
change('new Pending{go=go,distance=distance}','new Pending{go=go,distance=distance,index=_proximity?_proximity.PlanIndex(go):-1}')
change('''                        _pending[k]=default;
                        WakeEntry(g);taken++;early++;''','''                        var item=_pending[k];_pending[k]=default;
                        WakeEntry(item);taken++;early++;''')
change('''                    var g=_pending[at].go;_pending[at++]=default;
                    WakeEntry(g);''','''                    var item=_pending[at];_pending[at++]=default;
                    WakeEntry(item);''')
change('''            EndScan(2);
            ReportScan();''','''            EndRoadScan(false);
            EndScan(2);
            ReportRoadScan();
            ReportScan();''')
change('''            RestorePlayerHeadlights();
            if (car != null) player = car.transform;''','''            EndRoadScan(false);
            RestorePlayerHeadlights();
            if (car != null) player = car.transform;''')
change('''        void LateUpdate()
        {
            if(_inBiosphere || _scanHeld)StreamWork();''','''        // R14.38. City and stone-forest tests found no queued texture loads
        // through the settled first three legs. Share the bounded scan formula,
        // but never hold this budget across the portal, a seek or a dive.
        bool _roadHeld,_roadExternal,_roadReported;
        int _roadBase,_roadTarget,_roadLevel,_roadQuiet,_roadResume,_roadRuns;
        int _roadFirst,_roadLast,_roadPeak,_roadPressure,_roadStops;
        int _cityFrames,_mountainFrames,_forestFrames;
        void EndRoadScan(bool pressure){
            _roadQuiet=0;
            if(!_roadHeld)return;
            _roadHeld=false;
            _roadLast=Time.frameCount;
            if(QualitySettings.GetQualityLevel()==_roadLevel &&
               QualitySettings.streamingMipmapsRenderersPerFrame==_roadTarget)
                QualitySettings.streamingMipmapsRenderersPerFrame=_roadBase;
            else _roadExternal=true;
            if(pressure){
                _roadStops++;
                _roadResume=_roadLast+Mathf.Min(480,60*_roadStops);
            }
        }
        void ReportRoadScan(){
            if(_roadReported||_roadRuns==0||VRRacing.Desktop.R161Trace.Now<=0)return;
            _roadReported=true;
            Debug.Log(System.FormattableString.Invariant($"R178 ROAD first={_roadFirst} last={_roadLast} baseline={_roadBase} target={_roadTarget} runs={_roadRuns} city={_cityFrames} mountain={_mountainFrames} forest={_forestFrames} peakPopulation={_roadPeak} peakPending={_roadPressure} stops={_roadStops} external={(_roadExternal?1:0)} restored={QualitySettings.streamingMipmapsRenderersPerFrame}"));
        }
        void RoadScan(){
            var race=VRRacing.Desktop.R164Race.Current;
            int stage=VRRacing.Desktop.R164Course.PlayerStage;
            float station=VRRacing.Desktop.R164Course.PlayerMetres;
            if(_roadExternal||!_loadDone||!_hasBridgeIndex||_scanHeld||_inBiosphere||
               !player||!race||!race.Started||race.Finished||race.ContactProtected||
               !VRRacing.Desktop.R164Course.Ready||VRRacing.Desktop.R164Course.Relocated||
               stage<0||stage>2||station>=VRRacing.Desktop.R164Course.End(2)-100f||
               Mathf.Abs(station-VRRacing.Desktop.R164Course.End(0))<100f||
               Time.unscaledDeltaTime>.075f||Application.platform!=RuntimePlatform.WindowsPlayer||
               UnityEngine.XR.XRSettings.isDeviceActive||!QualitySettings.streamingMipmapsActive){
                EndRoadScan(false);return;
            }
            if(Time.frameCount<_roadResume)return;
            if(_roadRuns>0 && (QualitySettings.GetQualityLevel()!=_roadLevel ||
                QualitySettings.streamingMipmapsRenderersPerFrame!=(_roadHeld?_roadTarget:_roadBase))){
                _roadExternal=true;EndRoadScan(false);return;
            }
            int pressure=Mathf.Max((int)Texture.streamingTexturePendingLoadCount,(int)Texture.streamingTextureLoadingCount);
            if(pressure>0){
                _roadPressure=Mathf.Max(_roadPressure,pressure);
                EndRoadScan(true);return;
            }
            if(!_roadHeld && ++_roadQuiet<12)return;
            int live=(int)Texture.streamingRendererCount;
            _roadPeak=Mathf.Max(_roadPeak,live);
            if(!_roadHeld){
                _roadBase=QualitySettings.streamingMipmapsRenderersPerFrame;
                _roadLevel=QualitySettings.GetQualityLevel();
                _roadTarget=ScanBudget(live,_roadBase);
                if(_roadTarget>=_roadBase){
                    _roadQuiet=0;_roadResume=Time.frameCount+120;return;
                }
                if(_roadRuns++==0)_roadFirst=Time.frameCount;
                QualitySettings.streamingMipmapsRenderersPerFrame=_roadTarget;
                _roadHeld=true;
            }else if(live<=0||ScanBudget(live,_roadBase)>_roadTarget){
                EndRoadScan(true);return;
            }
            if(stage==0)_cityFrames++;
            else if(stage==1)_mountainFrames++;
            else _forestFrames++;
        }

        void LateUpdate()
        {
            if(_roadHeld||VRRacing.Desktop.R164Course.PlayerStage<=2)RoadScan();
            if(_inBiosphere || _scanHeld)StreamWork();''')
finish()
(out/'Source/InputHashes.json').write_text(json.dumps(hashes,indent=2))
