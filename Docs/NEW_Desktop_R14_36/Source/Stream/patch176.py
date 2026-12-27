from pathlib import Path
import hashlib,json,sys
root=Path(sys.argv[1])
d=Path(__file__).resolve().parents[1]
p=Path('Assets/_Game/Environment/OceanTunnel/Scripts/OceanTunnelStreamer.cs')
before=(root/p).read_bytes()
assert hashlib.sha256(before).hexdigest()=='312911356885017aa1459d1cd71925545822075f7e299fa404e44fd05e2810d4'
s=before.decode('utf8').replace('\r\n','\n')
def sub(src,dst):
    global s
    assert s.count(src)==1,src
    s=s.replace(src,dst)
sub('''        void LateUpdate()
        {''','''        // NEW R14.36. Budget only the renderer scan in a settled desktop
        // dive. Do not change texture residency, quality, upload bandwidth,
        // memory limits, camera selection or the gate into the next scene.
        int _scanOriginal,_scanTarget,_scanLevel,_scanPopulation;
        int _scanFirst,_scanLast,_scanQuiet,_scanReason;
        bool _scanHeld,_scanAttempted,_scanReported;
        int _scanRuns,_scanEndA,_scanBeginB,_scanEndB,_scanBeginC;
        int _scanPeak,_scanBacklog,_scanLoadStops,_scanSizeStops;

        static int ScanBudget(int population,int baseline){
            if(baseline<=256 || population<=0)return baseline;
            // At the sampled renderer population, add at most five frames
            // per full scan. Round up in groups of 16, retaining at least half
            // the project's existing throughput even for a small scene.
            int passes=(population+baseline-1)/baseline;
            int required=(population+passes+4)/(passes+5);
            int limit=Mathf.Max((baseline+1)/2,Mathf.Max(256,required));
            return Mathf.Min(baseline,((limit+15)/16)*16);
        }

        void EndScan(int reason){
            if(!_scanHeld)return;
            _scanHeld=false;
            _scanLast=Time.frameCount;
            if(_scanRuns==1)_scanEndA=_scanLast;
            else if(_scanRuns==2)_scanEndB=_scanLast;
            _scanQuiet=0;
            _scanReason=reason;
            // A quality switch or external override owns its new value.
            if(QualitySettings.GetQualityLevel()==_scanLevel &&
               QualitySettings.streamingMipmapsRenderersPerFrame==_scanTarget){
                QualitySettings.streamingMipmapsRenderersPerFrame=_scanOriginal;
            }else _scanReason=4;
        }

        void ReportScan(){
            if(_scanReported || !_scanAttempted || VRRacing.Desktop.R161Trace.Now<=0)return;
            _scanReported=true;
            // Probe only, after the measured gameplay. No synchronous logging
            // in the waterline, budgeting or scene handoff frames.
            Debug.Log(System.FormattableString.Invariant($"R176 STREAM first={_scanFirst} last={_scanLast} baseline={_scanOriginal} target={_scanTarget} population={_scanPopulation} reason={_scanReason} restored={QualitySettings.streamingMipmapsRenderersPerFrame} runs={_scanRuns} endA={_scanEndA} beginB={_scanBeginB} endB={_scanEndB} beginC={_scanBeginC} peakPopulation={_scanPeak} peakPending={_scanBacklog} queueStops={_scanLoadStops} sizeStops={_scanSizeStops}"));
        }

        void StreamWork(){
            // Only a real pressure event can be retried. XR, level changes,
            // relocation and the approach to the portal are terminal exits.
            bool retry=_scanAttempted && !_scanHeld;
            if(retry && (_scanReason!=5 || _scanRuns>=3))return;
            if(!_inBiosphere || !_staggerDone || !player || !VRRacing.Desktop.R164Course.Ready ||
               VRRacing.Desktop.R164Course.PlayerStage!=5 || VRRacing.Desktop.R164Course.Relocated){
                if(retry)_scanReason=2;
                EndScan(2);_scanQuiet=0;return;
            }
            float station=VRRacing.Desktop.R164Course.PlayerMetres;
            if(station<VRRacing.Desktop.R164Course.Start(5)+1020f ||
               station>=VRRacing.Desktop.R164Course.End(5)-100f){
                if(retry)_scanReason=1;
                EndScan(1);_scanQuiet=0;return;
            }
            if(Application.platform!=RuntimePlatform.WindowsPlayer ||
               UnityEngine.XR.XRSettings.isDeviceActive || !QualitySettings.streamingMipmapsActive ||
               Time.unscaledDeltaTime>.075f){
                if(retry)_scanReason=3;
                EndScan(3);_scanQuiet=0;return;
            }
            if(_scanHeld){
                if((Time.frameCount&7)!=0)return;
                if(QualitySettings.GetQualityLevel()!=_scanLevel ||
                   QualitySettings.streamingMipmapsRenderersPerFrame!=_scanTarget){
                    EndScan(4);return;
                }
                int pressure=Mathf.Max((int)Texture.streamingTexturePendingLoadCount,(int)Texture.streamingTextureLoadingCount);
                int population=(int)Texture.streamingRendererCount;
                _scanPeak=Mathf.Max(_scanPeak,population);
                _scanBacklog=Mathf.Max(_scanBacklog,pressure);
                // A growing population is normal as more reef groups appear.
                // Keep the budget while it still satisfies the full scan bound.
                // An actual queue spike still returns to the baseline at once.
                if(pressure>12){_scanLoadStops++;EndScan(5);}
                else if(ScanBudget(population,_scanOriginal)>_scanTarget){
                    _scanSizeStops++;EndScan(5);
                }
                return;
            }
            if(retry){
                // Stay on the original throughput for at least 48/96 frames,
                // then require 16 quiet frames. Never override another owner.
                if(Time.frameCount-_scanLast<48*_scanRuns)return;
                if(station>=VRRacing.Desktop.R164Course.End(5)-300f)return;
                if(QualitySettings.GetQualityLevel()!=_scanLevel ||
                   QualitySettings.streamingMipmapsRenderersPerFrame!=_scanOriginal){
                    _scanReason=4;return;
                }
            }
            if(Texture.streamingTexturePendingLoadCount!=0 || Texture.streamingTextureLoadingCount!=0){
                _scanQuiet=0;
                return;
            }
            if(++_scanQuiet<(retry?16:8))return;
            _scanAttempted=true;
            _scanLevel=QualitySettings.GetQualityLevel();
            _scanOriginal=QualitySettings.streamingMipmapsRenderersPerFrame;
            int live=(int)Texture.streamingRendererCount;
            int target=ScanBudget(live,_scanOriginal);
            if(target>=_scanOriginal){
                if(!retry){_scanTarget=target;_scanPopulation=live;}
                _scanReason=6;return;
            }
            _scanPopulation=live;_scanTarget=target;
            _scanPeak=Mathf.Max(_scanPeak,live);
            QualitySettings.streamingMipmapsRenderersPerFrame=_scanTarget;
            _scanHeld=true;
            ++_scanRuns;
            if(_scanRuns==1)_scanFirst=Time.frameCount;
            else if(_scanRuns==2)_scanBeginB=Time.frameCount;
            else _scanBeginC=Time.frameCount;
        }

        void LateUpdate()
        {
            if(_inBiosphere || _scanHeld)StreamWork();''')
