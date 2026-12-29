"""Build the offline R14.52 inspection page from recorded traces (5 Hz simulation sampling)."""
from pathlib import Path
import argparse
import base64
import csv
import gzip
import json
import math
import re

if not __debug__:raise RuntimeError('Do not disable data assertions')

TOURS={
      'NightFourEasyCalmPark':'四车 · 休闲雨夜',
      'Slow184ProWildPark':'八车 · 前段降速挑战',
      'AltDryPark':'八车 · 右支路干地',
      'SoftShield185NightSixPark':'六车 · 雨夜防护',
      'WildRearPark':'八车 · 激烈对抗',
      'ProDryWildPark':'八车 · 干地挑战',
      'NightProWildParkLeft':'八车 · 雨夜终章左线',
      'AltNightProWildParkRight':'八车 · 右支路雨夜',
      'NightSixParkRight':'六车 · 雨夜终章右线',
      'HeavyWildPark':'八车 · 大雨对抗',
      'Slow184WildPark':'八车 · 前段降速对抗'}
def group_name(name):
    if name.startswith('Perf'): return '右支路 · 驾驶位采集'
    return TOURS.get(name[7:],name)

def traces(folder):
    labels='tick m speedKmh calls escortLook escortGaze escortBreath escortTail escortJaw primaryLook primaryGaze primaryBreath primaryTail primaryJaw escortEvents primaryEvents escortEyeA escortEyeB escortLid escortFlex primaryEyeA primaryEyeB primaryLid primaryFlex'.split()
    paths={}
    for pat in ('Tour192*_observe.csv*','Perf192NewAltPark_observe.csv*'):
        for path in sorted(folder.glob(pat)):
            if not path.name.endswith(('.csv','.csv.gz')):continue
            key=path.name.split('_observe.')[0]
            if not re.fullmatch('[a-zA-Z0-9]+',key):continue
            if key in paths:continue
            paths[key]=path
    for name,p in sorted(paths.items()):
        log=p.with_name(name+'.log')
        if log.exists() and 'ROUND BENCH done=True' not in log.read_text(encoding='utf-8',errors='replace'):
            print('pending',name)
            continue
        op=gzip.open if p.suffix=='.gz' else open
        data=[]
        with op(p,'rt',encoding='utf-8-sig',newline='') as stream:
            for row in csv.DictReader(stream):
                if row['stage']!='5':continue
                values=[float(row[key]) for key in labels]
                if not all(map(math.isfinite,values)):raise ValueError(name)
                values=[int(v) if v==int(v) else v for v in values]
                data.append(values)
        if not data or data[-1][1]<17990:
            print('incomplete',name)
            continue
        assert all(b[0]-a[0]==4 and 0<=b[3]-a[3]<=1 and 0<=b[14]-a[14]<=1 and 0<=b[15]-a[15]<=1 for a,b in zip(data,data[1:])),name
        assert all(0<=r[k]<=1.0001 for r in data for k in [4,5,6,9,10,11]),name
        assert all(abs(r[k])<=2.451 for r in data for k in [7,12]),name
        assert all(0<=r[k]<=4.1 for r in data for k in [8,13]),name
        assert all(0<=r[k]<=1.0001 for r in data for k in [18,19,22,23]),name
        assert all(0<=r[k]<7.15 for r in data for k in [16,17,20,21]),name
        print(name,len(data),'samples; response counters',*[max(r[k] for r in data) for k in [14,15]],'peak gaze, breath, tail, jaw',*[round(max(abs(r[k]) for r in data),4) for k in (5,6,7,8,10,11,12,13)])
        yield dict(code=name,title=group_name(name),rows=data)

