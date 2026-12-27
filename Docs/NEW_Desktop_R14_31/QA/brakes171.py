"""NEW R14.31. Rebuild the bridge stop measurements using the Python standard library."""
import argparse
import csv
import io
import math
import re
from pathlib import Path

QA = Path(__file__).resolve().parent
RAW = QA / 'BrakingRaw'
REPORTS = QA.parent / 'Reports'
CASES = [('Dry', '干地', 0, 0), ('Light', '微雨', 1, .35), ('Night', '大雨', 4, 1)]
PRESS = tuple(f'dc{i}' for i in range(4))
LOCK = tuple(f'slip{i}' for i in range(4))
DT = .05


def require(ok, what):
    if not ok:
        raise ValueError(what)


def write(path, text):
    path.write_bytes(text.encode('utf-8'))


def collect(folder):
    RAW.mkdir(exist_ok=True)
    source = (folder / 'R162Probe.cs').read_text(encoding='utf-8-sig')
    snippets = [s.rstrip() for s in source.splitlines() if any(k in s for k in (
        'Time.captureDeltaTime=', 'testMode=output', 'var f=R170Weather.GripAt',
        'tierAI=output', 'TrySetFieldSize(output', 'TrySetContactLevel(output',
        'var p=rb.position;', 'float v=rb.velocity.magnitude;', 'int stage=stages['))]
    a = source.index('   if(output.Contains("Flood")')
    block = source[a:source.index('   if(output.StartsWith("BenchStop"))', a)]
    require('rb.velocity=' not in block and 'BrakeReverse=1;HandBrake=false;' in block, 'Brake branch')
    write(RAW / 'probe.txt', '\n'.join(snippets)+'\n\n'+block.rstrip()+'\n')
    for key, _, _, _ in CASES:
        name = 'Flood171'+key+'CalmFour'
        text = (folder / (name+'.log')).read_text(encoding='utf-8-sig', errors='replace')
        require(not re.search(r'^FAIL |Exception:|Shader error', text, re.M), name)
        keep = ('R167 CAR ', 'R160 BENCH name=', 'R165 START ', 'STAGE ', 'R171 BRAKE ',
                'R171 FLOOD ', 'R171 SUMMARY ', 'R170 DATA ', 'ROUND BENCH done=')
        write(RAW / (name+'.txt'), '\n'.join(s.rstrip() for s in text.splitlines() if s.startswith(keep))+'\n')
        csv_lines = (folder / (name+'_weather.csv')).read_text(encoding='utf-8-sig').splitlines()
        bridge = [s for s in csv_lines[1:] if s.split(',', 2)[1]=='4']
        write(RAW / (name+'.csv'), '\n'.join([csv_lines[0]]+bridge)+'\n')


