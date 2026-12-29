"""Create Geometry190.html offline from the two archived binary FBX files.
Python 3.10+, numpy and scipy, colocated sculpt190.py. No editor or network.
Usage: python -B geometry190.py before.fbx after.fbx [output.html]
"""
import hashlib, base64, json, sys
from pathlib import Path
import numpy as np
from sculpt190 import File, geometry
first,second=map(File,sys.argv[1:3])
old,new=(hashlib.sha256(f.b).hexdigest() for f in (first,second))
assert old=='a572d54f3980274ecf17411cec8ba6d953a51e32f76bbf41d2532c629fb14dff'
assert new=='dcd575619078e0e74788e22b549408907c154acb5922dd37acf6624ec375d256'
def packed(v,dtype):
    return base64.b64encode(v.astype(dtype).tobytes()).decode()
models=[]
for g,h in zip(first.meshes(),second.meshes(),strict=True):
    p,q,u=geometry(first,g)
    r,s,v=geometry(second,h)
    assert p.shape==r.shape and (q==s).all() and (u==v).all()
    delta=r-p
    length=np.linalg.norm(delta,axis=1)
    assert np.all(np.isfinite(length)) and len(p)<65536
    name={2292:'侧眼',764:'主眼',1928:'下颌',8866:'上颌',13924:'躯干'}[len(p)]
    flags=0
    if name in ('下颌','上颌'):
        x,y=u.T
        mask=((x<.28)&(y<.806)) | ((x>.488)&(x<.628)&(y<.650)) | ((x>.523)&(x<.595)&(y<.691))
        assert mask.reshape(-1,4).all(axis=1).sum()==(354 if name=='下颌' else 1940)
        flags=packed(mask.reshape(-1,4).all(axis=1),'u1')
    models.append(dict(name=name,points=packed(p,'<f4'),offsets=packed(delta,'<f4'),quads=packed(q,'<u2'),
                       enamel=flags,n=len(p),faces=len(q),changed=int((length>1e-7).sum()),max=float(length.max())))
