"""Build the offline NEW R14.53 diagnostics page. Python 3 standard library.
python BuildDuel193.py <QA folder> [output.html]
Pass the local QA folder or the review bundle root (Reports + QA/Raw193).
Requires 11 completed engine logs and matching track files.
Uses full-race counters, never infers manoeuvres from longitudinal tracks.
"""
import json,sys,re,csv,gzip
from pathlib import Path
root=Path(sys.argv[1])
source=Path(__file__).resolve().parent
out=Path(sys.argv[2]) if len(sys.argv)>2 and sys.argv[2]!='--preview' else source/('Preview193.html' if '--preview' in sys.argv else 'Duel193.html')
if not __debug__:raise RuntimeError('Run without -O so that validation remains active')
bundled=(root/'Reports').is_dir() and (root/'QA/Raw193').is_dir()
def source_names(title):
    return ((root/'Reports'/(title+'.txt'),root/'QA/Raw193'/(title+'_track.csv.gz')) if bundled
            else (root/(title+'.log'),root/(title+'_track.csv')))
order=['NightFourEasyCalmPark','SoftShield185NightSixPark','NightSixParkRight','AltDryPark','ProDryWildPark','NightProWildParkLeft','AltNightProWildParkRight','HeavyWildPark','WildRearPark','Slow184ProWildPark','Slow184WildPark']
zones=[('城市起段',65,340),('城市 S 弯',440,675),('盘山',5320,5990),('出弯',5990,6600),('石林',7750,8460),('山口',9480,10530),('大桥',10950,12860),('海底',14600,15500),('终章',19400,20100)]
bounds=[0,1224,6890,9392,10694,13296,18090,22594]
segments=[0,0,1,1,2,3,4,5,6]
for (_,x,y),k in zip(zones,segments):assert bounds[k]<x<y<bounds[k+1]
def parse_line(t,key):
    candidates=[s for s in t.splitlines() if s.startswith(key+' ')]
    assert len(candidates)==1,(key,len(candidates))
    return dict(it.split('=',1) for it in candidates[0].split() if '=' in it)
def num(row,*keys):return [int(row[k]) for k in keys]
def read(n):
    title='Tour193'+n
    location,track=source_names(title)
    log=location.read_text(encoding='utf8',errors='replace')
    assert 'ROUND BENCH done=True' in log and not re.search(r'^FAIL |^BLOCK |Exception:|Shader error',log,re.M)
    data=parse_line(log,'R164 RESULT')
    field=parse_line(log,'R165 DATA')
    assert data['finished']==data['valid']==data['park']==field['parked']=='True'
    assert data['splits']=='7' and data['stageMask']=='127' and field['end']==field['field']
    count=int(field['field'])
    assert count in (4,6,8)
    drive=parse_line(log,'R185 RACE')
    detail=parse_line(log,'R186 SUMMARY')
    curves=parse_line(log,'R187 DUEL')
    impact=parse_line(log,'R166 HIT')
    pack=parse_line(log,'R188 CRAFT')
    chase=parse_line(log,'R190 PURSUIT')
    tactic=parse_line(log,'R193 TACTIC')
    traps,paired,breaks,repass,wins,retry,retryWins=num(tactic,'traps','paired','breaks','returns','wins','missed','missedWins')
    waits,reads=num(tactic,'syncWait','exitReads')
    unwind,relay=num(tactic,'unwind','relay')
    assert unwind>=0 and relay>=0
    if int(impact['mode'])==0 or 'Shield' in n:assert unwind==0 and relay==0
    assert waits>=0 and 0<=reads<=retry,(title,tactic)
    if count<6 or int(impact['mode'])!=2 or 'Shield' in n:assert waits==0,(title,tactic)
    assert 0<=paired<=paired+breaks<=traps,(title,tactic)
    assert 0<=retryWins<=retry<=repass and 0<=wins-retryWins<=repass-retry,(title,tactic)
    if count<6 or int(impact['mode'])!=2 or 'Shield' in n:assert traps==0,(title,tactic)
    if int(impact['mode'])==0 or 'Shield' in n:assert repass==0,(title,tactic)
    weather=parse_line(log,'R170 DATA')
    starts,drives,lost,gains,missed,linked,stops,holds,lifts,cut=num(chase,'starts','drives','lost','gained','missedChase','linked','impacts','holds','lift','stops')
    close=int(detail['gains'])
    assert 0<=gains<=lost<=starts and 0<=close-gains<=starts-lost and 0<=missed<=starts-lost
    assert 0<=drives<=starts and 0<=close<=starts
    contact=['休闲','标准','激烈']
    sky={0:'干地',1:'微雨',2:'大雨',3:'动态',4:'雨夜'}
    v=sky.get(int(weather['mode']),'天气 '+weather['mode'])
    road='左路' if n.endswith('Left') else '右路' if n.endswith('Right') else ('慢车' if 'Slow184' in n else ('保护' if 'Shield' in n else '常规'))
    label=f"{count} 车 · {v} · {road} · {contact[int(impact['mode'])]}"
    stats=dict(unwind=unwind,relay=relay,waits=waits,reads=reads,start=starts,gain=close,drives=drives,miss=starts-lost,missGain=close-gains,missPower=missed,lost=lost,lostGain=gains,linked=linked,
               traps=traps,paired=paired,breaks=breaks,repass=repass,wins=wins,retry=retry,retryWins=retryWins,
               guard=holds,lift=lifts,cut=cut,slides=int(impact['slides']),recoveries=int(impact['recoveries']),hits=stops,returns=int(pack['returns']),
               side=int(impact['sides']),rear=int(impact['rears']),touch=int(impact['carhits']),drift=int(drive['challenges']),driftPass=int(drive['passes']),bends=int(curves['entries']),bendPass=int(curves['passes']))
    assert 0<=stats['driftPass']<=stats['drift'] and 0<=stats['bendPass']<=stats['bends']
    tracks=[[] for _ in zones]
    with (gzip.open if bundled else open)(track,'rt',encoding='utf-8-sig',newline='') as f:
        rows=list(csv.DictReader(f))
        for k,row in enumerate(rows):
            p=float(row['p'])
            for i,(_,begin,end) in enumerate(zones):
                if not begin<=p<=end:continue
                assert int(row['segment'])==segments[i],(title,p,i,row['segment'])
                mask=int(row['visible'])
                gaps=[round(float(row['s'+str(j)])-p,2) if mask&(1<<j) else None for j in range(count-1)]
                # Use neighbouring world positions to infer travel direction.
                # Do not treat spatial proximity as an AI tactic or collision.
                near=None
                if 0<k<len(rows)-1:
                    left,right=rows[k-1],rows[k+1]
                    dx=float(right['x'])-float(left['x'])
                    dz=float(right['z'])-float(left['z'])
                    mag=(dx*dx+dz*dz)**.5
                    if left['segment']==row['segment']==right['segment'] and 1.2<mag<30:
                        near=[]
                        for j,g in enumerate(gaps):
                            if g is None or abs(g)>20:continue
                            ax=float(row['x'+str(j)])-float(row['x'])
                            az=float(row['z'+str(j)])-float(row['z'])
                            lat=(ax*dz-az*dx)/mag
                            along=(ax*dx+az*dz)/mag
                            if abs(lat)<13 and abs(along)<13:near.append([j,round(lat,2),round(along,2)])
                tracks[i].append([p,float(row['seconds']),int(row['rank']),*gaps,near])
    assert all(len(t)>30 and all(h[0]<=z[0]+.01 for h,z in zip(t,t[1:])) for t in tracks),title
    return dict(title=title,label=label,field=count,level=int(data['level']),rank=int(data['P']),stats=stats,tracks=tracks)
