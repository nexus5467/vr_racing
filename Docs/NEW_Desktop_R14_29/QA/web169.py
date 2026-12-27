from pathlib import Path
import csv,json,sys
d=Path(__file__).resolve().parent
d=d.parent if d.name=='QA' else d.parents[1]/'VR_Art/R14_29_NEW'
def tab(k):return list(csv.DictReader((d/'Reports'/(k+'.csv')).read_text('utf8').splitlines()))
def j(t):return json.dumps(t,ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c')
runs=tab('Race');perf=tab('Performance') if (d/'Reports/Performance.csv').is_file() else []
def dataset(k):return json.loads((d/'Reports'/(k+'.json')).read_text('utf8'))
sync=dataset('Sync');brake=dataset('Brake');margins=tab("Margins")
assert [len(a) for a in sync]==[360]*3 and len(runs)==18
html=r"""<!doctype html>
<html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>NEW R14.29 · 抓地与温度</title><style>
:root{color-scheme:dark;--bg:#111418;--ink:#f1f1ed;--sub:#acb4c2;--wire:#343941;--orange:#ffa269;--mint:#79e2e5}
*{box-sizing:border-box}body{margin:0;color:var(--ink);background:var(--bg);font:16px/1.65 "Microsoft YaHei UI",system-ui,sans-serif}header,main,footer{width:min(91%,1220px);margin:auto}header,.row,nav,.tabs{display:flex;align-items:center;justify-content:space-between;gap:1rem;flex-wrap:wrap}header{padding:20px 0;border-bottom:1px solid var(--wire);margin-bottom:30px}header b{font-weight:850;letter-spacing:.05em}small,code,.stat b{font-family:Consolas,monospace;font-variant-numeric:tabular-nums}header b i,small{color:var(--orange);font-style:normal}small{letter-spacing:.14em;font-size:14px;font-weight:bold}a,button,select{color:inherit;text-decoration:none;font:inherit}button,select{background:#20252c;border:1px solid var(--wire);border-radius:6px;padding:9px 16px;cursor:pointer}a:hover,button:hover,button:focus-visible{color:var(--mint)}button[aria-pressed=true]{border-color:var(--mint);color:var(--mint);background:#203933}a:focus-visible,input:focus-visible,button:focus-visible,select:focus-visible{outline:2px solid var(--orange);outline-offset:3px}
.hero{position:relative;width:100%;max-width:100%;min-width:0;border-radius:14px;overflow:hidden;isolation:isolate;min-height:410px;aspect-ratio:2.66/1;display:flex;align-items:end;padding:clamp(18px,4vw,56px)}.hero img,.hero:after{position:absolute;inset:0;width:100%;height:100%;object-fit:cover;z-index:-2}.hero img{object-position:60% 61%}.hero:after{content:"";background:linear-gradient(80deg,#0c1118e8,transparent 79%),linear-gradient(0deg,#090d14c7,transparent 76%);z-index:-1}
h1,h2,h3,p,figure{margin:0}h1{letter-spacing:-.055em;line-height:1.15;font-weight:800;font-size:clamp(40px,6.5vw,84px);margin:.16em 0 .28em}.hero p{color:#ebeef3;max-width:30em}.hero a{display:inline-block;margin-top:22px;padding:10px 20px;color:#121212;background:var(--orange);font-weight:bold;border-radius:4px}section{padding:48px 0 38px;border-bottom:1px solid var(--wire)}h2{font-size:clamp(24px,3.3vw,39px);font-weight:670;letter-spacing:-.04em}h3{font-size:19px;margin:15px 0 4px}.tabs{justify-content:start;gap:8px;margin:17px 0}.tabs button{font-size:14px}
p,figcaption,nav,footer,.note{font-size:15px;color:var(--sub)}figure,video{width:100%;display:block}.cols{display:grid;grid-template-columns:1.65fr 1fr;gap:clamp(16px,3vw,42px);align-items:center;margin-top:17px}.cols>*{min-width:0}video,figure,.plot{border-radius:9px;overflow:hidden;position:relative;background:#070a0e}video,figure{aspect-ratio:16/9}#pick button{display:block;width:100%;text-align:left;margin-bottom:10px;padding:15px 17px}#pick button span{display:block;font-size:14px;color:var(--sub)}#pick button code{color:var(--orange);font-size:13px}
figure img{position:absolute;inset:0;height:100%;width:100%;object-fit:contain}figure b{position:absolute;bottom:14px;border-radius:4px;font-size:14px;padding:3px 10px;background:#0c1119c4;pointer-events:none}figure b.l{left:12px}figure b.r{right:12px}#divider{height:100%;width:2px;position:absolute;top:0;background:white;pointer-events:none}#divider:after{content:'‹  ›';position:absolute;white-space:pre;left:-22px;top:45%;background:#f2f3ef;color:#101011;padding:6px 9px;text-align:center;border-radius:24px;min-width:28px;font-size:18px}#wipe{position:absolute;inset:0;opacity:0;width:100%;height:100%;cursor:ew-resize;margin:0;touch-action:pan-y}figure:focus-within{outline:2px solid var(--mint)}.cars{padding:12px 0}.cars select{max-width:100%}.links{display:flex;flex-wrap:wrap;gap:14px;color:var(--mint);font-size:14px}.stats{display:grid;grid-template-columns:repeat(3,1fr);gap:10px;margin:20px 0}.stat{padding:16px;background:#1b2026;border-top:2px solid var(--wire);border-radius:4px}.stat b{display:block;font-size:clamp(23px,3vw,35px);line-height:1.3}.stat span{color:var(--sub);font-size:14px}.faint{color:var(--sub)}.green{color:var(--mint)}.orange{color:var(--orange)}.plot{padding:20px;background:#1b2026}.plot svg{display:block;width:100%;margin:10px 0}input{width:100%;accent-color:var(--mint)}.scroll{overflow-x:auto}table{width:100%;border-collapse:collapse;font-size:14px;font-variant-numeric:tabular-nums;margin:17px 0}th,td{text-align:right;white-space:nowrap;padding:11px 13px;border-bottom:1px solid var(--wire)}th{font-weight:500;color:var(--sub)}td:first-child,th:first-child{text-align:left}footer{padding:30px 0 50px}.foot{margin-top:16px}.muted{color:var(--sub)}@media(max-width:850px){.cols{grid-template-columns:1fr}.hero{min-height:330px}#pick button{padding:10px 15px}header,nav{gap:10px}nav{font-size:13px}section{padding:30px 0}.hero img{object-position:40% 55%}}@media(max-width:540px){.hero{min-height:285px}.stats{gap:6px}.stat{padding:10px 7px}.stat span{font-size:12px}.stat b{font-size:20px}.tabs button{padding:7px 9px}figure b{font-size:12px;bottom:6px}.plot{padding:13px}p{font-size:14px}#pick button span{font-size:13px}h1{font-size:37px}.hero p{font-size:13px}}

.live{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px}
.corner{border:1px solid var(--wire);border-radius:8px;padding:14px;background:#1b2026;min-width:0}.corner strong,.clock{font:600 18px Consolas,monospace}
.corner small{font-size:12px}.corner i{display:block;height:4px;background:#363f4d;border-radius:6px;margin:6px 0 10px}.corner i b{display:block;height:100%;border-radius:6px;background:var(--mint)}.corner i.heat b{background:var(--orange)}
.corner label{display:flex;justify-content:space-between;font-size:14px;color:var(--sub)}.corner code{color:var(--ink);font-size:15px}
.dials{display:grid;grid-template-columns:1fr 1fr 1fr;gap:8px}.dials code{display:block;color:var(--mint);font-size:18px}.dials div{padding:11px 0;font-size:13px;color:var(--sub)}
.roads{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:12px;margin:16px 0}.roads img{width:100%;border-radius:7px;display:block}.roads span{font-size:13px;color:var(--sub)}
#plot text{fill:#cad2da;font:15px Consolas,sans-serif}#plot{overflow:visible}.peak{margin:12px 0}.carlabel{font-size:12px;color:var(--sub)}
@media(max-width:850px){.roads{grid-template-columns:1fr}.corner label{font-size:13px}.hero{aspect-ratio:auto}.corner{padding:10px}}@media(max-width:520px){.dials code{font-size:15px}.corner code{font-size:13px}.hero{min-height:260px}.hero p{max-width:19em}}
</style><body id="top"><header><b>VR RACING　<i>R14.29</i></b><nav><a href="#drive">实时回看</a><a href="#hot">制动热量</a><a href="#body">812 曲面</a><a href="#drift">换向</a><a href="#time">加载</a></nav></header><main>
<div class="hero"><img src="Frames/RunStandShoulder.jpg" alt="812 前翼子板实拍"><div><small>NEW　/　R14.29</small><h1>抓地与温度</h1><p>跟着轮胎转过三个街角，听打滑声，观察轮迹，逐帧看四轮如何升温和恢复。</p><a href="#drive">观看实录　↓</a></div></div>
<section id="drive"><small>01　/　DRIVE</small><div class="row"><h2>随车回放</h2><code id="stamp" class="clock"></code></div><div class="tabs" id="clips"></div>
<div class="cols"><div><video id="movie" controls playsinline preload="metadata"></video><div class="dials"><div>车速<code id="speed"></code></div><div>手刹<code id="lever"></code></div><div>摩擦声控制量<code id="sound"></code></div></div></div>
<div><div class="live" id="wheels"></div><div class="dials"><div>累计胎印段<code id="marks"></code></div><div>累计烟团<code id="puffs"></code></div><div>采样间隔<code>50 ms</code></div></div></div></div>
<div class="row"><p>拖动播放器进度条查看当前四轮。蓝色为胎面温度，橙色为盘温。侧滑与纵滑共同决定强度，声音数值为控制量。正常行驶的制动盘不会一直发红。</p><div class="links"><a id="movieFile" target="_blank">单独打开影片 ↗</a></div></div></section>
<section id="hot"><small>02　/　BRAKE TEST</small><h2>七次重刹，驶入海底后降温</h2><div class="tabs" id="brakeCars"></div>
<div class="cols"><div class="plot"><div class="row"><strong id="chartHead"></strong><code id="seconds"></code></div><svg id="plot" viewBox="0 0 630 230" role="img" aria-label="四轮胎面和制动盘温度曲线"></svg><input type="range" id="seek" min="0" max="2349" value="0" aria-label="选择大桥测试时刻"><div class="row"><span class="green">胎面 °C</span><span class="orange">刹车盘 °C</span><span class="faint">灰条 · 制动力</span></div></div><div><h3>选择观察位置</h3><div id="wheelPick" class="tabs"></div><div id="heatInfo" class="stats"></div><p id="peaks"></p><p class="peak">试验重复加速到约 152 km/h，再制动到约 79 km/h。模型依赖轮载、制动力矩、轮速与空气冷却。PG86 后胎在这组极端输入下触及 174°C 模型上限。游戏读数不应当作真实车辆数据。</p><div class="links"><a href="Reports/Brake.csv">测试数据 ↗</a><a href="Source/Thermal/README.md">热模型 ↗</a></div></div></div></section>
<section id="body"><small>03　/　SURFACE</small><h2>812 · 弧面与折边</h2><div class="tabs" id="angles"></div>
<figure><img id="old" alt="前一版"><img id="fresh" alt="本轮"><b class="l">R14.28</b><b class="r">R14.29</b><i id="divider"></i><input id="wipe" type="range" min="0" max="100" value="45" aria-label="新旧对比线"></figure>
<div class="row foot"><p>拖动竖线查看前杠、翼子板和侧裙。车身新增 561 个曲率点，原开口边与九个附属网格未动。静止机位适合检视细节，动态机位的车辆姿态可能略有差别。</p><div class="links"><a id="a" target="_blank">旧图 ↗</a><a id="b" target="_blank">本轮 ↗</a><a href="Source/Body/README.md">几何验证 ↗</a></div></div></section>
<section id="drift"><small>04　/　DIRECTION CHANGE</small><h2>连续换向时，车身偏离了多少？</h2><div class="tabs" id="mode"></div><p>同一城市路线、相同输入，显示每个弯道车身基准点相对路线中心的最大横向偏移，单位米。偏移量并非离墙距离。</p>
<div class="scroll"><table><thead><tr><th>车型</th><th>版本</th><th>第一弯</th><th>第二弯</th><th>第三弯</th><th>最大偏移</th><th>峰值滑角</th></tr></thead><tbody id="offsets"></tbody></table></div>
<div class="links"><a href="Reports/Skid.csv">十二车漂移 48 场 ↗</a><a href="Reports/Fleet.csv">逐车全程 ↗</a><a href="Reports/Race.csv">竞速专项 18 场 ↗</a><a href="Source/Effects/README.md">烟、印与声音 ↗</a></div></section>
<section id="time"><small>05　/　STREAMING</small><h2>山口、大桥与入水段</h2>
<div class="roads"><a href="Frames/Road3.jpg"><img src="Frames/Road3.jpg" alt="山口"><span>01　山口</span></a><a href="Frames/Road4.jpg"><img src="Frames/Road4.jpg" alt="大桥"><span>02　大桥</span></a><a href="Frames/Road5.jpg"><img src="Frames/Road5.jpg" alt="海底"><span>03　海底</span></a></div>
<div class="tabs" id="stages"></div><div class="scroll"><table><thead><tr><th>回放</th><th>帧数</th><th>中位数</th><th>P95</th><th>P99</th><th>最大值</th><th>超过 16 ms</th></tr></thead><tbody id="timing"></tbody></table></div>
<p>Windows 桌面离屏回放，1600 × 900。时间单位为毫秒。发车准备期提前请求大桥和海底场景，首段加载时间也单独列出。没有测试实体头显。</p><div class="links foot"><a href="Reports/Performance.md">复测报告 ↗</a><a href="Reports/Streaming.csv">加载事件 ↗</a></div></section>
<footer class="row"><span>团结引擎游戏实录　/　R14.29</span><a href="#top">回到顶部 ↑</a></footer></main>
<script>
const $=s=>document.querySelector(s),sync=__sync__,heat=__heat__,margins=__margins__,perf=__perf__
function tabs(key,items,callback){
 const host=$(key);host.innerHTML='';
 items.forEach((label,index)=>{const b=document.createElement('button');b.innerHTML=label;b.onclick=()=>{for(const q of host.children)q.setAttribute('aria-pressed',q===b?'true':'false');callback(index)};host.appendChild(b)});host.firstElementChild.click()
}
const clamp=()=>{let pos=+$('#wipe').value;$('#divider').style.left=pos+'%';$('#fresh').style.clipPath='inset(0 0 0 '+pos+'%)'}
function stat(n,title,cl=''){return '<div class="stat"><b class="'+cl+'">'+n+'</b><span>'+title+'</span></div>'}
function row(vals){return '<tr>'+vals.map(x=>'<td>'+x+'</td>').join('')+'</tr>'}
const player=$('#movie');let clip=0,prev=-1,car=0,wheel=0
const corners=['左前','右前','左后','右后']
$('#wheels').innerHTML=corners.map((name,i)=>'<div class="corner"><strong>'+name+'</strong><label>胎面<code id="ty'+i+'"></code></label><i><b id="tb'+i+'"></b></i><label>盘温<code id="di'+i+'"></code></label><i class="heat"><b id="db'+i+'"></b></i><label>滑移<code id="sl'+i+'"></code></label></div>').join('')
const to=(id,v)=>$(id).textContent=v
function display(){
 let n=Math.max(0,Math.min(359,Math.floor(player.currentTime*20+.00001)));if(n===prev)return;prev=n
 const s=sync[clip][n];to('#stamp',(n/20).toFixed(2)+' s　/　18 s');to('#speed',s[0].toFixed(1)+' km/h');to('#lever',s[1]?'拉起':'松开')
 to('#marks',s[2]);to('#puffs',s[3]);to('#sound',Math.round(100*Math.max(s[4],s[5]))+'%')
 corners.forEach((c,i)=>{
  let x=6+i*3;to('#ty'+i,s[x].toFixed(1)+' °C');to('#di'+i,s[x+1].toFixed(1)+' °C');to('#sl'+i,Math.round(s[x+2]*100)+'%')
  $('#tb'+i).style.width=Math.min(100,100*s[x]/120)+'%';$('#db'+i).style.width=Math.min(100,s[x+1])+'%'
 })
}
let raf=0
function step(){display();if(!player.paused&&!player.ended)raf=requestAnimationFrame(step)}
player.onplay=()=>{cancelAnimationFrame(raf);step()};player.onpause=player.onseeked=player.ontimeupdate=display
tabs('#clips',['812 · 给油漂移','PG86 · 连续摆尾','GMS 4×4 · 驾驶位'],i=>{
 clip=i;player.pause();player.poster='Frames/start'+i+'.jpg';player.src='NEW_R14_29_'+['812','PG86','GMS'][i]+'.mp4'
 $('#movieFile').href=player.src;prev=-1;display()
})
function chart(reset){
 const v=heat[car],s=v.samples,h=$('#seek'),len=s.length
 h.max=len-1
 const dt=2+wheel,tt=6+wheel,peak=s.reduce((k,r,i)=>r[dt]>s[k][dt]?i:k,0)
 if(reset)h.value=peak
 const k=+h.value,a=s[k],x=i=>40+580*i/(len-1),y=t=>207-.47*t
 to('#chartHead',v.name+' · '+corners[wheel]);to('#seconds',a[0].toFixed(2)+' s')
 let xml=''
 for(let n=0;n<=400;n+=100)xml+='<path d="M40 '+y(n)+'H620" stroke="#3b4754"/><text x="0" y="'+(y(n)+5)+'">'+n+'</text>'
 for(let i=0;i<len;i+=5)if(s[i][10]>.06)xml+='<path d="M'+x(i)+' 207 v-'+(s[i][10]*177)+'" stroke="#98a3b3" opacity=".22" stroke-width="2"/>'
 for(const [id,c] of [[dt,'#ffa269'],[tt,'#79e2e5']]){
 xml+='<polyline fill="none" stroke="'+c+'" stroke-width="2.7" points="'+s.map((r,i)=>i%3===0?x(i).toFixed(2)+','+y(r[id]).toFixed(2):'').join(' ')+'"/><circle cx="'+x(k)+'" cy="'+y(a[id])+'" r="5" fill="'+c+'"/>'
 }
 xml+='<path d="M'+x(k)+' 14V209" stroke="white" stroke-dasharray="4 4"/><text x="40" y="227">0 s</text><text x="620" y="227" text-anchor="end">'+s[len-1][0]+' s</text>'
 $('#plot').innerHTML=xml
 $('#heatInfo').innerHTML=stat(a[1].toFixed(0),'km/h')+stat(a[tt].toFixed(1),'胎面 °C','green')+stat(a[dt].toFixed(1),'盘温 °C','orange')
 to('#peaks','当前轮盘温由 '+s[0][dt].toFixed(1)+'°C 升至最高 '+s[peak][dt].toFixed(1)+'°C，记录结束时为 '+s[len-1][dt].toFixed(1)+'°C。')
}
tabs('#brakeCars',heat.map(v=>v.name),i=>{car=i;chart(true)});tabs('#wheelPick',corners,i=>{wheel=i;chart(true)});$('#seek').oninput=()=>chart(false)
$('#wipe').oninput=clamp;tabs('#angles',['前保险杠','前翼子板','侧裙','轮拱','前侧全景','车门侧面','风挡'],i=>{
 const tag=['StandNose','StandShoulder','StandSill','StandArch','StandFront','RunFlank','RunScreen'][i]
 $('#a').href=$('#old').src='Frames/Old'+tag+'.jpg';$('#b').href=$('#fresh').src='Frames/Run'+tag+'.jpg';clamp()
})
tabs('#mode',['持续手刹换向','满舵后短反打'],i=>{
 $('#offsets').innerHTML=margins.filter(x=>x.mode===(i?'Keys':'Flick')).map(x=>row([x.slot==='9'?'PG86':'GMS 4×4',x.run.startsWith('Old')?'R14.28':'<b class="green">R14.29</b>',x.bend1,x.bend2,x.bend3,x.worst,x.peakSlip+'°'])).join('')
})
const labels={OldSix:'旧版 六车',OldEight:'旧版 八车',OldWild:'旧版 八车激烈',Four:'四车',Six:'六车',Eight:'八车',Wild:'八车激烈',SixB:'六车 · 复测',EightB:'八车 · 复测',WildB:'八车激烈 · 复测'}
tabs('#stages',['全程','准备期','山口','大桥','海底','入水段'],i=>$('#timing').innerHTML=perf.filter(x=>+x.stage===[-1,-2,3,4,5,7][i]).map(x=>row([labels[x.case],x.frames,x.median,x.p95,x.p99,x.peak,x.over16])).join(''))
</script></body></html>"""
s=html.replace('__perf__',j(perf)).replace('__margins__',j(margins)).replace('__sync__',j(sync)).replace('__heat__',j(brake))
(d/'Review.html').write_bytes((s.strip()+'\n').encode())
print('Timeline ready')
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
    assert int(l('#marks').inner_text())==sync[i][20*sec][2]
    assert int(l('#puffs').inner_text())==sync[i][20*sec][3]
    assert abs(float(l('#ty2').inner_text().split()[0])-sync[i][sec*20][12])<=.051
   l('#brakeCars button').nth(i).click()
   for k in range(4):
    l('#wheelPick button').nth(k).click()
    for n in [0,770,len(brake[i]['samples'])-1]:
     l('#seek').fill(str(n));assert 'NaN' not in l('#plot').inner_html()+l('#heatInfo').inner_text()
     assert abs(float(l('#heatInfo b').last.inner_text())-brake[i]['samples'][n][2+k])<.051
  for k in range(7):
   l('#angles button').nth(k).click();t.evaluate("async()=>{await Promise.all([...document.images].map(v=>v.decode()))}")
   assert t.evaluate("Array.from(document.images).every(v=>v.naturalWidth>=1200)")
   l('#wipe').fill(str(k*15));assert l('#divider').evaluate('v=>v.style.left')==str(k*15)+'%'
  for k in range(2):
   l('#mode button').nth(k).click();assert l('#offsets tr').count()==4
  if perf:
   for k in range(6):
    l('#stages button').nth(k).click();assert l('#timing tr').count()==10
  for href in t.evaluate("Array.from(document.links).map(a=>a.getAttribute('href'))"):
   if href and not href.startswith(('#','file:')) and (perf or 'Performance' not in href and 'Streaming' not in href):assert (d/href).exists(),href
  for width in [1600,1440,1280,1140,1040,960,851,850,840,760,720,630,570,540,520,460,410,380,350,320]:
   t.set_viewport_size(dict(width=width,height=850))
   assert t.evaluate("document.documentElement.scrollWidth<=window.innerWidth"),width
  assert not errors,errors
  b.close();print('PASS synced playback 3x360 / 12 temperature plots / 7 A-B views / 20 widths')
