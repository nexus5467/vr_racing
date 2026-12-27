"""Report on three matched R162Probe rear-contact trials, or re-check the bundled excerpts."""
import csv
import gzip
import re
import sys
from pathlib import Path

here=Path(__file__).resolve().parent
raw=Path(sys.argv[1]) if len(sys.argv)>1 else None
prefix=sys.argv[2] if len(sys.argv)>2 and sys.argv[2]!='--export' else 'ShipRun167'
cols='tick kmh steer slip yaw heading front rear offset contact command saves'.split()
runs={}
log=[]
samples=[]
if not raw:
    with (here/'Rear.csv').open(encoding='utf-8') as f:
        samples=list(csv.DictReader(f))
    log=(here/'Rear.txt').read_text(encoding='utf-8').splitlines()

for mode,start in [('Neutral',12),('Counter',2),('EarlyCounter',1)]:
    if raw:
        label=prefix+'Wild'+mode+'RearPark'
        bundled=(raw/'Reports').is_dir() and (raw/'QA').is_dir()
        logs=raw/'Reports'/(label+'.txt') if bundled else raw/(label+'.log')
        lines=logs.read_text(encoding='utf-8',errors='replace').splitlines()
        for tag in ['R167 STRIKE','R167 ROAD']:
            message=next(line for line in lines if tag in line)
            log.append(mode+' '+message[message.index(tag):])
    def fields(tag):
        line=next(line for line in log if line.startswith(mode+' R167 '+tag))
        return {k:float(v) for k,v in re.findall(r'(\w+)=(-?[\d.]+)',line)}
    hit,road=fields('STRIKE'),fields('ROAD')
    tick=int(hit['tick'])
    if raw:
        source=raw/'QA'/(label+'_pilot.csv.gz') if bundled else raw/(label+'_pilot.csv')
        reader=gzip.open if bundled else open
        with reader(source,'rt',encoding='utf-8-sig') as f:
            for row in csv.DictReader(f):
                if tick-2<=int(row['tick'])<=tick+20:
                    samples.append({'mode':mode,**{col:row[col] for col in cols}})
    rows={int(row['tick'])-tick:{col:float(row[col]) for col in cols} for row in samples if row['mode']==mode}
    assert set(rows)==set(range(-2,21))
    assert all(rows[i]['contact']==rows[0]['contact'] for i in range(21))
    assert rows[-1]['contact']<rows[0]['contact']
    for i in range(12):
        expected=rows[i]['command'] if start<=i<6 else 0.
        assert abs(rows[i]['steer']-expected)<.00002
    assert road['settled']>0 and road['first']==tick
    runs[mode]=(hit,road,rows)
    t99=next(i*.05 for i in range(2,21) if rows[i]['rear']>=.99)
    lost=sum(1-rows[i]['rear'] for i in range(12))*.05
    road.update(t99=t99,lost=lost,window_saves=int(rows[20]['saves']-rows[-1]['saves']),
                sample_slip=max(abs(rows[i]['slip']) for i in range(12)),
                sample_yaw=max(abs(rows[i]['yaw']) for i in range(12)))
    print(f"{mode} at={hit['at']:.2f}m speed={hit['speed']:.3f}km/h "
          f"rear_t99={t99:.2f}s rear_loss_integral={lost:.5f}s "
          f"settled={road['settled']:.4f}s lap_counter={road['counter']:.3f}s "
          f"sample_slip={road['sample_slip']:.4f}deg sample_yaw={road['sample_yaw']:.4f}deg/s "
          f"window_saves={int(rows[20]['saves']-rows[-1]['saves'])}")
a,b,c=runs.values()
assert a[0]['kind']==2 and a[1]['slot']==b[1]['slot']==c[1]['slot']==0
assert a[0]==b[0] and all(a[2][i]==b[2][i] for i in [-2,-1,0,1])
assert a[0]==c[0] and all(a[2][i]==c[2][i] for i in [-2,-1,0])
assert a[1]['trial']==0 and c[1]['trial']>b[1]['trial']>0
print(f"Matched onset. Neutral minus counter recovery: {a[1]['settled']-b[1]['settled']:.4f}s, "
      f"neutral minus early recovery: {a[1]['settled']-c[1]['settled']:.4f}s")

