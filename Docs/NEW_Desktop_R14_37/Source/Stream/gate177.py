"""Check the original additive scene's authored entry radii at sampled positions.
Pass the Assets directory, and optionally a Perf177... .log with a sibling _track.csv.
It does not load a game, retime samples, infer object identity or change the scene.
"""
from pathlib import Path
import sys,re,hashlib,csv,json,math
path=Path(sys.argv[1])/'Scenes'/'Ocean_Tunnel_Track.unity'
s=path.read_text('utf8')
idx=s[s.index('  entries:'):s.index('  checkInterval:')]
rows=re.findall(r'  - target: \{fileID: (\d+)\}\s+anchorPos: \{x: ([\d.-]+), y: ([\d.-]+), z: ([\d.-]+)\}\s+activateDistSq: ([\d.-]+)\s+isParticle: (\d+)',idx)
assert len(rows)==392==len(set(r[0] for r in rows))
radii=[math.sqrt(float(r[4])) for r in rows]
assert all(r>0 for r in radii)
info=dict(scene=path.name,sha256=hashlib.sha256(path.read_bytes()).hexdigest(),entries=len(rows),
    particles=sum(int(r[5]) for r in rows),minRadius=min(radii),maxRadius=max(radii))
if len(sys.argv)>2:
    p=Path(sys.argv[2])
    lines=p.read_text('utf8',errors='ignore')
    first=int(re.search(r'R161 EVENT ocean.waveStart f=(\d+)',lines)[1])
    last=int(re.search(r'R161 EVENT ocean.children f=(\d+)',lines)[1])
    records=list(csv.DictReader((p.parent/(p.stem+'_track.csv')).open()))
    positions=[(int(r['tick'])+1,*(float(r[k]) for k in ('x','y','z'))) for r in records if r['segment']=='5']
    window=[(f,x,y,z) for f,x,y,z in positions if first<=f<=last]
    anchors=[(float(r[1]),float(r[2]),float(r[3])) for r in rows]
    def close(pos,extra=0):
        return {i for i,a in enumerate(anchors) if math.dist(pos,a)<=radii[i]+extra}
    info['baseline']=p.stem
    info['firstFrame']=first;info['lastFrame']=last
    info['nearSamples']=[dict(frame=f,inRange=len(close((x,y,z))),withinBuffer=len(close((x,y,z),64))) for f,x,y,z in window]
    potential=set().union(*(close((x,y,z),64) for f,x,y,z in window))
    info['outsideAtEverySample']=len(rows)-len(potential)
    info['observedInRangeAlongRoute']=len(set().union(*(close((x,y,z)) for f,x,y,z in positions)))
    info['note']='Observed only at four-tick trajectory sample points, before filtering actor exclusions. Not a count of runtime activations.'
print(json.dumps(info,indent=2))
