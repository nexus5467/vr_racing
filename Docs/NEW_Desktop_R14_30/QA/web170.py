from pathlib import Path
import csv,json,sys
d=Path(__file__).resolve().parent
d=d.parent if d.name=="QA" else d.parents[1]/"VR_Art/R14_30_NEW"
def table(name):return list(csv.reader((d/'Reports'/(name+'.csv')).read_text('utf-8-sig').splitlines()))[1:]
def source(name):return json.loads((d/'Reports'/(name+'.json')).read_text('utf8'))
data=dict(sync=source('Sync'),cycle=source('Cycle'),stops=table('Stopping'),perf=table('Performance'),fleet=table('Fleet'))
assert len(data['stops'])==12 and len(data['fleet'])==12 and all(len(x)==360 for x in data['sync'])
html=r"""<!doctype html><html lang="zh-CN">
<head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>雨线 · NEW R14.30 / VR Racing</title>
<style>
:root{color-scheme:dark;--ink:#f1f6fa;--quiet:#a0b0bc;--line:#2c3b47;--teal:#7ce1db;--sky:#9ccaff;--gold:#ffc285;--ground:#0d141b}*{box-sizing:border-box}html{scroll-behavior:smooth;scroll-padding-top:16px}
body{margin:0;background:var(--ground);color:var(--ink);font:15px/1.72 "Segoe UI","Microsoft YaHei UI",sans-serif;font-variant-numeric:tabular-nums}main,nav{width:min(1320px,92%);margin:auto}nav,.split,.row,.tabs,.links{display:flex;align-items:center;gap:10px;flex-wrap:wrap}nav{min-height:74px;justify-content:space-between;border-bottom:1px solid var(--line)}nav strong{font:900 italic 21px Arial;letter-spacing:-.5px}span,small,p{color:var(--quiet)}a{color:var(--sky);text-decoration:none}a:hover{color:white;text-decoration:underline}.links{gap:21px;font-size:13px}nav b{color:var(--teal);font:600 13px Consolas;letter-spacing:1px}.split{justify-content:space-between;align-items:end}.title{margin:42px 0 22px}h1,h2,h3,p{margin:0}h1{font-size:clamp(30px,4vw,58px);letter-spacing:-1.8px;line-height:1.35}h1 i{font:italic 500 .84em Georgia;letter-spacing:-1px;color:var(--sky)}h2{font-size:clamp(22px,2.3vw,33px);font-weight:650}h3{font-size:20px}strong{font-weight:650}.tag{font:600 12px/2.4 Consolas;letter-spacing:2.4px;color:var(--teal)}button,select{border:1px solid #354958;color:#d2dde5;background:#15232d;cursor:pointer;font:inherit;font-size:14px;line-height:1.3;padding:10px 16px;border-radius:5px;max-width:100%}button:hover,select:focus{border-color:var(--teal)}button[aria-selected=true]{background:var(--teal);color:#082224;border-color:var(--teal);font-weight:700}
video,img{display:block;width:100%;aspect-ratio:16/9;border-radius:8px;background:#121d25;object-fit:cover}video{object-fit:contain}section{margin-bottom:42px;border-bottom:1px solid var(--line);padding-bottom:40px}section>.split{margin-bottom:21px}.hero{display:grid;grid-template-columns:minmax(0,3fr) minmax(230px,1fr);gap:24px}.metrics{display:grid;grid-template-columns:1fr 1fr;gap:15px 8px;align-content:center}.meter{padding:6px 5px 15px;border-bottom:1px solid var(--line);min-width:0}.metricTitle{grid-column:1/-1;padding-left:4px}.meter b{display:block;font:600 clamp(22px,2.3vw,34px)/1.35 Consolas;letter-spacing:-1px}.meter span{font-size:13px}.metricTitle strong{color:var(--teal);font-size:17px}small{display:block;font-size:13px;margin-top:12px}kbd{border-radius:4px;background:#223644;color:#d4ebf9;padding:3px 7px;font-family:Consolas}input{width:100%;accent-color:var(--teal);cursor:ew-resize;margin:8px 0}.dual{display:grid;grid-template-columns:1.25fr 1fr;gap:36px}.dual>div,.hero>div{min-width:0}svg{width:100%;display:block;overflow:visible}.key{font:15px Consolas}.badge{font:600 16px Consolas;color:var(--teal)}.plot{background:#13212b;border-radius:8px;padding:24px 25px;margin-top:18px}.brakes{display:grid;grid-template-columns:42px 1fr 65px;gap:15px 9px;align-items:center;margin:26px 0}.bar{height:20px;border-radius:3px;transition:width .25s;background:var(--teal)}.brakes b{font:600 15px Consolas;text-align:right}.two{display:grid;grid-template-columns:1fr 1fr;gap:18px}.tableArea{overflow:auto}table{border-collapse:collapse;width:100%;white-space:nowrap;text-align:right;font:15px/1.55 Consolas,"Microsoft YaHei UI"}td,th{padding:10px 14px;border-bottom:1px solid var(--line)}th{color:var(--quiet);font-size:13px;font-weight:500}td:first-child,th:first-child{text-align:left;padding-left:4px}td:nth-child(6){color:var(--gold)}tr:hover{background:#122532}footer{padding:0 0 50px}.tabs{gap:7px}.gold{color:var(--gold)}.cyan{color:var(--teal)}
@media(max-width:1060px){.hero,.dual{grid-template-columns:1fr}.metrics{grid-template-columns:repeat(4,1fr)}.metricTitle{grid-column:1/-1}.hero{gap:10px}.dual{gap:23px}}
@media(max-width:670px){.two{grid-template-columns:1fr}nav{padding:15px 0}.links{gap:13px}.title{margin:23px 0 14px}section{margin-bottom:23px;padding-bottom:26px}button,select{font-size:13px;padding:9px 11px}.metrics{grid-template-columns:1fr 1fr;gap:4px}.meter{padding-bottom:6px}.plot{padding:16px 13px}p{font-size:14px}.hero{gap:10px}}
</style></head><body>
<nav><div class="row"><strong>VR RACING</strong><b>NEW R14.30</b></div><div class="links"><a href="#video">实录</a><a href="#drive">制动</a><a href="#glass">车窗</a><a href="#perf">帧时间</a><a href="快速上手.txt">操作说明 ↗</a></div></nav>
<main><section id="video"><div class="split title"><div><div class="tag">01 / WEATHER TEST</div><h1>雨线 <i>After the rain</i></h1><p>团结引擎实录 · 1440 × 810 · 游戏原声</p></div><div id="clips" class="tabs"></div></div>
<div class="hero"><video id="movie" controls playsinline preload="metadata"></video>
<div class="metrics"><div class="metricTitle"><strong id="driver"></strong><p id="note"></p></div><div class="meter"><span>车速 · km/h</span><b id="speed"></b></div><div class="meter"><span>路面湿度</span><b id="wet"></b></div><div class="meter"><span>纵向抓地比 · 左前</span><b id="grip"></b></div><div class="meter"><span>前左轮排水</span><b id="drain"></b></div><div class="meter"><span>雨刮累计往返</span><b id="sweep"></b></div><div class="meter"><span>在场水雾粒子</span><b id="live"></b></div></div></div>
<small>拖动进度条可核对采样值。采集每秒 20 帧，最后两秒的仪表沿用上一条有效记录。湿度、抓地和排水为游戏模型值。打开车载声音前可先调整本机播放器音量。</small>
</section>
<section id="drive"><div class="split"><div><div class="tag">02 / GRIP</div><h2>雨停了，路面还没干</h2></div><div class="row"><kbd>F4</kbd><span>干地 / 微雨 / 大雨 / 动态</span></div></div>
<div class="dual"><div><p>首个动态周期 · 城市至盘山段</p><div class="plot"><div class="split"><span id="stamp" class="badge"></span><div><b class="cyan" id="rain"></b>　<b class="gold" id="film"></b></div></div>
<svg viewBox="0 0 610 181" role="img" aria-label="动态天气的降雨和路面水膜"><path stroke="#435569" d="M0 11H610M0 85H610M0 159H610" stroke-dasharray="3 6"/><g id="traces"></g><path id="cursor" stroke="#eee" d="M0 5V164"/><g class="key" fill="#a0b0bc"><text y="180">0s</text><text x="282" y="180">82s</text><text x="568" y="180">164s</text></g></svg>
<input type="range" id="clock" aria-label="天气时间"><p id="change"></p></div>
<small>记录包含路线遮蔽。雨量、路面水膜和玻璃残水各自变化。进入海底玻璃罩前降雨会逐渐消退，浮空岛维持月夜。</small></div>
<div><div class="split"><h3>制动距离</h3><select id="car" aria-label="选择制动车型"></select></div><div class="brakes" id="bars"></div><p id="delta"></p><small>城市同一直道，每车每档各一次。探针把起速设为 80 km/h，随后用游戏制动器全力刹车，量到约 2 km/h 以下。<a href="Reports/Stopping.csv">查看全部 36 组数据</a></small></div></div></section>
<section id="glass"><div class="split"><div><div class="tag">03 / COCKPIT</div><h2>雨刮扫过，视野恢复</h2></div><div id="panes" class="tabs"></div></div>
<div class="two"><div><img id="wind" alt="PG86 前挡"><small>PG86 · 关闭雨刮后的前挡积水</small></div><div><img id="window" alt="PG86 侧窗"><small>侧窗的水珠沿重力和相对风向移动</small></div></div>
<div class="split" style="margin:30px 0 14px"><h3>12 款车 · 大雨驾驶位</h3><select id="fleet" aria-label="查看其他车型"></select></div>
<div class="two"><img id="cab" alt="车内向前看"><img id="side" alt="向侧面看或展厅上车"></div>
<small id="spec"></small><small><kbd>I</kbd> 自动 / 关闭 / 间歇 / 常速 / 高速。雨刮臂和胶条沿玻璃曲面绘制，双眼使用相同的扫掠进度。</small></section>
<section id="perf"><div class="split"><div><div class="tag">04 / FRAME TIME</div><h2>进入深海</h2></div><div id="stages" class="tabs"></div></div>
<div class="tableArea"><table><thead><tr><th>版本与天气</th><th>样本</th><th>中位数</th><th>P95</th><th>P99</th><th>最慢帧</th><th>超过 16 ms</th></tr></thead><tbody id="timing"></tbody></table></div>
<small>越低越好，单位为毫秒。八车采用标准对抗，激烈组单列。大雨与动态指所选模式，海底罩内停雨。入水取海底段 570 至 950 米。1600 × 900，均衡档，桌面离屏重放。激烈与动态首测各有一次约 38.6 毫秒的长帧，复测另列。结果无法推算头显帧率。</small>
</section>
<footer><div class="links"><a href="Reports/Weather.md">天气与制动</a><a href="Reports/Board170Verify.txt">上车预载</a><a href="Reports/Performance.md">帧时间报告</a><a href="Reports/Windows.txt">正式构建</a><a href="README.md">完整说明</a></div><small>VR RACING　/　NEW R14.30　·　新做动态天气与湿地驾驶</small></footer></main>
<script>
const dat=__JSON__,$=id=>document.getElementById(id),pct=n=>Math.round(n*100)+'%',put=(id,v)=>$(id).textContent=v;
function tabs(id,keys,act,init=0){
 const holder=$(id);
 keys.forEach((label,i)=>{const b=document.createElement('button');b.textContent=label;
 b.onclick=()=>{[...holder.children].forEach(el=>el.setAttribute('aria-selected',String(el===b)));act(i)};holder.append(b)});
 holder.children[init].click()
}
function choose(id,rows,fn,idx=0){
 const s=$(id);rows.forEach((v,i)=>s.add(new Option(v[1],i)));s.onchange=()=>fn(+s.value,rows[+s.value]);s.value=idx;s.onchange()
}
const movie=$('movie');let which=0;
function display(){const row=dat.sync[which][Math.max(0,Math.min(359,Math.floor(movie.currentTime*20)))];
 put('speed',row[0].toFixed(1));put('wet',pct(row[2]));put('grip',row[5].toFixed(3));put('drain',pct(row[6]));put('sweep',row[9]);put('live',row[10])}
function show(){display();if(!movie.paused)requestAnimationFrame(show)}
movie.onplay=show;movie.onseeked=movie.ontimeupdate=display;
tabs('clips',['大雨 · 车内','微雨 · 车内','大雨 · 车外'],i=>{
 which=i;const file=['Rain','Light','Wake'][i];movie.pause();movie.poster='Frames/'+file+'119.jpg';movie.src='NEW_R14_30_'+file+'.mp4';movie.load();
 put('driver',['PG86　/　右舵','812 GTS　/　敞篷','812 GTS　/　跟车视角'][i]);
 put('note',['观察雨刮回位后水滴重新汇聚','注意轻雨时的间歇扫掠和转弯','看轮后水雾随速度和侧滑变化'][i]);display()
});
choose('car',dat.stops,(i,r)=>{
 $('bars').innerHTML=['干地','微雨','大雨'].map((k,j)=>'<span>'+k+'</span><div><div class="bar" style="width:'+Number(r[j+3])/34*100+'%;background:'+['var(--teal)','var(--sky)','var(--gold)'][j]+'"></div></div><b>'+(+r[j+3]).toFixed(2)+' m</b>').join('');
 put('delta',r[1]+' 在大雨里多用了 '+(r[5]-r[3]).toFixed(2)+' 米，较干地增加 '+r[7]+'%。')
});
const phase=dat.cycle,clock=$('clock');
$('traces').innerHTML=[2,1].map(k=>'<polyline fill="none" stroke="'+(k===1?'#7ce1db':'#ffc285')+'" stroke-width="3" points="'+phase.map(q=>q[0]/164*610+','+(159-q[k]*148)).join(' ')+'"/>').join('');
clock.max=phase.length-1;clock.value=phase.findIndex(q=>q[0]>=132);
clock.oninput=()=>{let q=phase[+clock.value];put('stamp',q[0].toFixed(1)+' s');put('rain','雨量 '+pct(q[1]));put('film','水膜 '+pct(q[2]));$('cursor').setAttribute('transform','translate('+q[0]/164*610+' 0)');put('change','前左轮横向抓地系数比 '+q[3].toFixed(3)+'　雨刮累计 '+q[6]+' 次')};clock.oninput();
tabs('panes',['干地','微雨','大雨'],i=>{let p='Frames/'+['Dry','Light','Heavy'][i];$('wind').src=p+'View246.jpg';$('window').src=p+'Window.jpg'},2);
choose('fleet',dat.fleet,(i,r)=>{
 let n=String(i).padStart(2,'0');$('cab').src='Frames/Cabin'+n+'.jpg';$('side').src='Frames/'+(i?'Window'+n:'Seat170_0_Open')+'.jpg';put('spec',r[1]+(i?'　·　大雨，前挡与侧窗独立采样。':'　·　保留敞篷设计，右图为展厅开门检查。'))},9);
const labels={PriorSix:'R14.29 六车干地',PriorEight:'R14.29 八车干地',PriorWild:'R14.29 八车激烈',Six:'本轮 六车干地',Eight:'本轮 八车干地',Wild:'本轮 八车激烈',Heavy:'本轮 八车大雨',Cycle:'本轮 八车动态',WildCheck:'复测 八车激烈',CycleCheck:'复测 八车动态',EightCheck:'复测 八车干地'};
tabs('stages',['入水段','海底','大桥','城市','全程'],i=>$('timing').innerHTML=dat.perf.filter(q=>+q[1]===[7,5,4,0,-1][i]).map(r=>'<tr>'+[labels[r[0]],...r.slice(4,9),r[10]].map(v=>'<td>'+v+'</td>').join('')+'</tr>').join(''))
</script></body></html>"""
content=html.replace('__JSON__',json.dumps(data,ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c'))
(d/'Review.html').write_bytes((content.strip()+'\n').encode())
if '--check' in sys.argv:
 from playwright.sync_api import sync_playwright
 with sync_playwright() as p:
  b=p.chromium.launch(channel='chrome',headless=True)
  t=b.new_page(viewport=dict(width=1440,height=900));t.set_default_timeout(9500);errors=[]
  t.on('pageerror',lambda e:errors.append(str(e)))
  t.on('requestfailed',lambda r:errors.append(r.url) if '.mp4' not in r.url else None)
  t.goto((d/'Review.html').resolve().as_uri());l=t.locator
  for i in range(3):
   l('#clips button').nth(i).click()
   t.wait_for_function("document.querySelector('video').readyState>=1")
   assert abs(l('#movie').evaluate("v=>v.duration")-18)<.05
   l('#movie').evaluate("v=>{v.muted=true;v.currentTime=4;return v.play()}")
   t.wait_for_function("document.querySelector('video').currentTime>4.15")
   l('#movie').evaluate('v=>v.pause()')
   for sec in [1,6,12,17]:
    l('#movie').evaluate('(v,x)=>v.currentTime=x',sec)
    t.wait_for_function('()=>!document.querySelector("video").seeking')
    t.evaluate('display()')
    assert abs(float(l('#speed').inner_text())-data['sync'][i][20*sec][0])<.051
    assert int(l('#live').inner_text())==data['sync'][i][20*sec][10]
   l('#panes button').nth(i).click()
   t.evaluate("async()=>{await Promise.all([...document.images].map(v=>v.decode()))}")
  for i in range(12):
   for name in ['fleet','car']:l('#'+name).select_option(str(i))
   assert data['stops'][i][1] in l('#delta').inner_text()
   t.evaluate("async()=>{await Promise.all([...document.images].map(v=>v.decode()))}")
   assert t.evaluate("Array.from(document.images).every(v=>v.naturalWidth>=1200)")
  for i in [0,10,115,341]:
   l('#clock').fill(str(i))
   assert abs(float(l('#stamp').inner_text().split()[0])-data['cycle'][i][0])<.051
  for i in range(5):
   l('#stages button').nth(i).click()
   assert l('#timing tr').count()==11
  for href in t.evaluate("Array.from(document.links).map(a=>a.getAttribute('href'))"):
   if href and not href.startswith('#'):assert (d/href).exists(),href
  for width in [1600,1440,1280,1140,1040,960,851,850,840,760,720,630,570,540,520,460,410,380,350,320]:
   t.set_viewport_size(dict(width=width,height=850))
   assert t.evaluate("document.documentElement.scrollWidth<=window.innerWidth"),width
  assert not errors,errors
  b.close();print('PASS 3 video timelines, 12 cars, 3 weather views, 5 segments, 20 widths')
