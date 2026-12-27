"""Offline R14.27 review. Run normally to build and verify. --embed-only
builds without Chrome. --preview tests in memory with media substitutes.
A preview never creates synthetic telemetry or placeholder media on disk."""
import argparse,csv,json,math
from pathlib import Path
here=Path(__file__).resolve().parent
p=argparse.ArgumentParser(description=__doc__)
p.add_argument('folder',nargs='?',type=Path,default=here.parent if here.name=='QA' else here.parents[1]/'VR_Art/R14_27_NEW')
p.add_argument('--embed-only',action='store_true')
p.add_argument('--preview','--fixtures',action='store_true')
p.add_argument('--skip-video',action='store_true')
options=p.parse_args()
root=options.folder.resolve()
movie='NEW_R14_27_Tour.mp4'
shots=[
 ('lineup','八车阵容','从发车区辨认不同的车身和涂装。28 号 PG86 和 73 号 S34 分别使用白红和紫银涂装。'),
 ('grid','城市发车位','八车同场，三辆对手在前，四辆在后，玩家从第四位出发。'),
 ('red','红灯倒计时','踩下油门进入三秒倒计时。车辆保持在发车位，可继续给油。'),
 ('green','绿灯放行','绿灯亮起后开始计时，车队共同出发。'),
 ('city','街头竞逐','靠近前车时，成绩牌显示沿赛道计算的距离。'),
 ('climb','盘山公路','驶离城市后，成绩牌提示首段用时。'),
 ('pass','争夺名次','超车与被超都有短促的声音和文字提示。'),
 ('exit','山口','穿过石林，驶向大桥前的短赛段。'),
 ('bridge','跨海大桥','从桥头到桥尾单独计时，可在曲线中回看名次。'),
 ('ocean','海底赛道','两条水下路线共用同一套里程标记。'),
 ('fork','三线分流','终章的三条路线通向同一条冲线直道。'),
 ('air','飞跃','观察车身离开跳台时的姿态和腾空距离。'),
 ('finish','冲线','名次与计时锁定，尚未到达的车手继续显示剩余距离。'),
 ('park','入库','停车后回看全场的名次、七段计时和个人纪录。'),
 ('show','完赛展示','绕车查看本场座驾，成绩牌继续保留。')]
chapters='起步 入弯 石林 山口 大桥 海底 雪山 分岔 飞跃 冲线 入库 展示'.split()
names=['812 GTS','V8 FASTBACK','ELECTRIC GT','HYPERCAR','POCKET ROCKET','RALLY HATCH','TARGA','TRACK DAY','WIDEBODY','PG86','S34','GMS 4×4']
def pack(data):
 return json.dumps(data,ensure_ascii=False,separators=(',',':'),allow_nan=False).replace('<',r'\u003c')

def read():
 with (root/'Reports/Race.csv').open(encoding='utf-8-sig',newline='') as f:
  rows=sorted([{k:float(r[k]) for k in 'level slot elapsed position gap passes passed t0 t1 t2 t3 t4 t5 t6 field'.split()} for r in csv.DictReader(f)],key=lambda r:r['level'])
 assert [r['level'] for r in rows]==[0,1,2]
 for i,r in enumerate(rows):
  assert all(math.isfinite(v) for v in r.values()) and r['slot'] in range(12)
  assert r['field']==8 and r['position'] in range(1,9) and r['gap']>=0
  r['times']=[r.pop('t'+str(k)) for k in range(7)]
  assert min(r['times'])>0 and abs(sum(r['times'])-r['elapsed'])<.08,(i,r)
  points=r['track']=[]
  with (root/f'Reports/Track{i}.csv').open(encoding='utf-8-sig',newline='') as f:
   for line in csv.DictReader(f):
    a=[float(line[k]) for k in 'seconds p rank s0 s1 s2 s3 s4 s5 s6'.split()]
    assert all(math.isfinite(v) for v in a) and a[2] in range(1,9)
    if a[0]>r['elapsed']+.005:break
    if points and a[0]==points[-1][0]:continue
    assert not points or a[0]>points[-1][0]
    points.append(a)
  assert points and abs(points[-1][0]-r['elapsed'])<.5
 return rows

def numeric(table,keys):
 with (root/'Reports'/table).open(encoding='utf-8-sig',newline='') as f:
  result=[{k:float(r[k]) for k in keys.split()} for r in csv.DictReader(f)]
 assert all(math.isfinite(v) for r in result for v in r.values()),table
 return result
groups=[(0,8,1),(1,8,1),(2,8,1),(1,4,1),(1,6,1),(1,8,0),(1,8,2)]
def read_boards():
 data=numeric('Board.csv','level field place id slot time gap contact')
 assert len(data)==50
 boards=[]
 for level,size,contact in groups:
  group=sorted([r for r in data if (r['level'],r['field'],r['contact'])==(level,size,contact)],key=lambda r:r['place'])
  assert [r['place'] for r in group]==list(range(1,size+1)),(size,level)
  assert sorted(r['id'] for r in group)==list(range(-1,size-1)),(size,level)
  for r in group:
   assert r['slot'] in range(12) and r['time']>0 and r['gap']>=0
   if r['id']!=-1:assert r['slot']==[0,1,5,1,5,9,10][int(r['id'])]
   if r['id']==-1 and size==8 and contact==1 and rows:
    assert r['place']==rows[level]['position'] and abs(r['time']-rows[level]['elapsed'])<.02
   assert abs(r['time']-group[0]['time']-r['gap'])<.025,r
  boards.append(group)
 return boards
rows=read() if (root/'Reports/Race.csv').exists() and all((root/f'Reports/Track{i}.csv').exists() for i in range(3)) else []
if not rows and not (options.preview or options.embed_only):raise FileNotFoundError('Reports/Race.csv + Track0.csv to Track2.csv')
boards=read_boards() if (root/'Reports/Board.csv').is_file() else []
hits=[('HitSide','侧面接触','看两车并行时的接触点和车身间距。'),
      ('HitRear','追尾','看前车尾部和后车车头相接的位置。'),
      ('HitSmoke','灯罩','看碰撞侧灯罩留下的裂纹和另一侧灯组的差别。'),
      ('HitMark','侧面压痕','沿车门看划痕、凹陷和反射的变化。')]
metrics='attacks blocks sides rears rubs slides recoveries pushes peak sparks smoke scuffs sounds carhits'.split()
def read_impacts():
 with (root/'Reports/Impacts.csv').open(encoding='utf-8-sig',newline='') as f:
  data=[]
  for row in csv.DictReader(f):
   r={'run':row['run'].strip()}
   for key in ['field','level','contact',*metrics]:
    raw=(row.get(key) or '').strip()
    if raw.lower() in ('','n/a','-','na','none','—','–'):r[key]=None;continue
    n=float(raw)
    assert math.isfinite(n),(r['run'],key)
    r[key]=n
   assert r['run']
   data.append(r)
 assert len(data)>=7
 return data
impacts=read_impacts() if (root/'Reports/Impacts.csv').is_file() else []
if not (boards and impacts) and not (options.preview or options.embed_only):raise FileNotFoundError('Reports/Board.csv + Impacts.csv')
if options.preview:
 boards=boards or [[dict(id=j-1,field=f,level=k,contact=c,place=j+1,slot=[0,0,1,5,1,5,9,10][j],time=620+2*j,gap=2*j)
                      for j in range(f)] for k,f,c in groups]
 impacts=impacts or [dict(run='PreviewRun_'+str(i+1),field=f,level=k,contact=c,**{m:(.2193 if m=='peak' else (i+3)*(j+2)) for j,m in enumerate(metrics)}) for i,(k,f,c) in enumerate(groups+[(2,8,2),(0,8,0)])]
