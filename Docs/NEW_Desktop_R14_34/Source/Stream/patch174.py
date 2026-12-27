from pathlib import Path
import sys,hashlib,json
base=Path(sys.argv[1])/'Assets'
d=Path(__file__).resolve().parents[1]
out=d/'Assets'
hashes={}
def load(rel):
    global file,src,source
    file=Path(rel)
    source=(base/file).read_bytes()
    src=source.decode('utf8').replace('\r\n','\n')
def sub(a,b):
    global src
    assert src.count(a)==1,a
    src=src.replace(a,b)
def save():
    data=src.replace('\n','\r\n' if b'\r\n' in source else '\n').encode()
    assert data!=source and src.count('{')==src.count('}')
    hashes[file.as_posix()]={'before':hashlib.sha256(source).hexdigest(),'after':hashlib.sha256(data).hexdigest()}
    (out/file).parent.mkdir(parents=True,exist_ok=True)
    (out/file).write_bytes(data)
    print(file)
load('_Game/Environment/NewTrack/BridgeExt/Shaders/BridgeSea.shader')
# Do the aperture test after derivative capture, before lighting.
a=src.index('                // ★ 海底玻璃隧道穿水口')
b=src.index('                float3 col = lerp(dayCol, nightCol',a)
cut=src[a:b]
src=src[:a]+src[b:]
a=src.index('                    // 计算每个屏幕像素')
b=src.index('                    // 3 层连续',a)
foot=src[a:b].replace('                    ', '                ')
src=src[:a]+src[b:]
sub('                float2 d2   = p.xz - cam.xz;','''                // R14.34. ZWrite is off and the pass uses SrcAlpha. A fully
                // transparent surface contributes nothing. Compute derivatives
                // before the eye-dependent tunnel aperture rejects fragments.
                UNITY_BRANCH if(_Alpha<=0.0)return half4(0,0,0,0);
'''+foot+cut+'''                float2 d2   = p.xz - cam.xz;''')
for band in ('Large','Mid','Fine'):
    line=next(line for line in src.splitlines() if 'float swell'+band+' =' in line)
    value=line.split(' = ',1)[1]
    sub(line,'                    float swell'+band+' = 0.0;\n                    UNITY_BRANCH if(atten'+band+'>0.0)swell'+band+' = '+value)
sub('                    if (_WaterSparkle > 0.001)','                    UNITY_BRANCH if (_WaterSparkle > 0.001 && attenMid > 0.0)')
a=src.index('                    float3 horizDir')
b=src.index('                    // 温和肩部压缩',a)
sub(src[a:b],'''                    // Skip the second ring evaluation inside the horizon
                    // fade radius, where its contribution is exactly zero.
                    UNITY_BRANCH if(far>0.0)
                    {
'''+''.join('    '+line+'\n' for line in src[a:b].splitlines() if line.strip())+'                    }\n\n')
save()
load('_Game/Environment/OceanTunnel/Scripts/OceanTunnelStreamer.cs')
sub('''        readonly List<HeadlightSnapshot> _playerHeadlights = new List<HeadlightSnapshot>();''','''        readonly List<HeadlightSnapshot> _playerHeadlights = new List<HeadlightSnapshot>(16);
        readonly List<Light> _candidateSpots = new List<Light>(16);
        Transform _indexedCar;
        PG.CarLighting _indexedLighting;''')
sub('''            if (_loadDone && !_staggerStarted && VRRacing.Desktop.R164Course.PlayerStage != 6 && alongFromD > 640f''','''            // Gather references on the straight, without changing the state
            // of a single lamp. Capture original settings only at handover.
            if (_loadDone && autoHeadlightsUnderwater && _indexedCar!=player &&
                VRRacing.Desktop.R164Course.PlayerStage==5 && alongFromD>415f)
                IndexPlayerLamps();
            if (_loadDone && !_staggerStarted && VRRacing.Desktop.R164Course.PlayerStage != 6 && alongFromD > 640f''')
