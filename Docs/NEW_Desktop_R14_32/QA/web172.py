from pathlib import Path
import csv,json,sys
d=Path(__file__).resolve().parent
d=d.parent if d.name=="QA" else d.parents[1]/"VR_Art/R14_32_NEW"
def table(name):return list(csv.reader((d/'Reports'/(name+'.csv')).read_text('utf-8-sig').splitlines()))[1:]
def source(name):return json.loads((d/'Reports'/(name+'.json')).read_text('utf8'))
data=dict(sync=source('Sync'),up=table('Upscale'),tiers=table('Tiers'),perf=table('Performance') if (d/'Reports/Performance.csv').exists() else [])
assert len(data['up'])==4 and len(data['tiers'])==5 and all(len(x)==360 for x in data['sync'])
html=r"""<!doctype html><html lang="zh-CN">
<head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>夜航 · NEW R14.32 / VR Racing</title>
<style>
:root{color-scheme:dark;--ink:#f1f6fa;--quiet:#a0b0bc;--line:#2c3b47;--teal:#9fe2c3;--sky:#9ccaff;--gold:#ff9d78;--ground:#0a101c}*{box-sizing:border-box}html{scroll-behavior:smooth;scroll-padding-top:16px}
body{margin:0;background:var(--ground);color:var(--ink);font:15px/1.72 "Segoe UI","Microsoft YaHei UI",sans-serif;font-variant-numeric:tabular-nums}main,nav{width:min(1320px,92%);margin:auto}nav,.split,.row,.tabs,.links{display:flex;align-items:center;gap:10px;flex-wrap:wrap}nav{min-height:74px;justify-content:space-between;border-bottom:1px solid var(--line)}nav strong{font:900 italic 21px Arial;letter-spacing:-.5px}span,small,p{color:var(--quiet)}a{color:var(--sky);text-decoration:none}a:hover{color:white;text-decoration:underline}.links{gap:21px;font-size:13px}nav b{color:var(--teal);font:600 13px Consolas;letter-spacing:1px}.split{justify-content:space-between;align-items:end}.title{margin:42px 0 22px}h1,h2,h3,p{margin:0}h1{font-size:clamp(30px,4vw,58px);letter-spacing:-1.8px;line-height:1.35}h1 i{font:italic 500 .84em Georgia;letter-spacing:-1px;color:var(--sky)}h2{font-size:clamp(22px,2.3vw,33px);font-weight:650}h3{font-size:20px}strong{font-weight:650}.tag{font:600 12px/2.4 Consolas;letter-spacing:2.4px;color:var(--teal)}button,select{border:1px solid #354958;color:#d2dde5;background:#15232d;cursor:pointer;font:inherit;font-size:14px;line-height:1.3;padding:10px 16px;border-radius:5px;max-width:100%}button:hover,select:focus{border-color:var(--teal)}button[aria-selected=true]{background:var(--teal);color:#082224;border-color:var(--teal);font-weight:700}
video,img{display:block;width:100%;aspect-ratio:16/9;border-radius:8px;background:#121d25;object-fit:cover}video{object-fit:contain}section{margin-bottom:42px;border-bottom:1px solid var(--line);padding-bottom:40px}section>.split{margin-bottom:21px}.hero{display:grid;grid-template-columns:minmax(0,3fr) minmax(230px,1fr);gap:24px}.metrics{display:grid;grid-template-columns:1fr 1fr;gap:15px 8px;align-content:center}.meter{padding:6px 5px 15px;border-bottom:1px solid var(--line);min-width:0}.metricTitle{grid-column:1/-1;padding-left:4px}.meter b{display:block;font:600 clamp(22px,2.3vw,34px)/1.35 Consolas;letter-spacing:-1px}.meter span{font-size:13px}.metricTitle strong{color:var(--teal);font-size:17px}small{display:block;font-size:13px;margin-top:12px}kbd{border-radius:4px;background:#223644;color:#d4ebf9;padding:3px 7px;font-family:Consolas}input{width:100%;accent-color:var(--teal);cursor:ew-resize;margin:8px 0}.dual{display:grid;grid-template-columns:1.25fr 1fr;gap:36px}.dual>div,.hero>div{min-width:0}svg{width:100%;display:block;overflow:visible}.key{font:15px Consolas}.badge{font:600 16px Consolas;color:var(--teal)}.plot{background:#13212b;border-radius:8px;padding:24px 25px;margin-top:18px}.brakes{display:grid;grid-template-columns:42px 1fr 65px;gap:15px 9px;align-items:center;margin:26px 0}.bar{height:20px;border-radius:3px;transition:width .25s;background:var(--teal)}.brakes b{font:600 15px Consolas;text-align:right}.two{display:grid;grid-template-columns:1fr 1fr;gap:18px}.tableArea{overflow:auto}table{border-collapse:collapse;width:100%;white-space:nowrap;text-align:right;font:15px/1.55 Consolas,"Microsoft YaHei UI"}td,th{padding:10px 14px;border-bottom:1px solid var(--line)}th{color:var(--quiet);font-size:13px;font-weight:500}td:first-child,th:first-child{text-align:left;padding-left:4px}td:nth-child(6){color:var(--gold)}tr:hover{background:#122532}footer{padding:0 0 50px}.tabs{gap:7px}.gold{color:var(--gold)}.cyan{color:var(--teal)}
@media(max-width:1060px){.hero,.dual{grid-template-columns:1fr}.metrics{grid-template-columns:repeat(4,1fr)}.metricTitle{grid-column:1/-1}.hero{gap:10px}.dual{gap:23px}}
@media(max-width:670px){.two{grid-template-columns:1fr}nav{padding:15px 0}.links{gap:13px}.title{margin:23px 0 14px}section{margin-bottom:23px;padding-bottom:26px}button,select{font-size:13px;padding:9px 11px}.metrics{grid-template-columns:1fr 1fr;gap:4px}.meter{padding-bottom:6px}.plot{padding:16px 13px}p{font-size:14px}.hero{gap:10px}}
.lead{color:#afbfce}.summary{border-top:1px solid #283d53;margin:18px 0;padding-top:12px}.flood{display:grid;grid-template-columns:1fr 1fr;gap:15px}.pressure{height:9px;border-radius:3px;background:#384956;overflow:hidden}.pressure div{background:var(--teal);height:100%}.flood small{display:flex;justify-content:space-between}.chart{background:#101e2e;border-radius:8px;padding:18px 22px}.chart .split{margin-bottom:8px}.telem{width:100%;height:130px;margin:6px 0}#select{margin:10px 0}.hero .meter b{font-size:clamp(22px,2.2vw,31px)}.pair{position:relative;overflow:hidden;border-radius:9px}.pair .left{position:absolute;inset:0;clip-path:inset(0 50% 0 0)}.divider{position:absolute;inset:0 auto 0 50%;width:2px;background:#fff;pointer-events:none}.flag{position:absolute;top:13px;padding:4px 11px;border:1px solid #ffffff25;background:#0b1826dd;border-radius:4px;color:#deecfa;font-size:13px;pointer-events:none}.first{left:13px}.last{right:13px}.zoom img{border-radius:0}.zoom{overflow:hidden}.zoom img{aspect-ratio:16/9}.row a{margin-right:10px} .num{font:500 22px Consolas;color:var(--teal)} .plate{background:#101e2e;padding:18px 24px;border-radius:8px} .xray{display:grid;gap:18px;grid-template-columns:1fr 1fr;align-items:center}.xray div{min-width:0} .xray p{margin:11px 0}.tint{color:#cbe2f8}.night{color:var(--gold)}.pane img{object-fit:contain}.pair .first,.pair .last{top:auto;bottom:16px}.pair input{margin:0;position:absolute;inset:0;width:100%;height:100%;opacity:.0001;cursor:ew-resize}.pair:focus-within{outline:2px solid var(--teal)}.divider:before{content:'↔';font-size:19px;text-align:center;line-height:34px;position:absolute;top:50%;left:-16px;width:34px;height:34px;border-radius:20px;background:#f9fbff;color:#19222a}.dual{grid-template-columns:minmax(0,2.05fr) minmax(0,1fr);gap:17px}.mini{display:grid;gap:10px;align-content:center}.mini .trim{aspect-ratio:auto}.pos{margin:15px 0}.sectionNote{margin:8px 0}
@media(max-width:870px){.xray,.dual{grid-template-columns:1fr}.flag{font-size:11px}.pair .first,.pair .last{bottom:7px}}@media(max-width:500px){.links{gap:10px}.plate{padding:13px}.num{font-size:18px}}
</style></head><body>
<nav><div class="row"><strong>VR RACING</strong><b>NEW R14.32</b></div><div class="links"><a href="#resolution">超分</a><a href="#mirrors">倒影</a><a href="#studio">812</a><a href="#video">实录</a><a href="#perf">帧时间</a><a href="快速上手.txt">操作说明 ↗</a></div></nav>

<main>
<section id="resolution">
<div class="split title"><div><div class="tag">01 / PC ULTRA　·　1920 × 1080</div><h1>夜航 <i>City reflections</i></h1><p>812 GTS　/　同机位原生与 DLSS 对照</p></div><div id="modes" class="tabs"></div></div>
<div class="pair"><img id="up" alt="DLSS 输出"><img class="left" id="native" alt="原生画面"><div id="divider" class="divider"></div><b class="flag first">原生　1920 × 1080</b><b class="flag last" id="dl"></b><input id="wipe" type="range" min="0" max="100" value="50" aria-label="左右对比原生与 DLSS"></div>
<div class="split pos"><div class="tabs" id="poses"></div><div class="row"><span id="pixels"></span><a id="bigL" target="_blank">原生原图 ↗</a><a id="bigR" target="_blank">超分原图 ↗</a></div></div>
<p class="sectionNote">拖动白线看雨刮边缘、车牌、后视镜和远处的窗框。<kbd>F7</kbd> 切换画质，<kbd>U</kbd> 切换超分。三种 DLSS 输入尺寸均来自 NVIDIA 插件的有效执行回执。</p>
<small>两侧输出相同，原生侧使用 4× MSAA，DLSS 使用时间重建。镜面、车漆与 HUD 的更新时间可能略有差异。输入像素占比不能用于推算帧率收益。</small>
</section>
<section id="mirrors"><div class="split"><div><div class="tag">02 / WET SURFACE</div><h2>灯带之外，看车身倒影</h2></div><div id="wetShots" class="tabs"></div></div>
<div class="pair"><img id="wetOn" alt="积水中的车身轮廓"><img class="left" id="wetOff" alt="保留灯光，关闭对手轮廓"><div id="wetLine" class="divider"></div><b class="flag first">仅灯光与环境</b><b class="flag last">叠加车辆倒影</b><input type="range" min="0" max="100" value="28" id="wetWipe" aria-label="对手倒影开关对照"></div>
<small>同一个模拟步分别绘制两次。拖动分割线移过紫车前轮，比较轮辋、车门和比赛编号在湿路上的倒影。光晕、灯带和环境反射始终保留。</small>
<div class="split pos"><h3>驾驶位与独立后视镜</h3><div class="tabs" id="mirrorPick"></div></div>
<div class="dual"><div><img id="pilot" alt="驾驶位原图"></div><div class="mini"><div><img class="trim" id="rear" alt="后视相机"><small>后视相机画面 · 贴到镜面之前</small></div><div><img id="road" alt="湿地投影缓存"><small>湿路反射缓存 · 黑色部分没有车辆</small></div></div></div>
<div class="tableArea pos"><table><thead><tr><th>画质</th><th>缓存宽度</th><th>近车上限</th><th>实测最多</th><th>后视镜更新</th><th>局部漆面捕获</th></tr></thead><tbody id="tiers"></tbody></table></div>
<small>四档均在雨夜短程重放中采样 498 个渲染帧。刷新按实际时间与车距调度，更新次数不等于赫兹。VR 采用共享投影，急坡、车底与近距离双眼视差可能不完全吻合。</small>
</section>
<section id="studio"><div class="split"><div><div class="tag">03 / BODYWORK</div><h2>812 的清漆与灯组</h2></div><div id="carViews" class="tabs"></div></div>
<div class="two"><div><img id="sun" alt="日间车漆"><small>日间 · 清漆高光与环境反射</small></div><div><img id="rain" alt="雨夜车漆"><small>雨夜 · 透镜、雾光与湿地反射</small></div></div>
<p class="summary">极致档增加 256 × 144 的局部环境采样。灯具与对手的高光随位置改变。VR 保留更轻的全景与光源近似。</p>
<div class="split pos"><h3>702 处城市窗面，两道远山</h3><a href="Source/City/README.md">查看建模说明 ↗</a></div>
<div class="two"><img src="Frames/Shop2.jpg" alt="临街橱窗"><img src="Frames/WetLow375.jpg" alt="灯下远山"></div><small>486 扇楼上窗和 216 处临街橱窗新增窗框、挑檐与灯条。窗内陈列利用有限深度的视差表现。远山沿城市外围增加双层网格。</small></section>
<section id="video"><div class="split"><div><div class="tag">04 / ON TRACK</div><h2>实车视角回放</h2></div><div id="clips" class="tabs"></div></div>
<div class="hero"><video id="movie" controls playsinline preload="auto"></video><div class="metrics"><div class="metricTitle"><strong id="driver"></strong><p id="note"></p></div><div class="meter"><span>车速 · km/h</span><b id="speed"></b></div><div class="meter"><span>路面湿度</span><b id="wet"></b></div><div class="meter"><span>近场灯具</span><b id="lamps"></b></div><div class="meter"><span>水雾粒子</span><b id="mist"></b></div></div></div>
<small>团结引擎实录 · 1440 × 810 · 每秒 20 帧 · 游戏内混音。驾驶位使用 DLSS 质量，车外使用原生辅助机位。播放帧率与游戏性能分开计算。</small></section>
<section id="rt"><div class="xray"><div><div class="tag">05 / RAY QUERY</div><h2>硬件光追独立验证</h2><p>Vulkan 在 RTX 4060 Laptop 上构建了 812 车漆外壳的加速结构，提交 230,400 条射线，并读回 GPU 的命中结果。图中越暖越近，黑色区域未命中。</p><p><b class="num">118,184</b> 个三角面　　<b class="num">22,439</b> 次车身命中</p><small>只测静态车壳和标靶。正式版保留 URP 与 DX11，未启用实时光追。</small><a href="Source/RayLab/README.md">查看独立实验 ↗</a></div><img src="Source/RayLab/Depth.png" alt="实际 GPU 光线命中深度"></div></section>
<section id="perf"><div class="split"><div><div class="tag">06 / FRAME TIME</div><h2>大桥与全程帧时间</h2></div><div id="stages" class="tabs"></div></div>
<div class="tableArea"><table><thead><tr><th>版本与模式</th><th>样本</th><th>中位数</th><th>P95</th><th>P99</th><th>最慢帧</th><th>超过 16 ms</th></tr></thead><tbody id="timing"></tbody></table></div>
<small>单位为毫秒。前六组是 1600 × 900 均衡档重放，末两组是 1920 × 1080 极致档的原生与 DLSS 质量对照。桌面 D3D11 离屏记录，前 120 个采样点单列。不能据此推算头显帧率。</small></section>
<footer><div class="links"><a href="Reports/SuperResolution.md">超分复验</a><a href="Reports/Race.csv">完赛数据</a><a href="Reports/Performance.md">帧时间报告</a><a href="Reports/Windows.txt">正式构建</a><a href="README.md">完整说明</a></div><small>VR RACING　/　NEW R14.32　·　夜航</small></footer></main>
<script>
const dat=__JSON__,$=id=>document.getElementById(id),pct=n=>Math.round(n*100)+'%',put=(id,v)=>$(id).textContent=v
function tabs(id,keys,act,init=0){
 const holder=$(id)
 keys.forEach((label,i)=>{const b=document.createElement('button');b.textContent=label
 b.onclick=()=>{[...holder.children].forEach(el=>el.setAttribute('aria-selected',String(el===b)));act(i)};holder.append(b)})
 holder.children[init].click()
}
function reveal(knob,img,divider){
 const slide=$(knob)
 slide.oninput=()=>{const p=+slide.value;$(img).style.clipPath='inset(0 '+(100-p)+'% 0 0)';$(divider).style.left=p+'%'}
 slide.oninput()
}
const poses=[64,118,132,175,240,320,416,498]
let shot=175,mode=1
function paint(){
 const r=dat.up[mode],name=['原生','质量','均衡','性能'][mode]
 $('native').src='Frames/Native'+shot+'.png';$('up').src='Frames/'+r[1]+shot+'.png'
 $('bigL').href=$('native').getAttribute('src');$('bigR').href=$('up').getAttribute('src')
 put('dl','DLSS '+name+'　'+r[2]+' × '+r[3]+' 输入')
 put('pixels','输入像素 '+(+r[6]).toFixed(1)+'%')
}
tabs('modes',['质量','均衡','性能'],i=>{mode=1+i;paint()})
tabs('poses',poses.map(n=>'F'+n),i=>{shot=poses[i];paint()},3)
reveal('wipe','native','divider')
tabs('wetShots',['起跑格','并排','制动','过弯'],i=>{
 const n=[96,151,179,375][i]
 $('wetOn').src='Frames/On'+n+'.png'
 $('wetOff').src='Frames/Off'+n+'.png'
})
reveal('wetWipe','wetOff','wetLine')
tabs('mirrorPick',['起跑','入弯','超越','出弯'],i=>{
 const n=[132,175,240,320][i]
 $('pilot').src='Frames/Native'+n+'.png'
 $('rear').src='Frames/Mirror'+n+'.png'
 $('road').src='Frames/Road'+n+'.png'
},2)
function row(parts){return '<tr>'+parts.map(v=>'<td>'+v+'</td>').join('')+'</tr>'}
$('tiers').innerHTML=dat.tiers.slice(0,4).map((v,i)=>row([['低','均衡','高','极致'][i],v[14]+' px',[2,4,4,7][i],v[2],v[7],v[9]])).join('')
tabs('carViews',['前翼子板','透镜','尾灯','侧面','前脸','后部'],i=>{
 const key=['Coat78','Lamp150','Tail150','Coat358','Nose179','Low375'][i]
 $('sun').src='Frames/Day'+key+'.jpg';$('rain').src='Frames/Wet'+key+'.jpg'
},1)
const movie=$('movie');let which=0
function display(){const r=dat.sync[which][Math.max(0,Math.min(359,Math.floor(movie.currentTime*20)))]
 put('speed',r[0].toFixed(1));put('wet',pct(r[5]));put('mist',r[3]);put('lamps',r[2])}
function show(){display();if(!movie.paused)requestAnimationFrame(show)}
movie.onplay=show;movie.onseeked=movie.ontimeupdate=display
tabs('clips',['雨夜车内','雨夜追车','日间追车'],i=>{
 which=i;const file=['Cockpit','Chase','Day'][i];movie.pause();movie.src='NEW_R14_32_'+file+'.mp4';movie.load()
 put('driver',['812 GTS · DLSS 质量','812 GTS · 雨夜','812 GTS · 日景'][i])
 put('note',['观察雨滴、清漆和镜中后车','观察轮胎下方的车身倒影','看环境高光经过车身曲面'][i]);display()
})
const labels={OldDry:'上版 · 干地',OldNight:'上版 · 雨夜',OldWild:'上版 · 激烈',Dry:'本轮 · 干地',Night:'本轮 · 雨夜',Wild:'本轮 · 激烈',NightFullHD:'极致 · 原生 1080p',NightFullHDDQuality:'极致 · DLSS 质量'}
tabs('stages',['大桥','城市','入水','海底','全程'],i=>$('timing').innerHTML=dat.perf.filter(q=>+q[1]===[4,0,7,5,-1][i]).map(r=>row([labels[r[0]],...r.slice(4,9),r[10]])).join(''))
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
    assert int(l('#mist').inner_text())==data['sync'][i][20*sec][3]
  def decoded():
   t.evaluate("async()=>{await Promise.all([...document.images].map(v=>v.decode()))}")
  for k in range(3):
   l('#modes button').nth(k).click()
   for i in range(8):
    l('#poses button').nth(i).click()
    decoded()
    assert l('#up').evaluate('v=>v.naturalWidth')==1920 and l('#native').evaluate('v=>v.naturalHeight')==1080
    l('#wipe').fill(str(i*12))
    assert l('#divider').evaluate('e=>e.style.left')==str(i*12)+'%'
  for name,total in [('wetShots',4),('mirrorPick',4),('carViews',6),('stages',5)]:
   for k in range(total):
    l('#'+name+' button').nth(k).click();decoded()
  assert l('#timing tr').count()==8
  for href in t.evaluate("Array.from(document.links).map(a=>a.getAttribute('href'))"):
   if href and not href.startswith('#'):assert (d/href).exists(),href
  for width in [1600,1440,1280,1140,1040,960,851,850,840,760,720,630,570,540,520,460,410,380,350,320]:
   t.set_viewport_size(dict(width=width,height=850))
   assert t.evaluate("document.documentElement.scrollWidth<=window.innerWidth"),width
  assert not errors,errors
  b.close();print('PASS 3 movies, 24 DLSS pairs, 4 wet pairs, 4 mirror sets, 6 812 sets, 20 widths')
