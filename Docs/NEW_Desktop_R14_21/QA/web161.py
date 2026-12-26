"""Generate the R14.21 offline review. Standard library only for --embed-only.
Full verification needs Python Playwright and installed Chrome.
Usage: python web161.py [folder] [--embed-only]
"""
import argparse,csv,json,math
from pathlib import Path
here=Path(__file__).resolve().parent
p=argparse.ArgumentParser(description=__doc__)
p.add_argument('folder',nargs='?',type=Path,default=Path(__file__).resolve().parents[2]/'VR_Art/R14_21_NEW')
p.add_argument('--embed-only',action='store_true')
options=p.parse_args()
root=options.folder.resolve()
movie='NEW_R14_21_Islands.mp4'
shots=[
 ('deck','航道全景','俯瞰三条并行车道，左侧升向观景台，右侧通往跳台。'),
 ('choose','分流路牌','看路牌和车道色带，提前选择路线。'),
 ('branches','驶入分岔','中间直行，左线与右线从两侧展开。'),
 ('city','夜城天际线','远处的夜城与两侧航标构成进弯参照。'),
 ('cliffs','临崖灯塔','近看岩台剖面、候车棚和沿街暖窗。'),
 ('leftSeat','左线驾驶位','随蓝色标记登上观景台。'),
 ('vista','高台远望','从屋顶上方回看灯塔和三条车道。'),
 ('rightSeat','右线驾驶位','沿橙色箭头接近上坡段。'),
 ('ramp','起跳坡面','观察坡顶轮廓与右侧照明。'),
 ('airSeat','腾空驾驶位','从座舱判断车头姿态与着陆方向。'),
 ('leap','跨越缺口','从侧面观察车辆离地和落坡位置。'),
 ('over','垂直俯视','从上方核对缺口两端与直行线的相对位置。'),
 ('side','车身姿态','观察离地后的车轮和车身俯仰。'),
 ('bridge','平桥辅助','同一条右线在平桥模式下连成连续路面。'),
 ('home','重归主线','三线汇合后，沿路灯驶向夜城。')]
names=['812','Fastback','Electric GT','Hyper','Pocket','Rally','Targa','Track','Widebody','PG86','S34','4×4']
with (root/'Reports/Vehicles.csv').open(encoding='utf-8-sig',newline='') as file:
 rows=list(csv.DictReader(file))
