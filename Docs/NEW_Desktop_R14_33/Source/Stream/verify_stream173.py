"""R14.33 stream verification. Run from Python 3.10+ on a mirrored Assets tree
and/or with one or more full R160 probe .log/.csv pairs."""
from pathlib import Path
import argparse, csv, gzip, io, re, statistics

def verify_assets(assets):
    base=assets/'_Game/Environment'
    deck=base/'NewTrack/BridgeExt'
    ocean=base/'OceanTunnel'
    skill=(ocean/'Scripts/OceanTunnelStreamer.cs').read_text('utf8')
    bridge=(deck/'Scripts/BridgeSceneStreamer.cs').read_text('utf8')
    a=(deck/'Shaders/BridgeSky.shader').read_text('utf8')
    c=(deck/'Shaders/BridgeSkyCommon.hlsl').read_text('utf8')
    b=(ocean/'Shaders/OceanUnderwaterSky.shader').read_text('utf8')
    shared=(ocean/'Shaders/R173Submerged.hlsl').read_text('utf8')
    for src in [skill,bridge,a,b,c,shared]:
        assert src.count('{')==src.count('}')
    for src in [a,b]:
        assert 'UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX' in src
        assert 'R173Submerged.hlsl' in src and 'Submerged173(normalize(i.dir)' in src
    assert 'if(_Dive173>=0.0)' in a and 'Float) = -1' in a
    assert 'SetFloat(WaterMode,-1f)' in skill
    uniforms=set(re.findall(r'_[A-Za-z][a-zA-Z0-9]*',shared)) - {'_Time','_R173','_SUBMERGED','_Depth'}
    assert len(uniforms)==10,uniforms
    for name in uniforms:
        for src in [skill,a,b,c]:assert name in src,name
    assert 'PrepareSky();' in skill and '_singleSky=_linkedSky && _snapSky==_linkedSky' in skill
    assert 'EntryDistance(t,eye)' in skill and 'child.TransformPoint(mesh.bounds.center)' in skill
    assert 'PlanWave(true)' in skill and 'PlanWave(false)' in skill
    assert 'foreach(var item in _pending)if(item.go)item.go.SetActive(true)' in skill
    assert 'RestoreWave();' in skill and 'token!=_dive' in skill
    assert 'if(full && _fullSky && _runtimeBridgeSky' in bridge
    print('Shared sky properties:',len(uniforms),'; both stereo paths and queue restoration present')
    scene=assets/'Scenes/Ocean_Tunnel_Track.unity'
    if scene.is_file():
        s=scene.read_text('utf8')
        origins=re.findall(r'm_Name: ((?:Corals|Rocks)_Cell_\S+)[\s\S]*?m_LocalPosition: ({[^}]+})',s)
        at_origin=sum(p=='{x: 0, y: 0, z: 0}' for _,p in origins)
        assert at_origin>0
        print('Exported static coral/rock cells with a zero pivot:',at_origin,'of',len(origins))
def verify_log(path,baseline=False):
    s=path.read_text('utf8',errors='ignore')
    assert 'ROUND BENCH done=True' in s and 'Exception:' not in s and 'Shader error' not in s
    events={}
    for line in s.splitlines():
        if line.startswith('R161 EVENT '):
            name=line.split()[2]
            attrs=dict(p.split('=',1) for p in line.split() if '=' in p)
            events[name]=(int(attrs['f']),int(attrs['count']),float(attrs['ms']))
    def frame(k):return events[k][0]
    def n(k):return events[k][1]
    assert n('ocean.plan')==n('ocean.children')>0
    assert n('ocean.exitIndex')>=n('ocean.cut')>0
    assert frame('bridge.prepared')<frame('bridge.swap')<frame('ocean.plan')<frame('ocean.cut')
    print(path.name)
    for k in ('bridge.core','bridge.primed','ocean.primed','ocean.planSlices','ocean.planPeakUs','ocean.waveFrames','ocean.peakMicroseconds','ocean.children','ocean.keepSky'):
        if k in events:print('  ',k,n(k),'frame',frame(k))
    if not baseline:
        assert n('bridge.core')>0 and n('ocean.keepSky')==1 and n('ocean.planSlices')>1
        assert n('ocean.waveStart')==n('ocean.plan')
        assert frame('ocean.plan')<frame('ocean.waveStart')<=frame('ocean.waterline')<=frame('ocean.keepSky')<=frame('ocean.cut')
    tcsv=path.with_suffix('.csv')
    if tcsv.exists():raw=tcsv.read_text('ascii')
    else:raw=gzip.decompress(tcsv.with_suffix('.csv.gz').read_bytes()).decode('ascii')
    rows=list(csv.DictReader(io.StringIO(raw)))
    for title,stage,minimum,maximum in [('Bridge',4,0,10000),('Entry ramp',5,280,569),('Dive',5,570,950),('Ocean',5,0,10000)]:
        section=[r for r in rows if int(r['stage'])==stage and minimum<=int(r['metres'])<=maximum]
        wall=[float(r['wall_ms']) for r in section]
        p=statistics.quantiles(wall,n=100,method='inclusive')
        print('  ',title,'n',len(wall),'P95 %.3f P99 %.3f max %.3f at %sm'%(p[94],p[98],max(wall),section[wall.index(max(wall))]['metres']))
if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--assets',type=Path)
    parser.add_argument('--baseline',action='store_true',help='R14.32 log format without new events')
    parser.add_argument('logs',type=Path,nargs='*')
    args=parser.parse_args()
    if args.assets:verify_assets(args.assets)
    for log in args.logs:verify_log(log,args.baseline)
    if not (args.logs or args.assets):parser.error('Supply --assets or one or more replay logs')
