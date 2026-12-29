"""NEW R14.53. Offline comparison of the game's two 812 shells.
python -B coach193.py <R14.52 Resources> <R14.53 Resources> <output.html>
Run alongside form193.py, formCheck193.txt and specular193.csv.
"""
from pathlib import Path
from hashlib import sha256
import sys,json,numpy as np,base64
from form193 import read,length,unit,angle
root=Path(__file__).resolve().parent
old,new,out=map(Path,sys.argv[1:4])
def pack(q,scale,dtype):
    a=np.rint(q*scale)
    assert np.max(abs(a))<=np.iinfo(dtype).max
    return a.astype(dtype).view('u1').reshape(len(q),-1)
def b64(a):return base64.b64encode(a.tobytes()).decode('ascii')
def mesh(a,b,t,hand):
    x,y,z=a[:,:3].T
    take=(x*hand>.56)&(z>-.97)&(z<1.42)&(y<1.03)
    f=t[take[t].any(1)]
    idx,remap=np.unique(f,return_inverse=True)
    assert len(idx)<65536
    v=a[idx]; d=b[idx]-v
    dist=length(d[:,:3])*1000
    deg=angle(unit(v[:,3:6]),unit(b[idx,3:6]))
    av=np.column_stack((pack(v[:,:3],11500,'<i2'),pack(v[:,3:6],32000,'<i2'),pack(d[:,:3],680000,'i1'),pack(d[:,3:6],13000,'i1')))
    assert av.shape==(len(idx),18)
    return dict(n=len(idx),f=len(f),v=b64(av),tri=b64(remap.astype('<u2')),count=int((dist>.001).sum()),maxmm=dist.max(),deg=deg.max())
cases=[]
for line in (root/'formCheck193.txt').read_text('utf-8-sig').splitlines():
    item=json.loads(line); fn=item['name']+'.bytes'
    b0=(old/fn).read_bytes();b1=(new/fn).read_bytes()
    assert sha256(b0).hexdigest()==item['input_sha'] and sha256(b1).hexdigest()==item['output_sha']
    a,t,_=read(b0);b,f,_=read(b1)
    assert np.array_equal(t,f)
    item['sides']=[mesh(a,b,t,k) for k in (-1,1)]
    assert sum(k['count'] for k in item['sides'])==item['moved']
    cases.append(item)