if '--preview' in sys.argv:
    order=[n for n in order if (root/('Tour193'+n+'_track.csv')).is_file() and 'ROUND BENCH done=True' in (root/('Tour193'+n+'.log')).read_text(encoding='utf8',errors='replace')]
    if not order:raise SystemExit('No completed Tour193 runs for preview')
else:
    assert len(order)==11 and all(all(k.is_file() for k in source_names('Tour193'+n)) for n in order)
runs=[read(n) for n in order]
total={k:sum(r['stats'][k] for r in runs) for k in runs[0]['stats']}
# Fixed-step engine totals and trajectory excerpts share the same validated runs.


def independent():
    cases={}
    with (source/'Case193.csv').open(encoding='utf8',newline='') as f:
        for row in csv.DictReader(f):
            assert row['car']=='0' and row['rival']=='2'
            cases.setdefault(float(row['step_s']),[]).append([row['event'],float(row['elapsed_s']),float(row['station_m']),float(row['lead_m']),float(row['lateral_m'])])
    assert sorted(cases)==[.0125,.02,.0333333,.05,.08]
    for step,events in cases.items():
        assert [e[0] for e in events]==['attempt','short','retry','won']
        assert all(h[1]<z[1] and h[2]<z[2] for h,z in zip(events,events[1:]))
        assert events[0][3]<0 and events[1][3]<=5.3 and events[2][3]<0 and events[3][3]>5.3
        assert events[3][1]-events[2][1]<=4.4+step and min(t[4] for t in events)>=3.6
    return [dict(step=k,events=cases[k]) for k in sorted(cases)]
def city():
    rows=[]
    for n in ('Before','After'):
        with (source/('Pass'+n+'193.csv')).open(encoding='utf8',newline='') as f:
            sample=list(csv.DictReader(f))
            track=[[float(r['player_m']),float(r['lead_m']),int(r['active']),int(r['wins']),int(r['tick']),float(r['car_m']),float(r['car_kmh']),float(r['yaw_deg']),float(r['lateral_m'])] for r in sample]
        assert len(track)>200 and all(b[4]==a[4]+1 and b[0]>a[0] for a,b in zip(track,track[1:]))
        event=[i for i,row in enumerate(track) if row[2]]
        assert event==list(range(event[0],event[-1]+1))
        a,b=event[0],event[-1]+1
        assert track[a][1]<0 and 0<(b-a)*.05<=4.451
        assert track[b][3]==(n=='After') and (track[b][1]>5.3)==(n=='After')
        rows.append(dict(trace=track,start=a,end=b))
    assert [(r[0],r[4]) for r in rows[0]['trace']]==[(r[0],r[4]) for r in rows[1]['trace']]
    assert rows[0]['start']==rows[1]['start']
    return rows
def substep():
    lines=(source/'Steps193.txt').read_text(encoding='utf-8-sig').splitlines()
    assert len(lines)==15
    result=[]
    for i in range(0,len(lines),3):
        step=float(lines[i].split('=')[1])
        checks=[]
        for line in lines[i+1:i+3]:
            item=dict(w.split('=',1) for w in line.split())
            assert int(item['total'])==11
            for category in ('wings','counter','missedPass','drift','bends'):
                n,b=[int(x) for x in item[category].split('/')[:2]]
                assert 0<=n<=b
                checks.append([n,b])
        result.append([step,*checks])
    return result
