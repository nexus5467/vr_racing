"""Build and verify the R14.20 offline field review (Python 3).
Run with --embed-only to rebuild after updating Reports/Performance.csv.
--preview tests the layout using existing local capture fixtures.
--skip-video validates all release photographs and metrics before film export.
The full test uses Playwright and Chrome. Generation uses the standard library.
"""
from pathlib import Path
import argparse, csv, json, math
from urllib.parse import urlsplit, unquote
here=Path(__file__).resolve().parent
ap=argparse.ArgumentParser(description=__doc__)
ap.add_argument("folder",type=Path,nargs="?",default=here.parents[1]/"VR_Art"/"R14_20_NEW")
ap.add_argument("--embed-only",action="store_true")
ap.add_argument("--embed",action="store_true",help="Retained for compatibility. CSV embedding is automatic.")
ap.add_argument("--preview",action="store_true")
ap.add_argument("--skip-video",action="store_true")
opts=ap.parse_args()
root=opts.folder.resolve()
pagefile=root/"Review.html"
movie="NEW_R14_20_Drive.mp4"
perf=root/"Reports"/"Performance.csv"
runs=["Before","Economy","Balanced","High"]
metrics="frames median_ms p95_ms p99_ms avg_fps cpu_ms gpu_ms over_11ms_pct over_16ms_pct".split()
angles="driver left right street road".split()
cases="wall rail traffic tunnel volume".split()
modes="off low high".split()
stills={f"Frames/{v}_{a}{i:02}.jpg" for v in ('Before','After') for a in angles for i in range(20)}
stills.update(f"Road/{c}_{m}.jpg" for c in cases for m in modes)
def number(v):
    try:n=float(v.rstrip("%"))
    except (TypeError,ValueError,AttributeError):return None
    return n if math.isfinite(n) and n>=0 else None
data={}
if perf.is_file():
    with perf.open(encoding="utf-8-sig",newline="") as fp:
        lines=csv.DictReader(fp)
        assert set(['run','stage']+metrics)<=set(lines.fieldnames or []),lines.fieldnames
        for line in lines:
            kind=line["run"].strip()
            if kind not in runs:continue
            stage=line["stage"].strip()
            group=data.setdefault(stage,{})
            assert kind not in group,(stage,kind)
            group[kind]=[number(line[key]) for key in metrics]
