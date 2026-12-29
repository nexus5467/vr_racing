"""Build the offline NEW R14.50 diagnostics page. Python 3 standard library.
python BuildDuel190.py <QA folder> [output.html]
Pass the local QA folder or the review bundle root (Reports + QA/Raw190).
Requires 11 completed engine logs and matching track files.
The illustration uses a separate offline test in Trace189.txt.
"""
import json,sys,re,csv,gzip
from pathlib import Path
root=Path(sys.argv[1])
source=Path(__file__).resolve().parent
out=Path(sys.argv[2]) if len(sys.argv)>2 else source/'Duel190.html'
bundled=(root/'Reports').is_dir() and (root/'QA/Raw190').is_dir()
def source_names(title):
    return ((root/'Reports'/(title+'.txt'),root/'QA/Raw190'/(title+'_track.csv.gz')) if bundled
            else (root/(title+'.log'),root/(title+'_track.csv')))
order=['NightFourEasyCalmPark','SoftShield185NightSixPark','NightSixParkRight','AltDryPark','ProDryWildPark','NightProWildParkLeft','AltNightProWildParkRight','HeavyWildPark','WildRearPark','Slow184ProWildPark','Slow184WildPark']
zones=[('城市',65,340),('盘山',5320,5990),('石林',7750,8460)]
def parse_line(t,key):
    candidates=[s for s in t.splitlines() if s.startswith(key+' ')]
    assert len(candidates)==1,(key,len(candidates))
    return dict(it.split('=',1) for it in candidates[0].split() if '=' in it)
def num(row,*keys):return [int(row[k]) for k in keys]
def read(n):
    title='Tour190'+n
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
    stats=dict(start=starts,gain=close,drives=drives,miss=starts-lost,missGain=close-gains,missPower=missed,lost=lost,lostGain=gains,linked=linked,
               guard=holds,lift=lifts,cut=cut,slides=int(impact['slides']),recoveries=int(impact['recoveries']),hits=stops,returns=int(pack['returns']),
               side=int(impact['sides']),rear=int(impact['rears']),touch=int(impact['carhits']),drift=int(drive['challenges']),driftPass=int(drive['passes']),bends=int(curves['entries']),bendPass=int(curves['passes']))
    assert 0<=stats['driftPass']<=stats['drift'] and 0<=stats['bendPass']<=stats['bends']
    tracks=[[] for _ in zones]
    with (gzip.open if bundled else open)(track,'rt',encoding='utf-8-sig',newline='') as f:
        for row in csv.DictReader(f):
            p=float(row['p'])
            for i,(_,begin,end) in enumerate(zones):
                if not begin<=p<=end:continue
                mask=int(row['visible'])
                gaps=[round(float(row['s'+str(k)])-p,2) if mask&(1<<k) else None for k in range(count-1)]
                tracks[i].append([p,float(row['seconds']),int(row['rank']),*gaps])
    assert all(len(t)>30 and all(h[0]<=z[0]+.01 for h,z in zip(t,t[1:])) for t in tracks),title
    return dict(title=title,label=label,field=count,level=int(data['level']),rank=int(data['P']),stats=stats,tracks=tracks)
if '--preview' in sys.argv:
    order=[n for n in order if (root/('Tour190'+n+'_track.csv')).is_file() and 'ROUND BENCH done=True' in (root/('Tour190'+n+'.log')).read_text(encoding='utf8',errors='replace')]
else:
    assert len(order)==11 and all(all(k.is_file() for k in source_names('Tour190'+n)) for n in order)
