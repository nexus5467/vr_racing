"""Render R14.51 812 QA report. No geometry is downloaded.
python -B coach191.py <original-R14.50-Resources> <R14.51-Resources> <output.html>
Requires numpy and scipy. Place form191.py, formCheck191.txt and this report generator together.
"""
from pathlib import Path
from hashlib import sha256
import numpy as np, json, sys, base64
from form191 import read
here=Path(__file__).resolve().parent
old,new,page=map(Path,sys.argv[1:4])
cases=[]
for label,limit,s in zip(('展厅近景','玩家驾驶'),(29400,22800),(here/'formCheck191.txt').read_text('utf-8-sig').splitlines()):
 item=json.loads(s)
 fn=item['name']+'.bytes'
 b0=(old/fn).read_bytes(); b1=(new/fn).read_bytes()
 assert sha256(b0).hexdigest()==item['input_sha'] and sha256(b1).hexdigest()==item['output_sha']
 a,t,_=read(b0);b,ti,_=read(b1)
 assert np.array_equal(t,ti) and np.array_equal(a[:,6],b[:,6])
 moved=np.linalg.norm(b[:,:3]-a[:,:3],axis=1)>1.e-6
 assert moved.sum()==item['moved']
 # Deterministic stratification. 61% from the moving set, remainder from unaffected areas.
 ids=np.arange(len(a))
 rng=np.random.default_rng(191)
 m=round(limit*.61)
 pick=np.r_[rng.choice(ids[moved],m,replace=False),rng.choice(ids[~moved],limit-m,replace=False)]
 v=a[pick]; d=b[pick]-v
 def pack(q,f,dtype,lim):
  a=np.rint(q*f);assert abs(a).max()<=lim
  return a.astype(dtype).view('u1').reshape(limit,-1)
 raw=np.column_stack((pack(v[:,:3],10000,'<i2',32767),pack(v[:,3:6],32000,'<i2',32767),pack(d[:,:3],400000,'i1',127),pack(d[:,3:6],11000,'i1',127)))
 assert raw.shape==(limit,18)
 item.update(label=label,sample=limit,points=base64.b64encode(raw.tobytes()).decode())
 cases.append(item)
