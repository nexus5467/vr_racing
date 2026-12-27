"""Recheck per-wheel samples from the game. No synthetic road rows."""
import statistics
import csv,hashlib,io,sys,gzip,re,math
from pathlib import Path
root=Path(__file__).resolve().parent
export='--export' in sys.argv
source=Path(sys.argv[1]).resolve() if export else root/'Samples'
def csvtext(columns,rows):
    blob=io.StringIO(newline='')
    w=csv.writer(blob,lineterminator='\n')
    w.writerow(columns.split())
    w.writerows(rows)
    return blob.getvalue()
def write(name,text):
    if export:(root/name).write_bytes(text.encode('utf8'))
    else:assert text==(root/name).read_text('utf-8-sig'),name

def smooth(a,b,v):
    x=max(0,min(1,(v-a)/(b-a)))
    return x*x*(3-2*x)

profiles=[list(map(float,t.replace('f','').split(','))) for t in re.findall(r'new Setup\(([0-9.,f]+)\)',(root/'R169Thermal.cs.txt').read_text('utf8'))]
assert len(profiles)==12
balance=[]
stops=[]
def residuals(stem,corners):
    slot=int(re.search(r'Car(\d+)_heat',stem)[1])
    tyreJ,frontJ,duct,_,_=profiles[slot]
    tread=[];rotor=[]
    for i,seq in enumerate(corners):
        discJ=frontJ*(.78 if i>=2 else 1)
        for a,b in zip(seq,seq[1:]):
            if not (a['ground'] and b['ground'] and b['tick']==a['tick']+1):continue
            mean=lambda k:.5*(a[k]+b[k])
            t=mean('tyre');c=mean('disc');v=min(95,mean('kmh')/3.6)
            # 20 Hz trapezoidal approximation to the signed heat balance,
            # separately reconstructed from the 120 Hz controller data.
            bridge=1.8*(c-t)
            tq=min(42000,mean('treadW'))+bridge-(9+.68*v)*(t-22)
            dq=.88*min(320000,mean('brakeW'))-bridge-((9+1.17*v)*duct+.000035*c*c)*(c-22)
            tread.append(abs(b['tyre']-a['tyre']-.05*tq/tyreJ))
            rotor.append(abs(b['disc']-a['disc']-.05*dq/discJ))
    assert len(tread)>100
    summary=lambda a:[round(i,6) for i in (statistics.median(a),statistics.quantiles(a,n=100,method='inclusive')[94],max(a))]
    balance.append([stem,len(tread),*summary(tread),*summary(rotor)])
    if stem.startswith('Heat169Brake'):
        brake=[]
        for j,v in enumerate(corners[0]):
            if j and v['m']<corners[0][j-1]['m']-100:break
            if v['brake']>.30:
                if not brake or j-brake[-1][-1]>8:brake.append([])
                brake[-1].append(j)
        for num,group in enumerate(brake,1):
            start,end=group[0],group[-1]
            a=corners[0][start];b=corners[0][end]
            stops.append([stem,num,int(a['tick']),int(b['tick']),a['kmh'],b['kmh'],a['disc'],b['disc'],corners[2][start]['disc'],corners[2][end]['disc']])
def describe(path):
    blob=path.read_bytes()
    if path.suffix=='.gz':blob=gzip.decompress(blob)
    stem=path.name.removesuffix('.gz')
    filehash=hashlib.sha256(blob).hexdigest()
    rows=list(csv.DictReader(io.StringIO(blob.decode('utf-8-sig'))))
    assert rows and len(rows)%4==0,path
    assert set('tick m kmh id ground slip side long load tyre disc grip brake fade glow brakeW treadW'.split())<=set(rows[0]),rows[0]
    corners=[[] for i in range(4)]
    wheels=[]
    for item in rows:
        q={key:(1.0 if v=='True' else 0.0 if v=='False' else float(v)) for key,v in item.items()}
        assert all(math.isfinite(v) for v in q.values())
        assert q['id'] in range(4) and q['ground'] in (0,1)
        assert 0<=q['slip']<=1 and -1<=q['side']<=1 and -1<=q['long']<=1
        assert 22<=q['tyre']<=174 and 22<=q['disc']<=935
        assert .891<=q['grip']<=1.0101 and .849<=q['fade']<=1
        assert min(q['brakeW'],q['treadW'],q['load'])>=0 and 0<=q['brake']<=1
        assert not (q['ground']==0 and any(q[k]>0 for k in ['slip','brake','load','brakeW','treadW']))
        heat=.38*smooth(90,450,q['disc'])+.62*smooth(450,815,q['disc'])
        assert abs(q['glow']-heat)<.0025,(q,heat)
        c=corners[int(q['id'])]
        if c:
            assert q['tick']>c[-1]['tick']
            assert abs(q['grip']-c[-1]['grip'])<=.037*(q['tick']-c[-1]['tick'])*.05+.002
            assert abs(q['fade']-c[-1]['fade'])<=.062*(q['tick']-c[-1]['tick'])*.05+.002
        c.append(q)
    for i,c in enumerate(corners):
        assert len(c)*4==len(rows)
        assert [q['tick'] for q in c]==[q['tick'] for q in corners[0]]
        value=lambda k:max(q[k] for q in c)
        cold=lambda k:min(q[k] for q in c)
        top=max(c,key=lambda q:q['disc'])
        peak=max(c,key=lambda q:q['tyre'])
        worst=max(c,key=lambda q:q['slip'])
        highest=sum(q['slip']>=.245 for q in c)
        wheels.append([stem,('FL','FR','RL','RR')[i],len(c),sum(int(q['ground']) for q in c),
          highest,value('slip'),int(worst['tick']),c[0]['tyre'],value('tyre'),int(peak['tick']),c[-1]['tyre'],
          c[0]['disc'],value('disc'),int(top['tick']),c[-1]['disc'],value('glow'),cold('grip'),value('grip'),
          cold('fade'),value('brakeW'),value('treadW'),sum(q['disc']>=450 for q in c)])
    residuals(stem,corners)
    if export:
        (root/'Samples').mkdir(exist_ok=True)
        (root/'Samples'/(stem+'.gz')).write_bytes(gzip.compress(blob,compresslevel=6,mtime=0))
    return [stem,filehash,len(rows)],wheels

if export:paths=[source/(k+'_heat.csv') for k in sys.argv[sys.argv.index('--export')+1:]]
else:paths=list(source.glob('*_heat.csv.gz'))
assert len(paths)>0
info=[];measurements=[]
for file in sorted(paths):
    line,data=describe(file)
    info.append(line)
    measurements.extend(data)
write('BridgeStops.csv',csvtext('file interval beginTick endTick beginKmh endKmh FLdiscBeginC FLdiscEndC RLdiscBeginC RLdiscEndC',stops))
write('RoadBalance.csv',csvtext('file pairs tyreMedianC tyreP95C tyreMaxC discMedianC discP95C discMaxC',balance))
write('InputHashes.csv',csvtext("file sha256 rows",info))
write('Road.csv',csvtext("file corner samples onRoad slipSamples peakSlip slipTick firstTyreC maxTyreC tyreTick lastTyreC firstDiscC maxDiscC discTick lastDiscC maxMaterialHeat minGrip maxGrip minBrakeScale peakBrakeWatts peakTreadWatts discAbove450",measurements))
print(f"PASS {len(paths)} archived runs / {sum(v[2] for v in info)} corner samples. Checked signatures, field limits, ungrounded gating, glow curve and feedback slew.")