def report():
    hit=a[0]
    roads=[r[1] for r in runs.values()]
    neutral,ordinary,early=roads
    lines=['### 本组结果','',
           f"三场均在 {hit['at']:,.2f} 米处以 {hit['speed']:.3f} 公里每小时记录到首个追尾施力采样，"
           f"偏航脉冲参数为 {hit['kick']:.5f} 弧度每秒。首次操舵前，三场记录中的初始状态一致。",'',
           '| 指标 | 回中 | 100 毫秒后反打 | 50 毫秒后反打 |','| --- | ---: | ---: | ---: |']
    def add(label,key,fmt,unit=''):
        values=' | '.join(f"{r[key]:{fmt}}{unit}" for r in roads)
        lines.append(f"| {label} | {values} |")
    add('连续稳定判定','settled','.4f',' 秒')
    one=all(r['contacts']==1 for r in roads)
    if one:
        add('相对碰撞前的侧滑变化峰值','slip','.4f',' 度')
        add('相对偏航角速度变化峰值','yaw','.4f',' 度每秒')
    else:
        add('前 0.60 秒侧滑角绝对值最大采样','sample_slip','.4f',' 度')
        add('前 0.60 秒偏航角速度绝对值最大采样','sample_yaw','.4f',' 度每秒')
    add('首次记录后轴系数 ≥ 0.99','t99','.2f',' 秒')
    add('前 0.60 秒后轴失附积分','lost','.5f',' 秒')
    add('测试探针实际转向输入时长','trial','.3f',' 秒')
    if one:
        add('满足修正方向和幅度的时长','counter','.3f',' 秒')
    add('本次救车计数增量','window_saves','d')
    lines.append('')
    notes=[]
    for road,label in [(ordinary,'100 毫秒组'),(early,'50 毫秒组')]:
        dt=road['settled']-neutral['settled']
        if abs(dt)<1e-7:
            notes.append(label+'和回中组的稳定判定时间相同')
        else:
            notes.append(label+('比回中组提前 ' if dt<0 else '比回中组延后 ')+f'{abs(dt):.4f} 秒满足稳定判定')
    lines.append('，'.join(notes)+'。')
    if one and early['slip']>neutral['slip']:
        lines.append('50 毫秒组的瞬时侧滑变化峰值略高于回中组。')
    if not one:
        lines.append('整场还有其他接触，表格仅列本次对照可单独核实的量。侧滑和偏航读数为 20 Hz 样本的最大绝对值，采样间的瞬时峰值可能更高。')
    lines.append('两组反打在相同时间松开，先反打的组多操舵了一个采样间隔。结果只适用于本车和本次自动驾驶对照，不能单独归因于出手时机，也不能推断玩家的反应速度。')
    return '\n'.join(lines)+'\n'

if raw and '--export' in sys.argv:
    readme=here/'README.md'
    heading='### 本组结果'
    old=readme.read_text(encoding='utf-8')
    assert heading in old
    updated=old.split(heading)[0]+report()
    with (here/'Rear.csv').open('w',encoding='utf-8',newline='') as f:
        writer=csv.DictWriter(f,fieldnames=['mode',*cols],lineterminator='\n')
        writer.writeheader()
        writer.writerows(samples)
    (here/'Rear.txt').write_bytes(('\n'.join(log)+'\n').encode('utf-8'))
    readme.write_bytes(updated.encode('utf-8'))
else:
    assert (here/'README.md').read_text(encoding='utf-8').endswith(report()), "README data differs from this pair"
    if raw:
        with (here/'Rear.csv').open(encoding='utf-8') as f:
            assert samples==list(csv.DictReader(f)), "CSV excerpt mismatch"
        assert log==(here/'Rear.txt').read_text(encoding='utf-8').splitlines(), "Log excerpt mismatch"