def analyse(case):
    key, label, mode, rain = case
    name = 'Flood171'+key+'CalmFour'
    log = (RAW / (name+'.txt')).read_text(encoding='utf-8').splitlines()

    def detail(prefix):
        lines = [s for s in log if s.startswith(prefix)]
        require(len(lines)==1, name+' '+prefix)
        return dict(x.split('=', 1) for x in lines[0].split() if '=' in x)

    require('ROUND BENCH done=True' in log, name+' completion')
    require(detail('R160 BENCH ')['name']==name, name+' label')
    require(detail('R170 DATA ')['slot']=='0', name+' car')
    require(any('signal=4 held=False' in x and 'cars=3' in x for x in log), name+' green')
    first, last = detail('R171 BRAKE '), detail('R171 FLOOD ')
    begin, end = int(first['t']), int(last['t'])
    data = [{k:float(v) for k,v in item.items()} for item in csv.DictReader(
        (RAW / (name+'.csv')).read_text(encoding='utf-8').splitlines())]
    require(all(all(math.isfinite(v) for v in x.values()) for x in data), name+' numeric')
    require(all(x['stage']==4 and x['mode']==mode and x['rain']==x['wet']==rain and x['night']==0
                for x in data), name+' bridge conditions')
    require(all(b['tick']==a['tick']+1 for a,b in zip(data,data[1:])), name+' sequence')
    rows = [r for r in data if begin<=r['tick']<=end]
    require(len(rows)==end-begin+1 and data[-1]['tick']==end, name+' sample count')
    start, finish = rows[0], rows[-1]
    require(start['m']==int(first['m'])==450 and start['kph']==float(first['kph'])>=145, name+' trigger')
    require(0<=finish['kph']<1.98 and abs(finish['kph']-float(last['end']))<=.0051, name+' stop')
    require(abs((end-begin)*DT-float(last['duration']))<.001, name+' time base')
    require(abs(finish['time']-start['time']-(end-begin)*DT)<.011, name+' race time')
    for key0, tag in (('abs','releases'), ('skims','skims'), ('clicks','clicks')):
        require(all(b[key0]>=a[key0] for a,b in zip(rows,rows[1:])), name+' counter')
        require(finish[key0]==int(last[tag]), name+' final counter')
        if tag in first:
            require(start[key0]==int(first[tag]), name+' initial counter')
    distance = float(last['distance'])
    integral = sum((a['kph']+b['kph'])*DT/7.2 for a,b in zip(rows,rows[1:]))
    require(abs(distance-integral)<.25 and distance>5, name+' path integral')
    require(all(0<=q[k]<=1 for q in rows for k in PRESS+LOCK+('pulse','hydro')), name+' bounds')
    require(all(start[k]==finish[k]==1 for k in PRESS), name+' pressure reset')
    require(all(min(q[k] for q in rows)<.99 for k in PRESS), name+' all four valves')
    require(all(finish[k]==0 for k in LOCK+('pulse','hydro')), name+' final relief')
    peak_lock = max(q[k] for q in rows for k in LOCK)
    require(0<peak_lock<1, name+' no sampled full lock')
    first_cut = next(i for i,q in enumerate(rows) if q['abs']>start['abs'])
    independent = [i for i,q in enumerate(rows) if min(q[k] for k in PRESS)<.995 and max(q[k] for k in PRESS)==1]
    require(independent, name+' split pressure')
    require(first_cut>0 and rows[first_cut]['pulse']>0, name+' valve activation')
    peak_idx = max(range(len(rows)),key=lambda i:rows[i]['hydro'])
    hydro = rows[peak_idx]['hydro']
    require(float(last['peak'])>=max(q['hydro'] for q in data), name+' overall peak')
    release, events, clicks = (int(finish[k]-start[k]) for k in ('abs','skims','clicks'))
    require(release>=clicks>0, name+' brake events')
    recovered = None
    if mode==4:
        require(hydro>.14 and events>0, name+' flotation')
        recovered = 1+max(i for i,q in enumerate(rows) if q['hydro']>=.055)
        require(peak_idx<recovered<len(rows) and all(q['hydro']<.055 for q in rows[recovered:]), name+' recovery')
    else:
        require(hydro==0 and events==0, name+' false skim')
    return dict(label=label,name=name,first=begin,last=end,start=start['kph'],end=finish['kph'],
                metres=distance,seconds=float(last['duration']),integral=integral,abs=release,clicks=clicks,
                events=events,first_cut=first_cut,independent=independent,locks=peak_lock,
                low=[min(q[k] for q in rows) for k in PRESS],hydro=hydro,peak_idx=peak_idx,
                recovered=recovered,rows=rows,bridge=len(data),origin=start,finish=finish)


