"""Generate an offline R14.23 review with the standard library.
Use --embed-only to refresh the release page from Reports/Powertrain.csv.
Normal verification uses headless Chrome and Playwright.
--preview (or --fixtures) tests an in-memory page with fallback media and
synthetic chart data. Those substitutes never enter the release folder.
"""
import argparse,csv,json,math
from pathlib import Path
here=Path(__file__).resolve().parent
p=argparse.ArgumentParser(description=__doc__)
p.add_argument('folder',nargs='?',type=Path,default=here.parents[1]/'VR_Art/R14_23_NEW')
p.add_argument('--embed-only',action='store_true')
p.add_argument('--preview','--fixtures',action='store_true')
p.add_argument('--skip-video',action='store_true')
options=p.parse_args()
root=options.folder.resolve()
movie='NEW_R14_23_Rivals.mp4'
shots=[
 ('hero','浮岛竞速','银色拉力车、蓝色 812 和红色 V8 同场出发。'),
 ('gt','812 GTS','技术型车手。观察近景轮圈和翼子板的反射。'),
 ('v8','V8 FASTBACK','进攻型车手。大排量 V8 录音随车距和速度变化。'),
 ('rally','RALLY HATCH','稳健型车手。辅助灯和双条涂装沿用展车造型。'),
 ('attack','争夺主路','保持直行，观察后车选择外侧的超车路线。'),
 ('defend','保护间距','同一接近机会下，对手向外侧留出空间。'),
 ('error','错过弯心','左路车手轻微走宽，收速修正后回到路线。'),
 ('touch','侧面轻擦','桌面 Standard 以车身包络计算接触，仅从质心短暂施力。'),
 ('split','三线分流','左侧走高架，中间沿主桥直行，右侧通往跳台。'),
 ('paired','腾空瞬间','挑战线保留保护，空中不施加侧向触碰力。'),
 ('cliff','崖壁断面','沿错动的岩层向下看，岩脊进入下方云层。'),
 ('water','跌水与云海','悬崖边的水幕在下落时散开，水雾逐渐与云层相接。'),
 ('station','山顶车站','木质围护、站牌和灯箱构成驶过时的近景。'),
 ('cable','双向缆车','云港两侧的缆车沿并行缆索运行。'),
 ('deck','堆场装卸','沿岸起重机抬升、横移货箱再缓缓放下。')]
names=['812 GTS','V8 FASTBACK','ELECTRIC GT','HYPERCAR','POCKET ROCKET','RALLY HATCH','TARGA','TRACK DAY','WIDEBODY','PG86','S34','GMS 4×4']
keys='lift_rpm open_rpm coast_rpm axle_lift axle_open axle_coast grip_ms air_s gear_changes_before gear_changes_after'.split()
def pack(data):
 return json.dumps(data,ensure_ascii=False,separators=(',',':'),allow_nan=False).replace('<',r'\u003c')
source=root/'Reports/Powertrain.csv'
rows=[]
if source.is_file():
 with source.open(encoding='utf-8-sig',newline='') as f:
  for line in csv.DictReader(f):
   slot=int(line['slot'])
   row=[float(line[k]) for k in keys]
   assert all(math.isfinite(v) for v in row),slot
   rows.append([slot,line['model'] or names[slot],*row])
 rows.sort(key=lambda r:r[0])
 assert [r[0] for r in rows]==list(range(12))
elif not options.preview and not options.embed_only:
 raise FileNotFoundError(source)