def pack(data):
 return json.dumps(data,ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c')
for k in ['jump','assist','edge']:
 group=sorted([r for r in rows if r['case']==k],key=lambda r:int(r['car']))
 assert [int(x['car']) for x in group]==list(range(12))
 for row in group:
  assert all(math.isfinite(float(row[key])) for key in 'entry_kmh exit_kmh no_wheels_s takeoff_z landing_z impact_mps avg_compression rebound_min max_pitch max_roll lost_again landings'.split())
html=r"""<!doctype html>
<html lang="zh-CN"><head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="color-scheme" content="dark"><title>浮岛飞跃 · 终章评审 | NEW R14.21</title>
<style>
:root{--bg:#080f1b;--fg:#eef6ff;--mut:#9faec3;--rule:#283647;--blue:#60e4fc;--gold:#ffab57;--in:#111d2d;--w:min(90vw,1296px)}
*{box-sizing:border-box}html{scroll-behavior:smooth;scroll-padding-top:22px}
body{margin:0;background:var(--bg);color:var(--fg);font:16px/1.65 "Microsoft YaHei UI","PingFang SC",system-ui,sans-serif}
main,header,footer,.hero{width:var(--w);margin:auto}a,button{color:inherit;text-decoration:none}button{appearance:none;cursor:pointer;background:none;border:0;font:inherit;padding:0}
button:focus-visible,a:focus-visible{outline:3px solid var(--blue);outline-offset:3px}
p,h1,h2,h3,figure,ul{margin:0}button,a{transition:color .18s,background .18s}
code,.mono,td,th,small,.num{font-family:Consolas,"SFMono-Regular","Microsoft YaHei UI",monospace;font-variant-numeric:tabular-nums}
header,nav,.row,.brand,.pages,.tabs,.bigLink,.footlinks{display:flex;align-items:center}
header,.row,footer{justify-content:space-between}
header{height:76px;gap:16px}nav{gap:30px;font-size:14px;color:#c4d4e9}
a:hover,button:hover{color:var(--blue)}.brand{font-weight:800;gap:12px;letter-spacing:.07em;font-size:15px}
.brand i{display:block;background:linear-gradient(90deg,var(--blue) 23%,transparent 23% 33%,#fff 33% 58%,transparent 58% 68%,var(--gold) 68%);transform:skewX(-23deg);width:35px;height:19px;margin-left:4px}
.brand span{color:var(--mut);font-weight:400;border-left:1px solid var(--rule);padding-left:12px;letter-spacing:0}
.hero{position:relative;min-height:clamp(480px,49vw,725px);display:flex;align-items:flex-end;overflow:hidden;background:#15293f;border-radius:5px;isolation:isolate}
.hero img,.hero:after{position:absolute;inset:0;width:100%;height:100%;z-index:-2;object-fit:cover;object-position:center 42%}
.hero:after{content:"";z-index:-1;background:linear-gradient(0deg,#040b18f2,transparent 66%),linear-gradient(35deg,#03091375,transparent 65%)}
.intro{width:100%;padding:clamp(26px,4vw,60px)}
.eyebrow{font:700 12px/1.6 Consolas,monospace;letter-spacing:.16em;color:var(--blue);text-transform:uppercase}
h1{font-size:clamp(50px,7vw,105px);letter-spacing:.015em;line-height:1.18;font-weight:900;margin:.12em 0 .18em}
.intro p{color:#d3dfef;letter-spacing:.075em}.intro .row{align-items:end;gap:16px}
.bigLink{background:var(--gold);color:#15110b;border-radius:3px;gap:20px;padding:14px 23px;font-weight:800;white-space:nowrap}
.bigLink:hover{color:#161009;background:#ffc993}.bigLink small{font-size:12px}
.route{display:grid;grid-template-columns:repeat(3,1fr);gap:24px;margin-top:25px}
.route>button{padding:17px 0;display:flex;text-align:left;gap:17px;align-items:center;border-top:2px solid var(--accent)}
.route b{color:var(--accent);font-size:26px;font-weight:500}.route strong{font-size:18px;display:block}
.route span{display:block;font-size:14px;color:var(--mut)}.route .num{font-size:12px;margin-left:auto;color:var(--accent)}
section{margin-top:85px}.sectionHead{margin-bottom:24px;align-items:end;gap:15px;flex-wrap:wrap}
h2{font-size:clamp(27px,3.4vw,46px);line-height:1.27;font-weight:780;letter-spacing:.02em}
h2 small{color:var(--blue);font-size:14px;vertical-align:top;margin-right:14px;letter-spacing:.08em}
.note{font-size:14px;color:var(--mut)}.screen{overflow:hidden;border:1px solid var(--rule);border-radius:4px}
video,.photos img{width:100%;aspect-ratio:16/9;display:block;background:#050910;object-fit:contain}
.chapters{display:grid;grid-template-columns:repeat(4,1fr);background:#0e1928}
.chapters button{padding:16px 20px;border-top:3px solid transparent;display:flex;gap:14px;align-items:center;justify-content:flex-start}
.chapters code{color:var(--mut);font-size:14px}
.chapters .on{background:#17273b;border-color:var(--gold)}.chapters .on code,.gold{color:var(--gold)}
.guide{display:grid;grid-template-columns:1fr 1.9fr;gap:22px;background:var(--in);border-left:3px solid var(--blue);padding:24px 28px;margin-top:22px;align-items:center}
.guide b{font-size:19px}.guide p{font-size:15px;color:#c3d1e4}
kbd{font:bold 14px Consolas;color:white;border:1px solid #57677f;display:inline-block;padding:5px 9px;border-radius:4px;background:#22334a}
.pages{gap:9px}.pages button{height:42px;width:46px;border:1px solid var(--rule);border-radius:3px;font-size:23px}.pages button:hover{background:var(--in)}
.pages code{margin-right:12px;font-size:14px;color:var(--mut)}.photos{position:relative;background:#000}.photos>a{position:absolute;bottom:14px;right:14px;padding:8px 15px;background:#040b16e0;border:1px solid #7c8fa070;border-radius:3px;font-size:13px}
figcaption{display:flex;align-items:baseline;gap:16px;padding:18px 0}figcaption b{font-size:19px}
.rail{display:grid;grid-template-columns:repeat(8,1fr);gap:10px}
.rail button{position:relative;aspect-ratio:16/9;overflow:hidden;border-radius:3px}
.rail img{width:100%;height:100%;display:block;object-fit:cover}
.rail button span{position:absolute;inset:0;display:flex;align-items:end;justify-content:start;padding:6px 9px;font-size:13px;background:linear-gradient(transparent,#020913df);color:#e0e8f2}
.rail button.on{outline:2px solid var(--blue)}.rail .on span{color:var(--blue)}
.tabs{background:var(--in);border:1px solid var(--rule);border-radius:5px;padding:4px;gap:4px}
.tabs button{font-size:14px;padding:8px 15px;border-radius:3px}.tabs button.on{background:#c0f5ff;color:#0b2232;font-weight:700}
.stats{display:grid;grid-template-columns:repeat(3,1fr);gap:18px;margin:24px 0}
.stats div{border-top:1px solid var(--rule);padding:16px 0}
.stats b{display:block;font:600 clamp(27px,3.6vw,50px)/1.35 Consolas,monospace;letter-spacing:-.045em}.stats span{color:var(--mut);font-size:14px}
table{width:100%;border-collapse:collapse;font-size:15px;text-align:right}
thead{background:#142236}th{color:#bbcade;font-weight:500}td,th{padding:13px 16px;border-bottom:1px solid var(--rule)}
td:first-child,th:first-child{text-align:left}td:first-child{font-weight:bold}tbody tr:hover{background:#112136}
td small{color:#7290aa;margin-right:14px}.bar{background:linear-gradient(90deg,#2cc9ea24 var(--bar),transparent var(--bar))}.ok{color:#80e1c5}.bad{color:#ff9471}
.explain{margin:18px 0}.footlinks{gap:18px;flex-wrap:wrap}.footlinks a{padding:10px 0;border-bottom:1px solid #435776;font-size:14px;color:#ccddf0}
footer{margin:66px auto 0;padding:26px 0 42px;border-top:1px solid var(--rule);display:flex;font-size:13px;color:var(--mut)}
@media(max-width:960px){
 .rail{grid-template-columns:repeat(5,1fr)}.chapters button{padding:13px 8px;gap:8px;justify-content:center}.guide{grid-template-columns:1fr}
 table,tbody{display:block}thead{display:none}tbody{display:grid;grid-template-columns:1fr 1fr;gap:13px}
 tr{display:grid;grid-template-columns:1fr 1fr;gap:10px;background:#0e1928;padding:15px}td{display:block;text-align:left;font-size:17px;padding:3px 0;border:0}
 td:first-child{grid-column:1/-1;padding-bottom:7px;border-bottom:1px solid var(--rule)}
 td:not(:first-child):before{content:attr(data-label);display:block;color:var(--mut);font:12px/1.6 "Microsoft YaHei",sans-serif}
 .bar{background:none}.stats b{font-size:26px}
}
@media(max-width:680px){
 :root{--w:92vw}header{height:62px}.brand{font-size:13px;gap:8px}.brand span{display:none}nav{gap:15px;font-size:13px}
 .hero{min-height:min(120vw,485px)}.intro{padding:21px}.intro .row{flex-direction:column;align-items:start}
 .intro p{font-size:14px;letter-spacing:0}.bigLink{font-size:14px;padding:11px 18px}.hero img{object-position:50% center}.hero:after{background:linear-gradient(0deg,#040c18fa,transparent 87%)}
 .route{grid-template-columns:1fr;gap:0;margin-top:14px}.route>button{padding:11px 0;border-width:1px;gap:13px}.route strong{font-size:16px}.route span{font-size:13px}
 section{margin-top:47px}.sectionHead{margin-bottom:16px}h2 small{margin-right:8px;font-size:12px}
 .chapters{grid-template-columns:1fr 1fr}.chapters button{font-size:14px}.chapters code{font-size:12px}.guide{gap:8px;padding:16px}.guide b{font-size:17px}.guide p{font-size:14px}
 .rail{grid-template-columns:repeat(3,1fr);gap:7px}.rail button span{font-size:12px;padding:4px}figcaption{display:block;padding:13px 0}figcaption b{display:block}
 .pages button{width:39px;height:37px}.pages code{margin-right:0}
 .tabs{width:100%}.tabs button{flex:1;padding:9px 2px;font-size:13px}
 .stats{gap:14px;grid-template-columns:1fr 1fr;margin:14px 0}.stats div{padding:9px 0}.stats div:last-child{grid-column:1/-1}.stats b{font-size:23px}.stats span{font-size:12px}
 tbody{grid-template-columns:1fr}footer{gap:10px;flex-wrap:wrap}.footlinks{gap:12px}
}
@media(prefers-reduced-motion:reduce){html{scroll-behavior:auto}*{transition:none!important}}
</style></head>
<body id="top">
<header><a class="brand" href="#top"><i></i>NEW R14.21 <span>终章试车册</span></a>
<nav><a href="#film">影片</a><a href="#gallery">实拍</a><a href="#data">实测</a></nav></header>
<div class="hero"><img src="Frames/deck.jpg" alt="灯塔照亮浮岛港，中央主桥两侧分别是观景线和跳台">
<div class="intro"><div class="eyebrow">FINAL STAGE　/　浮岛港</div><h1>浮岛飞跃</h1>
<div class="row"><p>三条路线，十二台车。沿着夜航灯，驶向终点。</p>
<a class="bigLink" href="#film" data-seek="0">▶　观看全片 <small>00:56</small></a></div></div></div>
<main>
<div class="route">
<button data-gallery="5" style="--accent:var(--blue)"><b>↖</b><div><strong>左线 · 观景</strong><span>抬升至灯塔旁的高台</span></div><span class="num">01</span></button>
<button data-gallery="2" style="--accent:#dbe5f1"><b>↑</b><div><strong>中线 · 直行</strong><span>沿原主桥穿过浮岛港</span></div><span class="num">02</span></button>
<button data-gallery="10" style="--accent:var(--gold)"><b>↗</b><div><strong>右线 · 飞跃</strong><span>起跳、跨越缺口、接坡落地</span></div><span class="num">03</span></button>
</div>
<section id="film"><div class="row sectionHead"><h2><small>01</small>四个视角</h2><a href="__MOVIE__" class="note">单独打开影片 ↗</a></div>
<div class="screen"><video controls playsinline preload="metadata" poster="Frames/branches.jpg" src="__MOVIE__">请用支持 MP4 的浏览器播放。</video>
<div class="chapters"><button data-seek="0"><code>00:00</code>主桥外景</button><button data-seek="14"><code>00:14</code>左线驾驶</button><button data-seek="28"><code>00:28</code>右线驾驶</button><button data-seek="42"><code>00:42</code>右线跟拍</button></div></div>
<div class="guide"><b>驾驶辅助　<kbd>F10</kbd></b><p>游戏中按 F10，或长按左手柄上方次键 1.15 秒，依次轮换原本、柔和 VR（默认）和平桥。平桥模式下，右侧跳台会接成连续路面。</p></div></section>
<section id="gallery"><div class="row sectionHead"><h2><small>02</small>实拍选帧</h2><div class="pages"><code id="count"></code><button aria-label="上一张" id="prev">←</button><button aria-label="下一张" id="next">→</button></div></div>
<figure><div class="photos"><img id="shot" alt=""><a id="raw" target="_blank" rel="noopener">查看原图 ↗</a></div><figcaption aria-live="polite"><b id="caption"></b><span class="note" id="desc"></span></figcaption></figure>
<div class="rail" aria-label="选择实拍照片"></div></section>
<section id="data"><div class="row sectionHead"><h2><small>03</small>十二车实测</h2><div class="tabs"><button data-case="jump">常规飞跃</button><button data-case="edge">低速飞跃</button><button data-case="assist">平桥辅助</button></div></div>
<p id="target" class="note"></p><div class="stats" aria-live="polite"></div>
<table aria-label="逐车测量结果"><thead></thead><tbody></tbody></table><p class="note explain"></p>
<div class="footlinks"><a href="Reports/Vehicles.csv">实车数据 CSV ↗</a><a href="Reports/Performance.md">性能报告 ↗</a><a href="FrameViewer.html">逐帧查看 ↗</a></div>
</section>
</main>
<footer><span>NEW R14.21　/　团结引擎实机采集</span><a href="#top">回到顶部 ↑</a></footer>
<script>
const photos=__SHOTS__,vehicles=__CARS__,rows=__ROWS__;
const $=s=>document.querySelector(s),all=s=>[...document.querySelectorAll(s)],pad=i=>String(i).padStart(2,'0');
function mark(btn,v){btn.classList.toggle('on',v);btn.setAttribute('aria-pressed',String(v))}
const film=$('video');
function chapter(){all('.chapters button').forEach(b=>mark(b, +b.dataset.seek===Math.min(3,Math.floor(film.currentTime/14))*14))}
all('[data-seek]').forEach(b=>b.onclick=()=>{film.currentTime=+b.dataset.seek;film.play().catch(()=>{});chapter()});
film.ontimeupdate=chapter;film.onseeked=chapter;chapter();
let which=0;
function show(n){
 which=(n+photos.length)%photos.length;
 const [key,label,text]=photos[which];
 $('#shot').src=$('#raw').href='Frames/'+key+'.jpg';$('#shot').alt=label;
 $('#caption').textContent=label;$('#desc').textContent=text;$('#count').textContent=pad(which+1)+' / '+photos.length;
 all('.rail button').forEach((b,j)=>mark(b,j===which));
}
photos.forEach(([key,label],j)=>{
 const b=document.createElement('button');b.innerHTML='<img alt="" src="Frames/'+key+'.jpg"><span>'+label+'</span>';
 b.onclick=()=>{show(j);if(innerWidth<681)$('#gallery').scrollIntoView()};$('.rail').append(b)
});
$('#prev').onclick=()=>show(which-1);$('#next').onclick=()=>show(which+1);
all('[data-gallery]').forEach(b=>b.onclick=()=>{show(+b.dataset.gallery);$('#gallery').scrollIntoView()});
$('#gallery').onkeydown=e=>{if(e.key==='ArrowRight'||e.key==='ArrowLeft'){e.preventDefault();show(which+(e.key==='ArrowRight'?1:-1))}};
let start=0;$('#shot').ontouchstart=e=>start=e.changedTouches[0].clientX;
$('#shot').ontouchend=e=>{let d=e.changedTouches[0].clientX-start;if(Math.abs(d)>55)show(which-Math.sign(d))};show(1);
function display(key){
 const list=rows.filter(r=>r.case===key).sort((a,b)=>+a.car- +b.car),assist=key==='assist';
 all('.tabs button').forEach(b=>mark(b,b.dataset.case===key));
 const range=(f,d=2)=>{let a=list.map(f);return Math.min(...a).toFixed(d)+'–'+Math.max(...a).toFixed(d)};
 const dist=r=>+r.landing_z- +r.takeoff_z;
 const air=r=>+r.no_wheels_s;
 const success=list.filter(r=>r.result==='True').length;
 const stats=assist?[
 ['平桥通过',success+'/12'],['发生起跳的车辆',list.filter(r=>+r.flights).length+'/12'],['驶出速度 · km/h',range(r=>+r.exit_kmh,1)]
 ]:[['测试通过',success+'/12'],['最长离地时间 · s',range(air,3)],['纵向飞跃距离 · m',range(dist)]];
 $('.stats').innerHTML=stats.map(([label,x])=>'<div><span>'+label+'</span><b>'+x+'</b></div>').join('');
 $('#target').textContent='目标车速 '+list[0].target+' km/h，表中速度取自车辆实测。'+(assist?'检查右线连续通行和车身姿态。':'横条按本组离地时间的最大值缩放。');
 let labels=['车辆','入口 km/h',...(assist?['出口 km/h','起跳次数','俯仰峰值 °','侧倾峰值 °','离地 s']:['离地 s','距离 m','触地 m/s','压缩峰值','回弹低点']),'结果'];
 $('thead').innerHTML='<tr>'+labels.map(x=>'<th scope="col">'+x+'</th>').join('')+'</tr>';
 const max=Math.max(.001,...list.map(air));
 $('tbody').innerHTML=list.map(r=>{
 let values=['<small>'+pad(r.car)+'</small>'+vehicles[+r.car],r.entry_kmh,...(assist?[r.exit_kmh,r.flights,r.max_pitch,r.max_roll,air(r).toFixed(3)]:[air(r).toFixed(3),dist(r).toFixed(2),r.impact_mps,r.avg_compression,r.rebound_min]),r.result==='True'?'通过':'复查'];
 return '<tr>'+values.map((x,i)=>'<td data-label="'+labels[i]+'" class="'+(i===2&&!assist?'bar':i===7?r.result==='True'?'ok':'bad':'')+'" style="--bar:'+air(r)/max*100+'%">'+x+'</td>').join('')+'</tr>'
 }).join('');
 $('.explain').textContent=(assist?'平桥模式保持右线连续，俯仰与侧倾取绝对峰值。':'离地时间取所有车轮同时离地的最长时段。距离按起跳与着陆的纵向坐标差计算。触地速度指相对接坡的垂向速度。压缩峰值与回弹低点取四轮平均悬架压缩比，分别在落地后 0–0.33 秒、0.09–0.55 秒内统计。')+' 完整 CSV 包含 '+rows.length+' 条测试记录。';
}
all('[data-case]').forEach(b=>b.onclick=()=>display(b.dataset.case));display('jump');
</script></body></html>"""
for k,v in [('__MOVIE__',movie),('__ROWS__',pack(rows)),('__CARS__',pack(names)),('__SHOTS__',pack(shots))]:
 html=html.replace(k,v)
page=root/'Review.html'
page.write_bytes(html.encode())
print('Review.html',len(rows),'cases',len(shots),'stills',flush=True)
if options.embed_only:raise SystemExit
from playwright.sync_api import sync_playwright
for f in [movie,'FrameViewer.html','Reports/Performance.md','Reports/Vehicles.csv']+['Frames/'+s[0]+'.jpg' for s in shots]:
 assert (root/f).is_file(),f
assert not any(x in html for x in ['file:/','localhost','Administrator','http://','https://'])
with sync_playwright() as pw:
 browser=pw.chromium.launch(channel='chrome',headless=True)
 for w,h in [(1440,900),(390,844)]:
  tab=browser.new_page(viewport={'width':w,'height':h})
  errors=[]
  tab.on('pageerror',lambda e:errors.append(str(e)))
  tab.on('requestfailed',lambda r: errors.append(r.url) if not r.url.endswith(movie) else None)
  tab.goto(page.as_uri())
  tab.add_style_tag(content='html{scroll-behavior:auto!important}*{transition:none!important}')
  tab.wait_for_function('document.querySelector("video").readyState>=1',timeout=5000)
  duration=tab.eval_on_selector('video','v=>v.duration')
  assert abs(duration-56)<.3,duration
  assert tab.evaluate('Array.from(document.images).every(x=>x.complete&&x.naturalWidth>0)')
  for k in ['edge','assist','jump']:
   tab.locator('[data-case='+k+']').click()
   assert tab.locator('tbody tr').count()==12
   assert tab.evaluate('document.documentElement.scrollWidth<=innerWidth')
   assert tab.locator('tbody tr').first.locator('td').nth(1).inner_text()==next(r['entry_kmh'] for r in rows if r['case']==k and r['car']=='0')
  tab.locator('#next').click()
  assert tab.locator('#shot').get_attribute('src').endswith('branches.jpg')
  tab.locator('.rail button').last.click()
  assert tab.locator('#shot').get_attribute('src').endswith('home.jpg')
  for t in [14,28,42,0]:
   tab.locator('.chapters button').nth(t//14).click()
   tab.wait_for_function('t=>{let v=document.querySelector("video");return v.readyState>=2&&!v.seeking&&v.currentTime>=t&&v.currentTime<t+2}',arg=t,timeout=5000)
   tab.eval_on_selector('video','v=>v.pause()')
  assert not errors,errors
  print('PASS',w,h,duration,flush=True)
  tab.screenshot(path=str(here/f'web161_{w}.jpg'),full_page=True,quality=85)
  tab.close()
 browser.close()