sub('''            VRRacing.Desktop.R161Trace.End("ocean.waveStart",VRRacing.Desktop.R161Trace.Now,_queued);
            for(int i=0;i<_underwaterBatches.Count;i++){
                var root=_underwaterBatches[i];
                if(!root||root.activeSelf)continue;
                root.SetActive(true);
                yield return null;
                if(token!=_dive)yield break;
            }
            int at=0,frames=0;''','''            VRRacing.Desktop.R161Trace.End("ocean.waveStart",VRRacing.Desktop.R161Trace.Now,_queued);
            int at=0,frames=0;
            double rootPeak=0;
            for(int i=0;i<_underwaterBatches.Count;i++){
                var root=_underwaterBatches[i];
                if(!root||root.activeSelf)continue;
                var begin=System.Diagnostics.Stopwatch.GetTimestamp();
                root.SetActive(true);
                // R14.34. Spread the first rocks and coral cells over the
                // empty parent frames. Preserve distance order, the original
                // waterline gate and the independent escort activation frame.
                if(i>0 && i<4){
                    int end=Mathf.Min(at+3,_pending.Count);
                    while(at<end && System.Diagnostics.Stopwatch.GetTimestamp()-begin<System.Diagnostics.Stopwatch.Frequency/4600){
                        var g=_pending[at].go;
                        if(g && (!g.transform.parent || !g.transform.parent.gameObject.activeInHierarchy))break;
                        _pending[at++]=default;
                        if(g)g.SetActive(true);
                    }
                }
                rootPeak=System.Math.Max(rootPeak,1000000.0*(System.Diagnostics.Stopwatch.GetTimestamp()-begin)/System.Diagnostics.Stopwatch.Frequency);
                yield return null;
                if(token!=_dive)yield break;
            }
            int early=at;''')
sub('''            VRRacing.Desktop.R161Trace.End("ocean.children",VRRacing.Desktop.R161Trace.Now,at);''','''            VRRacing.Desktop.R161Trace.End("ocean.children",VRRacing.Desktop.R161Trace.Now,at);
            VRRacing.Desktop.R161Trace.End("ocean.early",VRRacing.Desktop.R161Trace.Now,early);
            VRRacing.Desktop.R161Trace.End("ocean.rootPeakUs",VRRacing.Desktop.R161Trace.Now,(int)rootPeak);''')
sub('''        void SnapshotAtmosphere()
        {''','''        // R14.34. Keep one stable URP sun through the glass canopy. On this
        // route the surface key previously reached zero at the same frame
        // that the unshadowed ocean directional became the new main light.
        // Preserve the authored endpoints and use an intensity-weighted
        // interpolation of light colour and direction between them.
        Light _key;
        Quaternion _dayRotation,_reefRotation;
        Color _dayColor,_reefColor;
        float _dayIntensity,_dayShadow,_lastT=-1f,_lastDepth=-1f;
        bool _linear,_atDepth;

        void BindKey(){
            var sun=RenderSettings.sun;
            if(!_hasBridgeIndex || !sun || !sun.isActiveAndEnabled || sun.intensity<=0 ||
               !_oceanDirLight || _oceanDirLight==sun || _oceanDirLight.enabled ||
               sun.type!=LightType.Directional || _oceanDirLight.type!=LightType.Directional ||
               sun.transform.childCount!=0 || sun.cullingMask!=_oceanDirLight.cullingMask ||
               !_surface.Contains(sun) || sun.cookie || _oceanDirLight.cookie)return;
            _key=sun;
            _dayRotation=sun.transform.rotation;
            _reefRotation=Quaternion.FromToRotation(sun.transform.forward,_oceanDirLight.transform.forward)*_dayRotation;
            _dayColor=sun.color;
            _reefColor=_oceanDirLight.color;
            _linear=QualitySettings.activeColorSpace==ColorSpace.Linear;
            _dayIntensity=sun.intensity;
            _dayShadow=sun.shadowStrength;
        }

        void RestoreKey(){
            if(_key){
                _key.transform.rotation=_dayRotation;
                _key.color=_dayColor;
                _key.intensity=_dayIntensity;
                _key.shadowStrength=_dayShadow;
            }
            _key=null;_lastT=_lastDepth=-1f;_atDepth=false;
        }

        void TransferKey(float t,float depth){
            float sea=Mathf.Lerp(oceanLightMidIntensity,oceanLightAbyssIntensity,depth)*t;
            float level=_dayIntensity*(1f-t)+sea;
            float mix=level>1e-6f?sea/level:t;
            if(_lastT!=t){
                _key.transform.rotation=Quaternion.Slerp(_dayRotation,_reefRotation,mix);
                _key.color=t>=1?_reefColor:t<=0?_dayColor:(_linear?
                    Color.Lerp(_dayColor.linear,_reefColor.linear,mix).gamma:
                    Color.Lerp(_dayColor,_reefColor,mix));
                // The original underwater directional has no cast shadows.
                // Preserve that look without switching light or shadow type.
                _key.shadowStrength=_dayShadow*(1f-mix);
            }
            _key.intensity=level;
        }

        void SnapshotAtmosphere()
        {
            BindKey();
            VRRacing.Desktop.R161Trace.End("ocean.sharedKey",VRRacing.Desktop.R161Trace.Now,_key?1:0);''')