data=dict(cases=independent(),sweep=substep(),city=city(),runs=runs,total=total,zones=zones,finished=sum(r['field'] for r in runs),preview='--preview' in sys.argv)
print('runs',len(runs),'entrants',data['finished'],total)
page=r'''<!doctype html>
<html lang="zh-CN"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>漂移出弯与多车攻防 · VR Racing · NEW R14.53</title>
<style>
*{box-sizing:border-box}html{color-scheme:dark;--ink:#ebf4f3;--muted:#9aafb5;--mint:#6de8ce;--amber:#ffb980;--panel:#0d222e;--line:#24414c;background:#071720;color:var(--ink);font:15px/1.75 "Segoe UI","Microsoft YaHei",sans-serif;font-variant-numeric:tabular-nums}body{max-width:1120px;width:91%;margin:auto;padding:28px 0 54px}header,.flex,.legend,.meta,.species{display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap}
header{font-size:12px;letter-spacing:.12em;font-weight:600;color:var(--mint);border-bottom:1px solid var(--line);padding-bottom:18px}h1{font-size:clamp(31px,5.3vw,56px);line-height:1.1;letter-spacing:.02em;margin:36px 0 15px}h2{font-size:clamp(20px,3vw,27px);letter-spacing:.025em;margin:8px 0 0}p{color:var(--muted);max-width:74ch;margin:10px 0}section{margin-top:31px;padding-top:20px;border-top:1px solid var(--line)}small,.badge{font-size:12px;color:var(--mint);letter-spacing:.08em}strong,.value{color:var(--mint)}em{font-style:normal;color:var(--amber)}.badge{border:1px solid #34615f;border-radius:4px;padding:3px 9px}
.stats{display:grid;grid-template-columns:repeat(4,1fr);gap:10px;margin:24px 0 0}.stats>div{border:1px solid var(--line);background:linear-gradient(150deg,#102e38,#0d212b);padding:14px 18px;border-radius:10px}.stats span{display:block;font-size:13px;color:#bdd0d6}.stats b{display:block;color:var(--mint);font-size:clamp(23px,3.4vw,35px);line-height:1.35;font-weight:610}.stats i{font-size:14px;color:var(--muted);font-style:normal}.tabwrap{overflow-x:auto;border:1px solid var(--line);background:#0b1d28;border-radius:9px;margin:14px 0}
table{width:100%;border-collapse:collapse;white-space:nowrap;font-size:13px}th{font-size:12px;color:#b1c6cc;font-weight:500;background:#0f2936}th,td{text-align:right;padding:9px 12px;border-bottom:1px solid #203b47}td:nth-child(1),th:nth-child(1){text-align:left}td:nth-child(2),td:nth-child(4),td:nth-child(5){color:var(--mint)}td:first-child{padding:0}td button{background:none;text-align:left;border:0;padding:9px 12px;font-size:13px;white-space:nowrap;display:block;width:100%;border-radius:0}tr.active{background:#153540}tr.active button{color:var(--mint);box-shadow:inset 3px 0 var(--mint)}tr:last-child td{border:0}tbody tr:hover{background:#193844}
button,select{font:inherit;font-size:14px;cursor:pointer;border-radius:6px;border:1px solid #31515d;color:var(--ink);background:#112c39;padding:6px 11px;max-width:100%}button[aria-pressed=true],button:hover{color:#0e232a;background:var(--mint);border-color:var(--mint)}button:focus-visible,select:focus-visible{outline:2px solid var(--amber);outline-offset:2px}nav{display:flex;gap:5px;flex-wrap:wrap}select{min-width:0}
.panel{background:var(--panel);border-radius:10px;border:1px solid var(--line);padding:16px;margin-top:18px;overflow:hidden}#name{font-family:Consolas,monospace;color:var(--muted);font-size:12px;overflow-wrap:anywhere}#summary{max-width:100%;color:#c5d7da}.legend{justify-content:flex-start;font-size:13px}.legend span{padding:0 5px;color:#abc3cb}.legend i{display:inline-block;width:8px;height:8px;margin-right:5px;border-radius:50%}svg{display:block;width:100%;height:auto;overflow:visible}#paths{touch-action:pan-y;cursor:crosshair}#cursor{width:100%;accent-color:var(--mint);margin:8px 0}#focus{min-height:33px;font-weight:600;color:#d3e8eb}.note{font-size:13px;color:var(--muted);max-width:92ch}.stats .alt b{color:var(--amber)}
.compare{display:grid;grid-template-columns:1fr 1fr;gap:24px;align-items:center}.illustration{background:#102632;padding:20px;border-radius:10px}.illustration header{color:#efbc88;letter-spacing:0}.illustration .distance{display:grid;grid-template-columns:6em auto 4.1em;gap:10px;font-size:13px;align-items:center;padding-top:15px}.distance div{height:8px;border-radius:9px;background:#233e49}.distance i{display:block;height:100%;border-radius:8px}.distance b{text-align:right}footer{color:var(--muted);margin-top:28px;border-top:1px solid var(--line);padding-top:15px;font-size:12px}
@media(max-width:740px){body{width:93%;padding-top:18px}.stats{grid-template-columns:repeat(2,1fr)}.stats>div{padding:11px}.stats span{font-size:12px}.compare{grid-template-columns:100%}.panel{padding:12px}select{width:100%}nav button{font-size:13px}.legend{gap:5px}#focus{font-size:14px}.illustration{padding:12px}.illustration .distance{grid-template-columns:5em auto 4.2em}}
.live{display:grid;grid-template-columns:1fr minmax(198px,255px);align-items:center;gap:20px;border-top:1px solid var(--line);margin-top:14px;padding-top:16px}.live small{display:block}.live p{font-size:13px;max-width:52ch;margin:8px 0 12px}.live button:disabled{opacity:.65;cursor:default;pointer-events:none}#near{max-width:255px;justify-self:center;overflow:hidden;border-radius:8px;background:#081a26}.live button{font-size:13px}@media(max-width:600px){.live{grid-template-columns:1fr;gap:4px}}
</style>
<header><span>VR RACING　 /　 NEW R14.53</span><span>AI　·　赛后复核</span></header>
<h1>漂移出弯，给下一辆车留出空间</h1>
<p id="intro"></p>
<div id="overview" class="stats"></div>
<p class="note">各项均为全场累计的完成次数与发起次数。横线表示没有发起。主动失误和被反超分属两类机会，都计入再次进攻。</p>
<section>
<div class="flex"><h2>01　同场车群的距离变化</h2><span class="badge">引擎轨迹　/　5 Hz</span></div>
<p>选择场次和路段，拖动滑块查看每辆 AI 与玩家的纵向距离。上方为领先，下方为落后。可切换纵轴范围查看更远的对手。</p>
<div class="panel">
<div class="flex"><select id="race" aria-label="选择比赛"></select><nav id="zones" aria-label="选择路段"></nav><select id="span" aria-label="纵轴距离范围"><option value="40">± 40 米</option><option value="100">± 100 米</option><option value="250">± 250 米</option><option value="500">± 500 米</option></select></div>
<p id="name"></p>
<div id="legend" class="legend"></div>
<svg id="paths" role="img" aria-label="各车相对玩家的沿赛道距离，横轴为玩家里程"></svg>
<input id="cursor" type="range" min="0" value="0" aria-label="沿赛程移动">
<div class="meta"><div id="focus"></div><small>横轴为玩家里程 · 米</small></div>
<div class="live">
<div><small>临近车辆 · 俯视投影</small>
<p id="nearNote"></p>
<button id="beside" type="button">跳到本段两侧来车的时刻</button>
<p class="note">玩家在图中央。用相邻采样位置估算前进方向，箭头朝前，格距 5 米。车辆符号表示位置，方向和尺寸仅作示意。左右有车不能单独证明 AI 发起夹击。</p></div>
<svg viewBox="-16 -16 32 32" role="img" id="near" aria-label="根据实测世界坐标绘制的附近车辆相对位置"></svg>
</div>
<p id="summary"></p>
</div>
<p class="note">只连接相邻的激活记录。曲线表示累计里程差，不能凭曲线交叉、接近或分离判定进攻、回追或碰撞。下方事件次数取自游戏对手控制器与完赛日志。</p>
</section>
<section>
<div class="flex"><h2>02　单场进攻与守线</h2><span class="badge">引擎事件计数</span></div>
<p>点选场次查看轨迹。夹击须两车同时到位，反超须超过原对手 5.3 米。回追只要求缩短至少 2 米。部分车在追近后放弃进攻，这两组次数分别统计。</p>
<div class="tabwrap">
<table><thead><tr><th>比赛 · 天气 · 工况 · 对抗</th><th>夹击到位</th><th>等待片段</th><th>提前解散</th><th>出弯再攻</th><th>失误反超</th><th>失位反超</th><th>漂移</th><th>回正给油</th><th>守线</th><th>连续弯</th><th>失误回追</th><th>失位回追</th><th>换对手</th><th>撞后恢复 / 受撞</th><th>止滑 / 失稳</th></tr></thead><tbody id="rows"></tbody></table>
</div>
<p id="impact"></p><p id="specific"></p>
<p class="note">漂移与连续弯也按「完成超越 / 尝试」统计。换对手记录相邻挑战中同一参与者改与另一辆车交锋。撞后恢复须完成止滑、解除碰撞锁并度过 2.4 秒恢复期。止滑只看滑移是否结束。两项可能来自同一次接触。</p>
</section>
<section>
<div class="flex"><h2>03　回正给油和第三车守线</h2><span class="badge">本轮 AI 决策规则</span></div>
<p id="release"></p>
<div class="stats" style="display:grid;grid-template-columns:repeat(auto-fit,minmax(min(240px,100%),1fr))">
<div><strong>盘山出口</strong><p>跟随车尾回正速度恢复油门。仅当干地盘山前方的 15、19、24 米速度限制平稳，横向余量和可用抓地均足够时，才把制动预瞄延至 19 米。</p></div>
<div><strong>并排出弯</strong><p>抢线车贴近对手的车门时，先检查两车的相对位置和前方净空。在横向余量允许时，把目标线向外留出 0.31 米，方向盘仍按原有速度限制转动。</p></div>
<div><strong>第三辆车追上来</strong><p>周围再出现一辆紧追的车辆时，暂缓向它靠拢。把原车道留给它，等周围空间充足后再继续切线。跟车制动和防碰撞检查仍然生效。</p></div>
</div>
<div class="compare"><div><p>只有六车或八车的激烈对抗才会安排夹击。双方先估计赶到玩家两侧的时间，再看前方的弯速。两辆车到达时间相差太大时，靠前的车会放弃本次机会。两名对手沿左右空道前进，保持各自一侧。两车与玩家的纵向距离同时小于 3.65 米，才计一次到位。</p>
<p>一旦配合开始，先到的车会少给油门，两名车手都不会临时改抢别的出弯车道。玩家横移过快、擦碰、失控或有其他车辆占道时，AI 会取消配合。保护模式下不发起夹击，也不发起反超。全程记录区分到位、提前解散和其余情况。</p></div>
<div class="illustration"><header><span>夹击配合</span><span>全部场次 · 次</span></header><div id="outcomes"></div>
<p class="note">提前解散只计两车到位前因安全检查取消的尝试。其余包含计时结束或比赛结束时未到位的尝试。</p></div></div>
<p>错过进攻或丢掉位置后，AI 会记住原对手。通常需要落后 2.8 至 10.5 米且侧面留有空间。城市失误再攻有一个例外。进入过该距离区间后，若侧向间隔至少 4.45 米、弯道负荷下降且仍在追近，最接近至落后 1.25 米时也能开始再攻。4.4 秒内领先原对手超过 5.3 米才计一次反超。车辆失稳、进入保护状态或赛段切换会打断这一计划。</p>
<p class="note" id="pace"></p>
<div class="stats" style="grid-template-columns:repeat(auto-fit,minmax(min(220px,100%),1fr))">
<div><strong>谨慎型　2 号</strong><p>选择较宽的过弯空间，双侧接近时用 0.77 秒加到计划油门。</p></div>
<div><strong>进攻型　1、4、6 号</strong><p>更看重相对速度，双侧接近时用 0.46 秒逐步加大油门。</p></div>
<div><strong>走线型　0、3、5 号</strong><p>优先有利弯道半径，双侧接近时用 0.63 秒提高油门。</p></div>
</div>
<p class="note">车辆编号从 0 开始。实际车数受参赛规模影响。上述时间只描述额外动力请求的渐入阶段，车速仍受交通、抓地、制动及天气制约。</p></section>





<section id="exit">
<div class="flex"><h2>04　同一段盘山路，能否完成超越？</h2><span class="badge">同轨迹离线复演　/　20 Hz</span></div>
<p>以 R14.52 的 Tour192WildRearPark 玩家轨迹为输入，分别运行两版 AI。盘山出口，4 号车在 5,793 米附近漂移，5 号车领先约 5.1 米。对照两条曲线，观察车尾回正、速度恢复与领先距离的变化。</p>
<div class="panel">
<div class="flex"><nav id="keyframe"><button>共同起漂</button><button>本版回正</button><button>本版超越</button><button>上版收手</button></nav>
<small id="station"></small></div>
<svg id="raceGap" role="img" aria-label="两版 4 号车相对 5 号车的纵向距离"></svg>
<input type="range" id="place" aria-label="盘山段玩家位置" style="width:100%;accent-color:#6de8ce">
<div id="delta" class="flex"></div>
<p class="note" id="timing"></p></div>
<p class="note">背景色带为漂移进攻窗口，纵坐标是 4 号相对 5 号的领先距离，横坐标是玩家里程。两版使用同一批玩家输入，4 号与 5 号均由各自的 AI 驾驶。4.4 秒时限按模拟步减记，记录起止之间可能多出一个 50 毫秒步长。判定要求主动进攻期间领先超过 5.3 米。仅用于验证行为差异，不能代表玩家比赛成绩。</p>
</section>
<section>
<div class="flex"><h2>05　盘山段对同一对手再次进攻</h2><span class="badge">独立离线复演 · 不计入上方比赛</span></div>
<p>干地盘山段，0 号车从 2,670 米起步，2 号车在前方 4 米。两次进攻均由驾驶代码自行决策。切换模拟步长，查看四个关键时刻的车辆位置。</p>
<div class="panel">
<div class="flex"><label for="step">每次更新的模拟时长</label><select id="step" aria-label="选择离线复演时间步长"></select></div>
<div class="tabwrap"><table><thead><tr><th>0 号车动作</th><th>时间 / 秒</th><th>0 号车里程 / 米</th><th>领先 2 号车 / 米</th><th>横向间距 / 米</th></tr></thead><tbody id="caseRows"></tbody></table></div>
<p id="caseNote" aria-live="polite"></p></div>
<p class="note">负数代表落后。表中距离取自相应模拟步结束时的观测值。该场景读取原赛道数据和 AI 运动代码，用固定的玩家速度策略对照五种模拟步长。数据取自 Case193.csv，仅复核行为，不能据此估算实际比赛发生率。</p>
</section>
<section id="rate">
<div class="flex"><h2>06　改变模拟步长会怎样？</h2><span class="badge">同一批玩家轨迹　/　离线复算</span></div>
<p>每行将 R14.52 的 11 条玩家轨迹按同一时间步长进行两遍复演。先运行上版对手代码，再换成本版。模拟至 9,530 米附近，使用简化车体和天气，未重建整个接触物理过程。增加采样密度只能细分位置，不能补回未记录的驾驶动作。</p>
<div class="tabwrap"><table><thead><tr><th>步长 / 毫秒</th><th>夹击</th><th>再攻</th><th>失误再攻</th><th>漂移</th><th>连续弯</th></tr></thead><tbody id="substeps"></tbody></table></div>
<p class="note">每格从左到右为 R14.52 和 R14.53 的完成次数与尝试次数。横线表示没有尝试。五组步长中两组减少了一次未完成的漂移挑战，各组完成漂移超越的总次数保持不变。这里的模拟步长不同于显示器刷新率，不能据此估算游戏帧率。</p>
</section>
<footer>数据取自各场次 R164 RESULT、R165 DATA、R166 HIT、R185 RACE、R186 SUMMARY、R187 DUEL、R188 CRAFT、R190 PURSUIT 和 R193 TACTIC。横轴为赛程距离，轨迹采用模拟时间。固定步长测试不用于评估帧率或头显舒适度。</footer>
<script>
const src=__DATA__;
const $=k=>document.getElementById(k), races=src.runs, total=src.total;
const colours=['#60e7ce','#ffb36b','#90adff','#e69cc6','#f5e589','#9ee286','#b698ff'];
let current=0, segment=0;
const ratio=(a,b)=>b?a+' / '+b:'—';
$('substeps').innerHTML=src.sweep.map(a=>'<tr><td style="padding:9px 12px">'+Number(a[0].toFixed(2))+'</td>'+a.slice(1,6).map((v,j)=>'<td><span style="color:#ffb980">'+ratio(...v)+'</span> → <span style="color:#6de8ce">'+ratio(...a[6+j])+'</span></td>').join('')+'</tr>').join('');
const levels=['轻松','标准','挑战'];
$('intro').textContent=(src.preview?'预览 · ':'')+races.length+' 场固定步长测试，共 '+src.finished+' 个车位完赛。选一场比赛，看看前后车距怎样变化，再对照对手控制器记录的全场数据。';
$('overview').innerHTML=[[total.paired,total.traps,'两侧同时到位'],[total.wins,total.repass,'再次进攻后超越'],[total.driftPass,total.drift,'漂移超车'],[total.bendPass,total.bends,'连续弯超车']].map(([a,b,c],i)=>'<div class="'+(i==2?'alt':'')+'"><span>'+c+'</span><b>'+(b?a+' <i>/ '+b+'</i>':'—')+'</b></div>').join('');
$('outcomes').innerHTML=[['同时到位',total.paired,'#6de8ce'],['提前解散',total.breaks,'#ffb980'],['其余',total.traps-total.paired-total.breaks,'#94adbe']].map(([key,n,col])=>'<div class="distance"><span>'+key+'</span><div><i style="width:'+100*n/Math.max(1,total.traps)+'%;background:'+col+'"></i></div><b>'+n+'</b></div>').join('');
$('release').textContent='本批次中有 '+total.unwind+' 次漂移攻势在回正时提出更高的动力请求，'+total.relay+' 次进攻为第三车保持了原线。两者各自每次进攻至多记一次。这些决定可能被后续跟车或安全限制取消，不能直接算作超车。';
$('pace').textContent='本批次记录 '+total.waits+' 段双侧等待和 '+total.reads+' 次城市出弯再攻。连续等待只记一次，进攻完成还要看实际领先距离。';
$('impact').textContent='本轮记录 '+total.linked+' 次换对手连续交锋，主动失误后有 '+total.missPower+' 次实际提速超过基础目标，'+total.lift+' 次收油留出跟车距离。侧向保护介入 '+total.guard+' 个连续片段。全程有 '+total.hits+' 次进入撞后恢复，'+total.returns+' 次完成。';
const label=(r,i)=>String(i+1).padStart(2,'0')+'　'+r.label;
$('race').innerHTML=races.map((r,i)=>'<option value="'+i+'">'+label(r,i)+'</option>').join('');
$('zones').innerHTML=src.zones.map((z,i)=>'<button type="button" data-zone="'+i+'">'+z[0]+'</button>').join('');
$('rows').innerHTML=races.map((r,i)=>{
 const s=r.stats, values=[ratio(s.paired,s.traps),s.waits,s.traps?s.breaks:"—",s.reads,ratio(s.retryWins,s.retry),ratio(s.wins-s.retryWins,s.repass-s.retry),ratio(s.driftPass,s.drift),s.unwind,s.relay,ratio(s.bendPass,s.bends),ratio(s.missGain,s.miss),ratio(s.lostGain,s.lost),s.linked,ratio(s.returns,s.hits),ratio(s.recoveries,s.slides)];
 return '<tr><td><button type="button" data-run="'+i+'">'+label(r,i)+'</button></td>'+values.map(v=>'<td>'+v+'</td>').join('')+'</tr>'
}).join('');
const misses=races.filter(r=>r.stats.missGain>0);
const touched=races.filter(r=>r.stats.hits>0);
$('specific').textContent=(misses.length?misses.map(r=>label(r,races.indexOf(r))+' 记录 '+r.stats.missGain+' 次主动失误后追回至少 2 米。').join(' '):'本批次没有记录到主动失误后追回 2 米的案例。')+(touched.length?' '+touched.map(r=>label(r,races.indexOf(r))+' 记录 '+r.stats.returns+' 次撞后恢复，'+r.stats.recoveries+' 次完成止滑。').join(' '):'')+' 事件日志只提供整场汇总，不能将它们与图上某一处接近或超越直接对应。';
$('specific').textContent+=' '+(total.retry?'主动失误后发起 '+total.retry+' 次再次进攻，其中 '+total.retryWins+' 次完成反超。':'本批次未记录到主动失误后再次进攻，尚无这类反超的引擎样本。');
function drawNear(row){
 const local=row.at(-1);
 let view='<g stroke="#254750" stroke-width=".07">';
 for(let j=-15;j<=15;j+=5)view+='<path d="M'+j+' -15V15 M-15 '+j+'H15"/>';
 view+='</g><path d="M-.55 -12.8L0 -14L.55 -12.8" stroke="#fff" stroke-width=".22" fill="none"/>';
 function car(n,x,y,col,label){
  return '<g transform="translate('+x+' '+(-y)+')"><rect x="-1.04" y="-2" rx=".48" width="2.08" height="4" fill="'+col+'" stroke="#06141c" stroke-width=".13"/><rect x="-.72" y="-1.35" width="1.44" height=".41" rx=".11" fill="#14313c"/><text x="0" y=".74" font-size="1.57" font-weight="700" fill="#081933" text-anchor="middle">'+label+'</text></g>'
 }
 if(local)for(const [id,lat,ahead] of local)view+=car(id,lat,ahead,colours[id],id);
 $('near').innerHTML=view+car(-1,0,0,'#f7fbff','P');
 $('nearNote').textContent=local?local.length?'此刻附近 '+local.length+' 辆车。'+local.map(([id,lat,d])=>id+' 号在'+(lat<0?'左':'右')+'侧 '+Math.abs(lat).toFixed(1)+' 米').join('，')+'。':'附近没有捕获到其他车。':'当前采样的行驶方向不稳定，暂不显示相邻车辆。';
}
function flank(row){
 const near=row.at(-1)||[];
 return near.some(([id,x,z])=>x<=-3&&Math.abs(z)<3.65)&&near.some(([id,x,z])=>x>=3&&Math.abs(z)<3.65);
}
function draw(){
 const r=races[current],t=r.tracks[segment],c=$('paths'),width=Math.max(240,Math.floor(c.getBoundingClientRect().width)),height=width>550?280:205;
 const [name,a,b]=src.zones[segment],span=+$('span').value,pad=42,wide=width-pad-15;
 const x=m=>pad+wide*(m-a)/(b-a), y=d=>18+(height-45)*(.5-.5*d/span);
 c.setAttribute('viewBox','0 0 '+width+' '+height);
 let content='<defs><clipPath id="inside"><rect x="'+pad+'" y="18" width="'+wide+'" height="'+(height-45)+'"/></clipPath></defs>';
 const text=(u,v,title,anchor='end')=>'<text x="'+u+'" y="'+v+'" fill="#a6bec6" font-size="11" text-anchor="'+anchor+'">'+title+'</text>';
 let yt=width>460?4:2;
 for(let j=0;j<=yt;j++){
  const v=span*(1-2*j/yt);
  content+='<path stroke="'+(v?'#274652':'#95aeb6')+'" '+(!v?'stroke-dasharray="4 3"':'')+' d="M'+pad+' '+y(v)+'h'+wide+'"/>'+text(pad-6,y(v)+4,v?(v>0?'+':'')+v:'玩家')
 }
 let xt=width>600?6:3;
 for(let j=0;j<=xt;j++){
  const v=a+j*(b-a)/xt;
  content+=text(x(v),height-6,Math.round(v),'middle')
 }
 content+='<g clip-path="url(#inside)">';
 for(let k=0;k<r.field-1;k++){
  let path='',begin=true;
  for(const z of t){
   const v=z[3+k];
   if(v==null){begin=true;continue}
   path+=(begin?'M':'L')+x(z[0]).toFixed(2)+' '+y(v).toFixed(2)+' ';begin=false
  }
  if(path)content+='<path d="'+path+'" stroke="'+colours[k]+'" fill="none" stroke-width="2.3" stroke-linejoin="round"/>';
 }
 c.innerHTML=content+'</g><g id="pin"></g>';
 const focus=()=>{
  const row=t[+$('cursor').value],xx=x(row[0]);let pin='<path stroke="#d7e2e9" stroke-dasharray="2 3" d="M'+xx+' 15 V'+(height-23)+'"/>';
  $('legend').innerHTML=row.slice(3,-1).map((v,k)=>{
    if(v!=null&&Math.abs(v)<=span)pin+='<circle cx="'+xx+'" cy="'+y(v)+'" r="3.8" fill="'+colours[k]+'" stroke="#0b202b"/>';
    return '<span><i style="background:'+colours[k]+'"></i>'+k+' 号 '+(v==null?'—':(v>0?'+':'')+v.toFixed(1)+' m')+'</span>'
  }).join('');
  $('pin').innerHTML=pin;drawNear(row);
  $('focus').textContent=name+'　'+row[0].toFixed(1)+' 米　'+row[1].toFixed(1)+' 秒　P'+row[2]+' / '+r.field;
 };
 $('cursor').oninput=focus;
 const hit=t.findIndex(flank);
 $('beside').disabled=hit<0;
 $('beside').textContent=hit<0?'本段未采到双侧近车':'跳到本段两侧来车的时刻';
 $('beside').onclick=()=>{$('cursor').value=hit;focus()};
 c.onpointermove=c.onclick=ev=>{
  const m=a+(b-a)*(ev.clientX-c.getBoundingClientRect().left-pad)/wide;
  $('cursor').value=t.reduce((best,z,i)=>Math.abs(z[0]-m)<Math.abs(t[best][0]-m)?i:best,0);focus()
 };
 focus()
}
function select(i,z){
 current=i;segment=z;
 const r=races[i],t=r.tracks[z],s=r.stats;
 $('race').value=i;
 [...$('zones').children].forEach((q,n)=>q.setAttribute('aria-pressed',n==z));
 [...$('rows').children].forEach((q,n)=>{q.classList.toggle('active',i==n);q.querySelector('button').setAttribute('aria-current',i==n)});
 $('name').textContent=r.title+'　/　'+levels[r.level]+'难度　/　玩家完赛 P'+r.rank;
 $('summary').textContent='整场累计　'+s.waits+' 段双侧等待，'+s.traps+' 次夹击尝试，'+s.paired+' 次同时到位。'+s.repass+' 次再次进攻，'+s.wins+' 次超越。'+s.start+' 次回追，'+s.gain+' 次追回至少 2 米，'+s.linked+' 次连续交锋，'+s.recoveries+' 次完成止滑，侧碰 '+s.side+' 次、追尾 '+s.rear+' 次。';
 $('cursor').max=t.length-1;$('cursor').value=t.some(flank)?t.findIndex(flank):Math.floor(t.length/2);
 let near=t.flatMap(k=>k.slice(3,-1).filter(v=>v!=null).map(Math.abs));
 $('span').value=[40,100,250,500].find(v=>near.some(d=>d<v*.9))||500;
 draw()
}
$('race').onchange=()=>select(+$('race').value,segment);
$('zones').onclick=e=>{if(e.target.dataset.zone!=null)select(current,+e.target.dataset.zone)};
$('rows').onclick=e=>{if(e.target.dataset.run!=null){select(+e.target.dataset.run,segment);$('race').scrollIntoView({block:'start'})}};
$('span').onchange=draw;
window.onresize=draw;
const city=src.city, slider=$('place'), chart=$('raceGap'), jumps=[...$('keyframe').children];
const hits=[city[1].start,city[1].trace.findIndex((r,i)=>i>city[1].start && Math.abs(r[7])<.01),city[1].end,city[0].end];
slider.max=city[0].trace.length-1;
slider.value=hits[2];
const tags=['R14.52','R14.53'], pens=['#ffb980','#6de8ce'];
function plot(){
 const k=+slider.value, width=Math.max(238,Math.round(chart.getBoundingClientRect().width)),height=width<500?231:279;
 chart.setAttribute('viewBox','0 0 '+width+' '+height);
 const x=i=>42+(city[0].trace[i][0]-5400)*(width-60)/900;
 const y=v=>18+(11-v)*(height-60)/18;
 let b='';
 for(let j=0;j<2;j++){
   let d=city[j];b+='<rect x="'+x(d.start)+'" y="18" width="'+(x(d.end)-x(d.start))+'" height="'+(height-60)+'" fill="'+pens[j]+'" opacity=".095"/>';
 }
 for(const h of [-6,-4,-2,0,2,4,5.3,8,10]){
   b+='<path d="M42 '+y(h)+'H'+(width-18)+'" stroke="'+(h===0?'#89999e':h===5.3?'#f1d087':'#27434e')+'" stroke-dasharray="'+(h===5.3?'5 4':'none')+'"/><text x="35" y="'+(y(h)+4)+'" fill="#b2c8d0" font-size="11" text-anchor="end">'+h+' m</text>';
 }
 for(const xx of width<480?[5400,5850,6300]:[5400,5550,5700,5850,6000,6150,6300]){
   b+='<text x="'+(42+(xx-5400)*(width-60)/900)+'" y="'+(height-16)+'" fill="#b2c8d0" font-size="11" text-anchor="middle">'+xx+'</text>';
 }
 for(let j=0;j<2;j++){
   const data=city[j].trace;
   b+='<path d="'+data.map((r,i)=>(i?'L':'M')+x(i).toFixed(2)+' '+y(r[1]).toFixed(2)).join('')+'" stroke="'+pens[j]+'" stroke-width="'+(j?2.3:4)+'" opacity="'+(j?1:.75)+'" fill="none"/>';
 }
 b+='<path stroke="white" stroke-dasharray="3 4" d="M'+x(k)+' 18V'+(height-42)+'"/>';
 $('delta').innerHTML=city.map((v,i)=>{
   const a=v.trace[k],msg=a[3]?'已达标':a[2]?'漂移进攻中':k<v.start?'等待机会':'已收手';
   b+='<circle r="'+(i?3.5:5)+'" fill="'+pens[i]+'" cx="'+x(k)+'" cy="'+y(a[1])+'"/>';
   return '<span style="color:'+pens[i]+'">'+tags[i]+'　'+msg+'　'+(a[1]>0?'领先 ':'落后 ')+Math.abs(a[1]).toFixed(2)+' m　车速 '+a[6].toFixed(1)+' km/h　尾摆 '+a[7].toFixed(1)+'°</span>'
 }).join('');
 jumps.forEach((btn,i)=>btn.setAttribute('aria-pressed',hits[i]===k));
 $('station').textContent='玩家里程 '+city[0].trace[k][0].toFixed(1)+' 米';
 chart.innerHTML=b;
}
$('timing').textContent=city.map((c,i)=>tags[i]+' 在玩家行至 '+c.trace[c.start][0].toFixed(1)+' 米时发起漂移进攻，'+((c.end-c.start)*.05).toFixed(2)+' 秒后结束，此时领先 '+c.trace[c.end][1].toFixed(2)+' 米。').join(' ');
slider.oninput=plot;
jumps.forEach((btn,i)=>btn.onclick=()=>{slider.value=hits[i];plot()});
chart.onclick=e=>{
 const v=chart.getBoundingClientRect(),m=(e.clientX-v.left-42)/(v.width-60)*900+5400;
 const i=city[0].trace.findIndex(q=>q[0]>=m);slider.value=i<0?slider.max:i;plot()
};
window.addEventListener('resize',plot);plot();
const cases=src.cases;
$('step').innerHTML=cases.map((c,i)=>'<option value="'+i+'">'+Number((1000*c.step).toFixed(2))+' 毫秒</option>').join('');
$('step').value=cases.findIndex(c=>c.step===.05);
function showCase(){
 const e=cases[+$('step').value].events;
 const names=['首次进攻','未拉开距离','等待后再攻','完成反超'];
 $('caseRows').innerHTML=e.map((v,i)=>'<tr><td style="padding:9px 12px">'+names[i]+'</td><td>'+v[1].toFixed(2)+'</td><td>'+v[2].toFixed(1)+'</td><td>'+(v[3]>0?'+':'')+v[3].toFixed(2)+'</td><td>'+v[4].toFixed(2)+'</td></tr>').join('');
 $('caseNote').textContent='第一次进攻结束时，只领先 '+e[1][3].toFixed(2)+' 米。等到落后 '+Math.abs(e[2][3]).toFixed(2)+' 米，0 号车再攻，经过 '+(e[3][1]-e[2][1]).toFixed(2)+' 秒超过对手，领先 '+e[3][3].toFixed(2)+' 米。';
}
$('step').onchange=showCase;showCase();
const choice=races.find(r=>r.stats.paired)||races.find(r=>r.stats.retryWins)||races.find(r=>r.stats.wins)||races.find(r=>r.stats.traps)||races[0];
select(races.indexOf(choice),0);
</script>
</html>
'''
content=page.replace('__DATA__',json.dumps(data,separators=(',',':'),ensure_ascii=False)).encode('utf8')
assert len(content)<1_500_000,len(content)
out.write_bytes(content)
print('bytes',len(content))