html=r"""<!doctype html>
<html lang="zh-CN"><head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="color-scheme" content="dark"><title>港岛竞速 · 动力实测 | NEW R14.23</title>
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
[hidden]{display:none!important}
.plot{margin-top:22px;padding:24px;background:#101c2d;border:1px solid var(--rule);border-radius:5px}
#curve{width:100%;height:clamp(218px,25vw,326px);display:block;cursor:crosshair;margin:18px 0 0;touch-action:pan-y}
.chooser,.legend{font-size:14px}.chooser{color:var(--mut)}
select{background:#172a40;color:white;border:1px solid #475d74;padding:8px;border-radius:3px;font:inherit}
select:focus-visible{outline:2px solid var(--blue)}
.head,.legend{gap:15px;flex-wrap:wrap}
.legend{display:flex;align-items:center}
.legend span{color:#b5c3d7;display:flex;align-items:center;gap:7px}
.legend span:before{content:"";display:inline-block;background:#cad9ef;width:12px;height:3px}
.legend span:nth-child(2):before{background:var(--gold)}
.legend span:nth-child(3):before{background:var(--blue)}
#summary{grid-template-columns:repeat(3,minmax(0,1fr));margin:15px 0 0}
#summary div{display:flex;flex-direction:column;padding:12px 0}
#summary div:nth-child(2) b,td:nth-child(3){color:var(--gold)}
#summary div:last-child b,td:nth-child(4){color:var(--blue)}
#summary b{font-size:clamp(23px,3vw,38px)}
#summary div:last-child{grid-column:auto}
#axisNote{margin-top:3px;font-size:13px}
.methods{margin-bottom:18px}
tbody tr.selected{background:#1a3045;box-shadow:inset 3px 0 0 var(--gold)}
tbody button{font-weight:700}
tbody td,thead th{font-size:14px;padding:13px}
#gallery .photos img{touch-action:pan-y}
.rail{grid-template-columns:repeat(5,minmax(0,1fr))}
.rail button span{font-size:14px;font-weight:600;padding:10px}
.route strong{font-size:17px}
@media(max-width:960px){.route{gap:12px}.route>button{gap:10px}.route span{font-size:12px}.route strong{font-size:16px}.route .num{display:none}tbody td{padding:2px 0;font-size:16px}.chapters button{font-size:14px}.rail button span{font-size:12px;padding:6px}}
@media(max-width:680px){
 .hero img{object-position:center}
 .intro h1{font-size:clamp(35px,9.8vw,56px)}
 .hero{min-height:min(106vw,465px)}.intro{padding:18px}
 .plot{padding:12px}.head{gap:9px}.legend{font-size:12px;gap:10px}.legend span{gap:4px}
 .chooser{display:flex;align-items:center;width:100%}.chooser select{margin-left:auto;flex:1;min-width:0}
 #summary{gap:6px}#summary span{font-size:11px}#summary b{font-size:clamp(15px,4.5vw,23px)}
 #axisNote{font-size:12px}.chapters button{font-size:13px;gap:6px}
 .rail{grid-template-columns:repeat(3,minmax(0,1fr))}
 .rail button span{font-size:12px;padding:5px}
 .route{gap:0}.route span{font-size:13px}
 .tabs{display:grid;grid-template-columns:1fr 1fr}
}
@media(max-width:365px){.intro h1{font-size:33px}.chapters button{padding-inline:3px;font-size:12px}.chapters code{font-size:11px}nav{gap:10px}.brand{letter-spacing:0;font-size:12px}}

.duos{display:grid;grid-template-columns:repeat(2,1fr);gap:16px}.duos article{padding:12px;background:var(--in);border:1px solid var(--rule)}
.duos img{display:block;width:100%;aspect-ratio:16/9;margin-bottom:16px}.duos p{font:15px/1.7 Consolas,monospace;color:var(--blue);padding:8px}.duos article:first-child p{color:var(--gold)}.duos article div{font-weight:bold;margin-left:8px}#guardModel{min-width:120px;max-width:40%;width:auto}
@media(max-width:680px){.duos{grid-template-columns:100%}#guard .sectionHead{flex-wrap:wrap;gap:12px}#guardModel{max-width:100%}}
</style></head>
<body id="top">
<header><a class="brand" href="#top"><i></i>NEW R14.23 <span>港岛试车册</span></a>
<nav><a href="#film">影片</a><a href="#gallery">实拍</a><a href="#data">实测</a></nav></header>
<div class="hero"><img src="Frames/hero.jpg" alt="港岛赛道上的竞速实拍">
<div class="intro"><div class="eyebrow">NIGHT RACE　 /　浮岛港</div><h1>云港追逐</h1>
<div class="row"><p>三位对手、三条路线，在同一片云海上交会。</p>
<a class="bigLink" href="#film" data-seek="0">▶　观看全片 <small>00:56</small></a></div></div></div>
<main>
<div class="route">
<button data-gallery="1" style="--accent:var(--blue)"><b>01</b><div><strong>赛道上的对手</strong><span>三种车型与驾驶风格</span></div><span class="num">↗</span></button>
<button data-gallery="7" style="--accent:var(--gold)"><b>02</b><div><strong>主桥争位</strong><span>接近、轻擦与避让</span></div><span class="num">↗</span></button>
<button data-gallery="10" style="--accent:#dbe5f1"><b>03</b><div><strong>夜港生活</strong><span>崖壁水雾、缆车和吊机</span></div><span class="num">↗</span></button>
</div>
<section id="film"><div class="row sectionHead"><h2><small>01</small>四个视角</h2><a href="__MOVIE__" class="note">单独打开影片 ↗</a></div>
<div class="screen"><video controls playsinline preload="metadata" poster="Frames/paired.jpg" src="__MOVIE__">请用支持 MP4 的浏览器播放。</video>
<div class="chapters"><button data-seek="0"><code>00:00</code>主路跟拍</button><button data-seek="14"><code>00:14</code>左路车内</button><button data-seek="28"><code>00:28</code>右路车内</button><button data-seek="42"><code>00:42</code>右路外侧同飞</button></div></div>
<div class="guide"><b>四段实机录像 · 每段 14 秒</b><p>先跟车看主路的追逐，再从驾驶位分别走左路和右路。最后切到车身外侧，看两车如何先后离坡、同时腾空。</p></div></section>
<section id="gallery"><div class="row sectionHead"><h2><small>02</small>实拍选帧</h2><div class="pages"><code id="count"></code><button aria-label="上一张" id="prev">←</button><button aria-label="下一张" id="next">→</button></div></div>
<figure><div class="photos"><img id="shot" alt=""><a id="raw" target="_blank" rel="noopener">查看原图 ↗</a></div><figcaption aria-live="polite"><b id="caption"></b><span class="note" id="desc"></span></figcaption></figure>
<div class="rail" aria-label="选择实拍照片"></div></section>
<section id="guard"><div class="row sectionHead"><h2><small>03</small>同一处并线</h2><select id="guardModel" aria-label="选择对照车"></select></div>
<div class="duos"><article><img src="Frames/touch.jpg" alt="标准模式"><div>桌面 · Standard</div><p id="door"></p></article>
<article><img src="Frames/defend.jpg" alt="保护模式"><div>模拟防撞保护</div><p id="yield"></p></article></div>
<div class="guide"><b>横向间距怎么读</b><p>两张图固定展示 812。切换玩家车型，比较相同初始条件下两车并排时的最小横向中心距，以及车身收到的横向速度变化。没有并排时不计算距离。保护组用脚本开启与 VR 相同的避让逻辑，未连接实体头显。</p></div></section>
<section id="data"><div class="row sectionHead"><h2><small>04</small>十二车腾空实测</h2><div class="tabs" role="group" aria-label="选择转速"><button data-case="engine">动力转速</button><button data-case="axle">驱动轮转速</button></div></div>
<p class="note" id="target">起跳后保持 83% 油门，或松开油门。对照四轮离地第一步与腾空最后一步的转速。</p>
<div id="values">
<div class="plot">
<div class="row head"><label class="chooser">车型　<select id="select" aria-label="选择车型"></select></label><div class="legend"><span>起跳</span><span>83% 油门</span><span>松油门</span></div></div>
<canvas id="curve" aria-label="横轴为车型编号，纵轴为转速。具体数值见下表。"></canvas>
<div id="summary" class="stats" aria-live="polite"></div>
<p class="note" id="axisNote"></p>
</div>
<p class="note explain">点击曲线上的车型或表格中的车型名称，可同步查看该车的三组转速。驱动轮数据取所有驱动轮的平均值。Electric GT 以内部电机等效值表示动力转速。</p>
<table aria-label="逐车测量结果"><thead></thead><tbody></tbody></table>
<div class="guide methods"><b>落地后如何恢复抓地？</b><p>以 120 Hz 物理步记录，从首次着地算到抓地倍率达到 0.999。换挡次数比较旧版与新版在 83% 油门下的同一段飞跃，统计窗口为终章局部纵向坐标 3068 至 3160 米。</p></div>
</div>
<div class="footlinks"><a href="Reports/Powertrain.csv">动力数据 CSV ↗</a><a href="Reports/Races.csv">竞速记录 CSV ↗</a><a href="Reports/Performance.md">性能报告 ↗</a><a href="FrameViewer.html">F9 帧时间分析 ↗</a></div>
</section>
</main>
<footer><span>NEW R14.23　/　团结引擎实机采集</span><a href="#top">回到顶部 ↑</a></footer>
<script>
const photos=__SHOTS__,rows=__ROWS__;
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
$('#shot').ontouchend=e=>{let d=e.changedTouches[0].clientX-start;if(Math.abs(d)>55)show(which-Math.sign(d))};show(0);
let current=0,kind=0;
const curve=$('#curve'),chooser=$('#select'),tones=['#cad9ef','#ffab57','#60e4fc'];
const left=46,right=13;
function draw(){
 if(!rows.length)return;
 const w=curve.clientWidth,h=curve.clientHeight,unit=Math.min(window.devicePixelRatio||1,2);
 curve.width=Math.floor(w*unit);curve.height=Math.floor(h*unit);
 const ctx=curve.getContext('2d');ctx.scale(unit,unit);
 const o=kind?5:2;
 const values=rows.flatMap(q=>q.slice(o,o+3)),nice=kind?50:100;
 const low=Math.max(0,(Math.floor(Math.min(...values)/nice)-1)*nice);
 const step=Math.max(nice,Math.ceil((Math.max(...values)+nice-low)/(4*nice))*nice);
 const X=i=>left+(w-left-right)*i/11,Y=v=>h-26-(h-49)*(v-low)/(4*step);
 ctx.fillStyle='#1c344c';const span=(X(1)-X(0))*.46;
 ctx.fillRect(X(current)-span,14,span*2,h-37);
 ctx.font='12px Consolas,monospace';ctx.textAlign='right';ctx.fillStyle='#9fb3c8';ctx.fillText('rpm',left-8,12);
 for(let i=0;i<=4;i++){
  const value=low+i*step,y=Y(value);
  ctx.strokeStyle='#334961';ctx.beginPath();ctx.moveTo(left,y);ctx.lineTo(w-right,y);ctx.stroke();
  ctx.fillText(value,left-8,y+4);
 }
 ctx.textAlign='center';ctx.font=(w<390?'10px':'12px')+' Consolas,monospace';
 rows.forEach((r,i)=>{ctx.fillStyle=i===current?'#ffbe6c':'#aac0d9';ctx.fillText(pad(i+1),X(i),h-5)});
 for(let j=0;j<3;j++){
  ctx.beginPath();ctx.lineWidth=j?2.2:1.6;ctx.strokeStyle=tones[j];ctx.fillStyle=tones[j];
  rows.forEach((r,i)=>ctx[i?'lineTo':'moveTo'](X(i),Y(r[o+j])));
  ctx.stroke();
  rows.forEach((r,i)=>{ctx.beginPath();ctx.arc(X(i),Y(r[o+j]),i===current?5:2.7,0,Math.PI*2);ctx.fill()});
 }
}
function select(index){
 current=index;chooser.value=String(index);
 const r=rows[index],o=kind?5:2;
 $('#summary').innerHTML=['起跳','83% 油门','松油门'].map((v,i)=>'<div><span>'+v+'</span><b>'+r[o+i].toFixed(2)+'</b></div>').join('');
 const diff=r[o+1]-r[o+2],unit=kind?'驱动轮平均转速':index===2?'电机等效转速':'发动机转速';
 $('#axisNote').textContent=r[1]+' · 腾空末步，83% 油门时的'+unit+'比松油门'+(diff>=0?'高 ':'低 ')+Math.abs(diff).toFixed(2)+' rpm。';
 all('tbody tr').forEach((tr,i)=>{tr.classList.toggle('selected',i===index);tr.querySelector('button').setAttribute('aria-pressed',String(i===index))});
 draw();
}
function display(i){
 kind=i;
 all('.tabs button').forEach((b,n)=>mark(b,i===n));
 const labels=['车型','起跳 rpm','83% 油门 rpm','松油门 rpm','腾空 s','抓地恢复 ms','换挡次数 旧 → 新'];
 $('thead').innerHTML='<tr>'+labels.map(label=>'<th scope="col">'+label+'</th>').join('')+'</tr>';
 const tbody=$('tbody');tbody.replaceChildren();
 rows.forEach((r,j)=>{
  const tr=tbody.insertRow(),cell=tr.insertCell(),button=document.createElement('button'),tag=document.createElement('small');
  tag.textContent=pad(j+1);button.append(tag,document.createTextNode(r[1]));
  button.onclick=()=>{select(j);$('.plot').scrollIntoView({block:'nearest'})};
  cell.append(button);
  const o=i?5:2;
  [...r.slice(o,o+3).map(v=>v.toFixed(2)),r[9].toFixed(3),String(r[8]),r[10]+' → '+r[11]].forEach((v,n)=>{
   const t=tr.insertCell();t.textContent=v;t.dataset.label=labels[n+1];
  });
 });
 select(current);
}
if(rows.length){
 rows.forEach((r,j)=>chooser.add(new Option(pad(j+1)+'　'+r[1],j)));
 chooser.onchange=()=>select(+chooser.value);
 curve.onclick=e=>{const b=curve.getBoundingClientRect();select(Math.max(0,Math.min(11,Math.round(11*(e.clientX-b.left-left)/(b.width-left-right)))))};
 all('[data-case]').forEach((b,j)=>b.onclick=()=>display(j));
 window.addEventListener('resize',draw);display(0);
}else{
 $('#values').hidden=$('.tabs').hidden=true;
 $('#target').textContent='等待载入十二车动力实测。';
}
</script><script>
(()=>{
 const pairs=__PAIR__, choice=document.getElementById('guardModel');
 if(!pairs.length)return;
 rows.forEach((r,i)=>choice.add(new Option(r[1],i)));
 const drawPair=()=>pairs[Number(choice.value)].forEach(([gap,hits,dv],k)=>{
  document.getElementById(k?'yield':'door').textContent=(gap>=900?'未达并排窗口':'横向 '+gap.toFixed(2)+' m')+'　·　轻擦 '+hits+' 次　·　Δv '+dv.toFixed(3)+' m/s';
 });
 choice.onchange=drawPair;drawPair();
})();
</script></body></html>"""
cases=root/'Reports/Drivers.csv'
compare=[]
if cases.exists():
 with cases.open(encoding='utf8') as runs:
  info={(r['case'],int(r['slot'])):r for r in csv.DictReader(runs)}
 for j in range(12):
  pair=[]
  for act in ('nudge','guard'):
   d=info[act,j];pair.append([float(d['z_min_gap_m']),int(d['touch']),float(d['dv_mps'])])
  compare.append(pair)