def events(runs,strict):
    for tr in runs:
        rows=tr['rows']
        for i,r in enumerate(rows):
            for a,animal in enumerate(('escort','primary')):
                index=14+a
                if r[index]<=(rows[i-1][index] if i else 0):continue
                k=4+5*a
                w=rows[i:i+31]
                pk=[max(abs(q[k+j]) for q in w) for j in range(5)]
                swing=max(w,key=lambda q:abs(q[k+3]))
                look=next((q for q in w if q[k+1]>.01),None)
                tail=next((q for q in w if abs(q[k+3])>.01),None)
                def offset(q):return round((q[0]-r[0])*.05,2) if q else None
                idx=16+a*4
                detail=[max(q[idx+j] for q in w) for j in range(4)]
                blink=max(w,key=lambda q:q[idx+2])
                gap=round(max(abs(q[idx]-q[idx+1]) for q in w),5)
                if strict:
                    if min(detail[:3])<.001 or gap<.001:raise SystemExit(f"Missing eye channels in {tr['code']} {animal} at {r[1]}")
                    if (len(w)!=31 or min(pk)<=.001 or not look or not tail or look[0]>=tail[0]):
                        raise SystemExit(f"Response timing failed in {tr['code']} {animal} at {r[1]}")
                yield [tr['code'],animal,r[index],r[0],r[1],r[2],offset(look),offset(tail),*pk,
                       swing[k+3],offset(swing),*detail,gap,offset(blink)]

