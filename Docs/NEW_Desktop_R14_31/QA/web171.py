from pathlib import Path
import csv,json,sys
d=Path(__file__).resolve().parent
d=d.parent if d.name=="QA" else d.parents[1]/"VR_Art/R14_31_NEW"
def table(name):return list(csv.reader((d/'Reports'/(name+'.csv')).read_text('utf-8-sig').splitlines()))[1:]
def source(name):return json.loads((d/'Reports'/(name+'.json')).read_text('utf8'))
data=dict(sync=source('Sync'),stops=table('Braking'),perf=table('Performance') if (d/'Reports/Performance.csv').exists() else [],fleet=table('Fleet'))
assert len(data['stops'])==3 and len(data['fleet'])==12 and all(len(x)==360 for x in data['sync'])
with (d/'QA/BrakingRaw/Flood171NightCalmFour.csv').open('r',encoding='utf8') as f:
 data['trace']=[[float(z[k]) for k in ('kph','hydro','abs','dc0','dc1','dc2','dc3')] for z in csv.DictReader(f) if int(data['stops'][2][2])<=int(z['tick'])<=int(data['stops'][2][3])]
assert len(data['trace'])==98
html=r"""<!doctype html><html lang="zh-CN">
<head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>雨夜追光 · NEW R14.31 / VR Racing</title>
<style>
:root{color-scheme:dark;--ink:#f1f6fa;--quiet:#a0b0bc;--line:#2c3b47;--teal:#7edbf4;--sky:#9ccaff;--gold:#ff997e;--ground:#0a101c}*{box-sizing:border-box}html{scroll-behavior:smooth;scroll-padding-top:16px}
body{margin:0;background:var(--ground);color:var(--ink);font:15px/1.72 "Segoe UI","Microsoft YaHei UI",sans-serif;font-variant-numeric:tabular-nums}main,nav{width:min(1320px,92%);margin:auto}nav,.split,.row,.tabs,.links{display:flex;align-items:center;gap:10px;flex-wrap:wrap}nav{min-height:74px;justify-content:space-between;border-bottom:1px solid var(--line)}nav strong{font:900 italic 21px Arial;letter-spacing:-.5px}span,small,p{color:var(--quiet)}a{color:var(--sky);text-decoration:none}a:hover{color:white;text-decoration:underline}.links{gap:21px;font-size:13px}nav b{color:var(--teal);font:600 13px Consolas;letter-spacing:1px}.split{justify-content:space-between;align-items:end}.title{margin:42px 0 22px}h1,h2,h3,p{margin:0}h1{font-size:clamp(30px,4vw,58px);letter-spacing:-1.8px;line-height:1.35}h1 i{font:italic 500 .84em Georgia;letter-spacing:-1px;color:var(--sky)}h2{font-size:clamp(22px,2.3vw,33px);font-weight:650}h3{font-size:20px}strong{font-weight:650}.tag{font:600 12px/2.4 Consolas;letter-spacing:2.4px;color:var(--teal)}button,select{border:1px solid #354958;color:#d2dde5;background:#15232d;cursor:pointer;font:inherit;font-size:14px;line-height:1.3;padding:10px 16px;border-radius:5px;max-width:100%}button:hover,select:focus{border-color:var(--teal)}button[aria-selected=true]{background:var(--teal);color:#082224;border-color:var(--teal);font-weight:700}
video,img{display:block;width:100%;aspect-ratio:16/9;border-radius:8px;background:#121d25;object-fit:cover}video{object-fit:contain}section{margin-bottom:42px;border-bottom:1px solid var(--line);padding-bottom:40px}section>.split{margin-bottom:21px}.hero{display:grid;grid-template-columns:minmax(0,3fr) minmax(230px,1fr);gap:24px}.metrics{display:grid;grid-template-columns:1fr 1fr;gap:15px 8px;align-content:center}.meter{padding:6px 5px 15px;border-bottom:1px solid var(--line);min-width:0}.metricTitle{grid-column:1/-1;padding-left:4px}.meter b{display:block;font:600 clamp(22px,2.3vw,34px)/1.35 Consolas;letter-spacing:-1px}.meter span{font-size:13px}.metricTitle strong{color:var(--teal);font-size:17px}small{display:block;font-size:13px;margin-top:12px}kbd{border-radius:4px;background:#223644;color:#d4ebf9;padding:3px 7px;font-family:Consolas}input{width:100%;accent-color:var(--teal);cursor:ew-resize;margin:8px 0}.dual{display:grid;grid-template-columns:1.25fr 1fr;gap:36px}.dual>div,.hero>div{min-width:0}svg{width:100%;display:block;overflow:visible}.key{font:15px Consolas}.badge{font:600 16px Consolas;color:var(--teal)}.plot{background:#13212b;border-radius:8px;padding:24px 25px;margin-top:18px}.brakes{display:grid;grid-template-columns:42px 1fr 65px;gap:15px 9px;align-items:center;margin:26px 0}.bar{height:20px;border-radius:3px;transition:width .25s;background:var(--teal)}.brakes b{font:600 15px Consolas;text-align:right}.two{display:grid;grid-template-columns:1fr 1fr;gap:18px}.tableArea{overflow:auto}table{border-collapse:collapse;width:100%;white-space:nowrap;text-align:right;font:15px/1.55 Consolas,"Microsoft YaHei UI"}td,th{padding:10px 14px;border-bottom:1px solid var(--line)}th{color:var(--quiet);font-size:13px;font-weight:500}td:first-child,th:first-child{text-align:left;padding-left:4px}td:nth-child(6){color:var(--gold)}tr:hover{background:#122532}footer{padding:0 0 50px}.tabs{gap:7px}.gold{color:var(--gold)}.cyan{color:var(--teal)}
@media(max-width:1060px){.hero,.dual{grid-template-columns:1fr}.metrics{grid-template-columns:repeat(4,1fr)}.metricTitle{grid-column:1/-1}.hero{gap:10px}.dual{gap:23px}}
@media(max-width:670px){.two{grid-template-columns:1fr}nav{padding:15px 0}.links{gap:13px}.title{margin:23px 0 14px}section{margin-bottom:23px;padding-bottom:26px}button,select{font-size:13px;padding:9px 11px}.metrics{grid-template-columns:1fr 1fr;gap:4px}.meter{padding-bottom:6px}.plot{padding:16px 13px}p{font-size:14px}.hero{gap:10px}}
.lead{color:#afbfce}.summary{border-top:1px solid #283d53;margin:18px 0;padding-top:12px}.flood{display:grid;grid-template-columns:1fr 1fr;gap:15px}.pressure{height:9px;border-radius:3px;background:#384956;overflow:hidden}.pressure div{background:var(--teal);height:100%}.flood small{display:flex;justify-content:space-between}.chart{background:#101e2e;border-radius:8px;padding:18px 22px}.chart .split{margin-bottom:8px}.telem{width:100%;height:130px;margin:6px 0}#select{margin:10px 0}.hero .meter b{font-size:clamp(22px,2.2vw,31px)}</style></head><body>
<nav><div class="row"><strong>VR RACING</strong><b>NEW R14.31</b></div><div class="links"><a href="#video">实录</a><a href="#drive">制动</a><a href="#glass">车窗</a><a href="#perf">帧时间</a><a href="快速上手.txt">操作说明 ↗</a></div></nav>
<main>
<section id="video"><div class="split title"><div><div class="tag">01 / NIGHT RUN</div><h1>雨夜追光 <i>Night circuit</i></h1><p>团结引擎实录 · 城市八车竞速与大桥制动</p></div><div class="tabs" id="clips"></div></div>
<div class="hero"><video id="movie" controls playsinline preload="metadata"></video>
<div class="metrics"><div class="metricTitle"><strong id="driver"></strong><p id="note"></p></div><div class="meter"><span>车速 · km/h</span><b id="speed"></b></div><div class="meter"><span id="second">参与反光的对手</span><b id="live"></b></div><div class="meter"><span>雨刮换向累计</span><b id="sweeps"></b></div><div class="meter"><span>在场水雾粒子</span><b id="mist"></b></div><div class="meter"><span>滑水强度</span><b id="water"></b></div><div class="meter"><span>ABS 卸压累计</span><b id="abs"></b></div></div></div>
<small>点击播放，拖动视频进度条可同步读取实跑数据。前三段为雨夜八车，最后一段为白天大雨下的四车制动测试。画面以 20 Hz 采集，不代表显示帧率。</small></section>
<section id="lights"><div class="split"><div><div class="tag">02 / LIGHT ON WATER</div><h2>同一条街，白天和入夜</h2></div><div class="tabs" id="angles"></div></div>
<div style="position:relative" id="compare"><img id="lit" alt="夜间路面反射"><img id="day" style="position:absolute;inset:0;clip-path:inset(0 50% 0 0)" alt="白天同位置的湿地"><div id="divider" style="pointer-events:none;position:absolute;inset:0 auto 0 50%;width:2px;background:white"></div></div>
<input id="wipe" type="range" min="0" max="100" value="50" aria-label="拖动明暗分割线"><div class="split"><span>左 · 大雨日景</span><span>右 · 城市雨夜</span></div>
<small>同车、同路线、同采样点。滑动对比路灯和店招的冷暖倒影、制动红光以及轮胎溅起的水雾。采用环境全景与灯源位置计算湿路高光，未启用硬件光追。</small></section>
<section id="drive"><div class="split"><div><div class="tag">03 / BRAKING</div><h2>从 146 km/h 开始制动</h2></div><a href="Reports/Braking.md">查看逐轮复验 ↗</a></div>
<div class="dual"><div><p>812 GTS · 同一座大桥，三次重刹</p><div id="bars" class="brakes"></div><p id="delta"></p><small>每种天气一次。在桥面 450 米处开始制动，量至低于 2 km/h。各次初速相差不到 0.14 km/h。没有关闭 ABS 的对照组，不能用距离差推断 ABS 收益。</small></div>
<div class="chart"><div class="split"><b class="badge" id="stamp"></b><b id="rate" class="gold"></b></div><small>大雨制动 · 四轮保留的制动力矩占比</small>
<div id="corners" class="flood"></div>
<input type="range" min="0" max="97" value="6" id="progress" aria-label="制动经过时间">
<p id="phys"></p><small>100% 表示当次采样未限压。滑水强度为轮胎模型内部值。</small></div></div></section>
<section id="glass"><div class="split"><div><div class="tag">04 / COCKPIT</div><h2>前挡雨痕与机械雨刮</h2></div><div class="row"><select id="fleet" aria-label="选择车型"></select><div id="glassModes" class="tabs"></div></div></div>
<div class="two"><div><img id="cab" alt="驾驶位雨刮"><small>雨刮扫过前挡</small></div><div><img id="other" alt="停刮后雨滴或侧窗"><small id="otherNote"></small></div></div>
<p class="summary" id="spec"></p><small><kbd>I</kbd> 自动 / 关闭 / 间歇 / 常速 / 高速。VR 与低画质使用环境折射，避免额外的场景颜色复制。812 维持原来的敞篷侧面。</small></section>
<section id="perf"><div class="split"><div><div class="tag">05 / FRAME TIME</div><h2>帧时间与海底入水</h2></div><div id="stages" class="tabs"></div></div>
<div class="tableArea"><table><thead><tr><th>版本与模式</th><th>样本</th><th>中位数</th><th>P95</th><th>P99</th><th>最慢帧</th><th>超过 16 ms</th></tr></thead><tbody id="timing"></tbody></table></div>
<small>单位为毫秒，数值越低越好。1600 × 900，均衡档，八车，桌面离屏重放。前 120 帧单列，入水取海底赛段 570 至 950 米。城市雨夜离开城市后逐渐恢复日间照明。罩内与终章避雨。</small></section>
<footer><div class="links"><a href="Reports/Braking.csv">制动记录</a><a href="Reports/Race.csv">完赛数据</a><a href="Reports/Performance.md">帧时间报告</a><a href="Reports/Windows.txt">正式构建</a><a href="README.md">完整说明</a></div><small>VR RACING　/　NEW R14.31　·　城市雨夜八车竞速</small></footer></main>
<script>
const dat=__JSON__,$=id=>document.getElementById(id),pct=n=>Math.round(n*100)+'%',put=(id,v)=>$(id).textContent=v
function tabs(id,keys,act,init=0){
 const holder=$(id)
 keys.forEach((label,i)=>{const b=document.createElement('button');b.textContent=label
 b.onclick=()=>{[...holder.children].forEach(el=>el.setAttribute('aria-selected',String(el===b)));act(i)};holder.append(b)})
 holder.children[init].click()
}
const movie=$('movie');let which=0
function display(){const row=dat.sync[which][Math.max(0,Math.min(359,Math.floor(movie.currentTime*20)))]
 put('speed',row[0].toFixed(1));put('live',which===3?pct(row[21]):row[2]);put('mist',row[14]);put('abs',row[5]);put('sweeps',which===2?'—':row[10]);put('water',pct(row[3]))}
function show(){display();if(!movie.paused)requestAnimationFrame(show)}
movie.onplay=show;movie.onseeked=movie.ontimeupdate=display
tabs('clips',['812 · 驾驶位','PG86 · 前挡','812 · 追车','大桥 · 制动'],i=>{
 which=i;const file=['Driver','Wipers','Chase','Brake'][i];movie.pause();movie.preload='auto';movie.src='NEW_R14_31_'+file+'.mp4';movie.load()
 put('driver',['812 GTS　/　城市雨夜','PG86　/　右舵雨刮','812 GTS　/　车外跟拍','812 GTS　/　高速积水'][i])
 put('second',i===3?'车辆位置积水':'参与反光的对手')
 put('note',['观察前车尾灯照亮水雾，路灯在积水里拉出光带。','留意雨滴折射与扫过后的弧形水痕。','观察制动红光、四颗尾灯与车轮喷雾。','约第 14 秒开始制动。完整压降记录见下方。'][i]);display()
})
tabs('angles',['起跑','尾灯','迎面','店招','路口','路灯'],i=>{
 const key=['Low96','Low151','Nose179','Low222','Low292','Low375'][i]
 $('day').src='Frames/Day'+key+'.jpg';$('lit').src='Frames/Night'+key+'.jpg'
},2)
$('wipe').oninput=()=>{let p=+$('wipe').value;$('day').style.clipPath='inset(0 '+(100-p)+'% 0 0)';$('divider').style.left=p+'%'}
$('bars').innerHTML=dat.stops.map((v,i)=>'<span>'+v[1]+'</span><div><div class="bar" style="width:'+Number(v[6])/104*100+'%;background:'+['var(--teal)','var(--sky)','var(--gold)'][i]+'"></div></div><b style="font-size:13px">'+(+v[6]).toFixed(2)+' m</b>').join('')
put('delta','大雨额外用去 '+(dat.stops[2][6]-dat.stops[0][6]).toFixed(2)+' 米，滑水强度峰值为 '+pct(+dat.stops[2][13])+'。')
$('progress').max=dat.trace.length-1
$('progress').oninput=()=>{
 const sec=+$('progress').value,row=dat.trace[sec]
 put('stamp',(sec*.05).toFixed(2)+' s');put('rate',row[0].toFixed(1)+' km/h')
 $('corners').innerHTML=['左前','右前','左后','右后'].map((k,j)=>{
 let v=row[3+j],p=(v*100).toFixed(2)+'%'
 return '<div><small>'+k+'<b>'+p+'</b></small><div class="pressure"><div style="width:'+p+';background:'+(v<.999?'var(--gold)':'var(--teal)')+'"></div></div></div>'
 }).join('')
 put('phys','滑水强度 '+pct(row[1])+'　·　制动段卸压累计 '+(row[2]-dat.trace[0][2])+' 次')
};$('progress').oninput()
let side=0
function refresh(){
 const i=+$('fleet').value,n=String(i).padStart(2,'0'),r=dat.fleet[i]
 $('cab').src='Frames/Cabin'+n+'.jpg';$('other').src='Frames/'+(side?(i?'Window'+n:'Seat171_0_Open'):'Film'+n)+'.jpg'
 put('otherNote',side?i?'侧窗水珠和流痕':'812 敞篷侧面 · 展厅检查':'关闭雨刮后的玻璃水膜')
 put('spec',r[1]+'　·　'+r[2]+' 支机械雨刮　·　'+r[3]+' 个三角面　·　五档检查期间换向 '+r[4]+' 次')
}
dat.fleet.forEach((v,i)=>$('fleet').add(new Option(v[1],i)))
$('fleet').value=9;$('fleet').onchange=refresh
tabs('glassModes',['停刮积水','侧面'],i=>{side=i;refresh()})
const labels={BaseWild:'上版 · 干地激烈',BaseCycle:'上版 · 动态',BaseHeavy:'上版 · 大雨',PassWild:'初版 · 干地激烈',PassCycle:'初版 · 动态',PassHeavy:'初版 · 大雨',Dry:'本轮 · 干地',Night:'本轮 · 城市雨夜',NightWild:'本轮 · 雨夜激烈',Cycle:'本轮 · 动态',Heavy:'本轮 · 大雨',Wild:'本轮 · 干地激烈'}
tabs('stages',['城市','入水段','海底','大桥','全程'],i=>$('timing').innerHTML=dat.perf.filter(q=>+q[1]===[0,7,5,4,-1][i]).map(r=>'<tr>'+[labels[r[0]],...r.slice(4,9),r[10]].map(v=>'<td>'+v+'</td>').join('')+'</tr>').join(''))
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
  for i in range(4):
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
    assert int(l('#mist').inner_text())==data['sync'][i][20*sec][14]
  for i in range(6):
   l('#angles button').nth(i).click()
   l('#wipe').fill(str(i*20))
   assert l('#divider').evaluate('e=>e.style.left')==str(i*20)+'%'
   t.evaluate("async()=>{await Promise.all([...document.images].map(v=>v.decode()))}")
  for i in range(12):
   l('#fleet').select_option(str(i))
   assert data['fleet'][i][1] in l('#spec').inner_text()
   for k in (0,1):
    l('#glassModes button').nth(k).click()
    t.evaluate("async()=>{await Promise.all([...document.images].map(v=>v.decode()))}")
    assert t.evaluate("Array.from(document.images).every(v=>v.naturalWidth>=1200)")
  for i in [0,6,22,97]:
   l('#progress').fill(str(i))
   assert abs(float(l('#stamp').inner_text().split()[0])-i*.05)<.001
   assert abs(float(l('#corners b').nth(1).inner_text().strip('%'))-100*data['trace'][i][4])<.01
  for i in range(5):
   l('#stages button').nth(i).click()
   assert l('#timing tr').count()==12
  for href in t.evaluate("Array.from(document.links).map(a=>a.getAttribute('href'))"):
   if href and not href.startswith('#'):assert (d/href).exists(),href
  for width in [1600,1440,1280,1140,1040,960,851,850,840,760,720,630,570,540,520,460,410,380,350,320]:
   t.set_viewport_size(dict(width=width,height=850))
   assert t.evaluate("document.documentElement.scrollWidth<=window.innerWidth"),width
  assert not errors,errors
  b.close();print('PASS 4 synced videos, 12 cars, 6 comparison views, 5 segments, 20 widths')