def page_text(items):
 result=html
 for k,v in [('__PAIR__',pack(compare)),('__MOVIE__',movie),('__ROWS__',pack(items)),('__SHOTS__',pack(shots))]:
  result=result.replace(k,v)
 return result
page=root/'Review.html'
page.write_bytes(page_text(rows).encode('utf8'))
print('Review.html',len(rows),'vehicles',len(shots),'stills',flush=True)
if options.embed_only:raise SystemExit
from playwright.sync_api import sync_playwright
if not options.preview:
 for f in (['FrameViewer.html','Reports/Performance.md','Reports/Powertrain.csv','Reports/Races.csv']+
           [f'Frames/{s[0]}.jpg' for s in shots]+([] if options.skip_video else [movie])):
  assert (root/f).is_file(),f
check=rows or [[i,names[i],5000+i*40,6200+i*20,4100-i*10,1100,1350,950,220,.8,2,0] for i in range(12)]
assert not any(s in page.read_text(encoding='utf8') for s in ['file:/','localhost','Administrator','http://','https://'])
fixture=here.parents[1]/'VR_Art/R14_21_NEW'
with sync_playwright() as pw:
 browser=pw.chromium.launch(channel='chrome',headless=True)
 errors=[];tab=browser.new_page(viewport={'width':1440,'height':900})
 tab.set_default_timeout(6500)
 tab.on('pageerror',lambda e:errors.append(str(e)))
 def guard(route):
  url=route.request.url
  if url.startswith(('http:','https:')):
   errors.append(url);return route.abort()
  if options.preview and url.endswith('Review.html'):
   preview=page_text(check)
   if not (root/movie).is_file():
    preview=preview.replace(movie,(fixture/'NEW_R14_21_Islands.mp4').as_uri())
   return route.fulfill(body=preview,content_type='text/html;charset=utf-8')
  if options.preview and url.endswith('.jpg'):
   item=url.split('/')[-1]
   path=root/'Frames'/item
   if not path.is_file():path=fixture/'Frames'/('deck.jpg' if item=='hero.jpg' else 'leap.jpg')
   return route.fulfill(path=path,content_type='image/jpeg')
  route.continue_()
 tab.route('**/*',guard)
 tab.goto(page.as_uri())
 tab.add_style_tag(content='html{scroll-behavior:auto!important}*{transition:none!important}')
 loc=tab.locator
 assert tab.evaluate('rows')==check
 if not options.preview:
  assert len(compare)==12
  for n in range(12):
   loc('#guardModel').select_option(str(n))
   for j,key in enumerate(['door','yield']):
    assert f'{compare[n][j][2]:.3f} m/s' in loc('#'+key).inner_text()
  loc('#guardModel').select_option('0')
 for i,(key,name,desc) in enumerate(shots):
  loc('.rail button').nth(i).click()
  assert loc('#caption').inner_text()==name
  assert loc('#raw').get_attribute('href')=='Frames/'+key+'.jpg'
  loc('#shot').evaluate('e=>e.decode()')
 assert tab.evaluate('Array.from(document.images).every(x=>x.complete&&x.naturalWidth>0)')
 loc('#next').click()
 assert loc('#shot').get_attribute('src')=='Frames/hero.jpg'
 loc('#next').press('ArrowLeft')
 assert loc('#shot').get_attribute('src')=='Frames/deck.jpg'
 for i,btn in enumerate(['engine','axle']):
  loc('[data-case='+btn+']').click()
  assert loc('tbody tr').count()==12
  for j,row in enumerate(check):
   loc('#select').select_option(str(j))
   assert loc('tbody tr.selected button').inner_text().endswith(row[1])
   values=loc('tbody tr').nth(j).locator('td').all_text_contents()
   o=5 if i else 2
   assert all(abs(float(values[1+k])-row[o+k])<=.0051 for k in range(3))
   assert abs(float(values[4])-row[9])<=.00051 and abs(float(values[5])-row[8])<.001
   assert values[6]==f'{int(row[10])} → {int(row[11])}'
   assert '等效' in loc('#axisNote').inner_text() if j==2 and i==0 else True
  loc('tbody button').nth(4).click()
  assert loc('#select').input_value()=='4'
  for w in (1536,1440,1220,1024,961,960,820,700,681,680,540,430,390,360,320):
   tab.set_viewport_size({'width':w,'height':900})
   assert tab.evaluate('document.documentElement.scrollWidth<=innerWidth'),w
   overflow=tab.evaluate("""()=>[...document.querySelectorAll('button,h1,td,th,select')].filter(v=>v.clientWidth>0&&v.scrollWidth>v.clientWidth+1).map(v=>v.innerText)""")
   assert not overflow,(w,overflow)
   loc('#curve').scroll_into_view_if_needed()
   loc('#curve').click(position={'x':46,'y':65})
   assert loc('#select').input_value()=='0'
 assert loc('.footlinks a').count()==4
 if not options.skip_video:
  tab.wait_for_function('document.querySelector("video").readyState>=1')
  duration=loc('video').evaluate('v=>v.duration')
  assert abs(duration-56)<.4,duration
  loc('video').evaluate('v=>v.muted=true')
  for t in (14,28,42,0):
   loc('.chapters button').nth(t//14).click()
   tab.wait_for_function('t=>{const v=document.querySelector("video");return v.readyState>=2&&!v.paused&&!v.seeking&&v.currentTime>=t&&v.currentTime<t+2}',arg=t)
   loc('video').evaluate('v=>v.pause()')
 assert not errors,errors
 print('PASS', 'PREVIEW' if options.preview else 'RELEASE','15 shots / 12 vehicles / 2 charts / 15 widths /', 'movie skipped' if options.skip_video else '4 chapter seeks',flush=True)
 browser.close()
