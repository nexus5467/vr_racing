"""Refresh the offline 30 Hz pitch/roll arrays embedded in Review.html."""
import csv,json,re
from pathlib import Path
base=Path(__file__).resolve().parents[2]/"VR_Art"/"R14_17_NEW"
rows=[]
for car in range(12):
    pair=[]
    for build in ("Before","After"):
        path=base/f"Reports/Telemetry/{build}_motion{car:02d}.csv"
        with path.open(encoding="utf-8-sig") as f: samples=list(csv.DictReader(f))
        assert len(samples)==347 and all(int(d['frame'])==i for i,d in enumerate(samples))
        pair.append([round((float(d[k])-float(samples[19][k]))*10000) for d in samples for k in ('tilt','lean')])
    rows.append(pair)
page=base/"Review.html"
text=page.read_text(encoding="utf-8-sig")
if 'id="motion"' not in text:
    text=text.replace('</style>',"""
#motion{display:grid;grid-template-columns:1fr 1fr;gap:14px;padding:3px 0 10px}
#motion output{display:flex;align-items:center;justify-content:space-between;gap:5px;font-size:13px;color:#c3d3d0}
#motion b{color:#ffcf50;font-variant-numeric:tabular-nums}
#motion i{display:block;position:relative;height:4px;background:linear-gradient(to right,#425353 49.65%,#c8d3ce 49.65% 50.35%,#425353 50.35%);margin-top:5px}
#motion em{position:absolute;height:4px;background:#f6c43d;top:0}
#listen .reference{font-size:12px;color:#a5bcb8;margin-bottom:6px}
@media(max-width:430px){#motion{gap:10px}#motion output{font-size:12px}}
</style>""")
    text=text.replace('<div class="line"><p>平路实录', '''<div id="motion" aria-label="同步悬挂姿态">
<div><output aria-live="off">俯仰<b id="pitch"></b></output><i><em id="pitchBar"></em></i></div>
<div><output aria-live="off">侧倾<b id="roll"></b></output><i><em id="rollBar"></em></i></div>
</div>
<p class="reference">悬挂姿态 · 30 Hz 采样，以第 19 帧为零点</p>
<div class="line"><p>平路实录''')
    text=text.replace('function startAudio(){','''const motionData=[];
let raf=0,lastSample=-1;
function showRide(){
 const samples=motionData[car][sound];
 const f=Math.min(samples.length/2-1,Math.floor((pending||audio.currentTime)*30+.0001));
 const key=(car*2+sound)*10000+f;
 if(lastSample===key)return;
 lastSample=key;
 for(const [i,name,plus,minus] of [[0,'pitch','抬头','点头'],[1,'roll','左倾','右倾']]){
  const v=samples[2*f+i]/10000;
  $(name).textContent=(Math.abs(v)<.005?'水平':v>0?plus:minus)+' '+Math.abs(v).toFixed(2)+'°';
  const bar=$(name+'Bar'),w=Math.min(50,Math.abs(v)*12.5);
  bar.style.width=w+'%';bar.style.left=((i?v>0:v<0)?50-w:50)+'%';
 }
}
function followRide(){
 cancelAnimationFrame(raf);showRide();
 if(!audio.paused&&!audio.ended&&tab==='sound')raf=requestAnimationFrame(followRide);
}
for(const ev of ['playing','pause','seeked','seeking','ended','timeupdate'])audio.addEventListener(ev,followRide);
function startAudio(){''')
    text=text.replace('audio.src=$(\'wave\').href=file;',"""audio.src=$('wave').href=file;
 showRide();""")
    text=text.replace('  pending=0;\n };','  pending=0;showRide();\n };')
text,count=re.subn(r'const motionData=.*?;',lambda m:'const motionData='+json.dumps(rows,separators=(',',':'))+';',text)
assert count==1
page.write_bytes(text.encode())
