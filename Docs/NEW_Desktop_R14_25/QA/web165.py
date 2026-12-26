"""Offline R14.25 review. Run normally to build and verify. --embed-only
builds without Chrome. --preview tests in memory with media substitutes.
A preview never creates synthetic telemetry or placeholder media on disk."""
import argparse,csv,json,math
from pathlib import Path
here=Path(__file__).resolve().parent
p=argparse.ArgumentParser(description=__doc__)
p.add_argument('folder',nargs='?',type=Path,default=here.parent if here.name=='QA' else here.parents[1]/'VR_Art/R14_25_NEW')
p.add_argument('--embed-only',action='store_true')
p.add_argument('--preview','--fixtures',action='store_true')
p.add_argument('--skip-video',action='store_true')
options=p.parse_args()
root=options.folder.resolve()
movie='NEW_R14_25_Tour.mp4'
shots=[
 ('hall','展厅选车','十二款车可选。直线加速表列出每款车的起步和加速表现。'),
 ('grid','城市发车位','六车同场，两辆对手在前，三辆在后，玩家从第三位出发。'),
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
chapters='发车灯 盘山 石林 山口 大桥 海底 雪山 分岔 飞跃 冲线 入库 展示'.split()
names=['812 GTS','V8 FASTBACK','ELECTRIC GT','HYPERCAR','POCKET ROCKET','RALLY HATCH','TARGA','TRACK DAY','WIDEBODY','PG86','S34','GMS 4×4']
def pack(data):
 return json.dumps(data,ensure_ascii=False,separators=(',',':'),allow_nan=False).replace('<',r'\u003c')

def read():
 with (root/'Reports/Race.csv').open(encoding='utf-8-sig',newline='') as f:
  rows=sorted([{k:float(r[k]) for k in 'level slot elapsed position gap passes passed t0 t1 t2 t3 t4 t5 t6 field'.split()} for r in csv.DictReader(f)],key=lambda r:r['level'])
 assert [r['level'] for r in rows]==[0,1,2]
 for i,r in enumerate(rows):
  assert all(math.isfinite(v) for v in r.values()) and r['slot'] in range(12)
  assert r['field']==6 and r['position'] in range(1,7) and r['gap']>=0
  r['times']=[r.pop('t'+str(k)) for k in range(7)]
  assert min(r['times'])>0 and abs(sum(r['times'])-r['elapsed'])<.08,(i,r)
  points=r['track']=[]
  with (root/f'Reports/Track{i}.csv').open(encoding='utf-8-sig',newline='') as f:
   for line in csv.DictReader(f):
    a=[float(line[k]) for k in 'seconds p rank s0 s1 s2 s3 s4'.split()]
    assert all(math.isfinite(v) for v in a) and a[2] in range(1,7)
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
def read_boards():
 data=numeric('Board.csv','level field place id slot time gap')
 assert len(data)==22
 boards=[]
 for level,size in [(0,6),(1,6),(2,6),(1,4)]:
  group=sorted([r for r in data if (r['level'],r['field'])==(level,size)],key=lambda r:r['place'])
  assert [r['place'] for r in group]==list(range(1,size+1)),(size,level)
  assert sorted(r['id'] for r in group)==list(range(-1,size-1)),(size,level)
  for r in group:
   assert r['slot'] in range(12) and r['time']>0 and r['gap']>=0
   if r['id']!=-1:assert r['slot']==[0,1,5,1,5][int(r['id'])]
   if r['id']==-1 and size==6 and rows:
    assert r['place']==rows[level]['position'] and abs(r['time']-rows[level]['elapsed'])<.02
   assert abs(r['time']-group[0]['time']-r['gap'])<.025,r
  boards.append(group)
 return boards
rows=read() if (root/'Reports/Race.csv').exists() and all((root/f'Reports/Track{i}.csv').exists() for i in range(3)) else []
if not rows and not (options.preview or options.embed_only):raise FileNotFoundError('Reports/Race.csv + Track0.csv to Track2.csv')
boards=read_boards() if (root/'Reports/Board.csv').is_file() else []
balance=sorted(numeric('Balance.csv','id stock50 stock100 stock12 t50 t100 v12'),key=lambda r:r['id']) if (root/'Reports/Balance.csv').is_file() else []
if balance:
 assert [r['id'] for r in balance]==list(range(12))
 assert all(0<r['t50']<r['t100'] and 0<r['stock50']<r['stock100'] for r in balance)
if not (boards and balance) and not (options.preview or options.embed_only):raise FileNotFoundError('Reports/Board.csv + Balance.csv')
if options.preview:
 boards=boards or [[dict(id=j-1,field=f,level=k,place=j+1,slot=[0,0,1,5,1,5][j],time=620+2*j,gap=2*j) for j in range(f)] for k,f in [(0,6),(1,6),(2,6),(1,4)]]
 balance=balance or [dict(id=j,stock50=2.25+j*.11,stock100=5+j*.25,stock12=170+j,t50=2+j*.16,t100=4+j*.31,v12=205-4*j) for j in range(12)]
html=r"""<!doctype html>
<html lang="zh-CN"><head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="color-scheme" content="dark"><title>六车同场 · 发车与冲线 | NEW R14.25</title>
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
</style></head>
<body id="top">
<header><a class="brand" href="#top"><i></i>NEW R14.25 <span>全程竞速</span></a>
<nav><a href="#film">影片</a><a href="#data">赛况</a><a href="#balance">加速</a><a href="#gallery">实拍</a></nav></header>
<div class="hero"><img src="Frames/grid.jpg" alt="城市赛道实拍">
<div class="intro"><div class="eyebrow">06 CARS　 /　07 SECTORS　 /　22.09 KM</div><h1>六车同场</h1>
<div class="row"><p>三盏红灯，五位对手。从城市街头，一路跑到云端。</p>
<a class="bigLink" href="#film" data-seek="0">▶　观看全片 <small>01:12</small></a></div></div></div>
<main>
<div class="route">
<button data-gallery="2" style="--accent:var(--blue)"><b>01</b><div><strong>三秒倒计时</strong><span>选择车数和难度，给油待发</span></div><span class="num">↗</span></button>
<button data-gallery="10" style="--accent:var(--gold)"><b>02</b><div><strong>三线竞逐</strong><span>分岔、腾空、并线</span></div><span class="num">↗</span></button>
<button data-gallery="14" style="--accent:#dbe5f1"><b>03</b><div><strong>抵达观景台</strong><span>减速入库，回看成绩</span></div><span class="num">↗</span></button>
</div>
<section id="film"><div class="row sectionHead"><h2><small>01</small>十二段赛道实录</h2><a href="__MOVIE__" class="note">单独打开影片 ↗</a></div>
<div class="screen"><video controls playsinline preload="metadata" poster="Frames/air.jpg" src="__MOVIE__">请用支持 MP4 的浏览器播放。</video>
<div class="chapters">__CHAPTERS__</div></div>
<div class="guide"><b>选好车数，等绿灯</b><p>按 <kbd>F11</kbd> 在六车和四车间切换，按 <kbd>F1</kbd> 选难度。VR 下长按右手 <kbd>A</kbd> 一秒选车数，长按左手 <kbd>X</kbd> 一秒选难度。给油后锁定设置，红灯倒数三秒，绿灯亮起时开始计时。</p></div></section>
<section id="data"><div class="row sectionHead"><h2><small>02</small>六车全程赛况</h2>
<div class="tabs" role="group" aria-label="选择比赛难度"><button>轻松</button><button>标准</button><button>挑战</button></div></div>
<p class="note" id="source"></p>
<div id="values">
<div class="stats" id="summary"></div>
<div class="plot"><div class="row" id="chartHead"><strong id="where"></strong><code id="at"></code></div>
<canvas id="curve" aria-label="玩家名次随比赛时间变化，第一名在最上方。可拖动下方滑块查看。"></canvas>
<input type="range" id="range" aria-label="逐点查看比赛时间与排名" min="0" max="1" value="0" step="1">
<div id="deltas"></div></div>
<p class="note explain">拖动曲线或滑块回看赛况。横轴是发车后的时间，亮色区间为选中赛段。距离按沿路里程计算，正值代表对手在前，负值代表对手在后。下表可跳转到各段末尾。</p>
<table aria-label="七段成绩"><thead><tr><th>赛段</th><th>本段用时</th><th>累计用时</th><th>占总用时</th><th>段末名次</th></tr></thead><tbody></tbody></table>
<p class="note explain">三次走测使用同一辆 812 GTS 和相同的自动驾驶策略，难度影响对手的节奏。排名图和中途段末名次采用记录中的采样值，最终成绩按过线时刻判定。超车统计会过滤短暂的并排交替。影片为单独录制的比赛，与三次走测独立计时。</p></div>
<div class="footlinks"><a href="Reports/Race.csv">成绩表 CSV ↗</a><a id="trackLink">本场轨迹 CSV ↗</a>__MORE__</div>
</section>
<section id="classification"><div class="row sectionHead"><h2><small>03</small>冲线排行榜</h2>
<div id="podium" class="chooser" role="group" aria-label="选择完赛记录"><button>轻松 · 6 车</button><button>标准 · 6 车</button><button>挑战 · 6 车</button><button>标准 · 4 车</button></div></div>
<p id="boardTitle" class="note explain" aria-live="polite"></p>
<div id="order" role="list" aria-label="全场完赛名次"></div>
<p class="note explain">车号区分同车型的对手。时间差以冠军过线为零，橙色行是玩家。四车标准场单独计时，成绩与六车场分别保存。</p>
<div class="footlinks"><a href="Reports/Board.csv">四场完整名次 CSV ↗</a></div>
</section>
<section id="balance"><div class="row sectionHead"><h2><small>04</small>十二车直线加速</h2>
<div id="metric" class="chooser" role="group" aria-label="选择加速项目"><button>0–50 km/h</button><button>0–100 km/h</button><button>第 12 秒车速</button></div></div>
<div class="row sectionHead"><p id="comparison" class="note"></p><div class="legend"><i></i>调整前<i></i>调整后</div></div>
<div id="benchmarks" role="list" aria-label="十二车前后对照"></div>
<div class="footlinks"><a href="Reports/Balance.csv">直线实测 CSV ↗</a></div></section>
<section id="gallery"><div class="row sectionHead"><h2><small>05</small>实拍选帧</h2><div class="pages"><code id="count"></code><button aria-label="上一张" id="prev">←</button><button aria-label="下一张" id="next">→</button></div></div>
<figure><div class="photos"><img id="shot" alt=""><a id="raw" target="_blank" rel="noopener">查看原图 ↗</a></div><figcaption aria-live="polite"><b id="caption"></b><span class="note" id="desc"></span></figcaption></figure>
<div class="rail" aria-label="选择实拍照片"></div></section>

<div class="guide"><b>冲线后，开往停车区</b><p>按 <kbd>B</kbd> 或 VR 右手 <kbd>A</kbd> 启用辅助入库。停稳后按 <kbd>P</kbd> 或 VR 右手 <kbd>A</kbd> 切换展示视角。按 <kbd>Enter</kbd> 或长按 VR 右手 <kbd>B</kbd> 返回展厅。</p></div>
</main>
<footer><span>NEW R14.25　/　团结引擎实机采集</span><a href="#top">回到顶部 ↑</a></footer>
<script>
const photos=__SHOTS__,rows=__ROWS__,boards=__BOARDS__,balance=__BALANCE__;
const numbers=[12,34,57,81,96],paint=['#ffad5b','#88c7ff','#ff9988','#dce6f2','#ffd26a','#66e4c9'];
const $=s=>document.querySelector(s),all=s=>[...document.querySelectorAll(s)],pad=i=>String(i).padStart(2,'0');
function mark(btn,v){btn.classList.toggle('on',v);btn.setAttribute('aria-pressed',String(v))}
const film=$('video');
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
const range=$('#range'),curve=$('#curve'),L=31,R=18;
let race,ends,idx=0,stage=0;
function clock(t,detail=true){
 let h=Math.round(t*100);return pad(Math.floor(h/6000))+':'+pad(Math.floor(h/100)%60)+(detail?'.'+pad(h%100):'');
}
function indexAt(seconds){
 let lo=0,hi=race.track.length-1;
 while(lo<hi){const m=(lo+hi+1)>>1;if(race.track[m][0]<=seconds)lo=m;else hi=m-1}
 return lo;
}
function draw(){
 if(!race)return;
 const w=curve.clientWidth,h=curve.clientHeight,dpr=Math.min(devicePixelRatio||1,2);
 curve.width=Math.round(w*dpr);curve.height=Math.round(h*dpr);
 const g=curve.getContext('2d'),X=t=>L+(w-L-R)*t/race.elapsed,Y=p=>26+(p-1)*(h-65)/5;
 g.scale(dpr,dpr);g.font='13px Consolas, monospace';g.textAlign='left';
 g.fillStyle='#203750';g.fillRect(X(ends[stage]),6,X(ends[stage+1])-X(ends[stage]),h-29);
 function rule(x,y,u,v,color){g.beginPath();g.moveTo(x,y);g.lineTo(u,v);g.strokeStyle=color;g.stroke()}
 g.fillStyle='#c2d5ea';
 for(let p=1;p<7;p++){rule(L,Y(p),w-R,Y(p),'#364d63');g.fillText('P'+p,2,Y(p)+4)}
 g.textAlign='center';g.font='12px Consolas, monospace';
 for(let i=0;i<7;i++){
  const x=X(ends[i]),end=X(ends[i+1]);
  rule(x,6,x,h-23,'#29415b');
  if(end-x>36){g.fillStyle=i===stage?'#fff':'#9db3ca';g.fillText(sectors[i],(x+end)/2,14)}
 }
 const div=w<470?3:w<720?5:8;
 for(let i=0;i<=div;i++){g.fillStyle='#b6cce5';g.fillText(clock(race.elapsed*i/div,false),X(race.elapsed*i/div),h-4)}
 g.lineWidth=2.3;g.strokeStyle='#5ce3ed';g.beginPath();
 const data=race.track;let rank=data[0][2];g.moveTo(L,Y(rank));
 for(let i=1;i<data.length;i++){
  const [t,,p]=data[i];if(p===rank)continue;
  g.lineTo(X(t),Y(rank));rank=p;g.lineTo(X(t),Y(p));
 }
 g.lineTo(X(race.elapsed),Y(rank));g.stroke();
 const [t,,p]=data[idx];g.lineWidth=1.5;rule(X(t),5,X(t),h-22,'#ffad5b');
 g.fillStyle='#ffad5b';g.beginPath();g.arc(X(t),Y(p),5.6,0,Math.PI*2);g.fill();
}
function seek(i){
 idx=Math.max(0,Math.min(race.track.length-1,i));range.value=String(idx);
 const [t,p,rank,...opponents]=race.track[idx];
 stage=0;while(stage<6&&t>ends[stage+1])stage++;
 $('#where').textContent=pad(stage+1)+'　'+sectors[stage]+'　·　'+(p*.001).toFixed(2)+' km';
 $('#at').textContent=clock(t);
 range.setAttribute('aria-valuetext',sectors[stage]+' '+clock(t)+' 第 '+rank+' 名');
 $('#deltas').innerHTML=['玩家','#12 812 GTS','#34 V8 FASTBACK','#57 RALLY HATCH','#81 V8 FASTBACK','#96 RALLY HATCH'].map((s,j)=>{
  const d=opponents[j-1]-p;
  return '<span style="--tint:'+paint[j]+'">'+s+'<b>'+(j?((d>0?'+':'')+d.toFixed(1)+' m'):'P'+rank+' / 6')+'</b></span>';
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
 $('#summary').innerHTML=[['完赛名次','P'+race.position+' / 6'],['总用时',clock(race.elapsed)],['超越 / 被超越',race.passes+' / '+race.passed+' 次']].map(a=>'<div><span>'+a[0]+'</span><b>'+a[1]+'</b></div>').join('');
 const body=$('tbody');body.replaceChildren();
 sectors.forEach((label,k)=>{
  const tr=body.insertRow(),b=document.createElement('button'),end=ends[k+1];
  b.innerHTML='<small>'+pad(k+1)+'</small>'+label;
  b.onclick=()=>{seek(indexAt(end));$('.plot').scrollIntoView({block:'nearest'})};
  tr.insertCell().append(b);
  const pct=race.times[k]*100/race.elapsed,rank=k===6?race.position:race.track[indexAt(end)][2];
  [clock(race.times[k]),clock(end),pct.toFixed(1)+'%','P'+rank].forEach((v,z)=>{
   const cell=tr.insertCell();cell.textContent=v;
   if(z===2){cell.className='bar';cell.style.setProperty('--bar',pct+'%')}
  });
 });
 range.max=race.track.length-1;
 seek(indexAt(percent*race.elapsed));if(boards.length)podium(i);
}
if(rows.length){
 all('.tabs button').forEach((b,i)=>b.onclick=()=>display(i));
 function drag(e){
  const box=curve.getBoundingClientRect();
  seek(indexAt((e.clientX-box.left-L)/(box.width-L-R)*race.elapsed));
 }
 curve.onpointerdown=e=>{curve.setPointerCapture(e.pointerId);drag(e)};
 curve.onpointermove=e=>{if(e.buttons===1||e.pointerType==='mouse')drag(e)};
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
 $('#boardTitle').textContent=levels[user.level]+'难度  /  '+group.length+' 辆车　·　玩家第 '+user.place+' 名，'+(user.place===1?'率先冲线':'距冠军 '+user.gap.toFixed(3)+' 秒');
 $('#order').innerHTML=group.map(q=>{
  const me=q.id===-1,no=me?'玩家':'#'+numbers[q.id];
  return '<div role="listitem" class="finisher'+(me?' driver':'')+'" style="--paint:'+paint[q.id+1]+'"><strong>P'+q.place+'</strong><b><small>'+no+'</small>'+models[q.slot]+'</b><time>'+finishTime(q.time)+'</time><code>'+(q.place===1?'冠军':'+'+q.gap.toFixed(3)+' s')+'</code></div>';
 }).join('');
}
function metric(k){
 const key=[['stock50','t50'],['stock100','t100'],['stock12','v12']][k],speed=k===2;
 const places=speed?2:3;
 const maximum=Math.max(...balance.flatMap(q=>key.map(n=>q[n])));
 all('#metric button').forEach((b,i)=>mark(b,i===k));
 $('#comparison').textContent=speed?'起步 12 秒时的车速，单位 km/h。数值越大，车速越高。':'从静止加速至 '+(k===0?'50':'100')+' km/h 的用时，单位为秒。用时越短，起步越快。';
 $('#benchmarks').innerHTML=balance.map(q=>{
  const [a,b]=key.map(n=>q[n]),delta=b-a,arrow=Math.abs(delta)<.0001?'':delta>0?'+':'−';
  return '<div class="comparisonRow" role="listitem"><strong><small>'+pad(q.id+1)+'</small>'+models[q.id]+'</strong><span class="railBar" aria-hidden="true">'+
  [a,b].map((n,j)=>'<i style="--size:'+100*n/maximum+'%;--sample:'+(j?'var(--blue)':'#7187a6')+'"></i>').join('')+
  '</span><code>'+a.toFixed(places)+' → '+b.toFixed(places)+'</code><code>'+arrow+Math.abs(delta).toFixed(places)+'</code></div>';
 }).join('');
}
if(boards.length){
 all('#podium button').forEach((b,i)=>b.onclick=()=>{if(i===3||!rows.length)podium(i);else display(i)});
 podium(1);
}else $('#classification').hidden=true;
if(balance.length){
 all('#metric button').forEach((b,i)=>b.onclick=()=>metric(i));metric(1);
}else $('#balance').hidden=true;
</script></body></html>"""
def page_text(items):
 result=html
 ch=''.join(f'<button data-seek="{i*6}"><code>{i//10:02d}:{i*6%60:02d}</code>{name}</button>' for i,name in enumerate(chapters))
 links=''.join(f'<a href="{path}">{title} ↗</a>' for path,title in [('Reports/Performance.md','性能报告'),('FrameViewer.html','F9 帧时间分析'),('Source/Race/README.md','计时与判定')] if (root/path).exists())
 for k,v in [('__MORE__',links),('__BOARDS__',pack(boards)),('__BALANCE__',pack(balance)),('__MODELS__',pack(names)),('__CHAPTERS__',ch),('__MOVIE__',movie),('__ROWS__',pack(items)),('__SHOTS__',pack(shots))]:
  result=result.replace(k,v)
 return result
page=root/'Review.html'
if not options.preview:page.write_bytes(page_text(rows).encode('utf8'))
print('Review.html',len(rows),'races',len(shots),'stills',flush=True)
if options.embed_only:raise SystemExit
from playwright.sync_api import sync_playwright
if not options.preview:
 for f in ([f'Frames/{s[0]}.jpg' for s in shots]+([] if options.skip_video else [movie])):assert (root/f).is_file(),f
check=rows or [dict(level=i,slot=0,field=6,elapsed=630,position=1+i,gap=i*2.09,passes=5,passed=4,times=[90]*7,
 track=[[k,k*35,1+((k//21+i)%6),k*35+1,k*35-3,k*35+2,k*35+15,k*35-28] for k in range(631)]) for i in range(3)]
assert not any(s in page_text(check) for s in ['file:/','localhost','Administrator','http://','https://'])
fixture=here.parents[1]/'VR_Art/R14_24_NEW'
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
    preview=preview.replace(movie,(fixture/'NEW_R14_24_Tour.mp4').as_uri())
   return route.fulfill(body=preview,content_type='text/html;charset=utf-8')
  if options.preview and url.endswith('.jpg'):
   item=url.split('/')[-1]
   path=root/'Frames'/item
   if not path.is_file():path=fixture/'Frames'/(item if (fixture/'Frames'/item).exists() else 'grid.jpg')
   return route.fulfill(path=path,content_type='image/jpeg')
  route.continue_()
 tab.route('**/*',guard)
 tab.goto(page.as_uri())
 tab.add_style_tag(content='html{scroll-behavior:auto!important}*{transition:none!important}')
 loc=tab.locator
 assert tab.evaluate('rows')==check
 for i,(key,name,desc) in enumerate(shots):
  loc('.rail button').nth(i).click()
  assert loc('#caption').inner_text()==name
  assert loc('#raw').get_attribute('href')=='Frames/'+key+'.jpg'
  loc('#shot').evaluate('e=>e.decode()')
 assert tab.evaluate('Array.from(document.images).every(x=>x.complete&&x.naturalWidth>0)')
 loc('#next').click()
 assert loc('#shot').get_attribute('src')=='Frames/hall.jpg'
 loc('#next').press('ArrowLeft')
 assert loc('#shot').get_attribute('src')=='Frames/show.jpg'
 for i,r in enumerate(check):
  loc('.tabs button').nth(i).click()
  assert loc('tbody tr').count()==7
  assert loc('#trackLink').get_attribute('href')==f'Reports/Track{i}.csv'
  assert loc('#summary b').first.inner_text()==f"P{int(r['position'])} / 6"
  for j in range(7):
   loc('tbody button').nth(j).click()
   assert tab.evaluate('stage')==j,(i,j,tab.evaluate('stage'))
   assert loc('tbody tr').nth(j).locator('td').nth(1).inner_text()==tab.evaluate('i=>clock(race.times[i])',j)
  loc('#range').press('Home')
  assert tab.evaluate('idx')==0
  loc('#range').press('End')
  assert tab.evaluate('idx')==len(r['track'])-1
  assert loc('#deltas b').first.inner_text()==f"P{int(r['track'][-1][2])} / 6"
  assert loc('#deltas b').count()==6
 assert tab.evaluate('boards')==boards and tab.evaluate('balance')==balance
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
 for k,(before,after) in enumerate([('stock50','t50'),('stock100','t100'),('stock12','v12')]):
  loc('#metric button').nth(k).click()
  assert loc('.comparisonRow').count()==12
  for j,r in enumerate(balance):
   q=loc('.comparisonRow').nth(j);assert names[j] in q.locator('strong').inner_text()
   old,new=map(float,q.locator('code').first.inner_text().split(' → '))
   assert abs(old-r[before])<.0051 and abs(new-r[after])<.0051
 loc('#podium button').nth(1).click()
 for w in (1536,1440,1220,1024,961,960,820,700,681,680,540,430,390,360,320):
  tab.set_viewport_size({'width':w,'height':900})
  assert tab.evaluate('document.documentElement.scrollWidth<=innerWidth'),w
  overflow=tab.evaluate("""()=>[...document.querySelectorAll('button,h1,td,th,select,.finisher b,.finisher time,.comparisonRow strong,.comparisonRow code')].filter(v=>v.clientWidth>0&&v.scrollWidth>v.clientWidth+1).map(v=>v.innerText)""")
  assert not overflow,(w,overflow)
  loc('#curve').scroll_into_view_if_needed()
  loc('#curve').click(position={'x':29,'y':65})
  assert tab.evaluate('idx')==0
 assert loc('.chapters button').count()==12
 if not options.skip_video and (root/movie).is_file():
  tab.wait_for_function('document.querySelector("video").readyState>=1')
  duration=loc('video').evaluate('v=>v.duration')
  assert abs(duration-72)<.5,duration
  loc('video').evaluate('v=>v.muted=true')
  for t in range(0,72,6):
   loc('.chapters button').nth(t//6).click()
   tab.wait_for_function('t=>{const v=document.querySelector("video");return v.readyState>=2&&!v.paused&&!v.seeking&&v.currentTime>=t&&v.currentTime<t+2}',arg=t)
   loc('video').evaluate('v=>v.pause()')
 assert not errors,errors
 print('PASS', 'PREVIEW' if options.preview else 'RELEASE','15 stills / 3 race charts / 4 boards / 12 cars / 3 metrics / 15 widths /', 'movie skipped' if options.skip_video or not (root/movie).is_file() else '12 chapter seeks',flush=True)
 browser.close()