html=r"""<!doctype html>
<html lang="zh-CN"><head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="color-scheme" content="dark"><title>八车竞速 · 尾流与救车 | NEW R14.27</title>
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

@media(max-width:960px){.rail{grid-template-columns:repeat(5,1fr)}.guide{grid-template-columns:1fr}.stats b{font-size:28px}.stats{gap:12px}}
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

.chapters{grid-template-columns:repeat(6,1fr)}.chapters button{padding:13px 8px;justify-content:center;gap:9px;font-size:14px}.chapters code{font-size:13px}
.rail{grid-template-columns:repeat(5,1fr)}
.tabs button.on{background:var(--gold)}
#data{min-width:0}.stats b{font-size:clamp(23px,3vw,41px)}
#summary div:first-child b,#at{color:var(--gold)}#champ{color:var(--blue)}
#chartHead{gap:14px;flex-wrap:wrap}#at{font-size:22px}
#range{width:100%;margin:10px 0;accent-color:var(--gold);cursor:ew-resize}
#deltas{display:flex;justify-content:space-between;flex-wrap:wrap;gap:12px;border-top:1px solid var(--rule);margin-top:18px;padding-top:15px}
#deltas span{font:14px Consolas,"Microsoft YaHei UI",monospace;display:block;color:#c6d6ea}
#deltas b{display:block;font:23px Consolas,"Microsoft YaHei UI",monospace;margin-top:4px}
#deltas span:first-child b{color:var(--gold)}
td button{display:flex;gap:14px;align-items:center;color:inherit;width:100%}
tbody tr.active{background:#1b2e44}tbody tr.active td:first-child{color:var(--gold)}
td:nth-child(2){color:var(--blue)}td:nth-child(4){font-size:13px;color:#b6cce5}
#curve{height:clamp(200px,19vw,275px)}#source{color:var(--blue)}
.raceFooter{margin-top:20px}
@media(max-width:930px){.chapters{grid-template-columns:repeat(4,1fr)}}
@media(max-width:680px){
 .chapters{grid-template-columns:repeat(3,1fr)}.chapters button{font-size:13px;gap:6px;padding:10px 2px}.chapters code{font-size:12px}
 .rail{grid-template-columns:repeat(3,1fr)}.plot{padding:14px 10px}
 .stats{grid-template-columns:repeat(2,minmax(0,1fr))}.stats b{font-size:21px}
 #deltas{display:grid;grid-template-columns:1fr 1fr}#deltas span{font-size:12px}#deltas b{font-size:19px}
 #at{font-size:16px}#where{font-size:14px}
 table{font-size:13px}td,th{padding:10px 5px}td button{gap:4px}td small{margin-right:3px}td:nth-child(4),th:nth-child(4){display:none}
 .intro h1{font-size:clamp(36px,11vw,62px)}
}
@media(max-width:410px){.brand{letter-spacing:0;font-size:12px}nav{gap:10px}.chapters button{display:grid;gap:0}.intro{padding:19px}.tabs button{font-size:13px}.hero{min-height:395px}td,th{font-size:12px}}
.chooser{display:flex;gap:5px;flex-wrap:wrap;padding:4px;border-radius:4px;background:#101e31}
.chooser button{font-size:14px;padding:8px 13px;border-radius:3px;color:#bdcfe6}.chooser .on{background:var(--gold);color:#141616;font-weight:700}
#deltas{display:grid;grid-template-columns:repeat(3,1fr)}#deltas span{border-left:2px solid var(--tint);padding-left:10px}
#curve{height:clamp(235px,25vw,340px)}
#order,.comparisonRow{font-variant-numeric:tabular-nums}
.finisher,.comparisonRow{display:grid;align-items:center;gap:12px;border-bottom:1px solid var(--rule);padding:15px 16px;background:var(--in)}
.finisher{grid-template-columns:58px 1fr 170px 168px;border-left:4px solid var(--paint)}
.finisher:first-child,.comparisonRow:first-child{border-top:1px solid var(--rule)}
.finisher.driver{background:#38291f;color:#ffd39b}
.finisher strong{color:var(--paint);font:700 25px Consolas,monospace}
.finisher b{font-size:17px}.finisher b small{font-size:16px;color:var(--paint);margin-right:16px;display:inline-block;min-width:34px}
.finisher time,.finisher code{text-align:right;font-size:17px}.finisher code{color:var(--blue)}.finisher:first-child code{color:var(--gold)}
.comparisonRow{padding:15px 10px;grid-template-columns:minmax(148px,17%) 1fr 170px 90px;background:transparent}
.comparisonRow:hover{background:#122034}.comparisonRow strong{font-size:15px}.comparisonRow strong small{color:#839bb8;margin-right:12px}
.comparisonRow code{text-align:right;font-size:15px}.comparisonRow code:last-child{font-weight:700;color:var(--gold)}
.railBar{display:grid;gap:5px}.railBar i{height:5px;width:var(--size);background:var(--sample);display:block}
.legend{display:flex;align-items:center;color:#c2cddd;font-size:13px;gap:9px}
.legend i{display:inline-block;width:23px;height:5px;background:#7187a6}.legend i:last-of-type{background:var(--blue);margin-left:8px}
@media(min-width:1060px){#deltas{grid-template-columns:repeat(6,1fr)}#deltas span{font-size:13px}}
@media(max-width:800px){.finisher{grid-template-columns:44px 1fr 115px 106px;padding:14px 10px;gap:7px}.finisher b,.finisher b small,.finisher code,.finisher time{font-size:14px}.finisher b small{margin-right:6px}.finisher strong{font-size:21px}
 .comparisonRow{grid-template-columns:154px 1fr 138px 70px;padding-inline:0;gap:6px}.comparisonRow code{font-size:13px}
 .chooser{width:100%}.chooser button{flex:1;padding-inline:5px}}
@media(max-width:630px){#deltas{grid-template-columns:repeat(2,1fr)}.finisher{grid-template-columns:36px minmax(0,1fr) 92px;grid-template-rows:auto auto;gap:3px;padding:11px 9px}
 .finisher strong,.finisher b{grid-row:1/3}.finisher time,.finisher code{grid-column:3;font-size:13px}.finisher b{font-size:13px}.finisher b small{display:block;font-size:12px}
 #podium{display:grid;grid-template-columns:1fr 1fr}.chooser button{font-size:13px}
 .comparisonRow{grid-template-columns:minmax(0,1fr) auto;gap:6px 12px;padding:12px 0}
 .comparisonRow .railBar{grid-row:2;grid-column:1}.comparisonRow strong{font-size:13px}.comparisonRow strong small{display:none}
 .comparisonRow code{font-size:13px}.comparisonRow code:last-child{grid-column:2;grid-row:2}
 nav{gap:10px}.brand{gap:6px;font-size:12px;letter-spacing:0}.brand i{width:24px;height:15px}}
@media(max-width:390px){.chooser button{font-size:12px;padding:8px 1px}.finisher{padding-inline:7px;grid-template-columns:30px 1fr 84px}
 .finisher b{font-size:12px}nav{font-size:12px;gap:7px}.comparisonRow code{font-size:12px}.comparisonRow strong{font-size:12px}}
#podium,#segments{display:grid;width:100%;grid-template-columns:repeat(7,minmax(0,1fr))}
#podium button,#segments button{padding:10px 0;white-space:nowrap}
#segments{grid-template-columns:repeat(8,minmax(0,1fr));gap:4px;margin:18px 0;background:#091423}
#segments .on{background:#b4eff7;color:#0b1a29}
#deltas{grid-template-columns:repeat(4,minmax(0,1fr));gap:20px 12px;padding-top:20px}
#curve{height:clamp(300px,30vw,404px);margin-top:6px}
#filters{display:flex;gap:20px;flex-wrap:wrap;justify-content:start;font-size:14px;padding:16px 0;border-block:1px solid var(--rule)}
#quantity{margin-left:auto;color:var(--blue)}
select{background:#14273a;border:1px solid #304a61;color:#ecf7ff;padding:8px 28px 8px 12px;margin-left:6px;font:inherit}
select:focus-visible,input:focus-visible{outline:2px solid var(--blue)}
#impactGrid{font-variant-numeric:tabular-nums}
.sample{display:grid;grid-template-columns:minmax(212px,1.7fr) repeat(var(--cols),minmax(0,1fr));align-items:center;gap:12px;padding:14px 16px;border-bottom:1px solid var(--rule);font:16px/1.4 Consolas,"Microsoft YaHei UI",monospace;text-align:right}
.sample.head{background:#162539;color:#bdcde4;font-size:14px}.sample>span:first-child{text-align:left;overflow-wrap:anywhere;color:#ecf6ff}
.sample:not(.head):hover{background:var(--in)}.sample small{display:block;font-size:13px;color:var(--mut);margin-top:6px}
.sample:not(.head) span:not(:first-child){border-bottom:2px solid #162637;padding-bottom:6px;background:linear-gradient(90deg,transparent calc(100% - var(--pct)),var(--blue) 0) bottom/100% 2px no-repeat}
.sample:not(.head) span:last-child{color:var(--gold)}.empty{text-align:center;padding:32px;color:var(--mut)}
@media(max-width:1050px){#podium{grid-template-columns:repeat(4,minmax(0,1fr))}.sample{gap:7px;padding-inline:9px}}
@media(max-width:820px){#deltas{grid-template-columns:repeat(2,minmax(0,1fr))}#segments{grid-template-columns:repeat(4,minmax(0,1fr))}#impactGrid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px}
 .sample{background:#111e2f;grid-template-columns:repeat(3,minmax(0,1fr));gap:13px;padding:14px;text-align:left}.sample.head{display:none}
 .sample span:first-child,.empty{grid-column:1/-1}.sample span:not(:first-child):before{display:block;content:attr(data-title);font:12px/1.75 "Microsoft YaHei UI",sans-serif;color:#b4c7dc}
 .sample{font-size:14px}.sample span:not(:first-child){overflow-wrap:anywhere}}
@media(max-width:630px){#podium{grid-template-columns:repeat(2,minmax(0,1fr))}#impactGrid{grid-template-columns:1fr}
 #deltas span{padding-left:6px;font-size:12px}#filters{gap:8px 12px;font-size:13px}#filters select{margin-left:2px;padding:6px}
 #deltas b{font-size:17px}#quantity{margin-left:0}#metric button{font-size:13px;white-space:nowrap}}
@media(max-width:370px){#deltas span{font-size:11px}.sample{gap:10px;padding:12px}.sample span:not(:first-child):before{font-size:11px}}
#hitCards{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:14px}
#hitCards button{cursor:zoom-in;text-align:left;background:#111d2d;border:1px solid var(--rule);border-radius:3px;overflow:hidden}
#hitCards button:hover{border-color:var(--blue)}#hitCards img{width:100%;display:block;aspect-ratio:16/9;object-fit:cover}
#hitCards b{display:flex;justify-content:space-between;align-items:center;gap:8px;padding:10px 13px;font-weight:600}
#hitCards b:after{content:'↗';color:var(--blue)}
.hitNote{margin:12px 0 23px}body:has(#hitDialog[open]){overflow:hidden}
#hitDialog{padding:0 14px 12px;width:min(96vw,1510px);max-width:98vw;max-height:97dvh;border:1px solid #3c576a;border-radius:4px;background:#0d1928;color:var(--fg);overscroll-behavior:contain}
#hitDialog::backdrop{background:#010711ed}
.tools{gap:7px;padding:9px 0;flex-wrap:wrap}.tools>div{display:flex;gap:6px}
.tools button,.tools a{background:#1c3045;border-radius:4px;font-size:14px;min-width:42px;text-align:center;min-height:36px;line-height:36px;padding:0 9px}
.tools button:hover,.tools a:hover{background:#274562}
#zoomRead{min-width:69px;color:var(--blue);font-family:Consolas,monospace}
#hitWindow{position:relative;overflow:hidden;touch-action:none;height:min(72vh,52vw);background:#050a11;min-height:165px}
#hitView{display:block;width:100%;height:100%;object-fit:contain;cursor:zoom-in;user-select:none;transform-origin:0 0}
@media(max-width:850px){#hitCards{grid-template-columns:repeat(2,1fr);gap:8px}#hitCards b{font-size:14px;padding:7px 10px}#hitWindow{height:54vh}}
@media(max-width:480px){#hitDialog{padding-inline:7px}.tools button,.tools a{min-width:34px;padding:0 6px;font-size:13px}.tools>div{gap:3px}#zoomRead{min-width:48px}.tools strong{font-size:14px}.tools{gap:4px}#hitText{font-size:13px}}
.twins{display:grid;grid-template-columns:1.18fr 1fr;gap:clamp(14px,3vw,44px);align-items:start}
.twins video{display:block;width:100%;border-radius:10px;margin:0 0 13px;background:black;aspect-ratio:16/9}
.twins>*{min-width:0}
#lab h3{font-size:18px;line-height:1.55;margin:0 0 8px}
.tyrePanel{border:1px solid var(--rule);border-radius:14px;background:var(--in);padding:clamp(13px,2vw,25px)}
#lab input{width:100%;accent-color:var(--blue);margin:21px 0 8px}
#braces>div,#stepsLab>div{padding:10px 0 12px}
#braces{margin-bottom:9px}
#lab .barTrack{height:5px;overflow:hidden;border-radius:5px;background:#2c3a50;margin-top:7px}
#lab .barTrack i{display:block;height:100%;border-radius:4px;background:var(--blue)}
#braces code,#stepsLab code{font-size:14px}
#slipTitle{margin:30px 0 10px;gap:10px;flex-wrap:wrap;border-top:1px solid var(--rule);padding-top:25px}
#stepsLab{display:grid;grid-template-columns:repeat(7,1fr);gap:16px;margin-top:6px}
#stepsLab span{display:block;font-size:13px;color:var(--mut)}
#stepsLab code{display:block;font-size:16px;margin:4px 0}
#tickLab{color:var(--blue);font:16px Consolas,monospace}
#lab .row{flex-wrap:wrap}
#lab select{max-width:100%}
#lab .note{line-height:1.8}
@media(max-width:1000px){.twins{grid-template-columns:1fr}#stepsLab{grid-template-columns:repeat(4,1fr)}}
@media(max-width:540px){#stepsLab{grid-template-columns:repeat(2,1fr)}#lab h3{font-size:16px}#braces .row{font-size:13px}#braces code{font-size:12px}}
</style></head>
<body id="top">
<header><a class="brand" href="#top"><i></i>NEW R14.27 <span>全程竞速</span></a>
<nav><a href="#film">影片</a><a href="#lab">救车</a><a href="#impacts">对抗</a><a href="#gallery">实拍</a></nav></header>
<div class="hero"><img src="Frames/lineup.jpg" alt="八车参赛阵容">
<div class="intro"><div class="eyebrow">12 MODELS　 /　07 SECTORS　 /　22.09 KM</div><h1>八车竞速</h1>
<div class="row"><p>跟上前车，拉出尾流。看 81 号车如何在盘山段抢到前位。</p>
<a class="bigLink" href="#film" data-seek="0">▶　观看全片 <small>01:12</small></a></div></div></div>
<main>
<div class="route">
<button data-gallery="2" style="--accent:var(--blue)"><b>01</b><div><strong>三秒倒计时</strong><span>选好车数与对抗强度</span></div><span class="num">↗</span></button>
<button data-gallery="10" style="--accent:var(--gold)"><b>02</b><div><strong>三线竞逐</strong><span>分岔、腾空、并线</span></div><span class="num">↗</span></button>
<button data-gallery="14" style="--accent:#dbe5f1"><b>03</b><div><strong>抵达观景台</strong><span>减速入库，回看成绩</span></div><span class="num">↗</span></button>
</div>
<section id="film"><div class="row sectionHead"><h2><small>01</small>十二段赛道实录</h2><a href="__MOVIE__" class="note">单独打开影片 ↗</a></div>
<div class="screen"><video controls playsinline preload="metadata" poster="Frames/air.jpg" src="__MOVIE__">请用支持 MP4 的浏览器播放。</video>
<div class="chapters">__CHAPTERS__</div></div>
<div class="guide"><b>选好车数，等绿灯</b><p>按 <kbd>F1</kbd> 选难度，<kbd>F11</kbd> 切换四、六、八车，<kbd>F12</kbd> 调整对抗强度。在 VR 中，分别长按左手 <kbd>X</kbd>、右手 <kbd>A</kbd> 和右手 <kbd>B</kbd> 一秒。VR 始终开启玩家车身保护。给油后锁定设置，红灯倒数三秒，绿灯亮起时开始计时。</p></div></section>
<section id="lab"><div class="row sectionHead"><h2><small>02</small>尾流与救车</h2><a class="note" href="Reports/Handling.csv">行驶记录 ↗</a></div>
<div class="twins">
<div><video controls playsinline preload="metadata" id="wakeFilm" poster="Reports/Pass.jpg" src="NEW_R14_27_Wake.mp4"></video>
<h3>81 号对 12 号　/　盘山段</h3><p class="note" id="pull"></p></div>
<div class="tyrePanel">
<div class="row"><h3>追尾后 1 秒</h3><span id="tickLab"></span></div>
<p class="note">拖动时间轴，对比同一追尾下的后轴抓地系数。数值越接近 1，越接近正常抓地状态。</p>
<input id="moment" type="range" min="0" max="20" step="1" value="6" aria-label="撞后时间">
<div id="braces"></div><p class="note">三组都在 0.60 秒恢复循迹。两组反打同时在 0.30 秒结束，介入越早，动作也持续得越久。单次脚本试验不代表每次碰撞结果。</p></div></div>
<div class="row" id="slipTitle"><h3>十二款车　/　七段计时对照</h3><select aria-label="选择对比车型" id="carPick"></select></div>
<div id="timeInfo" class="note"></div><div id="stepsLab"></div>
<div class="footlinks"><a href="Reports/AllCars.csv">十二车原始成绩 ↗</a><a href="Reports/Recovery.csv">追尾输入和车身响应 ↗</a><a href="NEW_R14_27_Wake.mp4">打开超车实录 ↗</a></div></section>
<section id="data"><div class="row sectionHead"><h2><small>03</small>八车全程赛况</h2>
<div class="tabs" role="group" aria-label="选择比赛难度"><button>轻松</button><button>标准</button><button>挑战</button></div></div>
<p class="note" id="source"></p>
<div id="values">
<div class="stats" id="summary"></div>
<div class="plot"><div class="row" id="chartHead"><strong id="where"></strong><code id="at"></code></div>
<div class="chooser" id="segments" role="group" aria-label="放大赛段"><button>全程</button><button>城市</button><button>盘山</button><button>石林</button><button>山口</button><button>大桥</button><button>海底</button><button>终章</button></div>
<canvas id="curve" aria-label="玩家名次随比赛时间变化，第一名在最上方。可拖动下方滑块查看。"></canvas>
<input type="range" id="range" aria-label="逐点查看比赛时间与排名" min="0" max="1" value="0" step="1">
<div id="deltas"></div></div>
<p class="note explain">选择赛段放大曲线，拖动滑块逐点回看。横轴为发车后经过的时间，纵轴为玩家名次。距离按沿路里程计算，正值代表对手在前，负值代表对手在后。下表的赛段名称可跳到该段最后一个采样点。</p>
<table aria-label="七段成绩"><thead><tr><th>赛段</th><th>本段用时</th><th>累计用时</th><th>占总用时</th><th>段末名次</th></tr></thead><tbody></tbody></table>
<p class="note explain">三场均为八车、标准对抗，难度影响对手的节奏。排名图和中途段末名次采用记录中的采样值，最终成绩按过线时刻判定。超车统计会过滤短暂的并排交替。影片为单独录制的比赛，与三次走测独立计时。</p></div>
<div class="footlinks"><a href="Reports/Race.csv">成绩表 CSV ↗</a><a id="trackLink">本场轨迹 CSV ↗</a>__MORE__</div>
</section>
<section id="classification"><div class="row sectionHead"><h2><small>04</small>冲线排行榜</h2>
<div id="podium" class="chooser" role="group" aria-label="选择完赛记录"><button>八车 · 轻松难度</button><button>八车 · 标准难度</button><button>八车 · 挑战难度</button><button>四车 · 标准难度</button><button>六车 · 标准难度</button><button>八车 · 休闲对抗</button><button>八车 · 激烈对抗</button></div></div>
<p id="boardTitle" class="note explain" aria-live="polite"></p>
<div id="order" role="list" aria-label="全场完赛名次"></div>
<p class="note explain">车号区分同车型的对手。时间差以冠军过线为零，橙色行是玩家。车数、难度和对抗强度分别计入纪录。前五场都是标准对抗，后两场在标准难度下切换对抗强度。</p>
<div class="footlinks"><a href="Reports/Board.csv">七场完整名次 CSV ↗</a></div>
</section>
<section id="impacts"><div class="row sectionHead"><h2><small>05</small>赛道上的接触</h2>
<div id="metric" class="chooser" role="group" aria-label="选择指标"><button>攻防与接触</button><button>车辆响应</button><button>视听反馈</button></div></div>
<p class="note explain">两段大桥跟车实录。前 9 秒是追尾和修正，后 9 秒是外侧挤压与恢复。建议使用耳机辨认接触的方位。</p>
<div class="screen" style="max-width:860px;margin:20px auto 24px"><video controls playsinline preload="metadata" aria-label="十八秒大桥碰撞实录" id="hitFilm" poster="Reports/HitSide.jpg" src="NEW_R14_27_Contact.mp4"></video></div>
<div id="hitCards" aria-label="碰撞专项图片"></div>
<p class="note hitNote">点击照片放大查看。可切换原图、调整倍率，或拖动放大的画面。</p>
<dialog id="hitDialog" aria-labelledby="hitTitle">
<div class="row tools"><strong id="hitTitle"></strong><button id="closeHit" autofocus aria-label="关闭放大图">关闭　×</button></div>
<div id="hitWindow"><img src="Reports/HitSide.jpg" id="hitView" draggable="false" alt="侧面接触"></div>
<div class="row tools"><div><button id="hitPrev" aria-label="上一幅专项图">←</button><button id="hitNext" aria-label="下一幅专项图">→</button></div>
<div><button id="minus" aria-label="缩小">−</button><button id="zoomRead" aria-label="恢复默认倍率">100%</button><button id="plus" aria-label="放大">+</button></div>
<a target="_blank" rel="noopener" id="hitRaw">原图 ↗</a></div>
<p class="note" id="hitText"></p>
</dialog>
<div id="filters" class="row"><label>对抗强度 <select id="strength"><option value="all">全部</option><option value="0">休闲</option><option value="1">标准</option><option value="2">激烈</option></select></label><label>参赛车数 <select id="field"><option value="all">全部</option><option value="4">四车</option><option value="6">六车</option><option value="8">八车</option></select></label><code id="quantity"></code></div>
<p id="comparison" class="note explain"></p>
<div id="impactGrid" role="table" aria-label="比赛与专项记录"></div>
<p class="note explain">此处同时包含整场走测与专项测试。路线和观察时长可能不同，各列对应单次运行，没有按距离折算。未提供的数值用横线标示。</p>
<div class="footlinks"><a href="Reports/Impacts.csv">对抗实测 CSV ↗</a></div></section>
<section id="gallery"><div class="row sectionHead"><h2><small>06</small>实拍选帧</h2><div class="pages"><code id="count"></code><button aria-label="上一张" id="prev">←</button><button aria-label="下一张" id="next">→</button></div></div>
<figure><div class="photos"><img id="shot" alt=""><a id="raw" target="_blank" rel="noopener">查看原图 ↗</a></div><figcaption aria-live="polite"><b id="caption"></b><span class="note" id="desc"></span></figcaption></figure>
<div class="rail" aria-label="选择实拍照片"></div></section>

<div class="guide"><b>冲线后，开往停车区</b><p>按 <kbd>B</kbd> 或 VR 右手 <kbd>A</kbd> 启用辅助入库。停稳后按 <kbd>P</kbd> 或 VR 右手 <kbd>A</kbd> 切换展示视角。按 <kbd>Enter</kbd> 或长按 VR 右手 <kbd>B</kbd> 返回展厅。</p></div>
</main>
<footer><span>NEW R14.27　/　团结引擎实机采集</span><a href="#top">回到顶部 ↑</a></footer>
<script>
const photos=__SHOTS__,rows=__ROWS__,boards=__BOARDS__,impacts=__IMPACTS__;
const numbers=[12,34,57,81,96,28,73],paint=['#ffad5b','#88c7ff','#ff9988','#dce6f2','#ffd26a','#66e4c9','#ff785b','#be9bff'],contacts=['休闲','标准','激烈'];
const $=s=>document.querySelector(s),all=s=>[...document.querySelectorAll(s)],pad=i=>String(i).padStart(2,'0');
function mark(btn,v){btn.classList.toggle('on',v);btn.setAttribute('aria-pressed',String(v))}
const film=$('video');
const shortFilm=document.getElementById('hitFilm');shortFilm.addEventListener('play',()=>film.pause());film.addEventListener('play',()=>shortFilm.pause());
function chapter(){all('.chapters button').forEach(b=>mark(b, +b.dataset.seek===Math.min(11,Math.floor(film.currentTime/6))*6))}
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
 b.onclick=()=>{show(j);if(innerWidth<681||$('#shot').getBoundingClientRect().top<0)$('#gallery').scrollIntoView()};$('.rail').append(b)
});
$('#prev').onclick=()=>show(which-1);$('#next').onclick=()=>show(which+1);
all('[data-gallery]').forEach(b=>b.onclick=()=>{show(+b.dataset.gallery);$('#gallery').scrollIntoView()});
$('#gallery').onkeydown=e=>{if(e.key==='ArrowRight'||e.key==='ArrowLeft'){e.preventDefault();show(which+(e.key==='ArrowRight'?1:-1))}};
let start=0;$('#shot').ontouchstart=e=>start=e.changedTouches[0].clientX;
$('#shot').ontouchend=e=>{let d=e.changedTouches[0].clientX-start;if(Math.abs(d)>55)show(which-Math.sign(d))};show(0);
const models=__MODELS__,sectors=['城市','盘山','石林','山口','大桥','海底','终章'],levels=['轻松','标准','挑战'];
const range=$('#range'),curve=$('#curve'),L=32,R=23;
let race,ends,idx=0,stage=0,zoom=-1;
function clock(t,detail=true){
 let h=Math.round(t*100);return pad(Math.floor(h/6000))+':'+pad(Math.floor(h/100)%60)+(detail?'.'+pad(h%100):'');
}
function indexAt(seconds){
 let lo=0,hi=race.track.length-1;
 while(lo<hi){const m=(lo+hi+1)>>1;if(race.track[m][0]<=seconds)lo=m;else hi=m-1}
 return lo;
}
function expand(k,target){
 zoom=k;
 const a=k<0?0:k===0?0:indexAt(ends[k])+1,b=k<0||k===6?race.track.length-1:indexAt(ends[k+1]);
 range.min=a;range.max=b;
 all('#segments button').forEach((node,j)=>mark(node,j===k+1));
 seek(target??(idx>=a&&idx<=b?idx:a));
}
function draw(){
 if(!race)return;
 const w=curve.clientWidth,h=curve.clientHeight,dpr=Math.min(devicePixelRatio||1,2);
 curve.width=Math.round(w*dpr);curve.height=Math.round(h*dpr);
 const a=+range.min,b=+range.max,lo=race.track[a][0],hi=race.track[b][0],span=hi-lo||1;
 const g=curve.getContext('2d'),X=t=>L+(w-L-R)*(t-lo)/span,Y=p=>31+(p-1)*(h-71)/7;
 g.scale(dpr,dpr);g.font='13px Consolas, monospace';g.textAlign='left';
 if(zoom<0){g.fillStyle='#203750';g.fillRect(X(ends[stage]),5,X(ends[stage+1])-X(ends[stage]),h-28)}
 else{g.fillStyle='#142941';g.fillRect(L,5,w-L-R,h-28)}
 function rule(x,y,u,v,color){g.beginPath();g.moveTo(x,y);g.lineTo(u,v);g.strokeStyle=color;g.stroke()}
 g.fillStyle='#c2d5ea';
 for(let p=1;p<=8;p++){rule(L,Y(p),w-R,Y(p),'#364d63');g.fillText('P'+p,2,Y(p)+4)}
 g.textAlign='center';g.font='12px Consolas, monospace';
 for(let i=0;i<7;i++){
  if(zoom>=0&&zoom!==i)continue;
  const x=zoom>=0?L:X(ends[i]),end=zoom>=0?w-R:X(ends[i+1]);
  rule(x,6,x,h-23,'#29415b');
  if(end-x>36){g.fillStyle=i===stage?'#fff':'#9db3ca';g.fillText(sectors[i],(x+end)/2,14)}
 }
 const div=w<470?3:w<720?5:8;
 for(let i=0;i<=div;i++){g.fillStyle='#b6cce5';g.fillText(clock(lo+span*i/div,false),X(lo+span*i/div),h-4)}
 g.lineWidth=2.3;g.strokeStyle='#5ce3ed';g.beginPath();
 const data=race.track;let rank=data[a][2];g.moveTo(L,Y(rank));
 for(let i=a+1;i<=b;i++){
  const [t,,p]=data[i];if(p===rank)continue;
  g.lineTo(X(t),Y(rank));rank=p;g.lineTo(X(t),Y(p));
 }
 g.lineTo(X(hi),Y(rank));g.stroke();
 const [t,,p]=data[idx];g.lineWidth=1.5;rule(X(t),5,X(t),h-22,'#ffad5b');
 g.fillStyle='#ffad5b';g.beginPath();g.arc(X(t),Y(p),5.6,0,Math.PI*2);g.fill();
}
function seek(i){
 idx=Math.max(+range.min,Math.min(+range.max,i));range.value=String(idx);
 const [t,p,rank,...opponents]=race.track[idx];
 stage=0;while(stage<6&&t>ends[stage+1])stage++;
 $('#where').textContent=sectors[stage]+'　/　P'+rank+'　·　'+(p*.001).toFixed(2)+' km';
 $('#at').textContent=clock(t);
 range.setAttribute('aria-valuetext',sectors[stage]+' '+clock(t)+' 第 '+rank+' 名');
 $('#deltas').innerHTML=['玩家','#12 812 GTS','#34 V8 FASTBACK','#57 RALLY HATCH','#81 V8 FASTBACK','#96 RALLY HATCH','#28 PG86','#73 S34'].map((s,j)=>{
  const d=opponents[j-1]-p;
  return '<span style="--tint:'+paint[j]+'">'+s+'<b>'+(j?((d>0?'+':'')+d.toFixed(1)+' m'):'P'+rank+' / 8')+'</b></span>';
 }).join('');
 all('tbody tr').forEach((tr,k)=>{tr.classList.toggle('active',k===stage);tr.querySelector('button').setAttribute('aria-pressed',String(k===stage))});
 draw();
}
function display(i){
 const percent=race?race.track[idx][0]/race.elapsed:0;
 race=rows[i];ends=[0];race.times.forEach(t=>ends.push(ends.at(-1)+t));ends[7]=race.elapsed;
 all('.tabs button').forEach((b,k)=>mark(b,i===k));
 $('#source').textContent=models[race.slot]+'　/　'+levels[i]+'难度　·　'+(race.position===1?'获得冠军':'落后冠军 '+race.gap.toFixed(3)+' 秒');
 $('#trackLink').href='Reports/Track'+i+'.csv';
 $('#summary').innerHTML=[['完赛名次','P'+race.position+' / 8'],['总用时',clock(race.elapsed)],['超越 / 被超越',race.passes+' / '+race.passed+' 次']].map(a=>'<div><span>'+a[0]+'</span><b>'+a[1]+'</b></div>').join('');
 const body=$('tbody');body.replaceChildren();
 sectors.forEach((label,k)=>{
  const tr=body.insertRow(),b=document.createElement('button'),end=ends[k+1];
  b.innerHTML='<small>'+pad(k+1)+'</small>'+label;
  b.onclick=()=>{expand(k,indexAt(end));$('.plot').scrollIntoView({block:'nearest'})};
  tr.insertCell().append(b);
  const pct=race.times[k]*100/race.elapsed,rank=k===6?race.position:race.track[indexAt(end)][2];
  [clock(race.times[k]),clock(end),pct.toFixed(1)+'%','P'+rank].forEach((v,z)=>{
   const cell=tr.insertCell();cell.textContent=v;
   if(z===2){cell.className='bar';cell.style.setProperty('--bar',pct+'%')}
  });
 });
 expand(zoom,indexAt(percent*race.elapsed));if(boards.length)podium(i);
}
if(rows.length){
 all('.tabs button').forEach((b,i)=>b.onclick=()=>display(i));
 function drag(e){
  const box=curve.getBoundingClientRect();
  const lo=race.track[+range.min][0],hi=race.track[+range.max][0];
  seek(indexAt(lo+(e.clientX-box.left-L)/(box.width-L-R)*(hi-lo)));
 }
 curve.onpointerdown=e=>{curve.setPointerCapture(e.pointerId);drag(e)};
 curve.onpointermove=e=>{if(e.buttons===1)drag(e)};
 all('#segments button').forEach((node,j)=>node.onclick=()=>expand(j-1));
 range.oninput=()=>seek(+range.value);
 window.addEventListener('resize',draw);all('.tabs button').forEach((b,k)=>{b.textContent=levels[k]+' · P'+rows[k].position});
 display(1);
}else{
 $('#values').hidden=$('.tabs').hidden=true;
 $('#source').textContent='等待三档全程记录。';
}
function finishTime(seconds){
 const ms=Math.round(seconds*1000);
 return pad(Math.floor(ms/60000))+':'+pad(Math.floor(ms/1000)%60)+'.'+String(ms%1000).padStart(3,'0');
}
function podium(k){
 const group=boards[k],user=group.find(q=>q.id<0);
 all('#podium button').forEach((b,i)=>mark(b,i===k));
 $('#boardTitle').textContent=levels[user.level]+'难度  /  '+contacts[user.contact]+'对抗  /  '+group.length+' 辆车　·　玩家第 '+user.place+' 名，'+(user.place===1?'率先冲线':'距冠军 '+user.gap.toFixed(3)+' 秒');
 $('#order').innerHTML=group.map(q=>{
  const me=q.id===-1,no=me?'玩家':'#'+numbers[q.id];
  return '<div role="listitem" class="finisher'+(me?' driver':'')+'" style="--paint:'+paint[q.id+1]+'"><strong>P'+q.place+'</strong><b><small>'+no+'</small>'+models[q.slot]+'</b><time>'+finishTime(q.time)+'</time><code>'+(q.place===1?'冠军':'+'+q.gap.toFixed(3)+' s')+'</code></div>';
 }).join('');
}
const hits=__HITS__,viewer=$('#hitDialog'),pic=$('#hitView'),port=$('#hitWindow');
let activeHit=0,factor=1,x=0,y=0,pan=null;
function paintHit(){
 x=Math.min(0,Math.max((1-factor)*port.clientWidth,x));
 y=Math.min(0,Math.max((1-factor)*port.clientHeight,y));
 if(pic.naturalWidth&&pic.naturalHeight){
  const w=port.clientWidth,h=port.clientHeight,k=Math.min(w/pic.naturalWidth,h/pic.naturalHeight);
  const mx=Math.max(0,(factor*pic.naturalWidth*k-w)/2),my=Math.max(0,(factor*pic.naturalHeight*k-h)/2);
  x=w*(1-factor)/2+Math.max(-mx,Math.min(mx,x-w*(1-factor)/2));
  y=h*(1-factor)/2+Math.max(-my,Math.min(my,y-h*(1-factor)/2));
 }
 pic.style.transform='translate('+x+'px,'+y+'px) scale('+factor+')';
 pic.style.cursor=factor>1?'grab':'zoom-in';
 $('#zoomRead').textContent=Math.round(factor*100)+'%';
 $('#minus').disabled=factor<=1;$('#plus').disabled=factor>=4;
}
function zoomHit(value,u=port.clientWidth/2,v=port.clientHeight/2){
 const n=Math.min(4,Math.max(1,value));x=u-(u-x)*n/factor;y=v-(v-y)*n/factor;factor=n;paintHit();
}
function openHit(i){
 activeHit=(i+hits.length)%hits.length;
 const [key,name,note]=hits[activeHit];pic.src=$('#hitRaw').href='Reports/'+key+'.jpg';pic.alt=name;
 $('#hitTitle').textContent=pad(activeHit+1)+' / 04　'+name;$('#hitText').textContent=note;
 if(!viewer.open)viewer.showModal();
 pan=null;zoomHit(1);
}
hits.forEach(([key,name],i)=>{
 const b=document.createElement('button');b.innerHTML='<img src="Reports/'+key+'.jpg" alt=""><b>'+name+'</b>';
 b.onclick=()=>openHit(i);$('#hitCards').append(b)
});
$('#closeHit').onclick=()=>viewer.close();
$('#hitPrev').onclick=()=>openHit(activeHit-1);$('#hitNext').onclick=()=>openHit(activeHit+1);
$('#minus').onclick=()=>zoomHit(factor/1.5);$('#plus').onclick=()=>zoomHit(factor*1.5);$('#zoomRead').onclick=()=>zoomHit(1);
viewer.onkeydown=e=>{
 if(e.key==='ArrowLeft'||e.key==='ArrowRight'){e.preventDefault();openHit(activeHit+(e.key==='ArrowLeft'?-1:1))}
 if(e.key==='+'||e.key==='=')zoomHit(factor*1.5);
 if(e.key==='-')zoomHit(factor/1.5);
 if(e.key==='0')zoomHit(1);
};
pic.onload=paintHit;
port.onwheel=e=>{e.preventDefault();const r=port.getBoundingClientRect();zoomHit(factor*(e.deltaY>0?1/1.25:1.25),e.clientX-r.left,e.clientY-r.top)};
port.onpointerdown=e=>{if(pan)return;port.setPointerCapture(e.pointerId);pan={id:e.pointerId,u:e.clientX,v:e.clientY,x,y}};
port.onpointermove=e=>{if(!pan||pan.id!==e.pointerId)return;x=pan.x+e.clientX-pan.u;y=pan.y+e.clientY-pan.v;paintHit()};
port.onpointerup=e=>{
 if(!pan||pan.id!==e.pointerId)return;
 const r=port.getBoundingClientRect();
 if(Math.abs(e.clientX-pan.u)+Math.abs(e.clientY-pan.v)<6)zoomHit(factor===1?2:1,e.clientX-r.left,e.clientY-r.top);
 pan=null
};
port.onpointercancel=()=>pan=null;
window.addEventListener('resize',()=>{if(viewer.open)paintHit()});
let mode=0;
const columns=[
 [['attacks','进攻'],['blocks','封线'],['rubs','侧擦'],['sides','侧撞'],['rears','追尾'],['carhits','对手互碰']],
 [['slides','滑移'],['recoveries','恢复'],['pushes','推力反馈'],['peak','峰值 m/s']],
 [['sparks','火花粒子'],['smoke','烟雾粒子'],['scuffs','划痕条数'],['sounds','声音触发']]
];
if(!impacts.some(row=>row.carhits!=null))columns[0].pop();
function metric(k){
 mode=k;all('#metric button').forEach((b,i)=>mark(b,i===k));
 $('#comparison').textContent=['侧擦、侧撞和追尾按玩家车辆统计，对手之间的接触单独计数。短线长度表示该项在所有运行记录中的相对大小。','峰值是单次反馈带来的最大速度变化，单位为 m/s。其余列为次数。','火花和烟雾按粒子个数计，划痕按新增条数计，声音按触发次数计。'][k];
 const col=columns[k],table=$('#impactGrid'),field=$('#field').value,contact=$('#strength').value;
 const selection=impacts.filter(q=>(field==='all'||q.field===+field)&&(contact==='all'||q.contact===+contact));
 $('#quantity').textContent=selection.length+' / '+impacts.length+' 组记录';
 table.replaceChildren();table.style.setProperty('--cols',col.length);
 const max=col.map(([key])=>Math.max(.0001,...impacts.map(q=>q[key]??0)));
 const row=(className,label,summary,data)=>{
  const d=document.createElement('div');d.className='sample '+className;d.setAttribute('role','row');
  const cell=text=>{let el=document.createElement('span');el.setAttribute('role',data?'cell':'columnheader');el.textContent=text;d.append(el);return el};
  const first=cell(label);
  if(summary){let v=document.createElement('small');v.textContent=summary;first.append(v)}
  col.forEach(([key,name],j)=>{
   const n=data?data[key]:null,t=cell(!data?name:n===null?'—':key==='peak'?n.toFixed(3):String(n));
   t.dataset.title=name;t.style.setProperty('--pct',((n??0)/max[j])*100+'%')
  });
  table.append(d);
 };
 row('head','运行 / 赛制','',null);
 for(const q of selection)row('reading',q.run,[q.field?q.field+' 车':'专项',levels[q.level]?levels[q.level]+'难度':'',contacts[q.contact]?contacts[q.contact]+'对抗':''].filter(Boolean).join(' · '),q);
 if(!selection.length){const empty=document.createElement('p');empty.className='empty';empty.textContent='此组合暂无记录，请更换筛选条件。';table.append(empty)}
}
if(boards.length){
 all('#podium button').forEach((b,i)=>b.onclick=()=>{if(i>=3||!rows.length)podium(i);else display(i)});
 podium(1);
}else $('#classification').hidden=true;
if(impacts.length){
 all('#metric button').forEach((b,i)=>b.onclick=()=>metric(i));
 $('#strength').onchange=$('#field').onchange=()=>metric(mode);metric(0);
}else $('#impacts').hidden=true;
const lab=__LAB__, wakePlayer=$('#wakeFilm');
for(const v of [film,shortFilm,wakePlayer])v.addEventListener('play',()=>{for(const u of [film,shortFilm,wakePlayer])if(v!==u)u.pause()});
if(lab.cars.length){
 const primary=lab.runs.find(x=>x.id==='WakePark'),picker=$('#carPick'),momentControl=$('#moment');
 $('#pull').textContent='看橙色 V8 从 812 后方加速，再找机会向侧面拉开。标准场全程共进入尾流 '+primary.drafts+' 次、拉出 '+primary.pulls+' 次，完成 '+primary.passes+' 次尾流超车。只有真实并排并领先两车半车长之和再加 0.4 米，才计为完成。';
 const buildBar=(n,c)=>'<div class="barTrack"><i style="background:'+c+';width:'+Math.min(100,Math.max(0,n))+'%"></i></div>';
 function sample(){
  const tick=Number(momentControl.value);
  $('#tickLab').textContent='+'+(tick*.05).toFixed(2)+' s';
  $('#braces').innerHTML=['Neutral','Counter','EarlyCounter'].map((name,k)=>{
    const row=lab.recovery.find(r=>r.mode===name && +r.relative===tick);
    const r=lab.runs.find(x=>x.id==='Wild'+name+'RearPark'),color=['#a7b7d4','#ffab57','#60e4fc'][k];
    return '<div><div class="row"><strong>'+['回中','100 ms 反打','50 ms 反打'][k]+'</strong><code style="color:'+color+'">'+(+row.rear).toFixed(3)+'　回稳 '+(+r.settled).toFixed(3)+' s</code></div>'+buildBar(row.rear*100,color)+'</div>'
  }).join('')
 }
 momentControl.oninput=sample;sample();
 for(const c of lab.cars)picker.add(new Option(c.name,c.slot));
 function splitView(){
    const v=lab.cars[+picker.value], delta=Number(v.delta),speed=delta<0?'快了 ':delta>0?'慢了 ':'用时相同';
    $('#timeInfo').textContent='同一套限速循迹脚本　R14.26　'+finishTime(+v.old)+'　/　R14.27　'+finishTime(+v.new)+'　'+speed+(delta?Math.abs(delta).toFixed(3)+' 秒':'')+'。分段差值为新版减旧版。';
    const diffs=sectors.map((s,i)=>v['new'+i]-v['old'+i]),maxDelta=Math.max(.05,...diffs.map(Math.abs));
    $('#stepsLab').innerHTML=diffs.map((d,i)=>{
       const color=d<0?'#60e4fc':'#ffab57';
       return '<div><span>'+sectors[i]+'</span><code>'+(+v['new'+i]).toFixed(2)+' s</code><span style="color:'+color+'">'+(d>0?'+':'')+d.toFixed(3)+' s</span>'+buildBar(100*Math.abs(d)/maxDelta,color)+'</div>'
    }).join('')
 }
 picker.onchange=splitView;picker.value='9';splitView();
}else $('#lab').hidden=true;
</script></body></html>"""
def page_text(items):
 def to_rows(key):
  f=root/'Reports'/(key+'.csv')
  return list(csv.DictReader(f.read_text('utf-8-sig').splitlines())) if f.exists() else []
 result=html.replace('__LAB__',pack(dict(cars=to_rows("AllCars"),runs=to_rows("Handling"),recovery=to_rows("Recovery"))))
 ch=''.join(f'<button data-seek="{i*6}"><code>{i//10:02d}:{i*6%60:02d}</code>{name}</button>' for i,name in enumerate(chapters))
 links=''.join(f'<a href="{path}">{title} ↗</a>' for path,title in [('Reports/Performance.md','性能报告'),('FrameViewer.html','F9 帧时间分析'),('Source/Race/README.md','计时与判定')] if (root/path).exists())
 for k,v in [('__MORE__',links),('__HITS__',pack(hits)),('__BOARDS__',pack(boards)),('__IMPACTS__',pack(impacts)),('__MODELS__',pack(names)),('__CHAPTERS__',ch),('__MOVIE__',movie),('__ROWS__',pack(items)),('__SHOTS__',pack(shots))]:
  result=result.replace(k,v)
 return result