sub('''        void ApplyUnderwaterBiosphere(float t, float dT)
        {
            Material activeSky''','''        void ApplyUnderwaterBiosphere(float t, float dT)
        {
            if(_key && (!_key.isActiveAndEnabled || RenderSettings.sun!=_key))RestoreKey();
            if(!_atDepth && t>=1f){
                _atDepth=true;
                VRRacing.Desktop.R161Trace.End("ocean.fullDepth",VRRacing.Desktop.R161Trace.Now,_key?1:0);
            }
            // No repeated ambient-probe invalidation on the long flat portions.
            // Lamp circuits and the moving car still update on every frame.
            if(_key && t==_lastT && dT==_lastDepth && _singleSky &&
               _linkedSky && RenderSettings.skybox==_linkedSky){
                if(autoHeadlightsUnderwater && t>.12f)ApplyPlayerHeadlights(t,dT);
                return;
            }
            Material activeSky''')
sub('''                    if (l != null && l.type == LightType.Directional && l.gameObject.name != "Ocean_DirectionalLight" && l.enabled)''','''                    if (l != null && l!=_key && l.type == LightType.Directional && l!=_oceanDirLight && l.enabled)''')
sub('''            if (_oceanDirLight != null)
            {
                if (t > 0.02f''','''            if (_key)TransferKey(t,dT);
            else if (_oceanDirLight != null)
            {
                if (t > 0.02f''')
sub('''            if (autoHeadlightsUnderwater && t > 0.12f)''','''            _lastT=t;_lastDepth=dT;
            if (autoHeadlightsUnderwater && t > 0.12f)''')
sub('''        void ApplyPlayerHeadlights(float t, float dT)''','''        void IndexPlayerLamps(){
            double begin=VRRacing.Desktop.R161Trace.Now;
            _indexedCar=player;
            _indexedLighting=player.GetComponentInChildren<PG.CarLighting>(true);
            player.GetComponentsInChildren(true,_candidateSpots);
            VRRacing.Desktop.R161Trace.End("ocean.lampIndex",begin,_candidateSpots.Count);
        }

        void ApplyPlayerHeadlights(float t, float dT)''')
sub('''                _playerCarLighting = player.GetComponentInChildren<PG.CarLighting>(true);

                var spots = player.GetComponentsInChildren<Light>(true);
                for (int i = 0; i < spots.Length; i++)
                {
                    var l = spots[i];''','''                if(_indexedCar!=player)IndexPlayerLamps();
                _playerCarLighting=_indexedLighting;
                for (int i = 0; i < _candidateSpots.Count; i++)
                {
                    var l = _candidateSpots[i];''')
sub('''        void ExitBiosphereRestore()
        {
            RestorePlayerHeadlights();''','''        void ExitBiosphereRestore()
        {
            RestoreKey();
            RestorePlayerHeadlights();''')
sub('''        void OnDisable()
        {
            RestoreUploadBudget();''','''        void OnDisable()
        {
            if(_hasSnapshot)ExitBiosphereRestore();
            RestoreUploadBudget();''')
save()
(d/'Source'/'InputHashes.json').write_text(json.dumps(hashes,indent=2)+'\n','utf8')