layout=r'''<!doctype html>
<html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>812　曲面与清漆 · NEW R14.51</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#06151d;color:#dfeeed;font:15px/1.6 'Microsoft YaHei',system-ui,sans-serif}main{width:min(1160px,94vw);margin:auto;padding:32px 0 58px}a{color:#70edce}small,p,.muted{color:#abc7ce}p{margin:5px 0 15px}h1,h2{margin:16px 0 7px;line-height:1.3}h1{font-size:clamp(26px,4vw,49px);font-weight:700}h2{font-size:22px;margin-top:30px}.top{letter-spacing:.18em;color:#69dfc7;font-size:13px}nav,.bar{display:flex;flex-wrap:wrap;gap:7px;align-items:center;margin:10px 0}button,input{font:inherit}button{cursor:pointer;border:1px solid #345362;background:#122935;color:#d9eeed;padding:7px 13px;border-radius:8px}button[aria-pressed=true]{background:#7ce6ce;color:#0c1d22;border-color:#7ce6ce}button:hover{border-color:white}canvas{display:block;width:100%;height:clamp(320px,47vw,585px);touch-action:none;cursor:grab;background:#06111a}canvas:active{cursor:grabbing}.card{border:1px solid #234550;background:#0b202c;border-radius:14px;overflow:hidden}.box{padding:10px 17px}.row{display:flex;align-items:center;gap:16px;flex-wrap:wrap;justify-content:space-between}.row nav{margin:0}.stats{display:grid;grid-template-columns:repeat(4,1fr);gap:10px;margin:18px 0}.stats div{border-left:2px solid #347773;padding:0 13px}.stats b{color:#78e6d1;font-weight:550;font-size:clamp(17px,2.3vw,27px);display:block}input{accent-color:#7ce6ce;min-width:0}.key{display:inline-block;background:linear-gradient(90deg,#435964,#3896b4,#59e4c7,#ffd189,#f07858);width:min(37vw,240px);height:10px;border-radius:7px;margin:0 7px;vertical-align:middle}.overflow{overflow:auto}table{border-collapse:collapse;min-width:670px;width:100%;font-variant-numeric:tabular-nums}td,th{text-align:right;padding:10px 13px;border-bottom:1px solid #21404c}th{color:#9fc5cf;font-size:14px}td:first-child,th:first-child{text-align:left}.m{color:#75e0ca}.o{color:#ffb783}label{display:flex;gap:9px;align-items:center;flex-wrap:wrap}svg{width:100%;max-height:320px;display:block}#readout{font-variant-numeric:tabular-nums}code{overflow-wrap:anywhere;color:#b4cbd3}details{margin-top:19px}summary{cursor:pointer}#caption{margin:7px 0}.bar b{font-weight:normal;color:#a7c5ca}button:focus-visible,canvas:focus-visible{outline:2px solid white;outline-offset:-2px}
@media(max-width:610px){main{padding-top:18px}.stats{grid-template-columns:repeat(2,1fr)}body,button{font-size:13px}button{padding:6px 8px}.box{padding:10px}.row{gap:10px}.stats b{font-size:19px}input{width:118px}h2{font-size:19px}}
</style>
<main>
<div class="top">VR RACING　/　NEW R14.51　/　812</div>
<h1>从钣金曲面到清漆高光</h1>
<p>展厅版和驾驶版的网格实测。拖动旋转，滚轮或按键缩放。点云只包含喷漆车壳，车轮、玻璃与座舱为独立部件。游戏实拍见综合评审。</p>
<div class="row"><nav id="vehicle"></nav><nav id="zone"></nav></div>
<div id="stats" class="stats"></div>
<section class="card">
<div class="box row"><nav id="mode"></nav><button id="home">重置视角</button></div>
<canvas tabindex="0" aria-label="812 车身取样点，方向键旋转，加减号缩放，Home 复位"></canvas>
<div class="box">
<div class="row"><span id="legend"></span><label>位移显示 <input type="range" id="gain" min="0" max="80" step="1" value="1"><strong id="mag"></strong></label></div>
<p id="caption"></p><small id="sample"></small>
</div>
</section>
<h2>局部衔接　/　高分位误差</h2>
<p>对每条入选边的两侧三角面做局部展开。左侧指标反映相邻三角面之间的法线变化差异，右侧衡量边方向偏离平均切平面的程度。数值越低，表示这些样本更平顺。从两套完整网格筛选同一批边，比较调校前后读数。锐边和不稳定的细长三角面不参与比较。</p>
<div class="overflow"><table><thead><tr><th>覆盖区域</th><th>面对应边</th><th>法线变化跳差 P95</th><th>受测边</th><th>斜率偏差 P95</th></tr></thead><tbody id="regions"></tbody></table></div>
<h2>清漆层　/　高光亮度响应</h2>
<p>带色金属底漆和透明表层分别计算。移动观察角，比较亮光带经过不同曲率区域时的响应。横轴为线性反射环境强度，纵轴为合成漆层亮度。三档曲率由不同角足迹近似。曲线只含清漆与色层，不含最终曝光、补光与色调映射。</p>
<section class="card box">
<div class="row"><label>视线偏离法线 <input id="grazing" type="range" min="0" max="88" value="77"><b id="deg"></b></label><nav id="foot"></nav></div>
<svg viewBox="0 0 790 263" id="chart" role="img" aria-label="新旧清漆亮度曲线"></svg>
<div class="row"><span><span class="o">━ R14.50</span>　　 <span class="m">━ R14.51</span></span><span id="readout"></span></div>
</section>
<details><summary>取样方法与版本校验</summary><p id="technical"></p><code id="sha"></code></details>
</main>
<script>
const model=DATA191;
const $=id=>document.getElementById(id),cv=document.querySelector('canvas'),ctx=cv.getContext('2d',{alpha:false});
let side=0,mode=0,zone=0,foot=1,points,depth,img,yaw,pitch,zoom,scheduled=false;
function tabs(id,options,callback){const g=$(id);options.forEach((label,i)=>{const b=document.createElement('button');b.textContent=label;b.setAttribute('aria-pressed',i===0);b.onclick=()=>{[...g.children].forEach((c,k)=>c.setAttribute('aria-pressed',k===i));callback(i)};g.append(b)})}
const presets=[[0,.69,0,5.1,-.87,.33],[-.10,.72,1.39,2.06,-.35,.81],[-.74,.58,1.43,1.85,-1.13,.21],[-.92,.64,-.24,1.93,-1.55,.12],[-.67,.72,-1.6,2.35,-2.31,.34]];
function reset(){yaw=presets[zone][4];pitch=presets[zone][5];zoom=1;queue()}
function load(){
 const m=model[side],raw=Uint8Array.from(atob(m.points),x=>x.charCodeAt(0));let v=new DataView(raw.buffer);
 points=new Float32Array(12*m.sample);
 for(let n=0;n<m.sample;n++)for(let k=0;k<3;k++){let base=n*18,p=n*12+k;points[p]=v.getInt16(base+2*k,true)/1e4;points[p+3]=v.getInt16(base+6+2*k,true)/32e3;points[p+6]=v.getInt8(base+12+k)/4e5;points[p+9]=v.getInt8(base+15+k)/11e3}
 const fmt=v=>v.toLocaleString('en-US');
 $('stats').innerHTML=[[m.vertices,'顶点总数'],[m.faces,'三角面'],[m.moved,'位移超过 1 微米'],[m.max_mm.toFixed(4)+' mm','最大实测位移']].map(([v,k])=>'<div><b>'+fmt(v)+'</b><small>'+k+'</small></div>').join('');
 const names=['引擎盖','前翼子板与保险杠','后保险杠','左右车门','后轮拱与肩部'];
 const cell=pair=>'<td><span class="o">'+pair[0].toFixed(6)+'</span> → <span class="m">'+pair[1].toFixed(6)+'</span></td>';
 $('regions').innerHTML=Object.values(m.fine).map((e,i)=>'<tr><td>'+names[i]+'</td><td>'+fmt(e.count)+'</td>'+cell(e.normal_jump_p95)+'<td>'+fmt(e.edge_count)+'</td>'+cell(e.slope_error_p95)+'</tr>').join('');
 $('sample').textContent='当前显示 '+fmt(m.sample)+' 个分层采样点。位移倍率仅影响展示坐标，不改变统计和色标。原版与本版条纹用相同光带检查法线走势。';
 $('technical').textContent='从 '+m.name+' 保留的 '+fmt(m.pinned)+' 个受保护顶点所在区域及其他区域分层抽样，约 61% 样本来自位移超过 1 微米的顶点。原坐标以 0.1 mm、位移以 0.0025 mm 分辨率量化显示。曲面统计与哈希均来自未经量化的完整二进制数据。光学示例采用线性底色 (0.48,0.024,0.016)、金属度 0.38、清漆覆盖 1、基准颗粒 0、环境强度 0 至 6。';
 $('sha').textContent='R14.50　'+m.input_sha+'　/　R14.51　'+m.output_sha;queue()
}

const stops=[[67,89,100],[56,150,180],[89,228,199],[255,209,137],[240,120,88]];
function ramp(v){let t=Math.min(3.999,Math.max(0,v*4)),i=t|0;return stops[i].map((a,k)=>Math.round(a+(stops[i+1][k]-a)*(t-i)))}
const lut=Array.from({length:256},(_,i)=>ramp(i/255));
function draw(){
 scheduled=false;
 let scale=Math.min(1.6,window.devicePixelRatio||1),w=Math.floor(cv.clientWidth*scale),h=Math.floor(cv.clientHeight*scale);
 if(!w||!h)return;
 if(!img||cv.width!==w||cv.height!==h){cv.width=w;cv.height=h;img=ctx.createImageData(w,h);depth=new Float32Array(w*h)}
 const pixels=img.data;depth.fill(-1e9);
 for(let i=0;i<w*h;i++){let j=i*4;pixels[j]=6;pixels[j+1]=18;pixels[j+2]=26;pixels[j+3]=255}
 let [cx,cy,cz,span]=presets[zone],sy=Math.sin(yaw),co=Math.cos(yaw),sp=Math.sin(pitch),cp=Math.cos(pitch);
 const S=Math.min(w,h*1.75)/span*zoom,mag=+$('gain').value,rad=Math.min(7,Math.max(1,Math.round(S*.008))),r2=rad*rad;
 for(let j=0;j<points.length;j+=12){
   let mx=points[j+6],my=points[j+7],mz=points[j+8],gain=mode===2?0:mag;
   let x=points[j]-cx+gain*mx,y=points[j+1]-cy+gain*my,z=points[j+2]-cz+gain*mz;
   if(zone===1&&Math.abs(z)>1.12||zone===2&&(Math.abs(z)>1.1||Math.abs(x)>.56)||zone===3&&(Math.abs(z)>.94||Math.abs(x)>.55)||zone===4&&(Math.abs(z)>1||Math.abs(x)>.85))continue;
   let a=co*x-sy*z,b=sy*x+co*z,H=cp*y-sp*b,Z=sp*y+cp*b;
   let u=Math.round(w*.5+S*a),v=Math.round(h*.50-S*H);
   if(u<0||u>=w||v<0||v>=h)continue;
   let r,g,blue;
   let t=mode===2?0:1,nx=points[j+3]+t*points[j+9],ny=points[j+4]+t*points[j+10],nz=points[j+5]+t*points[j+11];
   const nzView=(sy*nx+co*nz)*cp+ny*sp;
   if(nzView<-.025)continue;
   if(mode<2){
     let amount=mode===0?Math.sqrt(mx*mx+my*my+mz*mz)/.00029:Math.hypot(points[j+9],points[j+10],points[j+11])/.0105;
     const c=lut[Math.min(255,Math.round(255*Math.sqrt(amount)))],lit=.62+.38*nzView;
     r=c[0]*lit;g=c[1]*lit;blue=c[2]*lit;
   }else{
     let line=2*nzView*(.83*ny+.23*nz+.47*nx)-(.83*sp+.23*co*cp+.47*sy*cp);
     let strip=Math.pow(.5+.5*Math.cos(line*33),5);
     r=26+strip*209;g=60+strip*160;blue=78+strip*155;
   }
   for(let yy=Math.max(v-rad,0);yy<=Math.min(h-1,v+rad);yy++)for(let xx=Math.max(u-rad,0);xx<=Math.min(w-1,u+rad);xx++){
       const q=yy*w+xx;
       if(Z<depth[q]||(xx-u)*(xx-u)+(yy-v)*(yy-v)>r2)continue;
       depth[q]=Z;const i=q*4;pixels[i]=r;pixels[i+1]=g;pixels[i+2]=blue;pixels[i+3]=255
   }
 }
 ctx.putImageData(img,0,0);ctx.fillStyle='#adc9d7';ctx.font='bold '+Math.round(12*scale)+'px sans-serif';ctx.fillText(model[side].name+'    /    '+['SHIFT','NORMAL','R14.50','R14.51'][mode],17*scale,27*scale);
 $('legend').innerHTML=mode<2?'0<span class="key"></span>'+(mode===0?'0.290 mm':'0.602°'):'静态反射条纹　/　同一视角与光带';
 $('caption').textContent=['暖色表示位移较大，灰蓝色包含未改动的锁定区。色标采用平方根映射。','法线夹角依据单位向量差近似，暖色表示转动较大。','原版法线反射方向的等值光带。空隙来自离散取样。','本版法线反射方向的等值光带。检查弧面上条纹的走向与转折。'][mode];
 $('mag').textContent=(mode===2?0:mag)+'×'; $('gain').disabled=mode===2
}
function queue(){if(!scheduled){scheduled=true;requestAnimationFrame(draw)}}
let grab=null;cv.onpointerdown=e=>{cv.focus();cv.setPointerCapture(e.pointerId);grab=[e.clientX,e.clientY,yaw,pitch]};
cv.onpointermove=e=>{if(!grab)return;yaw=grab[2]-(e.clientX-grab[0])*.006;pitch=Math.max(-1.5,Math.min(1.5,grab[3]+(e.clientY-grab[1])*.006));queue()};
cv.onpointerup=cv.onpointercancel=cv.onlostpointercapture=()=>{grab=null};
function resize(z){zoom=Math.max(.58,Math.min(3.2,z));queue()}
cv.onwheel=e=>{e.preventDefault();resize(zoom*Math.exp(-e.deltaY*.0015))};
cv.onkeydown=e=>{switch(e.key){case 'ArrowLeft':yaw-=.12;break;case 'ArrowRight':yaw+=.12;break;case 'ArrowUp':pitch=Math.min(1.5,pitch+.1);break;case 'ArrowDown':pitch=Math.max(-1.5,pitch-.1);break;case '+':case '=':resize(zoom*1.17);break;case '-':resize(zoom/1.17);break;case 'Home':reset();break;default:return}e.preventDefault();queue()};
$('home').onclick=reset;$('gain').oninput=queue;window.onresize=queue;
tabs('vehicle',['展厅车身','驾驶车身'],k=>{side=k;load()});tabs('mode',['表面位移','法线变化','原版条纹','本版条纹'],k=>{mode=k;queue()});tabs('zone',['全车','引擎盖','左前翼子板','左门板','左后轮拱'],k=>{zone=k;reset()});load();reset();
function radiance(version,env,deg,footprint){
 const c=Math.cos(deg*Math.PI/180),e=1-c,g=Math.sqrt(1.2801+c*c),ratio=t=>((t-g)/(t+g))**2,F=.5*(ratio(c)+ratio(2.2801*c)),metal=.38,dye=[.48,.024,.016];
 const aa=1/Math.sqrt(1+Math.min(version?5.6:4.2,(version?268:185)*footprint));
 const ref=dye.map(d=>{
  const under=((version?.016:.018)+(version?.126:.115)*metal)*d*(1-F)**2*(1-(1-c*c)*(version?.17+.15*.464:.16)*(1-d));
  return env*(F*(version?.37+.63*aa:.53+.50*aa)+under*(version?.92+.08*aa:.91+.09*aa));
 });
 const gain=1/(1+Math.max(0,Math.max(...ref)-.39)*(.096+.13*Math.min(1,footprint*620)));
 const f=.0413+.9587*e**5,T=(1-f)**2;
 const x=Math.max(0,Math.min(1,(footprint-.00009)/(.005-.00009))),weight=1-x*x*(3-2*x);
 return ref.reduce((a,b,k)=>a+[.2126,.7152,.0722][k]*b*(version?gain:(1-.029*weight+.038*e*e)*(1-(1-Math.sqrt(dye[k]))*.064*T)),0)
}
function chart(){
 let a=+$('grazing').value,f=[.00001,.00042,.0038][foot];
 let samples=[0,1].map(k=>Array.from({length:121},(_,i)=>radiance(k,i/20,a,f)));
 let ceiling=Math.max(.1,Math.ceil(Math.max(samples[0][120],samples[1][120])*10)/10);
 $('deg').textContent=a+'°';let svg='';
 for(let i=0;i<=4;i++){let y=230-i*51;svg+='<path stroke="#294654" d="M65 '+y+'h692"/><text x="55" y="'+(y+5)+'" text-anchor="end" fill="#aac4c7">'+(ceiling*i/4).toFixed(3)+'</text>'}
 for(let i=0;i<=6;i++){let x=65+i*692/6;svg+='<text text-anchor="middle" fill="#c2d7da" x="'+x+'" y="255">'+i+'</text>'}
 for(let k=0;k<2;k++){let P=samples[k].map((v,i)=>(65+692*i/120)+','+(230-v*204/ceiling));svg+='<polyline points="'+P.join(' ')+'" stroke="'+(k?'#7ce6ce':'#ffb783')+'" stroke-width="3.1" fill="none"/>'}
 $('chart').innerHTML=svg;$('readout').textContent='输入强度 6　'+samples[0][120].toFixed(3)+' → '+samples[1][120].toFixed(3)
}
tabs('foot',['宽面','弧面','急弯折'],k=>{foot=k;chart()});$('foot').children[1].click();$('grazing').oninput=chart
</script></html>'''
page.write_bytes((layout.replace('DATA191',json.dumps(cases,ensure_ascii=False,separators=(',',':')))+'\n').encode('utf8'))
assert page.stat().st_size<=1500000
print("Embedded points",sum(x['sample'] for x in cases),"bytes",page.stat().st_size)