runs=[read(n) for n in order]
total={k:sum(r['stats'][k] for r in runs) for k in runs[0]['stats']}
# The following milestones refer only to the tagged offline replay.
trace=(source/'Trace189.txt').read_text('utf8')
assert 'lead=-5.91' in trace and 'lead=-7.63' in trace and 'lead=-4.97' in trace and 'gain=2.66' in trace
data=dict(runs=runs,total=total,zones=zones,finished=sum(r['field'] for r in runs))
print('runs',len(runs),'entrants',data['finished'],total)
page=r'''<!doctype html>
<html lang="zh-CN"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>深海竞速 · 多车攻防复核 · NEW R14.50</title>
<style>
*{box-sizing:border-box}html{color-scheme:dark;--ink:#ebf4f3;--muted:#9aafb5;--mint:#6de8ce;--amber:#ffb980;--panel:#0d222e;--line:#24414c;background:#071720;color:var(--ink);font:15px/1.75 "Segoe UI","Microsoft YaHei",sans-serif;font-variant-numeric:tabular-nums}body{max-width:1120px;width:91%;margin:auto;padding:28px 0 54px}header,.flex,.legend,.meta,.species{display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap}
header{font-size:12px;letter-spacing:.12em;font-weight:600;color:var(--mint);border-bottom:1px solid var(--line);padding-bottom:18px}h1{font-size:clamp(31px,5.3vw,56px);line-height:1.1;letter-spacing:.02em;margin:36px 0 15px}h2{font-size:clamp(20px,3vw,27px);letter-spacing:.025em;margin:8px 0 0}p{color:var(--muted);max-width:74ch;margin:10px 0}section{margin-top:31px;padding-top:20px;border-top:1px solid var(--line)}small,.badge{font-size:12px;color:var(--mint);letter-spacing:.08em}strong,.value{color:var(--mint)}em{font-style:normal;color:var(--amber)}.badge{border:1px solid #34615f;border-radius:4px;padding:3px 9px}
.stats{display:grid;grid-template-columns:repeat(4,1fr);gap:10px;margin:24px 0 0}.stats>div{border:1px solid var(--line);background:linear-gradient(150deg,#102e38,#0d212b);padding:14px 18px;border-radius:10px}.stats span{display:block;font-size:13px;color:#bdd0d6}.stats b{display:block;color:var(--mint);font-size:clamp(23px,3.4vw,35px);line-height:1.35;font-weight:610}.stats i{font-size:14px;color:var(--muted);font-style:normal}.tabwrap{overflow-x:auto;border:1px solid var(--line);background:#0b1d28;border-radius:9px;margin:14px 0}
table{width:100%;border-collapse:collapse;white-space:nowrap;font-size:13px}th{font-size:12px;color:#b1c6cc;font-weight:500;background:#0f2936}th,td{text-align:right;padding:9px 12px;border-bottom:1px solid #203b47}td:nth-child(1),th:nth-child(1){text-align:left}td:nth-child(4),td:nth-child(5){color:var(--mint)}td:first-child{padding:0}td button{background:none;text-align:left;border:0;padding:9px 12px;font-size:13px;white-space:nowrap;display:block;width:100%;border-radius:0}tr.active{background:#153540}tr.active button{color:var(--mint);box-shadow:inset 3px 0 var(--mint)}tr:last-child td{border:0}tbody tr:hover{background:#193844}
button,select{font:inherit;font-size:14px;cursor:pointer;border-radius:6px;border:1px solid #31515d;color:var(--ink);background:#112c39;padding:6px 11px;max-width:100%}button[aria-pressed=true],button:hover{color:#0e232a;background:var(--mint);border-color:var(--mint)}button:focus-visible,select:focus-visible{outline:2px solid var(--amber);outline-offset:2px}nav{display:flex;gap:5px;flex-wrap:wrap}select{min-width:0}
.panel{background:var(--panel);border-radius:10px;border:1px solid var(--line);padding:16px;margin-top:18px;overflow:hidden}#name{font-family:Consolas,monospace;color:var(--muted);font-size:12px;overflow-wrap:anywhere}#summary{max-width:100%;color:#c5d7da}.legend{justify-content:flex-start;font-size:13px}.legend span{padding:0 5px;color:#abc3cb}.legend i{display:inline-block;width:8px;height:8px;margin-right:5px;border-radius:50%}svg{display:block;width:100%;height:auto;overflow:visible}#paths{touch-action:pan-y;cursor:crosshair}#cursor{width:100%;accent-color:var(--mint);margin:8px 0}#focus{min-height:33px;font-weight:600;color:#d3e8eb}.note{font-size:13px;color:var(--muted);max-width:92ch}.stats .alt b{color:var(--amber)}
.compare{display:grid;grid-template-columns:1fr 1fr;gap:24px;align-items:center}.illustration{background:#102632;padding:20px;border-radius:10px}.illustration header{color:#efbc88;letter-spacing:0}.illustration .distance{display:grid;grid-template-columns:6em auto 4.1em;gap:10px;font-size:13px;align-items:center;padding-top:15px}.distance div{height:8px;border-radius:9px;background:#233e49}.distance i{display:block;height:100%;border-radius:8px}.distance b{text-align:right}footer{color:var(--muted);margin-top:28px;border-top:1px solid var(--line);padding-top:15px;font-size:12px}
@media(max-width:740px){body{width:93%;padding-top:18px}.stats{grid-template-columns:repeat(2,1fr)}.stats>div{padding:11px}.stats span{font-size:12px}.compare{grid-template-columns:100%}.panel{padding:12px}select{width:100%}nav button{font-size:13px}.legend{gap:5px}#focus{font-size:14px}.illustration{padding:12px}.illustration .distance{grid-template-columns:5em auto 4.2em}}
</style>
<header><span>VR RACING　 /　 NEW R14.50</span><span>AI　·　赛后复核</span></header>
<h1>失去位置，怎样追回？</h1>
<p id="intro"></p>
<div id="overview" class="stats"></div>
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
<p id="summary"></p>
</div>
<p class="note">只连接相邻的激活记录。曲线表示累计里程差，不能凭曲线交叉、接近或分离判定进攻、回追或碰撞。下方各项取自游戏对手控制器与完赛日志。</p>
</section>
<section>
<div class="flex"><h2>02　攻防、回追和恢复</h2><span class="badge">引擎事件计数</span></div>
<p>点选行首的场次，切换上方轨迹。漂移和连续弯按「完成超越 / 尝试」统计。两种回追均按「缩短至少 2 米 / 开始追赶」统计。</p>
<div class="tabwrap">
<table><thead><tr><th>比赛 · 天气 · 工况 · 对抗</th><th>漂移</th><th>连续弯</th><th>进攻失误后</th><th>被超越后</th><th>换对手</th><th>撞后恢复 / 受撞</th><th>止滑 / 失稳</th></tr></thead><tbody id="rows"></tbody></table>
</div>
<p id="impact"></p><p id="specific"></p>
<p class="note">超越必须在 4.4 秒内领先超过 5.3 米。换对手只记录相邻挑战中有同一参与者改与另一辆车交锋。撞后恢复统计止滑和碰撞锁解除后的 2.4 秒恢复期结束。止滑只看滑移是否结束。两项可以来自同一次接触，不应相加。</p>
</section>
<section>
<div class="flex"><h2>03　主动失误后的一个例子</h2><span class="badge">离线复演　/　单独统计</span></div>
<div class="compare">
<div><p>将上版慢速八车用例的玩家轨迹输入两版驾驶代码，复演城市弯道。5 号 AI 在 140.7 米处错过进攻时机，落后玩家 5.91 米。上版恢复时已经接近到 2.03 米，安全距离不足，放弃继续追赶。</p>
<p>本版先收油，留出车距，再追原对手。从追赶起点算缩短了 <strong>2.66 米</strong>，从错失机会时算净缩短 <em>0.94 米</em>。这辆车仍在玩家身后，没有完成超越。</p></div>
<div class="illustration"><header><span>5 号车落后玩家的距离</span><span>离线 · 米</span></header>
<div class="distance"><span>错失进攻</span><div><i style="width:73.875%;background:#94adbe"></i></div><b>5.91</b></div>
<div class="distance"><span>收油后</span><div><i style="width:95.375%;background:#ffb980"></i></div><b>7.63</b></div>
<div class="distance"><span>追赶结束</span><div><i style="width:62.125%;background:#6de8ce"></i></div><b>4.97</b></div>
<p class="note">Tour189Slow184WildPark · 仅取 Trace189.txt 的三条状态切换记录，未计入上面的本轮引擎比赛。</p></div></div></section>
<footer>数据取自各场次 R164 RESULT、R165 DATA、R166 HIT、R185 RACE、R186 SUMMARY、R187 DUEL、R188 CRAFT 和 R190 PURSUIT。横轴为赛程距离，轨迹采用模拟时间。固定步长测试不用于评估帧率或头显舒适度。</footer>
<script>
const src=__DATA__;
const $=k=>document.getElementById(k), races=src.runs, total=src.total;
const colours=['#60e7ce','#ffb36b','#90adff','#e69cc6','#f5e589','#9ee286','#b698ff'];
let current=0, segment=0;
const ratio=(a,b)=>b?a+' / '+b:'—';
const levels=['轻松','标准','挑战'];
$('intro').textContent=races.length+' 场全程回归，共 '+src.finished+' 个车位完赛。对手在错失进攻后与被超越后，都可能等待车距拉开再追原车。下表将两类机会分开统计。';
$('overview').innerHTML=[[total.driftPass,total.drift,'漂移超越'],[total.bendPass,total.bends,'连续弯超越'],[total.missGain,total.miss,'进攻失误后追回 ≥ 2 米'],[total.lostGain,total.lost,'被超越后追回 ≥ 2 米']].map(([a,b,c],i)=>'<div class="'+(i==2?'alt':'')+'"><span>'+c+'</span><b>'+(b?a+' <i>/ '+b+'</i>':'—')+'</b></div>').join('');
$('impact').textContent='本轮记录 '+total.linked+' 次换对手连续交锋，主动失误后有 '+total.missPower+' 次实际提速超过基础目标，'+total.lift+' 次收油留出跟车距离。新增侧向保护介入 '+total.guard+' 个连续片段。全程有 '+total.hits+' 次进入撞后恢复，'+total.returns+' 次完成。';
const label=(r,i)=>String(i+1).padStart(2,'0')+'　'+r.label;
$('race').innerHTML=races.map((r,i)=>'<option value="'+i+'">'+label(r,i)+'</option>').join('');
$('zones').innerHTML=src.zones.map((z,i)=>'<button type="button" data-zone="'+i+'">'+z[0]+'</button>').join('');
$('rows').innerHTML=races.map((r,i)=>{
 const s=r.stats, values=[ratio(s.driftPass,s.drift),ratio(s.bendPass,s.bends),ratio(s.missGain,s.miss),ratio(s.lostGain,s.lost),s.linked,ratio(s.returns,s.hits),ratio(s.recoveries,s.slides)];
 return '<tr><td><button type="button" data-run="'+i+'">'+label(r,i)+'</button></td>'+values.map(v=>'<td>'+v+'</td>').join('')+'</tr>'
}).join('');
const misses=races.filter(r=>r.stats.missGain>0);
const touched=races.filter(r=>r.stats.hits>0);
$('specific').textContent=(misses.length?misses.map(r=>label(r,races.indexOf(r))+' 记录 '+r.stats.missGain+' 次主动失误后追回至少 2 米。').join(' '):'本批次没有记录到主动失误后追回 2 米的案例。')+(touched.length?' '+touched.map(r=>label(r,races.indexOf(r))+' 记录 '+r.stats.returns+' 次撞后恢复，'+r.stats.recoveries+' 次完成止滑。').join(' '):'')+' 事件日志只提供整场汇总，不能将它们与图上某一处接近或超越直接对应。';
function draw(){
 const r=races[current],t=r.tracks[segment],c=$('paths'),width=Math.max(270,Math.floor(c.getBoundingClientRect().width)),height=width>550?280:205;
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
  $('legend').innerHTML=row.slice(3).map((v,k)=>{
    if(v!=null&&Math.abs(v)<=span)pin+='<circle cx="'+xx+'" cy="'+y(v)+'" r="3.8" fill="'+colours[k]+'" stroke="#0b202b"/>';
    return '<span><i style="background:'+colours[k]+'"></i>'+k+' 号 '+(v==null?'—':(v>0?'+':'')+v.toFixed(1)+' m')+'</span>'
  }).join('');
  $('pin').innerHTML=pin;
  $('focus').textContent=name+'　'+row[0].toFixed(1)+' 米　'+row[1].toFixed(1)+' 秒　P'+row[2]+' / '+r.field;
 };
 $('cursor').oninput=focus;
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
 $('summary').textContent='整场累计　'+s.start+' 次回追，'+s.gain+' 次追回至少 2 米，'+s.linked+' 次连续交锋，'+s.recoveries+' 次完成止滑，侧碰 '+s.side+' 次、追尾 '+s.rear+' 次。';
 $('cursor').max=t.length-1;$('cursor').value=Math.floor(t.length/2);
 let near=t.flatMap(k=>k.slice(3).filter(v=>v!=null).map(Math.abs));
 $('span').value=[40,100,250,500].find(v=>near.some(d=>d<v*.9))||500;
 draw()
}
$('race').onchange=()=>select(+$('race').value,segment);
$('zones').onclick=e=>{if(e.target.dataset.zone!=null)select(current,+e.target.dataset.zone)};
$('rows').onclick=e=>{if(e.target.dataset.run!=null){select(+e.target.dataset.run,segment);$('race').scrollIntoView({block:'start'})}};
$('span').onchange=draw;
window.onresize=draw;
select(Math.max(0,races.findIndex(r=>r.stats.missGain>0)),0);
</script>
</html>
'''
content=page.replace('__DATA__',json.dumps(data,separators=(',',':'),ensure_ascii=False)).encode('utf8')
assert len(content)<1_000_000,len(content)
out.write_bytes(content)
print('bytes',len(content))