import csv
with (root/'specular193.csv').open(encoding='utf-8-sig') as f:spec=list(csv.DictReader(f))
with (root/'beads193.csv').open(encoding='utf-8-sig') as f:rays=list(csv.DictReader(f))
with (root/'rear193.csv').open(encoding='utf-8-sig') as f:rear=list(csv.DictReader(f))
assert len(rear)==len(spec)==20 and len(rays)==1111
lam={'spec':spec,'rear':rear,'rays':[[float(r[k]) for k in ['angle_deg','radial_position','offset_px','old_px','capture_degrees','discriminant','transmission']] for r in rays]}
template=r'''<!doctype html><html lang="zh-CN">
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>812　门板和挡风玻璃 · NEW R14.53</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#06151d;color:#dfefee;font:15px/1.65 'Microsoft YaHei',system-ui,sans-serif;font-variant-numeric:tabular-nums}
main{width:min(1130px,93vw);margin:auto;padding:32px 0 70px}h1,h2{line-height:1.25;margin:16px 0 10px}h1{font-size:clamp(26px,4vw,45px);font-weight:720}h2{font-size:23px;margin-top:37px}
.eyebrow{color:#74e3c9;letter-spacing:.13em;font-size:13px}p{color:#b2cbd3;margin:8px 0 16px}a{color:#80f0d7}button,input{font:inherit;cursor:pointer}
button{padding:7px 13px;background:#132d39;border:1px solid #37535d;color:#eaf5f8;border-radius:7px}button[aria-pressed=true]{color:#061b20;background:#7ce5ce;border-color:#7ce5ce}button:hover{border-color:#fff}button:focus-visible,canvas:focus-visible{outline:2px solid #ffd588;outline-offset:-2px}
label,nav,.row{display:flex;flex-wrap:wrap;gap:8px;align-items:center}.row{gap:12px;justify-content:space-between}label input{width:min(37vw,180px);accent-color:#81e9d0}
.controls{padding:14px 16px}.controls + .controls{padding-top:0}small{color:#a5bac4;font-size:13px}.card{border:1px solid #234550;background:#0b202c;border-radius:13px;overflow:hidden}
#scan{display:block;width:100%;height:clamp(260px,43vw,498px);touch-action:none;cursor:grab}#scan:active{cursor:grabbing}
.stats{display:grid;grid-template-columns:repeat(4,1fr);gap:10px;margin:22px 0 16px}.stats div{border-left:2px solid #327467;padding-left:14px}.stats b{display:block;font-size:clamp(18px,2.3vw,26px);color:#83e7d1;font-weight:580}
.swatch{display:inline-block;width:min(28vw,128px);height:8px;background:linear-gradient(90deg,#2a4659,#407aa1,#51d9c0,#ffd392,#ef724d);border-radius:5px;vertical-align:middle;margin:0 8px}
#note{display:block;margin-top:10px}.mint{color:#77e7cb}.gold{color:#ffc080}.scroll{overflow:auto}table{border-collapse:collapse;min-width:655px;width:100%}td,th{text-align:right;padding:10px 12px;border-bottom:1px solid #234150}th{color:#9bacb5;font-weight:500}td:first-child,th:first-child{text-align:left}
.glass{display:grid;grid-template-columns:1.35fr 1fr;gap:16px;padding:18px 20px;align-items:center}.glass b{font-size:21px;color:#7ee4cb}.glass b.gold{color:#ffc080}#schematic{cursor:crosshair}.glass svg{display:block;width:100%}
.glass label{margin-top:14px}.glass p{font-size:14px;color:#c0d2d5}.readout{margin-top:12px;display:flex;gap:22px;flex-wrap:wrap}.readout span{display:block;font-size:12px;color:#a9c7c9}code{overflow-wrap:anywhere;font-size:12px;color:#aac3cf}
@media(max-width:740px){.glass{grid-template-columns:1fr;gap:3px;padding:12px}.stats{grid-template-columns:repeat(2,1fr)}.row{gap:8px}.controls{padding:12px 10px}main{padding-top:15px}body,button{font-size:13px}button{padding:6px 9px}nav{gap:6px}h2{font-size:19px}}
</style>
<main><div class="eyebrow">VR RACING　/　NEW R14.53　/　812</div>
<h1>从车门反光到雨滴折射</h1>
<p>沿着光带检查门板和翼子板的弯折。拖动模型改变角度，滚轮可缩放。切换到位移或法线图，可以看到实际修整范围。 <a href="#rain">跳到驾驶位雨滴测试 ↓</a></p>
<div class="row"><nav id="car"></nav><nav id="side"></nav></div>
<div class="stats" id="counts"></div>
<section class="card">
<div class="controls row"><nav id="style"></nav><nav><button id="near">车门前缘</button><button id="aft">车门后缘</button><button id="reset">复位</button></nav></div>
<canvas tabindex="0" id="scan" aria-label="812 真实三角面，方向键旋转，加减号缩放，Home 复位"></canvas>
<div class="controls"><div class="row"><label>分界<input type="range" id="split" min="0" max="100" value="50"><span id="which"></span></label>
<label>移动灯带<input type="range" id="phase" min="-100" max="100" value="0"></label><span id="legend"></span></div>
<small id="note"></small></div>
</section>
<h2>01　曲面边界</h2>
<p>表中的 P95 为第 95 百分位，数值越小代表受测位置的变化更平缓。法线跳差按共享边两侧的三角面展开计算。斜率偏差衡量连线与平均切面之间的误差。两组测试各自固定样本，排除设计锐边与极细长三角面。</p>
<div class="scroll"><table><thead><tr><th>区域</th><th>边数</th><th>法线跳差 P95</th><th>边数</th><th>斜率偏差 P95</th></tr></thead><tbody id="results"></tbody></table></div>
<h2>02　不同观察位置的反射变化</h2>
<p>选择上方车壳和左右侧后，表格同步更新。比较范围包括没有修改的邻近三角面。表中列出各百分位相对上版的变化，负值表示反射方向更平缓，正值表示局部变化增大。</p>
<div class="row"><div id="scope" class="eyebrow"></div><nav id="zone"></nav></div>
<div class="scroll"><table><thead><tr><th>沿车身位置</th><th>边数</th><th>P50</th><th>P90</th><th>P95</th><th>P99</th></tr></thead><tbody id="angles"></tbody></table></div>
<h2 id="rain">03　驾驶位的雨滴折射</h2>
<p>相机视轴沿着入射方向。改变观察角度，看雨滴各处的取色偏移。青色是本版，橙色是上版。灰蓝色区域代表超过临界角而失去透射的部分。实际游戏在这里用雨珠表面的反光过渡。</p>
<section class="card glass"><svg id="schematic" viewBox="0 0 504 330" role="img" aria-label="4K 雨滴的取样偏移，横轴从左缘到右缘，纵轴为像素"></svg>
<div><div class="eyebrow">原生 4K　/　雨滴中央二维截面</div>
<label>视线与玻璃法线夹角<input type="range" min="0" max="10" value="5" id="angle"><b id="atm"></b></label>
<label>水滴局部位置<input type="range" min="0" max="100" value="76" id="coord"><b id="spot"></b></label>
<div class="readout"><div><span>旧版偏移</span><b id="oldmm" class="gold"></b></div><div><span>新版偏移</span><b id="newmm"></b></div><div><span>透射过渡系数</span><b id="frac"></b></div></div>
<p id="status"></p>
<p>采用固定的雨珠高度和像素覆盖参数。实际驾驶位还会随雨滴大小、刮水状态和双眼位置改变。头显模式只用环境贴图，不读取屏幕颜色。</p>
</div></section>
<h2>04　读图说明</h2>
<p id="about"></p><code id="digests"></code>
</main>
<script>
const shells=__MESH__, stack=__STACK__;
const el=id=>document.getElementById(id), canvas=el('scan'),ctx=canvas.getContext('2d',{alpha:false});
const nice=q=>q.toLocaleString('en-US'), clamp=(x,a,b)=>Math.min(b,Math.max(a,x));
let car=0,side=0,style=0,zone=0,centerZ=.17,yaw,pitch,zoom,points,indices,proj,buff,zbuf,scheduled=false;
function tabs(id,labels,action){
 const nav=el(id);labels.forEach((name,k)=>{let b=document.createElement('button');b.textContent=name;b.setAttribute('aria-pressed',k===0);
 b.onclick=()=>{[...nav.children].forEach((w,j)=>w.setAttribute('aria-pressed',j===k));action(k)};nav.append(b)})
}
function reset(close=false,back=false){centerZ=back?-.57:close?.30:.18;yaw=back?-.105:close?.025:.14;pitch=close?.053:.18;zoom=close?2.07:.94;queue()}
function load(){
 const body=shells[car], m=body.sides[side],decode=s=>new DataView(Uint8Array.from(atob(s),x=>x.charCodeAt(0)).buffer), v=decode(m.v),t=decode(m.tri);
 points=new Float32Array(m.n*12);indices=new Uint16Array(m.f*3);proj=new Float32Array(m.n*7);
 for(let i=0;i<m.n;i++)for(let k=0;k<3;k++){
   const j=12*i+k,a=i*18;
   points[j]=v.getInt16(a+2*k,true)/11500; points[j+3]=v.getInt16(a+6+2*k,true)/32000;
   points[j+6]=v.getInt8(a+12+k)/680000; points[j+9]=v.getInt8(a+15+k)/13000;
 }
 for(let k=0;k<indices.length;k++)indices[k]=t.getUint16(2*k,true);
 el('counts').innerHTML=[[m.f,'当前局部三角面'],[m.count,'此侧移动超 1 微米的顶点'],[m.maxmm.toFixed(3)+' mm','最大位移'],[m.deg.toFixed(3)+'°','最大法线调整']].map(([v,n])=>'<div><small>'+n+'</small><b>'+nice(v)+'</b></div>').join('');
 const names={rear_shut:'车门后半',front_fender:'前翼子板',hinge:'车门前缘',left:'左侧合计',right:'右侧合计'};
 const pair=p=>'<td><span class="gold">'+p[0].toFixed(6)+'</span> → <span class="mint">'+p[1].toFixed(6)+'</span></td>';
 el('results').innerHTML=Object.entries(body.fine).map(([k,e])=>'<tr><td>'+names[k]+'</td><td>'+nice(e.count)+'</td>'+pair(e.normal_jump_p95)+'<td>'+nice(e.edge_count)+'</td>'+pair(e.slope_error_p95)+'</tr>').join('');
 el('about').textContent=(car?'驾驶':'展厅')+'车壳共 '+nice(body.vertices)+' 个顶点、'+nice(body.faces)+' 个三角面。'+nice(body.pinned)+' 个锁定点保持原样，'+nice(body.moved)+' 个顶点实际位移超过 1 微米。上图从新旧车壳截取相同拓扑区域，以正交投影重建反射，轮胎、灯组、饰件与内饰均未合入。位移显示分辨率约 0.0015 毫米。统计值使用未经展示量化的完整资产。屏幕中反光由简化的平行灯带模型计算，实际游戏效果可在综合评审的 812 栏中对照。';
 el('digests').textContent='SHA-256　'+body.name+'　/　'+body.output_sha;
 const selected=(zone?stack.rear:stack.spec).filter(r=>r.asset===body.name&&r.side===(side?'right':'left'));
 const median=(q,k)=>(100*(+q['after_p'+k]/+q['before_p'+k]-1));
 const delta=(r,k)=>{let d=median(r,k);if(Math.abs(d)<.0005)return '<td>0.000%</td>';return '<td class="'+(d>0?'gold':'mint')+'">'+(d>0?'+':'')+d.toFixed(3)+'%</td>'};
 el('angles').innerHTML=selected.map(r=>'<tr><td>'+r.eye_z_m+' m</td><td>'+nice(+r.edges)+'</td>'+[50,90,95,99].map(k=>delta(r,k)).join('')+'</tr>').join('');
 el('scope').textContent=(car?'驾驶版':'展厅版')+' · '+(side?'右侧':'左侧')+' · '+(zone?'门后半与车肩':'门前半与翼子板');
 queue()
}
const ramp=[[42,70,89],[64,122,161],[81,217,192],[255,211,146],[239,114,77]];
const lut=Array.from({length:256},(_,i)=>{const t=4*i/255,a=Math.min(3,t|0);return ramp[a].map((x,k)=>x+(ramp[a+1][k]-x)*(t-a))});
function draw(){
 scheduled=false;
 const scale=Math.min(1.6,window.devicePixelRatio||1),w=Math.floor(canvas.clientWidth*scale),h=Math.floor(canvas.clientHeight*scale);
 if(!w||!h)return;
 if(!buff||canvas.width!==w||canvas.height!==h){canvas.width=w;canvas.height=h;buff=ctx.createImageData(w,h);zbuf=new Float32Array(w*h)}
 const pixels=buff.data;zbuf.fill(-9);for(let j=0;j<pixels.length;j+=4){pixels[j]=6;pixels[j+1]=18;pixels[j+2]=26;pixels[j+3]=255}
 const sn=Math.sin(yaw),cs=Math.cos(yaw),cp=Math.cos(pitch),sp=Math.sin(pitch),hand=side?1:-1;
 const S=Math.min(w,h*1.91)/2.29*zoom,middle=Math.round(w*el('split').value/100),offset=+el('phase').value*.009;
 const p=proj,ix=indices,pts=points;
 function render(k,lo,hi){
  if(lo>=hi)return;
  for(let j=0,o=0;j<pts.length;j+=12,o+=7){
   const x=hand*(pts[j]+k*pts[j+6])-.9,y=pts[j+1]+k*pts[j+7]-.595,z=pts[j+2]+k*pts[j+8]-centerZ;
   const d=x*cs+z*sn;
   p[o]=w*.5+S*(z*cs-x*sn);p[o+1]=h*.5-S*(cp*y-sp*d);p[o+2]=d*cp+y*sp;
   const nx=hand*(pts[j+3]+k*pts[j+9]),ny=pts[j+4]+k*pts[j+10],nz=pts[j+5]+k*pts[j+11];
   const nd=nx*cs+nz*sn;
   p[o+3]=nz*cs-nx*sn;p[o+4]=ny*cp-nd*sp;p[o+5]=nd*cp+ny*sp;
   if(style>=2){const jj=j+(style===2?6:9);p[o+6]=Math.hypot(pts[jj],pts[jj+1],pts[jj+2])/(style===2?.00016:.007)}
  }
  for(let q=0;q<ix.length;q+=3){
    const a=ix[q]*7,b=ix[q+1]*7,c=ix[q+2]*7;
    if(p[a+5]<0&&p[b+5]<0&&p[c+5]<0)continue;
    const ax=p[a],ay=p[a+1],bx=p[b],by=p[b+1],cx=p[c],cy=p[c+1];
    const x0=Math.max(lo,Math.ceil(Math.min(ax,bx,cx))),x1=Math.min(hi-1,Math.floor(Math.max(ax,bx,cx)));
    const y0=Math.max(0,Math.ceil(Math.min(ay,by,cy))),y1=Math.min(h-1,Math.floor(Math.max(ay,by,cy)));
    if(x0>x1||y0>y1)continue;
    const det=(bx-ax)*(cy-ay)-(cx-ax)*(by-ay);
    if(Math.abs(det)<1e-6)continue;
    const ru=(cy-ay)/det,rv=(ay-by)/det,tu=(ax-cx)/det,tv=(bx-ax)/det;
    for(let y=y0;y<=y1;y++){
     let u=(x0-ax)*ru+(y-ay)*tu,v=(x0-ax)*rv+(y-ay)*tv;
     for(let x=x0;x<=x1;x++,u+=ru,v+=rv){
       const a0=1-u-v;if(a0<-.000001||u<-.000001||v<-.000001)continue;
       const at=y*w+x,d=a0*p[a+2]+u*p[b+2]+v*p[c+2];
       if(d<=zbuf[at])continue;
       const across=(x-w*.5)/S,vert=(h*.5-y)/S,fore=(d*cp-vert*sp)*sn+across*cs;
       if(fore+centerZ < -.965||fore+centerZ>1.42||d*sp+vert*cp>.435)continue;
       let nz=a0*p[a+5]+u*p[b+5]+v*p[c+5];if(nz<-.015)continue;
       zbuf[at]=d;
       let j=at*4;
       if(style>=2){
         const amount=a0*p[a+6]+u*p[b+6]+v*p[c+6],color=lut[clamp(Math.round(Math.sqrt(Math.max(0,amount))*255),0,255)],light=.80+.20*nz;
         pixels[j]=color[0]*light; pixels[j+1]=color[1]*light;pixels[j+2]=color[2]*light;
         continue
       }
       let nx=a0*p[a+3]+u*p[b+3]+v*p[c+3],ny=a0*p[a+4]+u*p[b+4]+v*p[c+4];
       const inv=1/Math.sqrt(.0000001+nx*nx+ny*ny+nz*nz);
       nx*=inv;ny*=inv;nz*=inv;
       const l=2*nz*(.91*ny+.24*nx)+.18*(x-w*.5)/S+offset;
       if(style===0){
         let key=.5+.5*Math.cos(28*l);
         let s=key*key;s=s*s;
         const streak=.5+.5*ny;
         pixels[j]=17+24*streak+185*s;pixels[j+1]=40+42*streak+157*s;pixels[j+2]=59+36*streak+142*s;
       }else{
         const span=Math.abs(l-.54),spark=1/(1+span*span*860),broad=1/(1+span*span*26);
         const f=1-nz,edge=f*f*f,v=clamp(.68+.33*ny+.08*nx,0,1);
         const sheen=170*spark+68*broad+84*edge;
         pixels[j]=46+107*v+sheen*.75;pixels[j+1]=4+14*v+sheen*.93;pixels[j+2]=12+15*v+sheen;
       }
     }
    }
  }
 }
 if(style<2){render(0,0,middle);render(1,middle,w)}else render(1,0,w);
 ctx.putImageData(buff,0,0);
 const tag=(x,label,c)=>{ctx.font='bold '+Math.round(12*scale)+'px sans-serif';const len=ctx.measureText(label).width;
  ctx.fillStyle='rgba(3,15,21,.9)';ctx.fillRect(x,12*scale,len+20*scale,27*scale);ctx.fillStyle=c;ctx.fillText(label,x+10*scale,30*scale)};
 if(style<2){
   if(middle>100*scale)tag(12*scale,'R14.52','#ffd49c');
   if(w-middle>100*scale)tag(w-87*scale,'R14.53','#78f4d3');
   if(middle>0&&middle<w){ctx.fillStyle='#89f1d2';ctx.fillRect(middle,0,1.6*scale,h)}
 }else tag(12*scale,style===2?'位移　mm':'法线　°','#78f4d3');
 el('split').disabled=el('phase').disabled=style>=2;
 el('which').textContent=style<2?el('split').value+'%':'—';
 el('legend').innerHTML=style<2?'左为原版，右为本版':'0<span class="swatch"></span>'+(style===2?'0.160 mm':'0.401°');
 el('note').textContent=style<2?'亮带用同一组光源和观察方向计算。拖动分界到左端看本版，右端看原版。':'灰蓝色表示保留的原表面，暖色表示调整幅度较大。色标使用平方根映射。';
}
function queue(){if(!scheduled){scheduled=true;requestAnimationFrame(draw)}}
tabs('car',['展厅近景','玩家驾驶'],k=>{car=k;load()});
tabs('side',['左侧','右侧'],k=>{side=k;load()});
tabs('zone',['前段','后段'],k=>{zone=k;load()});
tabs('style',['检查光带','模拟车漆','实际位移','法线变化'],k=>{style=k;queue()});
el('near').onclick=()=>{el('zone').children[0].click();reset(true)};el('aft').onclick=()=>{el('zone').children[1].click();reset(true,true)}; el('reset').onclick=()=>reset(); el('phase').oninput=el('split').oninput=queue;
function turn(a,b){yaw=clamp(a,-.82,.82);pitch=clamp(b,-.52,.68);queue()}
function zoomBy(f){zoom=clamp(zoom*f,.74,3.8);queue()}
let grab;
canvas.onpointerdown=e=>{canvas.focus();canvas.setPointerCapture(e.pointerId);grab=[e.clientX,e.clientY,yaw,pitch]};
canvas.onpointermove=e=>{if(grab)turn(grab[2]-(e.clientX-grab[0])*.004,grab[3]+(e.clientY-grab[1])*.004)};
canvas.onpointerup=canvas.onpointercancel=canvas.onlostpointercapture=()=>{grab=null};
canvas.onwheel=e=>{e.preventDefault();zoomBy(Math.exp(-e.deltaY*.0014))};
canvas.onkeydown=e=>{switch(e.key){case 'ArrowLeft':turn(yaw-.09,pitch);break;case 'ArrowRight':turn(yaw+.09,pitch);break;case 'ArrowUp':turn(yaw,pitch+.09);break;case 'ArrowDown':turn(yaw,pitch-.09);break;case '+':case '=':zoomBy(1.17);break;case '-':zoomBy(1/1.17);break;case 'Home':reset();break;default:return}e.preventDefault()};
window.onresize=queue;load();reset();
function glass(){
 const i=+el('angle').value,j=+el('coord').value;
 const a=stack.rays.slice(i*101,i*101+101),r=a[j],w=440,top=39,base=152,ht=228;
 const xx=j=>46+j*w/100,py=v=>base-14.3*v;
 el('atm').textContent=r[0]+'°';el('spot').textContent=r[1].toFixed(2);
 el('oldmm').textContent=r[3].toFixed(2)+' px';el('newmm').textContent=r[2].toFixed(2)+' px';
 el('frac').textContent=(r[6]*100).toFixed(0)+'%';
 el('status').textContent=(r[5]<=0?'临界角之外，转为表面反光。':r[6]<.999?'临界角附近，透射逐渐减弱。':'当前点保持透射。')+' 同一切面环境取样方向变化 '+r[4].toFixed(2)+'°。';
 let out='';
 const word=(x,y,s,col='#b2cbd3')=>'<text x="'+x+'" y="'+y+'" text-anchor="middle" font-size="14" fill="'+col+'">'+s+'</text>';
 const line=(x1,y1,x2,y2,color,dash='')=>'<path d="M'+x1+','+y1+'L'+x2+','+y2+'" stroke="'+color+'" stroke-width="1.25" stroke-dasharray="'+dash+'"/>';
 const trace=(k,c)=>'<polyline fill="none" stroke="'+c+'" stroke-width="2.4" stroke-linejoin="round" points="'+a.map((v,n)=>xx(n)+','+py(v[k])).join(' ')+'"/>';
 out+=word(42,19,'px')+word(177,19,'R14.52','#ffc080')+word(298,19,'R14.53','#78f4d3');
 out+='<rect x="46" y="39" width="440" height="228" fill="#071923" rx="4"/>';
 a.forEach((v,k)=>{if(v[5]<0)out+='<rect x="'+(xx(k)-2.2)+'" y="'+top+'" width="4.7" height="'+ht+'" fill="#25465c"/>'});
 for(const v of [-6,-3,0,3,6])out+=line(46,py(v),486,py(v),v?'#234655':'#728fa1')+word(22,py(v)+5,v);
 for(const u of [0,25,50,75,100])out+=line(xx(u),top,xx(u),top+ht,'#214352','5 6')+word(xx(u),286,(u/50-1).toFixed(1));
 out+=word(266,319,'水滴局部位置');
 out+=trace(3,'#ffc080')+trace(2,'#78f4d3');
 out+=line(xx(j),top,xx(j),top+ht,'#c8dae9');
 for(const k of [3,2])out+='<circle cx="'+xx(j)+'" cy="'+py(r[k])+'" r="4.7" fill="'+(k==3?'#ffc080':'#78f4d3')+'" stroke="#06151d" stroke-width="1.8"/>';
 el('schematic').innerHTML=out;
}
el('schematic').onclick=e=>{const box=e.currentTarget.getBoundingClientRect();el('coord').value=clamp(Math.round(((e.clientX-box.left)*504/box.width-46)/4.4),0,100);glass()};
el('angle').oninput=el('coord').oninput=glass;glass();
</script></html>
'''
out.write_text(template.replace('__MESH__',json.dumps(cases,separators=(',',':'))).replace('__STACK__',json.dumps(lam,separators=(',',':'))),encoding='utf8')
print(out.name,out.stat().st_size,[(case['name'],[(i['n'],i['f']) for i in case['sides']]) for case in cases])