assert sum(m['changed'] for m in models)==6534
assert sum(m['n'] for m in models)==27774
print([(m['name'],m['n'],m['faces'],m['changed']) for m in models])
html=r'''<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>利维坦曲面精雕 · NEW R14.50</title>
<style>
:root{color-scheme:dark;--teal:#66e7cf;--ink:#e4eff2;--soft:#91aebb;--hair:#24404e;--gold:#f5c287;--num:ui-monospace,Consolas,monospace}
*{box-sizing:border-box}
body{margin:0;background:#07141c;color:var(--ink);font:15px/1.65 system-ui,'Microsoft Yahei',sans-serif}
main{max-width:1440px;margin:auto;padding:clamp(14px,4vw,50px)}
header,.row,.tags,.bar,.legend,.views,.modes,.key,footer{display:flex;align-items:center;gap:12px;flex-wrap:wrap}
header,.row,.legend,.key,footer{justify-content:space-between}
header{padding-bottom:16px;border-bottom:1px solid var(--hair);letter-spacing:.14em;font-size:12px;color:var(--teal)}
header span,footer{color:var(--soft)}
header b::before{content:"";display:inline-block;height:12px;width:19px;background:repeating-linear-gradient(90deg,var(--teal) 0 4px,transparent 4px 7px);transform:skew(-20deg);margin-right:16px;vertical-align:middle}
h1,h2,p{margin:0}h1{font-size:clamp(30px,3.4vw,49px);letter-spacing:.03em;line-height:1.45}h2{font-size:22px;font-weight:550}p,.note{color:var(--soft)}
.hero{margin:26px 0;gap:22px}.hero p{margin-top:5px}
.tags{gap:clamp(20px,3vw,48px);font-size:13px;color:var(--soft)}
.tags b,.metric{display:block;font:500 clamp(20px,2.2vw,32px)/1.36 var(--num);color:var(--ink)}
.tags div:first-child b{color:var(--teal)}
button{border:1px solid var(--hair);padding:8px 15px;color:#bfd3da;background:#0d202b;border-radius:6px;cursor:pointer;font:inherit}
button:hover{background:#173746;color:white}button:focus-visible,canvas:focus-visible{outline:2px solid var(--gold);outline-offset:3px}
button[aria-pressed=true]{color:#052a29;background:var(--teal);border-color:transparent;font-weight:600}
.views,.modes{gap:6px}.views button{font-size:15px}.modes button{font-size:13px;padding:6px 11px}
.layout{display:grid;grid-template-columns:minmax(0,1fr) minmax(258px,27%);gap:20px;margin:14px 0 24px}
.screen{position:relative;overflow:hidden;background:radial-gradient(ellipse at 54% 48%,#123445,#091a26 68%,#091721);height:clamp(362px,41vw,577px);border-radius:10px;border:1px solid var(--hair);isolation:isolate}
.screen:before{position:absolute;content:"";inset:0;background:linear-gradient(#69c6da0b 1px,transparent 1px),linear-gradient(90deg,#69c6da0b 1px,transparent 1px);background-size:36px 36px;pointer-events:none}
canvas{display:block;position:absolute;inset:0;width:100%;height:100%;cursor:grab;touch-action:none}
canvas:active{cursor:grabbing}.cap,.screen .modes,.foot{position:absolute;z-index:2}
.cap,.foot{pointer-events:none;color:#c5dce3;text-shadow:0 1px 6px #000;font-size:12px;letter-spacing:.06em}
.cap{top:15px;left:17px}.screen .modes{right:12px;top:11px}.foot{bottom:14px;left:17px;right:17px;display:flex;justify-content:space-between}
#scale{color:var(--gold);font-family:var(--num)}.legend{font-size:12px;margin:12px 0 0;gap:10px;color:var(--soft)}
.ramp{height:7px;border-radius:5px;min-width:95px;flex:1;background:linear-gradient(90deg,#38556e,#24c6c5 35%,#80edd1 56%,#f9d485 78%,#ff8558)}
aside{border-top:2px solid var(--teal);padding:16px 4px 0 4px}
aside p{font-size:14px;min-height:73px;margin-top:8px}
.key{margin:12px 0;color:#b0c6d0;font-size:14px}.key strong{color:var(--teal);font:16px var(--num)}.key b{font-weight:500}
.controls{margin:18px 0;border-block:1px solid var(--hair);padding:16px 0}.controls label{display:flex;justify-content:space-between;gap:12px;font-size:14px}.controls output{font-family:var(--num);color:var(--gold)}input{width:100%;accent-color:var(--teal);cursor:pointer;margin:16px 0 12px}
.bar{gap:5px}.bar button{flex:1;padding:6px;font-size:14px}
#hint{margin-top:13px;min-height:0;font-size:13px}
#hist{display:flex;align-items:end;height:60px;gap:3px;padding-top:8px;border-bottom:1px solid #385565}
#hist i{display:block;flex:1;min-width:1px;background:var(--teal);border-radius:1px 1px 0 0}
.tiny{font-size:12px;color:var(--soft)}
.data{border-top:1px solid var(--hair);padding-top:20px;margin-top:18px;display:grid;grid-template-columns:minmax(0,1.4fr) minmax(0,1fr);gap:4vw}
table{width:100%;border-collapse:collapse;font-size:14px;white-space:nowrap}th,td{text-align:right;border-bottom:1px solid #17323f;padding:9px 4px}
th{font-size:13px;color:var(--soft);font-weight:500}td{font-family:var(--num)}th:first-child,td:first-child{text-align:left;font-family:inherit}td:nth-child(3){color:var(--teal)}
.data h2{font-size:18px;margin-bottom:8px}.data p{font-size:14px;margin-bottom:12px}.scroll{overflow:auto}
code{font:12px var(--num);overflow-wrap:anywhere;color:#c0ddd8}footer{border-top:1px solid var(--hair);padding-top:14px;margin-top:22px;font-size:12px}
@media(max-width:820px){.layout,.data{grid-template-columns:minmax(0,1fr)}aside p{min-height:0}.hero{margin:17px 0}.views button{font-size:14px;padding:6px 10px}.tags{gap:16px}.tags b{font-size:20px}.screen{height:clamp(315px,65vw,465px)}.tags{font-size:12px}.foot{font-size:11px}.cap{top:13px;left:11px}.screen .modes{top:9px;right:8px}.modes button{padding:4px 8px}.data{gap:22px}}
@media(max-width:520px){.cap{display:none}.foot{gap:4px;left:10px;right:10px}.foot span:first-child{display:none}.screen .modes{left:8px;right:auto}.screen{height:305px}header{gap:5px}.tags{gap:12px}.tags b{font-size:18px}.views{gap:5px}.views button{font-size:13px;padding:6px 8px}.legend{gap:6px}th,td{padding:8px 3px;font-size:12px}}
</style>
</head>
<body>
<main>
<header><b>VR RACING　 /　 NEW R14.50</b><span>海底隧道　 /　模型检视</span></header>
<div class="hero row">
<div><h1>利维坦曲面精雕</h1><p>对齐两版 FBX 的相同控制点，查看眼睑、齿列与躯干的形变。</p></div>
<div class="tags">
<div><b>6,534</b>调整控制点</div><div><b>27,774</b>原控制点</div><div><b>0.006412</b>最大位移</div>
</div></div>
<div class="row">
<nav class="views" id="views" aria-label="选择部位"></nav>
<button type="button" id="reset">↺　复位视角</button>
</div>
<div class="layout">
<div>
<div class="screen">
<div class="cap">正交投影　 /　静态网格</div>
<nav class="modes" id="modes" aria-label="显示方式"></nav>
<canvas tabindex="0" aria-label="利维坦几何分析。方向键旋转或拖拽，正负键或滚轮缩放，Home 复位。" id="cv"></canvas>
<div class="foot"><span>拖动旋转　 ·　 滚轮缩放</span><span id="scale"></span></div>
</div>
<div class="legend"><span>位移</span><span>0</span><span class="ramp"></span><span>0.006412</span><span>FBX 单位</span></div>
</div>
<aside><h2 id="title"></h2><p id="story"></p>
<div class="key">取样点数<strong id="sample"></strong></div>
<div class="key">调整点数<strong id="modified"></strong></div>
<div class="key">局部峰值<strong id="max"></strong></div>
<section class="controls">
<label for="ratio">位移显示倍率<output id="amount"></output></label>
<input id="ratio" type="range" min="0" max="8" value="1" step=".25" aria-label="形变倍率">
<div class="bar" id="presets"><button>原形</button><button>实际</button><button>放大 8×</button></div>
<p id="hint"></p></section>
<div class="tiny">调整点的位移分布</div>
<div id="hist"></div>
<div class="row tiny"><span>接近 0</span><span>0.006412</span></div>
</aside>
</div>
<div class="data">
<section><h2>原网格逐项核对</h2><div class="scroll">
<table><thead><tr><th>部位</th><th>控制点</th><th>已调整</th><th>四边面</th><th>最大位移</th></tr></thead><tbody id="summary"></tbody></table>
</div></section>
<section><h2>读图说明</h2>
<p>模型来自 <code>MoonHarvest_Leviathan.fbx</code> 的 R14.49 与 R14.50 版。画面使用静态控制点和原四边面连接，未应用游戏中的骨骼动画、材质、雾效及镜头。局部视图按部位裁开，统计包含该局部被遮挡的点。</p>
<p>位移是同一控制点新旧坐标差的欧氏长度，单位取自 FBX 原坐标，未换算成场景米数。超过 0.0000001 计为调整。着色按位移平方根映射，叠加几何明暗。直方图以等距区间分箱，条高按点数平方根显示。</p>
<p>通过哈希定位来源文件。下列为两份 FBX 的 SHA-256 前 16 位。</p>
<code>R14.49　A572D54F3980274E<br>R14.50　DCD575619078E0E7</code>
</section></div>
<footer><span>原面索引、绑定与 UV 保持一致</span><span>离线几何检查　 /　无需网络或外部资源</span></footer>
</main>
<script>
const $=id=>document.getElementById(id);
const cv=$('cv'),ctx=cv.getContext('2d',{alpha:true});
const raw=__PACKED__;
function decode(text,type){
 const a=atob(text),bytes=new Uint8Array(a.length);
 for(let i=0;i<a.length;i++)bytes[i]=a.charCodeAt(i);
 return new type(bytes.buffer);
}
const all=raw.map(m=>{
 const p=decode(m.points,Float32Array),d=decode(m.offsets,Float32Array),q=decode(m.quads,Uint16Array),en=m.enamel?decode(m.enamel,Uint8Array):null;
 const dist=Float64Array.from({length:m.n},(_,i)=>Math.hypot(d[3*i],d[3*i+1],d[3*i+2]));
 return {p,d,q,en,dist}
});
const fmt=n=>n.toLocaleString('en-US');
$('summary').innerHTML=raw.map(m=>'<tr><td>'+[m.name,fmt(m.n),fmt(m.changed),fmt(m.faces),m.max.toFixed(6)].join('</td><td>')+'</td></tr>').join('');
const cuts=[
 ['头部','颌面轮廓','上颌、下颌与八颗眼球一同显示。切到线框可检查牙颈与牙床如何共用同一圈控制点。', [0,.366,1.99],1.98,1.43,.27,.10],
 ['主眼','角膜与眼睑','沿可见瞳孔中心抬高角膜，眼睑边缘保留隆起与浅沟。此处展示一侧眼球及周边皮肤。',[.303,.512,2.367],.38,.254,.76,.03],
 ['齿列','牙颈与牙尖','单独提取原 UV 中的十六个牙齿岛。齿尖略向后弯，颈部与牙床共用 284 个控制点。',[0,.223,2.394],.965,.61,.85,-.12],
 ['鳞褶','躯体侧面的浅褶','截取身体中央段，检查侧面鳞褶的起伏。轻微的法线变化有助于游动时的掠射反光。',[.30,-.106,-.20],3.42,2.02,.11,.07],
 ['全身','完整原始网格','五组网格采用相同的模型坐标。深色区域大多保持原形，变化集中于头部和身体两侧。',[0,.005,-1.86],10.34,3.6,.18,.27]
];

const stop=[[0,56,85,110],[.35,36,198,197],[.56,128,237,209],[.78,249,212,133],[1,255,133,88]];
function paint(t){
 const i=Math.max(1,stop.findIndex(p=>p[0]>=Math.min(1,t)));
 const a=stop[i-1],b=stop[i],f=(t-a[0])/(b[0]-a[0]);
 return [1,2,3].map(k=>a[k]+f*(b[k]-a[k]));
}
const maxD=Math.max(...raw.map(m=>m.max));
let part=0,mode=0,zoom=1,yaw=0,tilt=0,ratio=1;
let P,D,L,Q,N,C,S,fast=false,scheduled=false,timer,active=null;
function choose(which){
 part=which;
 const xyz=[],offset=[],len=[],indices=[];
 all.forEach(({p,d,q,en,dist},k)=>{
  if(part===0&&k===4 || part===1&&k!==1&&k!==3 || part===2&&!en || part===3&&k!==4)return;
  const map=new Map();
  for(let i=0;i<q.length;i+=4){
   if(part===2&&!en[i/4])continue;
   if(part===1||part===3){
    let x=0,y=0,z=0;
    for(let t=i;t<i+4;t++){let base=q[t]*3;x+=p[base]*.25;y+=p[base+1]*.25;z+=p[base+2]*.25}
    if(part===1&&(x<.128||z<2.17||z>2.57||y<.36||y>.685))continue;
    if(part===3&&(y<-.13||Math.abs(x)>.96||z< -1.6||z>1.22))continue;
   }
   for(let t=i;t<i+4;t++){
    const j=q[t];
    if(!map.has(j)){
     map.set(j,len.length);
     const r=j*3;
     xyz.push(p[r],p[r+1],p[r+2]);offset.push(d[r],d[r+1],d[r+2]);len.push(dist[j]);
    }
    indices.push(map.get(j));
   }
  }
 });
 P=new Float32Array(xyz);D=new Float32Array(offset);L=new Float64Array(len);Q=new Uint16Array(indices);
 N=new Float32Array(P.length);C=new Float32Array(P.length);S=new Float32Array(P.length);
 $('title').textContent=cuts[part][1];$('story').textContent=cuts[part][2];
 $('sample').textContent=fmt(L.length);
 const changed=len.filter(v=>v>1e-7);
 $('modified').textContent=fmt(changed.length);$('max').textContent=Math.max(...changed).toFixed(6);
 const buckets=Array(23).fill(0);
 changed.forEach(v=>buckets[Math.min(22,Math.floor(23*v/maxD))]++);
 $('hist').innerHTML=buckets.map((n,i)=>'<i title="'+(i*maxD/23).toFixed(6)+' 至 '+((i+1)*maxD/23).toFixed(6)+' · '+fmt(n)+' 点" style="background:rgb('+paint(Math.sqrt((i+.5)/23)).join(',')+');height:'+100*Math.sqrt(n/Math.max(...buckets))+'%"></i>').join('');
 mark('views',part); reset();
}
function mark(id,k){[...$(id).children].forEach((b,i)=>b.setAttribute('aria-pressed',String(i===k)))}
function setRatio(t){
 ratio=t;$('ratio').value=String(t);$('amount').textContent=t+'×';
 mark('presets',[0,1,8].indexOf(t));
 $('hint').textContent=t===1?'实际新形态。颜色表示新旧两版之间的位移。':t===0?'保持旧版形态。颜色仍按本次改动标出。':'仅为观察曲面变化而调节。放大可造成穿插，统计值仍取实际位移。';
 request();
}
function reset(){zoom=1;yaw=cuts[part][6];tilt=cuts[part][7];request()}
function request(quick=false){
 if(!P)return;
 fast=quick;
 clearTimeout(timer);
 if(quick)timer=setTimeout(()=>request(),135);
 if(!scheduled){scheduled=true;requestAnimationFrame(()=>{scheduled=false;render()})}
}
function render(){
 const dpr=fast?.76:Math.min(2.2,Math.max(window.devicePixelRatio||1,1.62));
 const W=cv.width=Math.max(8,Math.round(cv.clientWidth*dpr)), H=cv.height=Math.max(8,Math.round(cv.clientHeight*dpr));
 const depth=new Float32Array(W*H);depth.fill(-1e9);
 const image=ctx.createImageData(W,H),px=image.data;
 let ref=cuts[part],center=ref[3];
 const scale=zoom*Math.min(W/ref[4],H/ref[5]);
 const a=Math.cos(yaw),b=Math.sin(yaw),c=Math.cos(tilt),s=Math.sin(tilt);
 for(let i=0;i<P.length;i+=3){
  const x=P[i]-center[0]+ratio*D[i],y=P[i+1]-center[1]+ratio*D[i+1],z=P[i+2]-center[2]+ratio*D[i+2];
  const u=a*z-b*x,w=a*x+b*z;
  S[i]=u*scale+W*.50;S[i+1]=H*.525-(c*y-s*w)*scale;S[i+2]=(s*y+c*w)*scale;
 }
 N.fill(0);
 for(let i=0;i<Q.length;i+=4){
  const a=Q[i]*3,b=Q[i+1]*3,c=Q[i+2]*3,d=Q[i+3]*3;
  const x=S[c]-S[a],y=S[c+1]-S[a+1],z=S[c+2]-S[a+2],u=S[d]-S[b],v=S[d+1]-S[b+1],w=S[d+2]-S[b+2];
  const nx=y*w-z*v,ny=z*u-x*w,nz=x*v-y*u;
  for(let t=i;t<i+4;t++){
   const j=Q[t]*3;
   N[j]+=nx;N[j+1]+=ny;N[j+2]+=nz;
  }
 }
 for(let i=0;i<L.length;i++){
  const j=3*i,normal=Math.hypot(N[j],N[j+1],N[j+2])+1e-9;
  const sign=N[j+2]<0?-1:1;
  let diff=Math.max(-.7,(-.40*N[j]-.63*N[j+1]+.64*N[j+2])*sign/normal);
  let value=.69+.32*diff+.09*(1-Math.abs(N[j+2])/normal);
  const rgb=paint(Math.sqrt(Math.min(1,L[i]/maxD)));
  for(let k=0;k<3;k++)C[j+k]=rgb[k]*value;
 }
 function tri(A,B,E){
  const x=S[A],y=S[A+1],z=S[A+2],x1=S[B],y1=S[B+1],x2=S[E],y2=S[E+1];
  const minX=Math.max(0,Math.floor(Math.min(x,x1,x2))),minY=Math.max(0,Math.floor(Math.min(y,y1,y2)));
  const maxX=Math.min(W-1,Math.ceil(Math.max(x,x1,x2))),maxY=Math.min(H-1,Math.ceil(Math.max(y,y1,y2)));
  if(minX>maxX||minY>maxY)return;
  const dx=x1-x,dy=y1-y,ux=x2-x,uy=y2-y,det=dx*uy-dy*ux;
  if(Math.abs(det)<1e-6)return;
  const g1=uy/det,g2=-dy/det,g3=-ux/det,g4=dx/det;
  const l1=Math.sqrt(g1*g1+g3*g3),l2=Math.sqrt(g2*g2+g4*g4);
  const ex=S[B+2]-z,ez=S[E+2]-z;
  for(let v=minY;v<=maxY;v++){
   let u1=(minX+.5-x)*g1+(v+.5-y)*g3,u2=(minX+.5-x)*g2+(v+.5-y)*g4;
   for(let u=minX;u<=maxX;u++,u1+=g1,u2+=g2){
    if(u1<0||u2<0||u1+u2>1)continue;
    let pos=v*W+u,at=z+u1*ex+u2*ez;
    if(depth[pos]>=at)continue;
    depth[pos]=at;
    const i=pos*4,rem=1-u1-u2;
    let line=mode===1?Math.max(0,1-Math.min(u1/l1,u2/l2)/(.68*dpr)):0;
    let light=mode===2?.21:mode===1?.75-line*.39:1;
    px[i]=(C[A]*rem+C[B]*u1+C[E]*u2)*light+line*84;
    px[i+1]=(C[A+1]*rem+C[B+1]*u1+C[E+1]*u2)*light+line*157;
    px[i+2]=(C[A+2]*rem+C[B+2]*u1+C[E+2]*u2)*light+line*165;
    px[i+3]=255;
   }
  }
 }
 for(let i=0;i<Q.length;i+=4){
  const a=Q[i]*3,b=Q[i+1]*3,c=Q[i+2]*3,d=Q[i+3]*3;
  // Each triangle starts at the corner opposite the internal diagonal.
  tri(b,c,a);tri(d,a,c);
 }
 ctx.putImageData(image,0,0);
 if(mode===2){
  const rad=Math.max(1.2,Math.min(2.7,1.26*zoom))*dpr;
  for(let i=0;i<S.length;i+=3){
   const x=S[i],y=S[i+1];
   if(x<0||x>=W||y<0||y>=H)continue;
   if(depth[Math.floor(y)*W+Math.floor(x)]>S[i+2]+2*dpr)continue;
   ctx.fillStyle='rgb('+[C[i],C[i+1],C[i+2]].map(v=>Math.min(255,v*1.35+14)).join(',')+')';
   ctx.beginPath();ctx.arc(x,y,rad,0,Math.PI*2);ctx.fill();
  }
 }
 $('scale').textContent='视图 '+zoom.toFixed(2)+'×　位移 '+ratio+'×';
}
function buttons(id,labels,fn){
 labels.forEach((name,k)=>{const el=document.createElement('button');el.textContent=name;el.onclick=()=>fn(k);$(id).appendChild(el)})
}
buttons('views',cuts.map(c=>c[0]),choose);
buttons('modes',['曲面','线框','点云'],k=>{mode=k;mark('modes',k);request()});
mark('modes',0);
[...$('presets').children].forEach((el,i)=>el.onclick=()=>setRatio([0,1,8][i]));
$('reset').onclick=reset;$('ratio').oninput=e=>setRatio(+e.target.value);
cv.onpointerdown=e=>{cv.setPointerCapture(e.pointerId);active=[e.pointerId,e.clientX,e.clientY]};
cv.onpointermove=e=>{
 if(!active||active[0]!==e.pointerId)return;
 yaw-=(e.clientX-active[1])*.008;
 tilt=Math.min(1.43,Math.max(-1.43,tilt+(e.clientY-active[2])*.008));
 active=[e.pointerId,e.clientX,e.clientY];request(true)
};
cv.onpointerup=cv.onpointercancel=cv.onlostpointercapture=()=>{active=null};
function magnify(v){zoom=Math.min(6,Math.max(.45,zoom*v));request(true)}
cv.onwheel=e=>{e.preventDefault();magnify(Math.exp(-e.deltaY*.0012))};
cv.onkeydown=e=>{
 switch(e.key){
  case 'Home':reset();break;
  case 'ArrowLeft':yaw+=.13;break;
  case 'ArrowRight':yaw-=.13;break;
  case 'ArrowUp':tilt=Math.min(1.43,tilt+.13);break;
  case 'ArrowDown':tilt=Math.max(-1.43,tilt-.13);break;
  case '+':case '=':magnify(1.1);break;
  case '-':magnify(1/1.1);break;
  default:return
 }
 e.preventDefault();request(true)
};
window.addEventListener('resize',()=>request(true));
choose(0);setRatio(1);
</script>
</body>
</html>
'''
out=Path(sys.argv[3]) if len(sys.argv)>3 else Path(__file__).with_name('Geometry190.html')
payload=html.replace('__PACKED__',json.dumps(models,ensure_ascii=False,separators=(',',':')))
out.write_bytes(payload.encode('utf8'))
print('html bytes',out.stat().st_size,'sha256',hashlib.sha256(out.read_bytes()).hexdigest())