template=r'''<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>VR Racing　/　全程勘景　·　NEW R14.20</title>
<style>
:root{--ink:#142232;--slate:#354b5e;--paper:#f4f5f5;--line:#cbd4d8;--fire:#ffd053;--aqua:#73dfcb}
*{box-sizing:border-box}
[hidden]{display:none!important}
body{margin:0;color:var(--ink);background:var(--paper);font:14px/1.55 "Microsoft YaHei","PingFang SC",system-ui,sans-serif}
h1,h2,h3,p,figure{margin:0}
button,select{border:0;padding:0;background:transparent;color:inherit;font:inherit;cursor:pointer;touch-action:manipulation}
button{font-weight:600;line-height:1.35}
a{color:inherit;font-weight:600;text-underline-offset:4px}
button:focus-visible,a:focus-visible,select:focus-visible,#stage:focus-within{outline:3px solid #008f94;outline-offset:2px}
.mono,.counter,.stamp,.distance,td,.value,#chart b{font:600 13px/1.5 Consolas,"Courier New",monospace;font-variant-numeric:tabular-nums}
.wrap{width:min(94%,1540px);margin:auto}
.flex,nav,.brand,.switch,.navrow,.links,.legend{display:flex;align-items:center;gap:10px}
.flex,.navrow{justify-content:space-between;flex-wrap:wrap}
header{background:#101e30;color:#f9faf8}
header .flex{min-height:67px}
.brand{font:italic 900 22px Arial,sans-serif;letter-spacing:-.8px}
.brand i{width:42px;height:21px;background:repeating-conic-gradient(var(--fire) 0 25%,transparent 0 50%) 0 0/14px 14px;transform:skew(-16deg);margin-left:4px}
nav{gap:4px}
nav button{min-height:41px;padding:8px 19px;color:#d6e2eb}
nav button[aria-pressed=true]{background:var(--fire);color:#152637}
.stamp{color:var(--fire);letter-spacing:1.5px}
main{padding-top:22px}
#work{display:grid;grid-template-columns:clamp(208px,17vw,254px) minmax(0,1fr);gap:clamp(18px,2.2vw,36px)}
aside{border-right:1px solid var(--line);padding-right:16px}
article,aside,main,section{min-width:0}
h1{font-size:18px;letter-spacing:1px}
h2{font-size:clamp(21px,1.85vw,29px);line-height:1.3}
h2:before{content:"";display:inline-block;height:.85em;width:7px;margin:0 12px 0 3px;transform:skew(-13deg);background:#da9f05}
h3{font-size:17px}
.counter,.distance{color:#536475}
#list{display:grid;margin-top:14px;border-top:1px solid var(--line)}
#list button{display:flex;align-items:center;gap:11px;min-height:52px;border-bottom:1px solid var(--line);padding:9px;text-align:left}
#list .distance{margin-left:auto;font-size:12px}
#list button[aria-pressed=true],.switch button[aria-pressed=true]{background:var(--ink);color:white;border-color:var(--ink)}
#list button[aria-pressed=true] span{color:var(--fire)}
#list button[aria-pressed=true]{box-shadow:inset 3px 0 0 var(--fire)}
select{border:1px solid #aebcc7;padding:8px;font-weight:600;border-radius:0;background:var(--paper)}
#pick{display:none}
#junction{margin-top:21px;font-size:13px;color:#485c6b}
#junction p{margin-bottom:6px}
.navrow{margin-bottom:12px}
.switch{gap:5px}
.switch button,.jump button{border:1px solid var(--line);min-height:37px;font-size:13px;padding:7px 13px}
.jump{display:flex;gap:4px}
.jump button{font-size:19px;padding:0;width:37px}
#angle,#spots{display:grid;gap:5px}
#angle{grid-template-columns:repeat(var(--n,5),1fr);margin-bottom:12px}
#spots{grid-template-columns:repeat(2,1fr);margin-top:9px}
#angle button,#spots button{background:#e4e9ed;min-height:38px;color:#35495b;padding:6px 5px;font-size:13px}
#angle button[aria-pressed=true],#spots button[aria-pressed=true]{background:var(--fire);color:var(--ink)}
#distance{font-weight:600;font-size:14px;color:var(--slate);margin-left:12px}
#stage{position:relative;aspect-ratio:16/9;overflow:hidden;isolation:isolate;background:#10202e;user-select:none;--cut:44%}
#stage img{position:absolute;inset:0;width:100%;height:100%;object-fit:contain;pointer-events:none}
#before{clip-path:inset(0 calc(100% - var(--cut)) 0 0)}
#rail{position:absolute;inset:0 auto 0 var(--cut);width:2px;background:var(--fire);transform:translateX(-50%);box-shadow:0 0 5px #0007}
#rail:after{content:"◂  ▸";white-space:pre;position:absolute;left:50%;top:50%;transform:translate(-50%,-50%);font:800 18px/39px Arial,sans-serif;text-align:center;border-radius:50%;width:39px;background:var(--fire);color:var(--ink);box-shadow:0 1px 8px #0003}
#sweep{position:absolute;inset:0;margin:0;width:100%;height:100%;opacity:0;cursor:ew-resize;touch-action:pan-y}
.tag{position:absolute;top:13px;color:white;font:700 13px/1.5 Consolas,"Microsoft YaHei",monospace;padding:5px 11px;background:#101e30ec}
#left{left:13px}#right{right:13px;color:var(--ink);background:var(--fire)}
#missing{position:absolute;top:65%;left:0;right:0;background:#101e30e8;color:white;text-align:center;padding:10px}
.caption{font-size:13px;color:#455b6b;margin-top:12px}
.links{gap:17px;flex-wrap:wrap}
#foot span{text-wrap:balance}
#foot{padding:14px 0 22px;border-top:1px solid var(--line);font-size:12px;color:#526573;margin-top:24px}
#video,#performance{max-width:1220px;margin:auto}
video{display:block;width:100%;aspect-ratio:16/9;max-height:76vh;background:var(--ink);margin-top:16px}
#graph{padding:20px 24px 23px;color:#f2f7fc;background:var(--ink);margin-top:17px}
.legend{gap:10px 19px;flex-wrap:wrap;color:#cdd8e2;font-size:13px}
.legend i{display:inline-block;width:10px;height:10px;margin-right:7px}
.run0{--tone:#9fb3cc}.run1{--tone:#73dfcb}.run2{--tone:#ffd053}.run3{--tone:#ff997a}
.legend i,.runbar em{background:var(--tone)}
#chart{display:grid;grid-template-columns:repeat(2,1fr);gap:14px 35px;margin-top:15px}
#chart button{display:grid;grid-template-columns:1fr;gap:4px;text-align:left;border-top:1px solid #435464;padding:10px 8px}
#chart button[aria-pressed=true]{background:#23394b;box-shadow:inset 3px 0 0 var(--fire)}
#chart strong{font-size:14px;margin-bottom:3px}
.runbar{display:grid;align-items:center;grid-template-columns:44px 1fr 75px;gap:9px;color:var(--tone)}
.runbar span{font-size:12px;letter-spacing:0}
.runbar i{display:block;background:#394c5b;height:7px}
.runbar em{display:block;height:100%}
#chart b{text-align:right}
#explain{font-size:13px;color:#bed1df;margin-top:12px}
#detail{margin-top:20px}
table{border-collapse:collapse;width:100%;margin-block:12px}
td,th{text-align:right;border-bottom:1px solid var(--line);padding:8px 12px}
th{font-weight:650}
tr>*:first-child{text-align:left}
thead{background:#e3e8ec}
#pending{padding:48px 10px;background:#e2e9ee;margin-top:18px;text-align:center;color:#475f70}
@media(hover:hover){
 #list button[aria-pressed=false]:hover,#angle button[aria-pressed=false]:hover,.switch button[aria-pressed=false]:hover,#spots button[aria-pressed=false]:hover,.jump button:hover{background:#d2dce3}
 nav button[aria-pressed=false]:hover,#chart button[aria-pressed=false]:hover{background:#2f4557}
 a:hover{color:#08767d}
}
@media(max-width:1080px){
 #work{display:block}aside{border:0;padding:0}
 #list{display:none}#pick{display:block}#junction{margin:0}
 #asideHead{justify-content:flex-start}#counter{margin-left:auto}
 #junction p{display:none}
 #spots{display:flex;flex-wrap:wrap;margin-top:8px}
 #spots button{flex:1;min-width:62px}
 aside{margin-bottom:12px}
 #distance{display:none}
}
@media(max-width:800px){
 header .flex{padding-top:12px}
 .brand{font-size:18px}
 .brand i{width:36px;height:18px;background-size:12px 12px}
 nav{order:3;width:100%;display:grid;grid-template-columns:repeat(4,1fr)}
 nav button{padding:7px 0;font-size:13px}
 main{padding-top:13px}.wrap{width:calc(100% - 28px)}
 #title{display:none}h2{font-size:21px}h1{font-size:15px}
 #angle,#spots{gap:4px}#angle button,#spots button{font-size:12px;padding:5px 2px}
 .switch button{padding:6px 9px}.jump button{width:34px}
 #pick{min-height:38px;font-size:13px;padding:6px}
 .tag{top:7px;font-size:11px;padding:3px 7px}#left{left:7px}#right{right:7px}
 #rail:after{font-size:14px;width:30px;line-height:30px}
 .caption{margin-top:10px}.caption p{width:100%}
 .keys{display:none}
 #graph{padding:13px}#chart{gap:9px 15px}
 .legend{gap:7px 11px}#metric{font-size:13px}
 th,td{font-size:12px;padding:7px 4px}
}
@media(max-width:620px){
 #chart{grid-template-columns:1fr}
 .runbar{grid-template-columns:40px 1fr 64px;gap:6px}
 #chart b{font-size:12px}#metric{max-width:100%}
 #spots{display:grid;grid-template-columns:repeat(var(--cells,4),minmax(0,1fr))}
 #spots button{min-width:0}
 #pick{flex:1}.stamp{font-size:12px}
 #detail h3{font-size:15px}
}
@media(max-width:380px){
 #counter{font-size:11px}
 .switch{gap:3px}.switch button{padding:6px 7px;font-size:12px}
 .jump button{width:30px}
 #angle button{font-size:12px}
 td,th{padding:7px 2px;font-size:11px}
 .legend{font-size:12px}
}
</style>
</head>
<body>
<header><div class="wrap flex">
<div class="brand"><i></i>VR RACING</div>
<nav aria-label="浏览内容">
<button data-tab="photo">全程对照</button><button data-tab="light">车灯实测</button><button data-tab="perf">性能记录</button><button data-tab="film">驾驶影片</button>
</nav>
<span class="stamp">NEW R14.20</span>
</div></header>
<main class="wrap">
<div id="work">
<aside>
<div class="flex" id="asideHead"><h1 id="sideTitle"></h1><select id="pick" aria-label="选择路段"></select><span class="counter" id="counter"></span></div>
<div id="list" role="group" aria-label="路段目录"></div>
<div id="junction"><p>本段采样点　·　距段首</p><div id="spots" role="group" aria-label="段内采样点"></div></div>
</aside>
<article>
<div class="navrow">
<h2 id="title"><span id="name"></span><span id="distance"></span></h2>
<div class="switch" role="group" aria-label="对照方式"><button data-mode="old">只看左图</button><button data-mode="split">拖动对比</button><button data-mode="new">只看右图</button></div>
<div class="jump"><button id="prev" aria-label="上一个采样点">←</button><button id="next" aria-label="下一个采样点">→</button></div>
</div>
<div id="angle" role="group" aria-label="选择机位"></div>
<figure id="stage">
<img id="after" alt=""><img id="before" alt="">
<div id="rail" aria-hidden="true"></div>
<span class="tag" id="left"></span><span class="tag" id="right"></span>
<span id="missing" hidden role="alert">未找到本组图片，请检查文件是否完整。</span>
<input id="sweep" type="range" min="0" max="100" value="44" aria-label="左图占比">
</figure>
<div class="caption flex"><p id="guide"></p><div class="links"><a id="leftLink" target="_blank" rel="noopener"></a><a id="rightLink" target="_blank" rel="noopener"></a></div></div>
<p class="caption" id="note"></p>
</article>
</div>
<section id="performance" hidden>
<div class="flex"><h2>分段性能记录</h2><select id="metric" aria-label="选择性能指标"></select></div>
<p id="pending" hidden>等待正式性能数据。报告生成后将显示各路段和各画质的实测结果。</p>
<div id="graph">
<div class="flex"><div class="legend"></div><span class="mono" id="unit"></span></div>
<div id="chart"></div><p id="explain"></p>
</div>
<div id="detail"><h3 id="tableTitle"></h3><table><thead><tr><th>指标</th><th>旧版</th><th>低档</th><th>均衡</th><th>精细</th></tr></thead><tbody id="rows"></tbody></table></div>
<div class="caption flex"><p>首次启动的桌面回放为 1600 × 900。均衡档再次启动后，旧版和新版的 P95 分别为 4.08 和 4.69 毫秒，未显示稳定提速。VR 实际帧率待测。横线代表缺测。</p><div class="links"><a target="_blank" rel="noopener" href="FrameViewer.html">打开 F9 帧记录 ↗</a><a target="_blank" rel="noopener" href="Reports/Repeat.csv">再次启动 ↗</a><a id="csv" target="_blank" rel="noopener" href="Reports/Performance.csv">性能 CSV ↗</a><a id="report" target="_blank" rel="noopener" href="Reports/Performance.md">采集口径 ↗</a></div></div>
</section>
<section id="video" hidden>
<div class="navrow"><h2>座舱驾驶</h2><a id="openFilm" href="NEW_R14_20_Drive.mp4" target="_blank" rel="noopener">单独播放 ↗</a></div>
<video id="film" controls playsinline preload="none" aria-label="R14.20 驾驶影片"></video>
</section>
</main>
<footer id="foot" class="wrap flex"><span>团结引擎　 /　20 个采样点　·　100 组画面对照　·　15 张车灯样片</span><span class="keys">← → 切换采样点　·　选中分隔线后用方向键微调</span></footer>
<script>
'use strict';
const records=__DATA__;
const $=id=>document.getElementById(id),all=q=>[...document.querySelectorAll(q)],num=i=>String(i).padStart(2,'0');
const sections=['城市','盘山公路','石林','出口隧道','大桥','海底','终章'];
const stops=[0,4,10,14,15,16,18,20],metres=[56,300,696,1006,626,1194,1296,2170,3430,4752,226,832,1446,2168,822,910,1934,3714,566,3836];
const views=[['driver','驾驶位'],['left','向左看'],['right','向右看'],['street','车前景观'],['road','路面近景']];
const lights=[['wall','墙体'],['rail','护栏'],['traffic','其他车辆'],['tunnel','隧道'],['volume','雾中光束']];
const beams=[['off','low','关闭','近光'],['low','high','近光','远光'],['off','high','关闭','远光']];
let tab='photo',point=0,angle=0,lamp=0,beam=0,mode='split',menu='';
const slider=$('sweep'),film=$('film');
function mark(selector,index){all(selector).forEach((b,i)=>b.setAttribute('aria-pressed',String(i===index)))}
function button(key,value,label,fn){
 const b=document.createElement('button');b.dataset[key]=value;b.textContent=label;b.onclick=fn;return b;
}
function section(){return stops.findIndex(v=>v>point)-1}
function choose(i){
 if(tab==='photo')point=stops[i];else lamp=i;
 render();
}
function step(d){
 if(tab==='photo')point=(point+d+20)%20;else lamp=(lamp+d+5)%5;
 render();
}
function updateMenu(){
 const light=tab==='light',idx=light?lamp:section(),names=light?lights.map(q=>q[1]):sections;
 if(menu!==tab){
  menu=tab;
  $('list').replaceChildren();$('pick').replaceChildren();$('angle').replaceChildren();
  const title=light?'照明对象':'路段目录';$('sideTitle').textContent=title;
  $('list').setAttribute('aria-label',title);$('pick').setAttribute('aria-label',title);
  names.forEach((name,i)=>{
   const b=button('group',i,name,()=>choose(i)),count=document.createElement('span'),order=document.createElement('span');
   count.className='distance';order.className='mono';order.textContent=num(i+1);
   count.textContent=light?'':(stops[i+1]-stops[i])+' 个点';
   b.prepend(order);b.append(count);$('list').append(b);
   $('pick').add(new Option(num(i+1)+'　'+name,i));
  });
  const options=light?beams:views;
  $('angle').style.setProperty('--n',options.length);
  $('angle').setAttribute('aria-label',light?'选择灯光组合':'选择机位');
  options.forEach((v,i)=>$('angle').append(button('angle',i,light?v[2]+' / '+v[3]:v[1],()=>{
    if(light)beam=i;else angle=i;render();
  })));
 }
 $('pick').value=String(idx);
 $('counter').textContent=light?num(lamp+1)+' / 05':num(point+1)+' / 20';
 $('name').textContent=names[idx];$('distance').textContent=light?'':metres[point]+' m';
 $('junction').hidden=light;
 if(!light){
  const start=stops[idx],count=stops[idx+1]-start;
  $('spots').replaceChildren();$('spots').style.setProperty('--cells',count===6?3:count);
  for(let j=start;j<start+count;j++){
   $('spots').append(button('point',j,metres[j]+' m',()=>{point=j;render()}));
  }
  mark('[data-point]',point-start);
 }
 mark('[data-group]',idx);mark('[data-angle]',light?beam:angle);
}
function check(){
 $('missing').hidden=!['before','after'].some(k=>!$(k).hidden&&$(k).complete&&!$(k).naturalWidth);
}
function place(){
 const pos=+slider.value,a=$('left').textContent,b=$('right').textContent;
 $('stage').style.setProperty('--cut',mode==='split'?pos+'%':'100%');
 $('before').hidden=$('leftLink').hidden=mode==='new';
 $('after').hidden=$('rightLink').hidden=mode==='old';
 $('rail').hidden=slider.hidden=mode!=='split';
 $('left').hidden=$('before').hidden||(mode==='split'&&pos<16);
 $('right').hidden=$('after').hidden||(mode==='split'&&pos>84);
 $('guide').textContent=mode==='split'?'拖动分隔线，左侧 '+a+'，右侧 '+b+'。':(mode==='old'?a:b)+' 完整画面。';
 slider.setAttribute('aria-valuetext',a+' '+pos+'%，'+b+' '+(100-pos)+'%');
 mark('[data-mode]',['old','split','new'].indexOf(mode));
 check();
}
function load(id,side,path,label,info){
 $(side).textContent=label;$(side+'Link').textContent=label+' 原图 ↗';$(side+'Link').href=path;
 if($(id).getAttribute('src')!==path)$(id).src=path;
 $(id).alt=info+' · '+label;
}
function frames(){
 updateMenu();
 const info=$('name').textContent+' · ';
 let a,b;
 if(tab==='photo'){
  const [suffix,title]=views[angle],tail=suffix+num(point)+'.jpg';
  a='R14.19';b='R14.20';
  load('before','left','Frames/Before_'+tail,a,info+title);
  load('after','right','Frames/After_'+tail,b,info+title);
  $('note').textContent='同一路段、同一相对机位。里程取自旧版采样点，两次行驶的车速和画面时刻可能略有差异。';
 }else{
  const file='Road/'+lights[lamp][0]+'_',q=beams[beam];a=q[2];b=q[3];
  load('before','left',file+q[0]+'.jpg',a,info+'R14.20');
  load('after','right',file+q[1]+'.jpg',b,info+'R14.20');
  $('note').textContent='灯光样片使用精细档，固定机位并将日照降到 15%。游戏中按 J 循环切换自动、近光、远光和关闭。节能档关闭雾束。';
 }
 all('[data-mode]')[0].textContent=tab==='photo'?'只看旧版':a;
 all('[data-mode]')[2].textContent=tab==='photo'?'只看新版':b;
 place();
}
for(const k of ['before','after'])$(k).onload=$(k).onerror=check;
slider.oninput=place;
function drag(e){
 const rect=slider.getBoundingClientRect();
 slider.value=String(Math.round(100*(e.clientX-rect.left)/rect.width));place();
}
slider.onpointerdown=e=>{
 if(!e.isPrimary||e.button!==0)return;
 e.preventDefault();slider.focus({preventScroll:true});slider.setPointerCapture(e.pointerId);drag(e);
};
slider.onpointermove=e=>{if(slider.hasPointerCapture(e.pointerId))drag(e)};
$('pick').onchange=e=>choose(+e.target.value);
$('prev').onclick=()=>step(-1);$('next').onclick=()=>step(1);
all('[data-mode]').forEach(b=>b.onclick=()=>{mode=b.dataset.mode;place()});
all('[data-tab]').forEach(b=>b.onclick=()=>{tab=b.dataset.tab;render()});
document.addEventListener('keydown',e=>{
 if(!['photo','light'].includes(tab)||e.ctrlKey||e.altKey||e.metaKey||e.target.matches('input,select,video'))return;
 if(['ArrowLeft','ArrowRight'].includes(e.key)){e.preventDefault();step(e.key==='ArrowLeft'?-1:1)}
});
const labels=['旧版','低档','均衡','精细'],runs=['Before','Economy','Balanced','High'];
const metricLabels=['采样帧数','帧耗时中位数','帧耗时 P95','帧耗时 P99','平均帧率','CPU 中位数','GPU 中位数','超过 11 ms','超过 16 ms'];
const units=['帧','ms','ms','ms','FPS','ms','ms','%','%'];
const stageNames={city:'城市',spiral:'盘山公路',stone:'石林',exit:'出口隧道',bridge:'大桥',ocean:'海底',finale:'终章',all:'全程',overall:'全程',total:'全程'};
const stages=Object.keys(records),stageTitle=k=>stageNames[k.toLowerCase()]||sections[k]||k;
let metric=2,chosen=0;
const fmt=(v,i)=>v==null?'—':v.toFixed(i===0?0:i===4?1:2);
const val=(stage,run,i)=>records[stage]?.[run]?.[i]??null;
metricLabels.forEach((v,i)=>$('metric').add(new Option(v+'　'+units[i],i)));
$('metric').value=metric;
$('metric').onchange=e=>{metric=+e.target.value;graph()};
labels.forEach((label,i)=>{
 const item=document.createElement('span');
 item.innerHTML='<i class="run'+i+'"></i>'+label;document.querySelector('.legend').append(item);
});
function table(){
 const stage=stages[chosen];mark('[data-chart]',chosen);
 $('tableTitle').textContent=stageTitle(stage)+' · 指标明细';
 $('rows').replaceChildren();
 metricLabels.forEach((label,i)=>{
  const row=document.createElement('tr'),th=document.createElement('th');
  th.scope='row';th.textContent=label+' ('+units[i]+')';row.append(th);
  runs.forEach(run=>{const cell=document.createElement('td');cell.textContent=fmt(val(stage,run,i),i);row.append(cell)});
  $('rows').append(row);
 });
}
function graph(){
 const empty=!stages.length;
 $('pending').hidden=!empty;$('report').hidden=empty;
 $('graph').hidden=$('detail').hidden=$('metric').hidden=$('csv').hidden=empty;
 if(empty)return;
 $('unit').textContent=metricLabels[metric]+' / '+units[metric];
 $('explain').textContent='点选路段可在下方查看全部指标。所有路段使用同一刻度。'+(metric===0?'采样帧数量随行驶时间和帧率而变化。':metric===4?'平均帧率越高越好。':metric===2||metric===3?'P95 与 P99 分别表示 95% 和 99% 的帧耗时未超过该数值，越低越好。':'该指标越低越好。');
 const peak=Math.max(.0001,...stages.flatMap(s=>runs.map(r=>val(s,r,metric)||0)));
 $('chart').replaceChildren();
 stages.forEach((stage,i)=>{
  const b=button('chart',i,'',()=>{chosen=i;table();$('detail').scrollIntoView({block:'nearest'})});
  const title=document.createElement('strong');title.textContent=stageTitle(stage);b.append(title);
  runs.forEach((r,j)=>{
   const line=document.createElement('div'),v=val(stage,r,metric);
   line.className='runbar run'+j;
   line.innerHTML='<span>'+labels[j]+'</span><i><em style="width:'+100*(v||0)/peak+'%"></em></i><b>'+fmt(v,metric)+'</b>';
   b.append(line);
  });
  $('chart').append(b);
 });
 table();
}
function render(){
 const photo=['photo','light'].includes(tab);
 mark('[data-tab]',['photo','light','perf','film'].indexOf(tab));
 $('work').hidden=!photo;$('performance').hidden=tab!=='perf';$('video').hidden=tab!=='film';
 document.querySelector('.keys').hidden=!photo;
 if(tab!=='film')film.pause();else if(!film.getAttribute('src'))film.src=$('openFilm').getAttribute('href');
 if(photo)frames();else if(tab==='perf')graph();
}
render();
</script>
</body>
</html>
'''
def compose(payload):
    return template.replace('__DATA__',json.dumps(payload,ensure_ascii=False,separators=(',',':'),allow_nan=False)
                            .replace('<','\\u003c').replace('>','\\u003e'))