sub('''        void OnDisable()
        {
            if(_hasSnapshot)''','''        void OnDisable()
        {
            EndScan(2);
            ReportScan();
            if(_hasSnapshot)''')
sub('''        void ExitBiosphereRestore()
        {
            RestoreKey();''','''        void ExitBiosphereRestore()
        {
            EndScan(2);_scanQuiet=0;
            RestoreKey();''')
sub('''        void OnApplicationQuit()
        {
            ExitBiosphereRestore();''','''        void OnApplicationQuit()
        {
            EndScan(2);
            ReportScan();
            ExitBiosphereRestore();''')
sub('''                h.Light.intensity = Mathf.Max(h.OrigIntensity, beamIntensity);
                h.Light.range = Mathf.Max(h.OrigRange, underwaterHeadlightRange);
                h.Light.color = underwaterHeadlightColor;''','''                // A stable beam must not invalidate the same light every
                // frame. Keep the live readback so external switches and
                // actual depth changes still get the original final values.
                float intensity=Mathf.Max(h.OrigIntensity,beamIntensity);
                float range=Mathf.Max(h.OrigRange,underwaterHeadlightRange);
                if(h.Light.intensity!=intensity)h.Light.intensity=intensity;
                if(h.Light.range!=range)h.Light.range=range;
                if(!h.Light.color.Equals(underwaterHeadlightColor))h.Light.color=underwaterHeadlightColor;''')
assert s.count('{')==s.count('}')
new=s.replace('\n','\r\n' if b'\r\n' in before else '\n').encode()
(d/p).parent.mkdir(parents=True,exist_ok=True)
(d/p).write_bytes(new)
r={'file':p.as_posix(),'before':hashlib.sha256(before).hexdigest(),'after':hashlib.sha256(new).hexdigest()}
(d/'Source/InputHashes.json').write_text(json.dumps(r,indent=2)+'\n','utf8')
print(r)
