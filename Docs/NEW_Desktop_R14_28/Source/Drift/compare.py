"""NEW R14.28. Compare matched 20 Hz scripted entries on the city approach.
Default: verify the archived summaries. --export DATA PREFIX: read the
original Old168Skid*/Last168Skid* CSV pairs and refresh summaries.
"""
from pathlib import Path
from statistics import mean
import csv,gzip,hashlib,io,math,sys

root=Path(__file__).resolve().parent
export=len(sys.argv)==4 and sys.argv[1]=='--export'
source=Path(sys.argv[2]) if export else root/'Trace'
prefix=sys.argv[3] if export else 'Last168'
assert prefix=='Last168',"Use the final Last168 trial set"
origins=[]
names=['812','V8','EV','Hyper','Pocket','Rally','Targa','Track','Widebody','PG86','S34','GMS']
if export: (root/'Trace').mkdir(exist_ok=True)

def read(slot,version,style):
    stem=('Old168' if version=='old' else prefix)+'Skid'+style+f'Car{slot:02d}'
    target=root/'Trace'/(stem+'_slide.csv.gz')
    if export:
        raw=(source/(stem+'_slide.csv')).read_bytes()
        assert 'ROUND BENCH done=True' in (source/(stem+'.log')).read_text('utf8',errors='ignore')
        target.write_bytes(gzip.compress(raw,mtime=0))
    raw=gzip.decompress(target.read_bytes())
    origins.append([target.stem,hashlib.sha256(raw).hexdigest()])
    text=raw.decode('utf8')
    data=[]
    for r in csv.DictReader(io.StringIO(text)):
        data.append({k:float(v) for k,v in r.items()})
    assert all(math.isfinite(x) for r in data for x in r.values()),stem
    assert data[-1]['turn']==3 and data[-1]['m']>=325
    assert all(abs(x['tick']-y['tick']-1)==0 for x,y in zip(data[1:],data))
    return data

def emit(name,header,rows):
    f=io.StringIO()
    w=csv.writer(f,lineterminator='\n')
    w.writerow(header.split())
    w.writerows(rows)
    file=root/name
    if export:file.write_bytes(f.getvalue().encode('utf8'))
    else:assert file.read_text('utf8')==f.getvalue(),name

def angle(r):return abs(r['slip'])
def sample(data,t):
    d=[r for r in data if r['turn']==t]
    assert all(r['age']==j for j,r in enumerate(d))
    assert len(d)>=20 and all(r['hb']==1 for r in d[:9])
    return d

def recovery(d,off):
    # The trigger frame is the first sample with the brake lifted.
    # Require three readings at or below 3 degrees, to reject zero crossings.
    for i in range(off,len(d)-2):
        if max(map(angle,d[i:i+3]))<=3:
            return round((i-off)*.05,2)
    return ''
def signed(v):return f'{v:.3f}'
rows=[];totals=[];first=[]
for slot,name in enumerate(names):
    for version in ['old','new']:
        coast=read(slot,version,'Coast')
        power=read(slot,version,'Power')
        # Until the throttle split, the first handbrake entry starts
        # from exactly the same vehicle state within each version.
        a,b=sample(coast,1),sample(power,1)
        assert all(abs(a[i][k]-b[i][k])<.002 for i in range(4) for k in ('speed','slip','yaw','side')),(slot,version)
        before=angle(a[9]);after=angle(b[9])
        first.append([slot,name,version,a[0]['speed'],signed(before),signed(after),signed(after-before)])
        cases=[('Coast',coast),('Power',power)]
        if version=='new':
            cases.extend((style,read(slot,version,style)) for style in ('Keys','Flick'))
        for style,data in cases:
            off=17 if style=='Flick' else 9
            for t in (1,2,3):
                d=sample(data,t)
                assert d[off]['hb']==0 and all(r['hb']==1 for r in d[:off])
                if style!='Flick':
                    assert all(r['pedal']==(0 if style=='Coast' else 1) for r in d[3:9])
                else:
                    assert all(r['pedal']==.55 and r['steer']*d[2]['steer']<0 for r in d[7:17])
                rows.append([slot,name,version,style,t,d[0]['speed'],d[off]['speed'],signed(angle(d[off])),
                    signed(max(map(angle,d[1:off+1]))),recovery(d,off),signed(max(abs(r['side']) for r in d))])
            totals.append([slot,name,version,style,signed(max(map(angle,data))),
                signed(max(abs(r['side']) for r in data)),signed(max(abs(r['yaw']) for r in data)),
                int(data[-1]['entry']),int(data[-1]['catch']),int(data[-1]['transfer'])])
emit('TraceSources.csv','source sha256',origins)
emit('Turns.csv','slot car version input turn entry_kmh release_kmh release_abs_deg hold_peak_deg stable_s max_offset_m',rows)
emit('Pedal.csv','slot car version entry_kmh coast_deg power_deg difference_deg',first)
emit('Runs.csv','slot car version input peak_deg offset_m max_yaw_dps entries catches transfers',totals)
print(len(totals),'runs',len(rows),'turns')
for version in ['old','new']:
    b=[float(q[6]) for q in first if q[2]==version]
    p=[q for q in totals if q[2]==version and q[3]=='Power']
    print(version,'mean pedal delta',signed(mean(b)),'positive',sum(x>0 for x in b),
          'mean peak offset',signed(mean(float(q[5]) for q in p)),'max offset',max(float(q[5]) for q in p))