html=compose(data)
if not (root/'Reports/Performance.md').is_file():html=html.replace('id="report"','id="report" style="display:none"')
pagefile.write_bytes(html.encode('utf-8'))
print('Wrote',pagefile.name,'with',len(data),'reported sections' if data else 'sections, placeholder only',flush=True)
if opts.embed_only:raise SystemExit()
if not opts.preview:
    assert data and all(any(r in group for group in data.values()) for r in runs), 'Incomplete Performance.csv'
    missing=[f for f in sorted(stills) if not (root/f).is_file()]
    assert not missing, (len(missing),missing[:4])
    if not opts.skip_video:assert (root/movie).is_file(),movie

from playwright.sync_api import sync_playwright
with sync_playwright() as pw:
    browser=pw.chromium.launch(channel="chrome",headless=True)
    page=browser.new_page(viewport={"width":1392,"height":900})
    page.set_default_timeout(5500)
    errors=[];seen=set()
    page.on("pageerror",lambda e:errors.append(str(e)))
    sample={s:{r:[25000,8.6,13.4,19,130.6,6.0,3.8,9.5,2.3] for r in runs} for s in ['All','City','Spiral','Stone','Exit','Bridge','Ocean','Finale']}
    def guard(route):
        url=urlsplit(route.request.url)
        if url.scheme in ('https','http'):
            errors.append(url.geturl());route.abort();return
        if opts.preview and url.path.lower().endswith('.jpg'):
            path=Path(unquote(url.path))
            candidate=root/path.parent.name/path.name
            if not candidate.is_file():
                suffix=path.name.split('_',1)[-1] if path.parent.name=='Frames' else 'driver06.jpg'
                candidate=here/'Before160'/suffix
            return route.fulfill(path=candidate,content_type='image/jpeg')
        route.continue_()
    page.route('**/*',guard)
    page.goto(pagefile.as_uri())
    loc=page.locator
    def click(s):loc(s).click()
    def tab(s):click('[data-tab="'+s+'"]')
    def width(n):page.set_viewport_size({"width":n,"height":880})
    def layout(n):
        assert page.evaluate('document.documentElement.scrollWidth')<=n,(n,page.evaluate('document.documentElement.scrollWidth'))
        overflow=page.evaluate("""()=>[...document.querySelectorAll('button,h1,td,th')].filter(v=>v.clientWidth&&v.scrollWidth>v.clientWidth+1).map(v=>v.innerText)""")
        assert not overflow,(n,overflow)
    def image(id,link,name):
        node=loc('#'+id)
        assert node.get_attribute('src')==name and loc('#'+link).get_attribute('href')==name,name
        assert node.is_visible()
        node.evaluate("v=>v.decode()")
        w,h=node.evaluate('v=>[v.naturalWidth,v.naturalHeight]')
        assert w>=960 and abs(w/h-16/9)<.015,(name,w,h)
        assert loc('#missing').is_hidden()
        seen.add(name)
    def pair(a,b):
        image('before','leftLink',a)
        image('after','rightLink',b)
        assert loc('#rail').is_visible()
    assert loc('[data-group]').count()==7
    for i in range(20):
        if i:click('#next')
        assert loc('#counter').inner_text()==f'{i+1:02} / 20'
        for k,name in enumerate(angles):
            click(f'[data-angle="{k}"]')
            pair(f'Frames/Before_{name}{i:02}.jpg',f'Frames/After_{name}{i:02}.jpg')
    page.keyboard.press('ArrowRight')
    pair('Frames/Before_road00.jpg','Frames/After_road00.jpg')
    click('[data-group="1"]')
    click('[data-point="9"]')
    tab('light')
    for i,name in enumerate(cases):
        click(f'[data-group="{i}"]')
        for j,(a,b) in enumerate([('off','low'),('low','high'),('off','high')]):
            click(f'[data-angle="{j}"]')
            pair(f'Road/{name}_{a}.jpg',f'Road/{name}_{b}.jpg')
    assert seen==stills,sorted(stills-seen)
    for view in ('new','old','split'):
        click('[data-mode="'+view+'"]')
        assert loc('#before').is_hidden()==(view=='new')
        assert loc('#after').is_hidden()==(view=='old')
        assert loc('#rail').is_visible()==(view=='split')
    tab('photo')
    pair('Frames/Before_road09.jpg','Frames/After_road09.jpg')
    sweep=loc('#sweep')
    sweep.press('Home')
    assert loc('#left').is_hidden()
    sweep.press('ArrowRight')
    assert sweep.input_value()=='1'
    tab('perf')
    assert page.evaluate('records')==data
    if not data:
        assert loc('#pending').is_visible() and loc('#graph').is_hidden()
        page.route('**/Review.html',lambda r:r.fulfill(body=compose(sample),content_type='text/html;charset=utf-8'))
        page.reload();tab('perf')
    values=data or sample
    assert loc('[data-chart]').count()==len(values)
    for j,metric in enumerate(metrics):
        loc('#metric').select_option(str(j))
        for i,stage in enumerate(page.evaluate("stages")):
            q=loc(f'[data-chart="{i}"] b')
            for k,run in enumerate(runs):
                value=values[stage].get(run,[None]*9)[j]
                text=q.nth(k).inner_text()
                if value is None:assert text=='—'
                else:assert abs(float(text)-value)<.501
    click('[data-chart="1"]' if len(values)>1 else '[data-chart="0"]')
    assert loc('#rows tr').count()==9
    for n in [1536,1380,1120,1081,1024,921,801,800,768,540,430,390,360,320]:
        width(n)
        for key in ['perf','film','light','photo']:
            tab(key);layout(n)
            if key=='photo':
                if loc('#pick').is_visible():loc('#pick').select_option('1')
                else:click('[data-group="1"]')
                layout(n)
        sweep.scroll_into_view_if_needed()
        box=sweep.bounding_box()
        y=box['y']+box['height']*.51
        page.mouse.move(box['x']+box['width']*.21,y);page.mouse.down()
        page.mouse.move(box['x']+box['width']*.73,y,steps=4);page.mouse.up()
        assert abs(int(sweep.input_value())-73)<2,n
    width(390);tab('light');sweep.scroll_into_view_if_needed()
    box=sweep.bounding_box()
    session=page.context.new_cdp_session(page)
    session.send('Emulation.setTouchEmulationEnabled',{'enabled':True})
    for j,k in enumerate([.75,.65,.55,.45,.35,.25]):
        session.send('Input.dispatchTouchEvent',{'type':'touchMove' if j else 'touchStart',
                     'touchPoints':[{'x':box['x']+k*box['width'],'y':box['y']+.5*box['height']}]})
    session.send('Input.dispatchTouchEvent',{'type':'touchEnd','touchPoints':[]})
    page.wait_for_function("()=>Math.abs(document.querySelector('#sweep').value-25)<3")
    session.send('Emulation.setTouchEmulationEnabled',{'enabled':False});session.detach()
    tab('film')
    assert loc('#film').get_attribute('src')==loc('#openFilm').get_attribute('href')==movie
    if not opts.preview and not opts.skip_video:
        loc('#film').evaluate('v=>{v.muted=true;return v.play()}')
        page.wait_for_function("()=>document.querySelector('video').currentTime>.25",timeout=15000)
    tab('photo')
    assert loc('#film').evaluate('v=>v.paused')
    assert not errors,errors
    browser.close()
print('PASS', 'preview fixtures' if opts.preview else 'release images',len(seen),'images, 14 widths, mouse, touch, keyboard,',
      'performance CSV' if data else 'in-memory layout test only', 'movie skipped' if opts.skip_video or opts.preview else 'movie played')