def render(cases):
    dry,light,rain = cases
    require(dry['metres']<light['metres']<rain['metres'], 'Distance order')
    starts = [row['start'] for row in cases]
    require(max(starts)-min(starts)<.5, 'Entry speed spread')
    buf = io.StringIO()
    csvout = csv.writer(buf, lineterminator='\n')
    csvout.writerow('case weather tick_start tick_end speed_start_kph speed_end_kph distance_m duration_s integral_m releases clicks first_abs_s skims peak_hydro peak_lock min_ratio_FL min_ratio_FR min_ratio_RL min_ratio_RR'.split())
    lines = ['# NEW R14.31 · 812 大桥制动与积水测试', '',
             '三次四车测试均从城市驶上大桥，在桥面 450 米处开始制动。固定驾驶 812 GTS，标准难度、休闲对抗。预设 Night 仅在城市开启夜景，进入本测试的桥段时为白天大雨，三组桥面样本的夜景权重均为零。', '',
             '| 桥面 | 实际起速 km/h | 末速 km/h | 路径距离 m | 时长 s | 速度积分 m |',
             '|---|---:|---:|---:|---:|---:|']
    for x in cases:
        csvout.writerow([x['name'],x['label'],x['first'],x['last'],f"{x['start']:.3f}",f"{x['end']:.3f}",
                         f"{x['metres']:.3f}",f"{x['seconds']:.2f}",f"{x['integral']:.3f}",x['abs'],x['clicks'],
                         f"{x['first_cut']*DT:.2f}",x['events'],f"{x['hydro']:.4f}",f"{x['locks']:.4f}",
                         *(f'{q:.4f}' for q in x['low'])])
        lines.append("| {label} | {start:.3f} | {end:.3f} | {metres:.3f} | {seconds:.2f} | {integral:.3f} |".format(**x))
    error = max(abs(x['metres']-x['integral']) for x in cases)
    lines.extend(['',f"微雨比干地多行驶 {light['metres']-dry['metres']:.3f} 米，大雨多行驶 {rain['metres']-dry['metres']:.3f} 米。起速最大差为 {max(starts)-min(starts):.3f} km/h。",
                  '', '探针在桥面 200 米以后用油门和脚刹控速。从最近的路线采样点达到 450 米且速度达到 145 km/h 开始，全踩脚刹，收油并松开手刹，沿用自动转向。未直接改写刚体速度。三组均在车速低于 1.98 km/h 时结束。',
                  '',f'按刚体位置逐步累加三维路径，与速度梯形积分交叉复查，绝对差最大 {error:.3f} 米。采样间隔为 0.05 个模拟秒。每种条件只跑一次，保留原始记录小数位，无法推断毫米级精度或真实车辆性能。','',
                  '## 限压和防抱死反馈','',
                  '| 桥面 | 首次卸压 s | 新增逐轮卸压 | 声源触发 | 轮速落后峰值 | 额外滑水峰值 |',
                  '|---|---:|---:|---:|---:|---:|'])
    for x in cases:
        lines.append(f"| {x['label']} | {x['first_cut']*DT:.2f} | {x['abs']} | {x['clicks']} | {x['locks']:.2%} | {x['hydro']:.4f} |")
    rows = rain['rows']
    index = rain['independent'][0]
    q = rows[index]
    low = min(range(len(rows)), key=lambda i:min(rows[i][k] for k in PRESS))
    require([i for i,k in enumerate(PRESS) if q[k]<1]==[1] and rows[low]['dc2']==min(rain['low']),'FR / RL samples')
    peak = rain['peak_idx']
    back = rain['recovered']
    lines.extend(['', '每轮单独计算限压后的力矩与本步原请求力矩之比，1 表示该步没有额外限压。四列依次为左前、右前、左后和右后，代表制动期间各自的最低采样值，可能来自不同时刻。','',
                  '| 桥面 | 左前 | 右前 | 左后 | 右后 |','|---|---:|---:|---:|---:|'])
    for x in cases:
        lines.append('| '+x['label']+' | '+' | '.join(f'{a:.2%}' for a in x['low'])+' |')
    lines.extend(['',
                  f"大雨刹车后 {index*DT:.2f} 秒，右前轮单独限压至 {q['dc1']:.2%}，另三轮保持 100%。{low*DT:.2f} 秒时左后轮降至 {rows[low]['dc2']:.2%}。三次测试的四轮在结束时均回到 100%。",
                  '', '轮速落后按当前接地轮沿路面纵向速度与胎面周速之差计算，只在有效脚刹条件下记录。三组没有采到完全抱死。采样间隔内可能有更短的瞬态事件。没有关闭 ABS 的对照组，因此不能据此断定 ABS 节省了多少米。',
                  '',f"制动段计数取末值减初值。例如大雨场全程卸压计数从 {int(rain['origin']['abs'])} 增至 {int(rain['finish']['abs'])}，净增 {rain['abs']} 次。一次制动可同时或连续触发多个车轮，机械声按事件合并播放。计数仅核对声源调用，不代表听感。",
                  '', '## 滑水恢复','',
                  f"大雨制动区间增加 {rain['events']} 次滑水事件。{peak*DT:.2f} 秒时四轮中最大的滑水量为 {rain['hydro']:.4f}，对应 {rows[peak]['kph']:.1f} km/h。自 {back*DT:.2f} 秒起持续低于恢复阈值 0.055，当时车速 {rows[back]['kph']:.1f} km/h，末值为零。干地与微雨均未触发额外滑水。",
                  '', '滑水量是受速度、轮荷、积水与轮胎排水能力影响的游戏参数，与轮速落后比例不同。中心点积水字段 pool 不能完全表示每个轮胎下的水深。', '',
                  '## 独立复核','',
                  '在 QA 文件夹内运行 `python -B brakes171.py --check`，可用标准库复算 [逐场结果](Braking.csv)。[采样逻辑](../QA/BrakingRaw/probe.txt) 与日志均为摘录。CSV 保留三个桥段全部采样与原始字段。',''])
    for row in cases:
        n = row['name']
        lines.append(f"- {row['label']} · [原始数据](../QA/BrakingRaw/{n}.csv) · [运行摘要](../QA/BrakingRaw/{n}.txt)")
    return {'Braking.csv':buf.getvalue(),'Braking.md':'\n'.join(lines)+'\n'}


if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--collect',type=Path,help='Folder containing original game logs and R162Probe.cs')
    cli.add_argument('--check',action='store_true')
    args=cli.parse_args()
    if args.collect:
        collect(args.collect)
    cases=[analyse(x) for x in CASES]
    for name,text in render(cases).items():
        path=REPORTS/name
        if args.check:
            require(path.read_text(encoding='utf-8')==text,name+' differs from measured data')
        else:
            write(path,text)
    print('PASS',len(cases),'stops,',sum(x['bridge'] for x in cases),'bridge samples,',
          sum(len(x['rows']) for x in cases),'braking samples')
