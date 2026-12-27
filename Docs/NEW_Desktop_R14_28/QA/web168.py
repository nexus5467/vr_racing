from pathlib import Path
import csv,json,sys
d=Path(__file__).resolve().parent
d=d.parent if d.name=='QA' else d.parents[1]/'VR_Art/R14_28_NEW'
def tab(k):return list(csv.DictReader((d/'Reports'/(k+'.csv')).read_text('utf8').splitlines()))
def j(t):return json.dumps(t,ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c')
cars=json.loads((d/'Reports/Cars.json').read_text('utf8'));runs=tab('Race');perf=tab('Performance') if (d/'Reports/Performance.csv').is_file() else []
turns=list(csv.DictReader((d/'Source/Drift/Turns.csv').read_text('utf8').splitlines()))
for c in cars:
 c['stable']=sum(int(v['slot'])==c['slot'] and v['version']=='new' and v['input']=='Keys' and v['stable_s'] and float(v['stable_s'])>0 for v in turns)
assert len(cars)==12 and len(runs)==18
for a in range(12):
 for v in ['old','new']:
  for s in ['front','arch','screen','flank','cab']:
   assert (d/'Frames'/f'{v}{a}_{s}.jpg').stat().st_size>12000
html=r"""<!doctype html>
<html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>NEW R14.28 · 城市三连弯</title><style>
:root{color-scheme:dark;--bg:#111418;--ink:#f1f1ed;--sub:#acb4c2;--wire:#343941;--orange:#ff885d;--mint:#9be5ce}
*{box-sizing:border-box}body{margin:0;color:var(--ink);background:var(--bg);font:16px/1.65 "Microsoft YaHei UI",system-ui,sans-serif}header,main,footer{width:min(91%,1220px);margin:auto}header,.row,nav,.tabs{display:flex;align-items:center;justify-content:space-between;gap:1rem;flex-wrap:wrap}header{padding:20px 0;border-bottom:1px solid var(--wire);margin-bottom:30px}header b{font-weight:850;letter-spacing:.05em}small,code,.stat b{font-family:Consolas,monospace;font-variant-numeric:tabular-nums}header b i,small{color:var(--orange);font-style:normal}small{letter-spacing:.14em;font-size:14px;font-weight:bold}a,button,select{color:inherit;text-decoration:none;font:inherit}button,select{background:#20252c;border:1px solid var(--wire);border-radius:6px;padding:9px 16px;cursor:pointer}a:hover,button:hover,button:focus-visible{color:var(--mint)}button[aria-pressed=true]{border-color:var(--mint);color:var(--mint);background:#203933}a:focus-visible,input:focus-visible,button:focus-visible,select:focus-visible{outline:2px solid var(--orange);outline-offset:3px}
.hero{position:relative;width:100%;max-width:100%;min-width:0;border-radius:14px;overflow:hidden;isolation:isolate;min-height:410px;aspect-ratio:2.66/1;display:flex;align-items:end;padding:clamp(18px,4vw,56px)}.hero img,.hero:after{position:absolute;inset:0;width:100%;height:100%;object-fit:cover;z-index:-2}.hero img{object-position:60% 61%}.hero:after{content:"";background:linear-gradient(80deg,#0c1118e8,transparent 79%),linear-gradient(0deg,#090d14c7,transparent 76%);z-index:-1}
h1,h2,h3,p,figure{margin:0}h1{letter-spacing:-.055em;line-height:1.15;font-weight:800;font-size:clamp(40px,6.5vw,84px);margin:.16em 0 .28em}.hero p{color:#ebeef3;max-width:30em}.hero a{display:inline-block;margin-top:22px;padding:10px 20px;color:#121212;background:var(--orange);font-weight:bold;border-radius:4px}section{padding:48px 0 38px;border-bottom:1px solid var(--wire)}h2{font-size:clamp(24px,3.3vw,39px);font-weight:670;letter-spacing:-.04em}h3{font-size:19px;margin:15px 0 4px}.tabs{justify-content:start;gap:8px;margin:17px 0}.tabs button{font-size:14px}
p,figcaption,nav,footer,.note{font-size:15px;color:var(--sub)}figure,video{width:100%;display:block}.cols{display:grid;grid-template-columns:1.65fr 1fr;gap:clamp(16px,3vw,42px);align-items:center;margin-top:17px}.cols>*{min-width:0}video,figure,.plot{border-radius:9px;overflow:hidden;position:relative;background:#070a0e}video,figure{aspect-ratio:16/9}#pick button{display:block;width:100%;text-align:left;margin-bottom:10px;padding:15px 17px}#pick button span{display:block;font-size:14px;color:var(--sub)}#pick button code{color:var(--orange);font-size:13px}
figure img{position:absolute;inset:0;height:100%;width:100%;object-fit:contain}figure b{position:absolute;bottom:14px;border-radius:4px;font-size:14px;padding:3px 10px;background:#0c1119c4;pointer-events:none}figure b.l{left:12px}figure b.r{right:12px}#divider{height:100%;width:2px;position:absolute;top:0;background:white;pointer-events:none}#divider:after{content:'‹  ›';position:absolute;white-space:pre;left:-22px;top:45%;background:#f2f3ef;color:#101011;padding:6px 9px;text-align:center;border-radius:24px;min-width:28px;font-size:18px}#wipe{position:absolute;inset:0;opacity:0;width:100%;height:100%;cursor:ew-resize;margin:0;touch-action:pan-y}figure:focus-within{outline:2px solid var(--mint)}.cars{padding:12px 0}.cars select{max-width:100%}.links{display:flex;flex-wrap:wrap;gap:14px;color:var(--mint);font-size:14px}.stats{display:grid;grid-template-columns:repeat(3,1fr);gap:10px;margin:20px 0}.stat{padding:16px;background:#1b2026;border-top:2px solid var(--wire);border-radius:4px}.stat b{display:block;font-size:clamp(23px,3vw,35px);line-height:1.3}.stat span{color:var(--sub);font-size:14px}.faint{color:var(--sub)}.green{color:var(--mint)}.orange{color:var(--orange)}.plot{padding:20px;background:#1b2026}.plot svg{display:block;width:100%;margin:10px 0}input{width:100%;accent-color:var(--mint)}.scroll{overflow-x:auto}table{width:100%;border-collapse:collapse;font-size:14px;font-variant-numeric:tabular-nums;margin:17px 0}th,td{text-align:right;white-space:nowrap;padding:11px 13px;border-bottom:1px solid var(--wire)}th{font-weight:500;color:var(--sub)}td:first-child,th:first-child{text-align:left}footer{padding:30px 0 50px}.foot{margin-top:16px}.muted{color:var(--sub)}@media(max-width:850px){.cols{grid-template-columns:1fr}.hero{min-height:330px}#pick button{padding:10px 15px}header,nav{gap:10px}nav{font-size:13px}section{padding:30px 0}.hero img{object-position:40% 55%}}@media(max-width:540px){.hero{min-height:285px}.stats{gap:6px}.stat{padding:10px 7px}.stat span{font-size:12px}.stat b{font-size:20px}.tabs button{padding:7px 9px}figure b{font-size:12px;bottom:6px}.plot{padding:13px}p{font-size:14px}#pick button span{font-size:13px}h1{font-size:37px}.hero p{font-size:13px}}
</style>
<body id="top"><header><b>VR RACING　<i>R14.28</i></b><nav><a href="#drive">驾驶实录</a><a href="#finish">外观对照</a><a href="#skid">漂移数据</a><a href="#battle">竞速</a><a href="#time">帧时间</a></nav></header>
<main><div class="hero"><img alt="812 车身反光" src="Frames/new0_front.jpg"><div><small>NEW　/　R14.28</small><h1>城市三连弯</h1><p>同样的入弯动作，油门能改变多少滑角？从驾驶位和车外观察，再用 12 辆车的实测曲线对照。</p><a href="#drive">观看实录　↓</a></div></div>
<section id="drive"><small>01　/　ON TRACK</small><h2>从入漂到回正</h2><div class="cols"><video id="player" controls playsinline preload="metadata"></video><div><div id="pick"></div><p>团结引擎桌面测试画面，每段 18 秒，保留引擎混音。录制使用脚本输入，固定每秒 20 帧。</p><div class="links foot"><a target="_blank" id="watch">单独打开影片 ↗</a></div></div></div></section>
<section id="finish"><div class="row"><div><small>02　/　BODYWORK</small><h2>车身高光与玻璃</h2></div><div class="cars"><select id="vehicle" aria-label="选择车型"></select></div></div>
<div class="tabs" id="angles"></div>
<figure><img id="old" alt="上一版"><img id="fresh" alt="本轮"><b class="l">R14.27</b><b class="r">R14.28</b><i id="divider"></i><input type="range" min="0" max="100" value="47" aria-label="移动新旧款对比线" id="wipe"></figure>
<div class="row foot"><p>左右拖动分隔线，检查轮拱的高光与玻璃边缘。车内取景用于看挡风玻璃，后视镜未按这个观察相机单独刷新。</p><div class="links"><a id="a" target="_blank">原图 ↗</a><a id="b" target="_blank">新版 ↗</a></div></div></section>
<section id="skid"><div class="row"><div><small>03　/　TELEMETRY</small><h2 id="model"></h2></div><select id="car2" aria-label="比较漂移车型"></select></div><div class="tabs" id="version"></div><div class="stats" id="numbers"></div>
<div class="cols"><div class="plot"><div class="row"><b>第一弯 · 车身侧滑角绝对值</b><code id="cursor"></code></div>
<svg id="graph" viewBox="0 0 650 236" role="img" aria-label="首弯给油与松油侧滑角随时间变化"></svg><input id="phase" type="range" min="0" max="32" value="9" aria-label="起漂后经过的时间"><div class="row"><span class="green" id="gas"></span><span class="orange" id="coast"></span></div></div><div><h3>同一弯道，分两次回放</h3><p>起漂后先保持相同输入，0.15 秒时分别给足油门或松油，0.45 秒松手刹，然后短暂反打。拖动时间轴观察两组滑角如何变化。</p><h3>连续换向</h3><p id="flick"></p><div class="links foot"><a href="Reports/Drift.csv">下载 72 组数据 ↗</a><a href="Reports/Surface.csv">表面处理记录 ↗</a></div></div></div></section>
<section id="battle"><small>04　/　RACING</small><h2>高速并排与连续接触</h2><div id="field" class="stats"></div><div class="row"><p>18 场完整回放。并排累计时长按车对计，同一时段可能有多对车辆并行。</p><select id="strength" aria-label="对抗强度"><option value="">全部强度</option><option value="0">休闲</option><option value="1">标准</option><option value="2">激烈</option></select></div>
<div class="scroll"><table><thead><tr><th>回放</th><th>车数</th><th>名次</th><th>并排次数</th><th>并排累计 / 秒</th><th>连续碰撞</th><th>重复拦截</th><th>预判让线</th></tr></thead><tbody id="results"></tbody></table></div><div class="links"><a href="Reports/Race.csv">竞速记录 ↗</a><a href="Reports/Fleet.csv">十二车全程 ↗</a><a href="Source/Drivers/README.md">近接检查 ↗</a></div></section>
<section id="time"><small>05　/　FRAME TIMES</small><h2>赛段帧时间</h2><div id="stages" class="tabs"></div><div class="scroll"><table><thead><tr><th>回放</th><th>帧数</th><th>中位数</th><th>P95</th><th>P99</th><th>最大值</th><th>超过 16 ms</th></tr></thead><tbody id="timing"></tbody></table></div><p>六车首测山口有一次 6 秒长帧，原始样本保留。标有「单独」的场次在构建、录制与打包结束后重跑。数字单位为毫秒。1600 × 900 均衡档，离屏驾驶相机。头显与显示器实际刷新率需单独实测。</p><div class="links foot"><a href="Reports/Performance.md">测试条件 ↗</a><a href="Reports/Streaming.csv">场景加载事件 ↗</a></div></section>
<footer class="row"><span>NEW R14.28　/　团结引擎桌面回放</span><a href="#top">返回顶部 ↑</a></footer></main>
<script>
const $=s=>document.querySelector(s),cars=__cars__,runs=__runs__,perf=__perf__
function tabs(key,items,callback){
 const host=$(key);host.innerHTML='';
 items.forEach((label,index)=>{const b=document.createElement('button');b.innerHTML=label;b.onclick=()=>{for(const q of host.children)q.setAttribute('aria-pressed',q===b?'true':'false');callback(index)};host.appendChild(b)});host.firstElementChild.click()
}
const movie=$('#player');
tabs('#pick',['812 GTS','Rally Hatch','PG86'].map((n,i)=>'<code>0'+(i+1)+'　/　00:18</code><br>'+n+'<span>'+['外部跟拍 · 油门控制滑角','驾驶位 · 键盘方向输入','外部跟拍 · 手刹换向'][i]+'</span>'),i=>{
 movie.pause();movie.poster='Frames/movie'+i+'.jpg';movie.src='NEW_R14_28_'+['812','Rally','PG86'][i]+'.mp4';$('#watch').href=movie.src;
})
let current=0,kind='front',version='Run'
for(const k of ['#vehicle','#car2']){
 const s=$(k);cars.forEach((a,i)=>s.add(new Option(a.name,i)))
 s.onchange=()=>{current=+s.value;$('#vehicle').value=$('#car2').value=String(current);sync()}
}
const clamp=()=>{let pos=+$('#wipe').value;$('#divider').style.left=pos+'%';$('#fresh').style.clipPath='inset(0 0 0 '+pos+'%)'}
$('#wipe').oninput=clamp
function stat(n,title,cl=''){return '<div class="stat"><b class="'+cl+'">'+n+'</b><span>'+title+'</span></div>'}
function sync(){
 const a=cars[current];$('#model').textContent=a.name+' · 控滑'
 $('#a').href=$('#old').src='Frames/old'+current+'_'+kind+'.jpg'
 $('#b').href=$('#fresh').src='Frames/new'+current+'_'+kind+'.jpg';clamp()
 let g=a[version+'Power'],u=a[version+'Coast'],v=a.RunFlick.summary,t=a.RunKeys.summary;
 $('#numbers').innerHTML=stat(g.summary[0].toFixed(1)+'°','松手刹时 · 给油','green')+stat(u.summary[0].toFixed(1)+'°','松手刹时 · 松油','orange')+stat((g.summary[0]-u.summary[0]).toFixed(1)+'°','给油减松油')
 $('#flick').textContent='本轮 '+a.name+' 在持续手刹换向测试中记录 '+v[5]+' 次换向。键盘满舵试验中记录 '+t[3]+' 次起漂，'+a.stable+' 次侧滑角连续三帧回到 3° 以内，'+t[4]+' 次满足有效反打判定。后者还要求偏航稳定。'
 const n=+$('#phase').value,xx=i=>42+18.3*i,yy=y=>207-4.32*Math.min(45,Math.abs(y))
 let lines=''
 for(let c=0;c<=45;c+=15){lines+='<path d="M42 '+yy(c)+' H640" stroke="#39404b"/><text x="0" y="'+(yy(c)+5)+'" fill="#a6b2c0" font-size="16">'+c+'°</text>'}
 lines+='<path d="M'+xx(9)+' 8V211" stroke="#b7c2d1" stroke-dasharray="4 6"/><text x="'+xx(9)+'" y="232" text-anchor="middle" fill="#b7c2d1" font-size="15">松手刹</text>'
 for(const [r,c] of [[g,'#9be5ce'],[u,'#ff885d']]){
 lines+='<polyline fill="none" stroke="'+c+'" stroke-width="3" points="'+r.trace.map((x,i)=>xx(i)+','+yy(x[0])).join(' ')+'"/><circle cx="'+xx(n)+'" cy="'+yy(r.trace[n][0])+'" r="6" fill="'+c+'"/>'
 }
 $('#graph').innerHTML=lines;$('#cursor').textContent='+'+(n*.05).toFixed(2)+' s'
 $('#gas').textContent='给油　'+Math.abs(g.trace[n][0]).toFixed(1)+'°'
 $('#coast').textContent='松油　'+Math.abs(u.trace[n][0]).toFixed(1)+'°'
}
$('#phase').oninput=sync;tabs('#angles',['前侧','前轮拱','门板','风挡外侧','驾驶位'],i=>{kind=['front','arch','flank','screen','cab'][i];sync()})
tabs('#version',['R14.28 本轮','R14.27 对照'],i=>{version=i?'Old':'Run';sync()})
const total=k=>runs.reduce((s,r)=>s+Number(r[k]),0)
$('#field').innerHTML=stat(total('parallel'),'高速并排','green')+stat(total('yields'),'提前让线')+stat(total('suppressed'),'重复拦截')
function row(vals){return '<tr>'+vals.map(x=>'<td>'+x+'</td>').join('')+'</tr>'}
const labels=['六车标准','四车标准','外侧反打','侧向施压','大桥追尾','追尾后侧撞','再次并线','外侧连续接触','轻松难度','标准难度','挑战难度','激烈对抗','休闲对抗','舒适保护','海底右岔','终章飞跃','外侧并排','尾流超车']
function race(){
 const pick=$('#strength').value
 $('#results').innerHTML=runs.map((x,i)=>pick&&x.contact!==pick?'':row([labels[i],x.field,'P'+x.rank,x.parallel,(+x.overlapSeconds).toFixed(1),x.repeat,x.suppressed,x.yields])).join('')
}
$('#strength').onchange=race;race()
const sessions={BaseWild:'旧版 八车激烈',BaseEight:'旧版 八车标准',Four:'四车标准',Six:'六车标准',Eight:'八车标准',Wild:'八车激烈',WildB:'八车激烈复测',SixClean:'六车标准 · 单独复测',SixSolo:'六车标准 · 再测',OldWildSolo:'旧版 八车激烈 · 单独',WildSolo:'八车激烈 · 单独',EightSolo:'八车标准 · 单独',OldEightSolo:'旧版 八车标准 · 单独'}
tabs('#stages',['全程','石林','山口','大桥'],i=>{$('#timing').innerHTML=perf.filter(v=>v.stage==[-1,2,3,4][i]).map(v=>row([sessions[v.case],v.frames,v.median,v.p95,v.p99,v.peak,v.over16])).join('')})
</script></body></html>"""
s=html.replace('__cars__',j(cars)).replace('__runs__',j(runs)).replace('__perf__',j(perf))
(d/'Review.html').write_bytes((s.strip()+'\n').encode())
print('Review page prepared')
if '--check' in sys.argv:
 from playwright.sync_api import sync_playwright
 with sync_playwright() as p:
  b=p.chromium.launch(channel='chrome',headless=True)
  t=b.new_page(viewport=dict(width=1440,height=900));t.set_default_timeout(8000);errors=[]
  t.on('pageerror',lambda e:errors.append(str(e)))
  t.on('requestfailed',lambda r:errors.append(r.url) if '.mp4' not in r.url else None)
  t.goto((d/'Review.html').resolve().as_uri());l=t.locator
  for i in range(3):
   l('#pick button').nth(i).click()
   t.wait_for_function("document.querySelector('video').readyState>=1")
   assert abs(l('#player').evaluate("v=>v.duration")-18)<.05
   l('#player').evaluate("v=>{v.muted=true;v.currentTime=6;return v.play()}")
   t.wait_for_function("document.querySelector('video').currentTime>6.1")
   l('#player').evaluate('v=>v.pause()')
  for i in range(12):
   l('#vehicle').select_option(str(i))
   assert l('#car2').input_value()==str(i)
   for k in range(5):
    l('#angles button').nth(k).click()
    t.evaluate("async()=>{await Promise.all([...document.images].map(v=>v.decode()))}")
    assert t.evaluate("Array.from(document.images).every(v=>v.naturalWidth>=1200)")
   for k in range(2):
    l('#version button').nth(k).click()
    for a in [0,9,32]:
     l('#phase').fill(str(a));assert 'NaN' not in l('#graph').inner_html()+l('#numbers').inner_text()
   l('#wipe').fill(str(i*8));assert l('#divider').evaluate('v=>v.style.left')==str(i*8)+'%'
  for i in ['0','1','2','']:
   l('#strength').select_option(i);assert l('#results tr').count()==sum(not i or v['contact']==i for v in runs)
  for i in range(4):
   l('#stages button').nth(i).click();assert l('#timing tr').count()==13
  for href in t.evaluate("Array.from(document.links).map(a=>a.getAttribute('href'))"):
   if href and not href.startswith(('#','file:')):assert (d/href).exists(),href
  for width in [1600,1440,1280,1140,1040,960,851,850,840,760,720,630,570,540,520,460,410,380,350,320]:
   t.set_viewport_size(dict(width=width,height=850))
   assert t.evaluate("document.documentElement.scrollWidth<=window.innerWidth"),width
  assert not errors,errors
  b.close();print('PASS 3 videos / 120 images / drift graphs / 18 races / 13 benchmarks / 20 widths')