page=root/'Review.html'
if not options.preview:page.write_bytes(page_text(rows).encode('utf8'))
print('Review.html',len(rows),'races',len(shots),'stills',flush=True)
if options.embed_only:raise SystemExit
from playwright.sync_api import sync_playwright
if not options.preview:
 for f in ([f'Frames/{s[0]}.jpg' for s in shots]+[f'Reports/{s[0]}.jpg' for s in hits]+([] if options.skip_video else [movie])):assert (root/f).is_file(),f
check=rows or [dict(level=i,slot=0,field=8,elapsed=630,position=1+i,gap=i*2.09,passes=5,passed=4,times=[90]*7,
 track=[[k,k*35,1+((k//21+i)%8),k*35+1,k*35-3,k*35+2,k*35+15,k*35-28,k*35+70,k*35+110] for k in range(631)]) for i in range(3)]
assert not any(s in page_text(check) for s in ['file:/','localhost','Administrator','http://','https://'])
fixture=here.parents[1]/'VR_Art/R14_25_NEW'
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
    preview=preview.replace(movie,(fixture/'NEW_R14_25_Tour.mp4').as_uri())
   return route.fulfill(body=preview,content_type='text/html;charset=utf-8')
  if options.preview and url.endswith('.jpg'):
   item=url.split('/')[-1]
   path=root/('Reports' if item.startswith('Hit') else 'Frames')/item
   if not path.is_file():path=fixture/'Frames'/(item if (fixture/'Frames'/item).exists() else 'grid.jpg')
   return route.fulfill(path=path,content_type='image/jpeg')
  route.continue_()
 tab.route('**/*',guard)
 tab.goto(page.as_uri())
 tab.add_style_tag(content='html{scroll-behavior:auto!important}*{transition:none!important}')
 loc=tab.locator
 assert tab.evaluate('rows')==check
 if not options.preview:
  assert loc('#carPick option').count()==12
  for c in range(12):
   loc('#carPick').select_option(str(c))
   assert loc('#stepsLab>div').count()==7 and 'NaN' not in loc('#stepsLab').inner_text()
  for j in range(21):
   loc('#moment').fill(str(j))
   assert loc('#braces strong').count()==3 and 'NaN' not in loc('#braces').inner_text()
  assert abs(loc('#wakeFilm').evaluate("e=>e.duration")-20)<.2
 for j,(key,name,note) in enumerate(hits):
  loc('#hitCards button').nth(j).click()
  assert loc('#hitDialog').is_visible() and loc('#hitTitle').inner_text().endswith(name)
  loc('#hitView').evaluate('e=>e.decode()')
  assert loc('#hitRaw').get_attribute('href')==f'Reports/{key}.jpg'
  loc('#plus').click();assert loc('#zoomRead').inner_text()=='150%'
  loc('#zoomRead').click();assert loc('#zoomRead').inner_text()=='100%'
  loc('#hitNext').click();assert loc('#hitView').get_attribute('src')==f'Reports/{hits[(j+1)%4][0]}.jpg'
  tab.keyboard.press('ArrowLeft');assert loc('#hitTitle').inner_text().endswith(name)
  tab.keyboard.press('Escape');assert not loc('#hitDialog').is_visible()
 for i,(key,name,desc) in enumerate(shots):
  loc('.rail button').nth(i).click()
  assert loc('#caption').inner_text()==name
  assert loc('#raw').get_attribute('href')=='Frames/'+key+'.jpg'
  loc('#shot').evaluate('e=>e.decode()')
 assert tab.evaluate('Array.from(document.images).every(x=>x.complete&&x.naturalWidth>0)')
 loc('#next').click()
 assert loc('#shot').get_attribute('src')=='Frames/lineup.jpg'
 loc('#next').press('ArrowLeft')
 assert loc('#shot').get_attribute('src')=='Frames/show.jpg'
 for i,r in enumerate(check):
  loc('.tabs button').nth(i).click()
  assert loc('tbody tr').count()==7
  assert loc('#trackLink').get_attribute('href')==f'Reports/Track{i}.csv'
  assert loc('#summary b').first.inner_text()==f"P{int(r['position'])} / 8"
  for j in range(7):
   loc('tbody button').nth(j).click()
   assert tab.evaluate('stage')==j,(i,j,tab.evaluate('stage'))
   assert loc('tbody tr').nth(j).locator('td').nth(1).inner_text()==tab.evaluate('i=>clock(race.times[i])',j)
   assert tab.evaluate('zoom')==j
   loc('#range').press('Home')
   assert tab.evaluate('stage')==j
  loc('#segments button').first.click()
  assert tab.evaluate('zoom')==-1
  loc('#range').press('Home')
  assert tab.evaluate('idx')==0
  loc('#range').press('End')
  assert tab.evaluate('idx')==len(r['track'])-1
  assert loc('#deltas b').first.inner_text()==f"P{int(r['track'][-1][2])} / 8"
  assert loc('#deltas b').count()==8
 assert tab.evaluate('boards')==boards and tab.evaluate('impacts')==impacts
 for i,group in enumerate(boards):
  loc('#podium button').nth(i).click()
  assert loc('#order .finisher').count()==len(group)
  for j,q in enumerate(group):
   node=loc('#order .finisher').nth(j)
   assert node.locator('strong').inner_text()=='P'+str(j+1)
   assert names[int(q['slot'])] in node.locator('b').inner_text()
   assert node.locator('time').inner_text()==tab.evaluate('t=>finishTime(t)',q['time'])
   assert ('driver' in node.get_attribute('class'))==(q['id']==-1)
   if j>0:assert abs(float(node.locator('code').inner_text().split()[0])-q['gap'])<.00051
 for k in range(3):
  loc('#metric button').nth(k).click()
  assert loc('.sample.reading').count()==len(impacts)
  expected=tab.evaluate('i=>columns[i].map(v=>v[0])',k)
  textrows=tab.evaluate("Array.from(document.querySelectorAll('.sample.reading'),el=>Array.from(el.children,v=>v.textContent))")
  for sample,r in zip(textrows,impacts):
   assert sample[0].startswith(r['run'])
   for key,value in zip(expected,sample[1:]):
    assert (value=='—' if r[key] is None else abs(float(value)-r[key])<.00051)
 for c in ['0','1','2','all']:
  loc('#strength').select_option(c)
  for f in ['4','6','8','all']:
   loc('#field').select_option(f)
   assert loc('.sample.reading').count()==sum(1 for q in impacts if (c=='all' or q['contact']==int(c)) and (f=='all' or q['field']==int(f)))
 loc('#metric button').first.click()
 loc('#podium button').nth(1).click()
 for w in (1536,1280,1140,1060,1051,1050,1440,1220,1024,961,960,820,700,681,680,540,430,390,360,320):
  tab.set_viewport_size({'width':w,'height':900})
  assert tab.evaluate('document.documentElement.scrollWidth<=innerWidth'),w
  overflow=tab.evaluate("""()=>[...document.querySelectorAll('button,h1,td,th,select,.finisher b,.finisher time,.sample span')].filter(v=>v.clientWidth>0&&v.scrollWidth>v.clientWidth+1).map(v=>v.innerText)""")
  assert not overflow,(w,overflow)
  if w in (320,390,820,1440):
   loc('#hitCards button').first.click()
   assert tab.evaluate('viewer.scrollWidth<=viewer.clientWidth+1')
   loc('#hitWindow').click();assert tab.evaluate('factor')==2
   loc('#closeHit').click()
  loc('#curve').scroll_into_view_if_needed()
  loc('#curve').click(position={'x':29,'y':65})
  assert tab.evaluate('idx')==0
 assert loc('.chapters button').count()==12
 if not options.skip_video and (root/movie).is_file():
  tab.wait_for_function('document.querySelector("video").readyState>=1')
  if not options.preview:
   tab.wait_for_function("document.getElementById('hitFilm').readyState>=1")
   assert abs(loc('#hitFilm').evaluate('v=>v.duration')-18)<.25
  duration=loc('#film video').evaluate('v=>v.duration')
  assert abs(duration-72)<.5,duration
  loc('#film video').evaluate('v=>v.muted=true')
  for t in range(0,72,6):
   loc('.chapters button').nth(t//6).click()
   tab.wait_for_function('t=>{const v=document.querySelector("video");return v.readyState>=2&&!v.paused&&!v.seeking&&v.currentTime>=t&&v.currentTime<t+2}',arg=t)
   loc('#film video').evaluate('v=>v.pause()')
 assert not errors,errors
 print('PASS', 'PREVIEW' if options.preview else 'RELEASE','15 stills + 4 zoomable details / 3 eight-car charts / 7 boards / 3 impact panels / 16 filters / 20 widths /', 'movie skipped' if options.skip_video or not (root/movie).is_file() else '12 chapter seeks',flush=True)
 browser.close()