page=r'''<!doctype html><html lang="zh-CN"><head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>深海双眼与瞬膜 · NEW R14.52</title>
<style>
*{box-sizing:border-box}
:root{font:15px/1.6 "Microsoft YaHei UI","Noto Sans CJK SC",Arial,sans-serif;background:#06161f;color:#ebf6fa;--muted:#9eb8c6;--green:#8de9d6;--faint:#224756;--panel:#0b222f;--blue:#82c5fa;--orange:#ffc08a;--purple:#c6aff7}
body{margin:0;background:radial-gradient(ellipse at 18% 5%,#0e3240 0,transparent 57%);min-height:100vh}
main{max-width:1180px;padding:34px 34px 58px;margin:auto}
header{display:flex;gap:20px;justify-content:space-between;border-bottom:1px solid #2a4d5c;padding-bottom:15px;align-items:center;font-size:13px;color:var(--green);font-weight:700;letter-spacing:1.6px}
h1,h2,p{margin:0}
h1{font-size:clamp(31px,4vw,47px);letter-spacing:.06em;line-height:1.35}
h2{font-size:20px;font-weight:600}
.sub,.muted{color:var(--muted);font-size:14px}
.sub{margin-top:9px}
.first{display:flex;justify-content:space-between;align-items:end;gap:26px;margin:26px 0 22px}
#course{display:block;width:100%;height:43px;margin-top:6px}
label{color:var(--muted);font-size:13px}
.choose{flex-shrink:0;min-width:250px}
button,select{font:inherit;color:#dcebf4;cursor:pointer;background:#102d3a;border-radius:7px;border:1px solid #335462;padding:7px 13px}
button:hover,select:hover{border-color:var(--green);color:#fff}
button:focus-visible,select:focus-visible,input:focus-visible,#plot:focus-visible{outline:3px solid #fff;outline-offset:3px}
button[aria-pressed=true]{color:#06212a;background:var(--green);border-color:var(--green);font-weight:700}
nav{display:flex;flex-wrap:wrap;gap:8px;align-items:center}
p,nav{overflow-wrap:anywhere}
#cuts{margin-bottom:17px}
#switch{margin:19px 0 9px;gap:6px}
#switch button{font-size:13px}
#snap{margin-left:auto}
#diagnostic{font-size:13px;color:#85d7d4;margin-bottom:8px}
@media(max-width:660px){#snap{margin-left:0}}
#cuts button{font-size:14px}
#cuts span{font:12px ui-monospace,Consolas,monospace;opacity:.78;padding-left:8px}
.hero{background:linear-gradient(115deg,rgba(18,49,65,.96),rgba(6,28,40,.95));border-radius:13px;border:1px solid #305767;padding:17px 21px 14px}
.flex{display:flex;justify-content:space-between;align-items:center;gap:14px;flex-wrap:wrap}
#km{font-size:clamp(24px,3vw,35px);font-weight:650;letter-spacing:.015em;font-variant-numeric:tabular-nums}
#clock{color:#bcd5e2;font-variant-numeric:tabular-nums}
#plot{display:block;position:relative;cursor:crosshair;touch-action:pan-y;line-height:0;margin-top:11px}
canvas{display:block;width:100%;height:280px}
#cursor{accent-color:var(--green);display:block;width:calc(100% - 36px);height:22px;margin:0 10px 0 26px;cursor:pointer}
.legend{display:flex;gap:6px 20px;flex-wrap:wrap;font-size:13px;color:#c8dbe4}
.legend span::before{content:'';display:inline-block;vertical-align:middle;width:18px;height:3px;background:var(--k);margin-right:6px;border-radius:2px}
.legend .mark::before{height:13px;width:2px;background:var(--orange);margin-right:6px;border-radius:0}
.legend .wash::before{height:10px;background:#20575d}
.readings{margin:19px 0 9px;display:grid;grid-template-columns:repeat(5,1fr);border:1px solid var(--faint);border-radius:10px;overflow:hidden}
.stat{padding:15px 16px;background:#0c2430;border-right:1px solid var(--faint)}
.stat:last-child{border-right:0}
.stat span{color:#b3cede;font-size:14px}
.stat strong{display:block;font-size:clamp(19px,2.5vw,28px);line-height:1.54;white-space:nowrap;letter-spacing:.02em;font-variant-numeric:tabular-nums}
.stat small{color:var(--muted);font-size:12.5px;white-space:nowrap}
#cue{font-size:14px;color:#bde2dd}
#stamp{font-size:12px;margin:12px 0 0;color:var(--muted);word-break:break-all}
.desc{border-top:1px solid var(--faint);padding-top:20px;margin-top:27px}
.cols{display:grid;grid-template-columns:1fr 1fr;gap:20px;margin-top:10px}
.cols p{font-size:14px;color:#b5cbd5;line-height:1.8}
.cols b{color:#e1edf1}
.summary{margin-top:25px}
.frames{margin-top:24px;padding-top:19px;border-top:1px solid var(--faint)}
.frames .flex{margin-bottom:12px}
.frames img{display:block;max-width:100%;width:100%;border-radius:10px;aspect-ratio:16/9;background:#0b1f28}
.frames p{font-size:13px;color:var(--muted);margin-top:9px}
#hint{color:var(--muted);font-size:13px;margin-top:6px}
.table{overflow-x:auto;margin-top:7px}
table{width:100%;border-collapse:collapse;white-space:nowrap;text-align:right;font-variant-numeric:tabular-nums}
td,th{padding:10px 9px;border-bottom:1px solid var(--faint)}
th{font-size:13px;color:var(--muted);font-weight:400}
td:first-child,th:first-child{text-align:left}
td:first-child{color:var(--green)}
@media(max-width:740px){
main{padding:21px 17px 38px}
.first{display:block;margin-top:17px}
.choose{margin-top:13px;min-width:0}
.hero{padding:13px}
.readings{grid-template-columns:1fr 1fr}
.stat{border-bottom:1px solid var(--faint);padding:12px}
.stat:last-child{grid-column:1/-1}
.cols{grid-template-columns:1fr;gap:10px}
header{font-size:11px;letter-spacing:.65px;gap:7px}
.legend{font-size:12px}
#cuts button{font-size:13px;padding:6px 8px}
#cuts span{font-size:11px;padding-left:3px}
canvas{height:247px}
td,th{font-size:13px;padding:8px}
}
</style></head>
<body><main>
<header><span>VR RACING　/　NEW R14.52</span><span>海底隧道　/　双眼运动记录</span></header>
<div class="first"><div><h1>当利维坦眨眼</h1><p class="sub">选一次相遇，查看两只主眼何时转向、瞬膜何时合拢。</p></div>
<div class="choose"><label for="course">采样场次</label><select id="course"></select></div></div>
<nav id="cuts" aria-label="按追视事件跳转"></nav>
<div class="hero">
<div class="flex"><div><div id="km"></div><div id="clock"></div></div>
<nav id="actors"><button id="a" type="button">伴游</button><button id="b" type="button">主利维坦</button></nav></div>
<nav id="switch" aria-label="切换曲线"><button id="sight" type="button">双眼与瞬膜</button><button id="body" type="button">呼吸与骨骼</button><button id="snap" type="button">本次闭合峰值</button></nav>
<div id="diagnostic"></div>
<div id="plot"><canvas id="timeline" aria-label="当前生物的关注、双眼转角、闭睑、呼吸、张颌与甩尾记录"></canvas></div>
<input type="range" id="cursor" value="0" min="0" max="0" aria-label="逐点查看海底段的实测参数">
<div class="legend">
<span class="wash">关注强度</span><span id="green" style="--k:var(--green)"></span><span id="blue" style="--k:var(--blue)"></span><span id="orange" style="--k:var(--orange)"></span><span id="purple" style="--k:var(--purple)"></span><span class="mark">生物音效触发</span>
</div></div>
<div class="readings" id="readings"></div>
<p id="cue"></p><p id="stamp"></p>
<div class="summary"><h2>本场海底记录</h2>
<div class="table"><table><thead><tr><th>生物</th><th>追视次数</th><th>首次追视</th><th>主眼 A</th><th>主眼 B</th><th>最大闭合</th><th>肌肉收缩</th><th>最大张颌角</th><th>最大甩尾幅度</th></tr></thead><tbody id="summary"></tbody></table></div>
<p id="hint"></p></div>
<section class="frames" id="frames" hidden>
<div class="flex"><h2>同一只眼睛，两个时刻</h2>
<nav id="motion" aria-label="切换瞬膜截图">
<button id="openEye" aria-pressed="true">睁眼 · 17.70 km</button>
<button id="blinkEye" aria-pressed="false">瞬膜覆盖 · 17.45 km</button>
</nav></div>
<img id="detail" alt="主利维坦主眼的瞬膜变化">
<p>右支路驾驶采集中的独立观察机位。闭合画面为 17,445.79 米，瞬膜控制量达到 80.8%。前后时刻有少量头部姿态和光线差异。此处固定使用这两帧，切换场次不会改变截图。</p>
</section>
<div class="desc"><h2>怎么看这组数据</h2>
<div class="cols">
<p><b>跟随车辆。</b>两只生物按车辆的位置与短时速度预测目标。每只主眼独立计算到车辆的方向，头显旋转不影响目标。伴游较快转头和眨眼，主利维坦先转眼，再转头，瞬膜稍晚合拢。近场权重跨过 0.16 时触发，降至 0.056 以下才能再次触发。接近后，目光先变化，再带动头部朝向，尾链随后摆动。三角标记代表新的追视，橙色竖线仅标出已有生物音效时刻。</p>
<p><b>读数范围。</b>时间轴从本场首个海底采样点起算。上图表示 0～1 的控制权重。下图显示主眼分别绕球心旋转的角度大小，A、B 对应原模型的正负 X 侧。切到骨骼图后，下图显示上颌和尾部第五节的附加角，不包含原动画。低画质关闭躯干收缩。曲线来自固定步长回归，不能据此判断驾驶员能否看清眼睛或推断头显帧率。</p>
</div></div></main>
<script>
const traces=__TRACES__;
'use strict';
const el=id=>document.getElementById(id);
const course=el('course'),slider=el('cursor'),chart=el('timeline'),labels=['伴游','主利维坦'];
const inks=['#7fd6c8','#8de9d6','#82c5fa','#c6aff7','#ffc08a'];
const km=m=>(m/1000).toFixed(3)+' km';
const val=(v,k)=>k<3?(v*100).toFixed(1)+'%':v.toFixed(2)+'°';
const bodyTitles=['关注强度','目标权重','吸气量','甩尾附加角','上颌附加角'];
const eyeTitles=['关注强度','瞬膜闭合','躯干收缩','主眼 B','主眼 A'];
let sight=true;
function fields(a){
    let k=4+5*a,e=16+4*a;
    return sight?[k,e+2,e+3,e+1,e]:[k,k+1,k+2,k+3,k+4];
}
const titles=()=>sight?eyeTitles:bodyTitles;
let series=[],actor=0,events=[],peaks=[],calls=[],left=0,width=1;
traces.forEach((t,i)=>course.add(new Option(String(i+1).padStart(2,'0')+'　'+t.title,i)));
function selectTrace(){
    let trace=traces[+course.value];
    series=trace.rows;
    slider.min=0;slider.max=series.length-1;
    events=[];calls=[];peaks=[];
    el('cuts').replaceChildren();
    el('summary').replaceChildren();
    for(let a=0;a<2;a++){
        let k=4+5*a, start=null;
        peaks[a]=Array(24).fill(0);
        series.forEach((r,i)=>{
            for(let j=0;j<24;j++)peaks[a][j]=Math.max(peaks[a][j],Math.abs(r[j]));
            if(r[14+a]>(i?series[i-1][14+a]:0)){
                if(start===null)start=i;
                events.push({a,i,n:r[14+a]});
            }
            if(a===0&&i&&r[3]>series[i-1][3])calls.push(i);
        });
        const row=el('summary').insertRow();
        for(const s of [labels[a],series.at(-1)[14+a],start===null?'未记录':km(series[start][1]),...[16+4*a,17+4*a,18+4*a,19+4*a,k+4,k+3].map((j,n)=>val(peaks[a][j],n==2||n==3?1:4))])row.insertCell().textContent=s;
    }
    events.sort((a,b)=>a.i-b.i);
    const all=document.createElement('button');
    all.id='all';all.type='button';all.textContent='全海底';
    all.onclick=()=>{slider.min=0;slider.max=series.length-1;render()};
    el('cuts').append(all);
    events.forEach(e=>{
        const b=document.createElement('button'),s=document.createElement('span');
        b.type='button';
        b.textContent=labels[e.a]+' '+e.n+' · ';
        s.textContent=km(series[e.i][1]);
        b.append(s);e.button=b;
        b.onclick=()=>{
            actor=e.a;slider.min=Math.max(0,e.i-8);slider.max=Math.min(series.length-1,e.i+72);
            slider.value=e.i;showBlink();
        };
        el('cuts').append(b);
    });
    el('stamp').textContent=trace.code+'_observe.csv　/　海底 '+series.length+' 次采样　/　5 Hz　/　'+traces.length+' 场记录可切换';
    el('hint').textContent='首次里程以采样时计数首次增加为准，可能比实际时刻晚约 0.2 秒。每项峰值单独统计，左右眼的峰值可能不在同一时刻。';
    actor=-1;changeActor(0);
}
function showBlink(){
    let k=18+4*actor,best=+slider.min;
    let stop=+slider.max;
    const e=events.find(e=>e.a===actor&&Math.max(0,e.i-8)===best&&stop===Math.min(series.length-1,e.i+72));
    if(e){best=e.i;stop=Math.min(stop,e.i+30);}
    for(let n=best;n<=stop;n++)if(series[n][k]>series[best][k])best=n;
    slider.value=best;sight=true;render();
}
function render(){
    const i=+slider.value,r=series[i],k=4+actor*5;
    const cols=fields(actor);
    el('sight').setAttribute('aria-pressed',sight);
    el('body').setAttribute('aria-pressed',!sight);
    ['green','blue','purple','orange'].forEach((id,j)=>el(id).textContent=titles()[1+j]);
    el('a').setAttribute('aria-pressed',actor===0);
    el('b').setAttribute('aria-pressed',actor===1);
    el('km').textContent=km(r[1]);
    el('clock').textContent='海底段 '+((r[0]-series[0][0])*.05).toFixed(1)+' 秒　·　'+r[2].toFixed(1)+' km/h';
    let active=null;
    for(const e of events)if(e.a===actor&&e.i<=i)active=e;
    const entire=+slider.max- +slider.min===series.length-1;
    el('snap').textContent=entire?'本段闭合峰值':'本次闭合峰值';
    el('diagnostic').textContent=sight?'此刻两眼转角相差 '+Math.abs(r[16+4*actor]-r[17+4*actor]).toFixed(2)+'°　·　瞬膜闭合 '+(100*r[18+4*actor]).toFixed(1)+'%':'上方显示控制权重，下方显示相对于原巡游动画的转角。';
    el('all').setAttribute('aria-pressed',entire);
    for(const e of events)e.button.setAttribute('aria-pressed',!entire&&+slider.min===Math.max(0,e.i-8));
    let phrase=active?'距第 '+active.n+' 次触发 '+((r[0]-series[active.i][0])*.05).toFixed(1)+' 秒':'尚未触发追视';
    let info=labels[actor]+'　'+phrase+'。';
    if(active&&i-active.i<74){
        const local=series.slice(active.i,active.i+31);
        const peak=(j)=>local.reduce((m,r)=>Math.abs(r[j])>Math.abs(m[j])?r:m);
        const t=j=>((peak(j)[0]-local[0][0])*.05).toFixed(1);
        info+='触发后第 '+t(18+actor*4)+' 秒记录到瞬膜闭合峰值，第 '+t(k+3)+' 秒尾部第五节摆幅最大。';
    }else{
        info+='本场海底共记录 '+calls.length+' 次生物音效触发。';
    }
    el('cue').textContent=info;
    el('readings').replaceChildren();
    for(const j of [0,1,2,4,3]){
        let stat=document.createElement('div'),label=document.createElement('span'),v=document.createElement('strong'),peak=document.createElement('small');
        stat.className='stat';
        label.textContent=titles()[j]; v.textContent=val(r[cols[j]],j);v.style.color=inks[j];
        peak.textContent=(j===3&&!sight?'最大幅度 ':'峰值 ')+val(peaks[actor][cols[j]],j);
        stat.append(label,v,peak);el('readings').append(stat);
    }
    draw(i,cols);
}
function draw(i,cols){
    const rect=chart.getBoundingClientRect(),w=rect.width,h=rect.height,d=Math.min(2,window.devicePixelRatio||1);
    if(chart.width!==Math.round(w*d)||chart.height!==Math.round(h*d)){
        chart.width=Math.round(w*d);chart.height=Math.round(h*d);
    }
    const g=chart.getContext('2d');
    g.setTransform(d,0,0,d,0,0);g.clearRect(0,0,w,h);
    left=34;width=w-left-18;
    const first=+slider.min,span=+slider.max-first;
    const x=n=>left+(n-first)*width/span,top=12,mid=h*.44,base=mid+18,end=h-28;
    const y=(v,j)=>j<3?mid-v*(mid-top):base+((sight?7.5:4.5)-v)*(end-base)/(sight?7.75:7.5);
    const line=(x1,y1,x2,y2,color,l=1)=>{
        g.strokeStyle=color;g.lineWidth=l;g.beginPath();g.moveTo(x1,y1);g.lineTo(x2,y2);g.stroke();
    };
    g.font='11px Consolas, monospace';g.fillStyle='#a6c1cc';g.textAlign='right';
    for(const [v,n,t] of [[1,1,'1.0'],[.5,1,'0.5'],[0,1,'0'],...(sight?[[6,4,'6°'],[4,4,'4°'],[2,4,'2°'],[0,4,'0°']]:[[4,4,'4°'],[2,4,'2°'],[0,4,'0°'],[-2,4,'−2°']])]){
        let yy=y(v,n);line(left,yy,left+width,yy,v===0?'#4f7484':'#264453');g.fillText(t,left-7,yy+3);
    }
    const sections=span===80?(width>=710?8:width>=360?4:2):Math.max(2,Math.floor(width/97));
    g.textAlign='center';
    for(let j=0;j<=sections;j++){
        let n=first+Math.round(span*j/sections),xx=x(n);
        line(xx,top,xx,end,'#203e4b');
        g.fillText(((series[n][0]-series[0][0])*.05).toFixed(1)+'s',xx,h-7);
    }
    const view=series.slice(first,first+span+1);
    for(const j of [0,2,1,3,4]){
        g.beginPath();
        view.forEach((r,n)=>g.lineTo(x(first+n),y(r[cols[j]],j)));
        if(j===0){
            g.lineTo(left+width,mid);g.lineTo(left,mid);g.closePath();g.fillStyle='#20575d';g.fill();
        }else{
            g.strokeStyle=inks[j];g.lineWidth=j===2?1.45:1.8;g.stroke();
        }
    }
    for(const n of calls)if(n>=first&&n<=first+span)line(x(n),top,x(n),end,'#fdb77999');
    for(const e of events)if(e.a===actor&&e.i>=first&&e.i<=first+span){
        const xx=x(e.i);
        g.fillStyle='#b3e3d5';
        g.beginPath();g.moveTo(xx-4,1);g.lineTo(xx+4,1);g.lineTo(xx,8);g.fill();
    }
    line(x(i),top,x(i),end,'#f6ffff',1.3);
    for(const j of [2,1,3,4]){
        g.beginPath();g.arc(x(i),y(series[i][cols[j]],j),3.5,0,2*Math.PI);
        g.fillStyle=inks[j];g.fill();g.strokeStyle='#09202a';g.lineWidth=1;g.stroke();
    }
}
function jump(e){
    const x=e.clientX-chart.getBoundingClientRect().left;
    const first=+slider.min;
    slider.value=first+Math.round((x-left)/width*(+slider.max-first));render();
}
chart.onpointerdown=e=>{chart.setPointerCapture(e.pointerId);jump(e)};
chart.onpointermove=e=>{if(chart.hasPointerCapture(e.pointerId))jump(e)};
function changeActor(a){
    if(a!==actor){
        actor=a;slider.min=0;slider.max=series.length-1;
        const k=sight?18+4*a:5+5*a;
        let best=0;
        series.forEach((r,i)=>{if(r[k]>series[best][k])best=i});
        slider.value=best;
        render();
    }
}
el('a').onclick=()=>changeActor(0);
el('b').onclick=()=>changeActor(1);
el('sight').onclick=()=>{sight=true;render()};
el('body').onclick=()=>{sight=false;render()};
el('snap').onclick=showBlink;
course.onchange=selectTrace;
slider.oninput=render;
const photos=__OPTICS__;
if(photos.length===2){
 const show=k=>{
   el('detail').src='data:image/jpeg;base64,'+photos[k];
   el('openEye').setAttribute('aria-pressed',k===0);
   el('blinkEye').setAttribute('aria-pressed',k===1);
 };
 el('frames').hidden=false;el('openEye').onclick=()=>show(0);el('blinkEye').onclick=()=>show(1);show(0);
}
window.addEventListener('resize',render);
selectTrace();
</script></body></html>
'''


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('folder',type=Path)
    p.add_argument('--strict',action='store_true',help='require all 12 successful runs')
    p.add_argument('--out',type=Path,default=Path(__file__).with_name('Response192.html'))
    p.add_argument('--events',type=Path,help='save six-second windows as a CSV table')
    args=p.parse_args()
    runs=list(traces(args.folder))
    if args.strict:
        expected={'Perf192NewAltPark'}|{'Tour192'+s for s in TOURS}
        actual={r['code'] for r in runs}
        if expected-actual:
            raise SystemExit('Missing '+str(sorted(expected-actual)))
        for r in runs:
            if r['rows'][-1][14]<2 or r['rows'][-1][15]<1:
                raise SystemExit('Insufficient responses: '+r['code'])
            if not all(any(abs(sample[k])>.001 for sample in r['rows']) for k in range(4,14)):
                raise SystemExit('Missing movement channel: '+r['code'])
    if not runs:raise SystemExit('No completed R14.52 sea observations found')
    ev=list(events(runs,args.strict))
    if args.events:
        with args.events.open('w',encoding='utf-8',newline='') as f:
            out=csv.writer(f,lineterminator='\n')
            out.writerow('run animal event tick m speedKmh gazeAbove001_s tailAbove001_s maxLook maxGaze maxBreath maxAbsTailDeg maxJawDeg signedTailAtPeakDeg peakTail_s eyeADeg eyeBDeg lidClosure flex eyeDifferenceDeg peakLid_s'.split())
            out.writerows(ev)
    print(len(ev),'response events across',len(runs),'recordings')
    photos=[]
    for key in ('LeadLiveEye0','LeadBlinkEye0'):
        f=args.folder/('Perf192NewAltPark_'+key+'.jpg')
        if not f.exists():f=args.folder.parent.parent/'Frames'/(key+'.jpg')
        if f.is_file():photos.append(base64.b64encode(f.read_bytes()).decode('ascii'))
    if args.strict:assert len(photos)==2,'missing reference frames from Perf192NewAltPark'
    args.out.write_text(page.replace('__OPTICS__',json.dumps(photos,separators=(',',':'))).replace('__TRACES__',json.dumps(runs,ensure_ascii=False,separators=(',',':'))),encoding='utf-8',newline='\n')
    print(args.out.name,len(runs),'runs',sum(len(r['rows']) for r in runs),'samples',args.out.stat().st_size,'bytes')


if __name__=='__main__':
    main()