if '--preview' not in sys.argv:
    note=f"""# NEW R14.53　漂移超车与多车攻防

[打开交互评审](Duel193.html) · [上版输入轨迹的基线复演](Baseline193.txt) · [同样输入的新代码复演](Replay193.txt) · [五组步长](Steps193.txt)

## 本轮引擎比赛

{len(runs)} 场完整比赛，覆盖四车、六车和八车。共 {data['finished']} 个车位完成七段赛程并停车。网页前两节展示整场日志计数与 5 Hz 轨迹摘录，后面的案例单独标明来源。下列数值按完成次数除以尝试次数列出。两次均为自动驾驶回归，样本有限。

|行为|R14.52|NEW R14.53|
|---|---:|---:|
|漂移超车|10 / 18|{total['driftPass']} / {total['drift']}|
|连续弯超车|10 / 13|{total['bendPass']} / {total['bends']}|
|夹击同时到位|2 / 2|{total['paired']} / {total['traps']}|
|主动失误后反超|1 / 1|{total['retryWins']} / {total['retry']}|
|被超后夺回位置|4 / 4|{total['wins']-total['retryWins']} / {total['repass']-total['retry']}|
|追回至少 2 米|11 / 17|{total['gain']} / {total['start']}|
|止滑恢复|4 / 4|{total['recoveries']} / {total['slides']}|

新记录包括 {total['unwind']} 次漂移回正后的动力请求增加、{total['relay']} 次第三车到来时暂缓回线。换对手连续交锋 {total['linked']} 次，撞后完成恢复 {total['returns']} 次。方向和动力请求后面还会经过避让、天气、跟车及制动限制，不能把指令直接当成超车次数。原始引擎轨迹无法独立证明某一帧发生了抢线或碰撞。

## 本轮改动

- 在盘山和石林，对手之间的漂移进攻根据车尾回正程度渐进恢复油门。干燥的盘山出口还会检查前方 15、19 和 24 米处的限速。当几个预瞄点速度限制稳定、两车横向净空充足且弯道负荷较低时，才允许将制动预瞄距离逐渐延至 19 米。仍使用前两个预瞄点中较低的速度限值，并保留当前弯速、24 米制动约束和每车加速度上限。未修改车辆的制动能力或玩家控制。
- 双车并排时，进攻方评估前方 0.87 秒的路线空间，满足条件才会尝试把目标线向离开对手的一侧调整 0.31 米。若另一辆车在该侧接近，则重新检查 0.56 秒内的净空，暂缓向其靠拢。后续让路和防撞仍可覆盖这次决定。
- 休闲、舒适保护、飞行、传送、碰撞恢复和道路风险均可阻止新增动作。没有修改原有的 4.4 秒计时、严格领先超过 5.3 米的成功判定或同一对手的路段冷却。原成功、失败与复攻计数路径仍然独立。

## 如何读离线案例

1. 使用同一批 R14.52 玩家轨迹分别执行两版源码。第 4 节来自 Tour192WildRearPark。4 号 AI 在盘山 5,793.39 米进入进攻，5 号当时领先约 5.10 米，双方都由代码驾驶。R14.52 的 4 号车到进攻计时结束时仅领先 4.898 米。R14.53 的 4 号车用时 3.80 秒，在 5,934.76 米领先 5.340 米，达到原有判定线。图的横轴是玩家里程，车速和姿态来自当前模拟步末，领先差与车手里程按步首快照。由 50 毫秒时间步造成的计时差最多一帧。[上版数据](PassBefore193.csv) · [本版数据](PassAfter193.csv)
2. 第 5 节为独立的盘山再攻模拟，从 2,670 米附近起步。0 号车首次进攻未能领先 5.3 米，再次进攻时反超 2 号。此案例沿用上版检查，用来防止更改破坏原行为。[五组独立案例](Case193.csv)
3. 第 6 节将 11 条旧轨迹复演到约 9,530 米。旧轨迹只给玩家位置，天气、接触和车体参数简化。50 毫秒时漂移成功次数为 11，尝试从 19 次变为 18 次。12.5 毫秒时成功 7 次，尝试从 16 次变为 15 次。其余三个时间步的漂移成功和尝试次数持平。不能把单次盘山例子的进步外推到全部赛况。
4. 新版离线断言 494 项通过，包括第三车追近时的保持路线、对方离开后恢复空间、碰撞锁和舒适保护。没有通过本脚本评估游戏帧率或佩戴舒适度。

## 复核

使用 Python 3 与 PowerShell 7。若验证浏览器交互，另需 Playwright 和 Chrome。完整工程的 Assets/NEW_R10 记为 `$assets`。将两次提交中的 Runtime/R164Convoy.cs 路径分别设为 `$old` 与 `$new`。将 `$tracks` 指向旧版 Tour192 开头的玩家轨迹解压目录，将 `$qa` 指向本轮游戏测试目录，或含 Reports 和 QA/Raw193 的评审包根目录。建议在本目录的独立工作副本中执行。

```powershell
& ./replay193.ps1 -SourceFile $old -AssetRoot $assets -TrackRoot $tracks -Tactics -ExitTrace Before
& ./replay193.ps1 -SourceFile $new -AssetRoot $assets -TrackRoot $tracks -Tactics -ExitTrace After -Scenario
$results=foreach($n in 1,2,3,4,6) {{
    "step_ms="+(50/$n)
    & ./replay193.ps1 -SourceFile $old -AssetRoot $assets -TrackRoot $tracks -Slices $n | Select-Object -Last 1
    & ./replay193.ps1 -SourceFile $new -AssetRoot $assets -TrackRoot $tracks -Slices $n | Select-Object -Last 1
}}
$results | Set-Content -LiteralPath ./Steps193.txt -Encoding utf8
python -B -X utf8 ./BuildDuel193.py $qa
python -B -X utf8 ./CheckPage193.py
```
"""
    out.with_name('AI193.md').write_bytes(note.encode('utf8'))
