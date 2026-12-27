"""Build data.js and check the local R14.39 page in Chrome. Use --check to verify only."""
from pathlib import Path
import argparse, csv, json, math
from playwright.sync_api import sync_playwright

here=Path(__file__).resolve().parent
default=here.parent if here.name=='QA' else here.parent/'VR_Art'/'R14_39_NEW'
args=argparse.ArgumentParser()
args.add_argument('root',nargs='?',type=Path,default=default)
args.add_argument('--check',action='store_true')
args.add_argument('--preview',type=Path,help='Read-only layout check using a previous release')
opt=args.parse_args()
preview=opt.preview is not None
d=(opt.preview if preview else opt.root).resolve()
id='178' if preview else '179'
def table(n):
    f=d/'Reports'/(n+id+'.csv')
    with f.open(encoding='utf-8-sig',newline='') as stream:
        return list(csv.DictReader(stream))
data=dict(tiers=table('Tiers'),gpu=table('GPU'),repeat=table('Repeat'),trials=table('Triple'))
for condition in ['Night','Dry','Wild']:
    for phase in ['Dive','Approach','Ocean']:
        items=[r for r in data['repeat'] if r['section']==phase and r['case'].endswith(condition)]
        ids={r['case'] for r in items}
        assert {'Perf'+id+k+condition for k in ('Old','New')}.issubset(ids),ids
        assert len(ids)==len(items),ids
        for r in items:
            assert int(r['frames'])>0 and float(r['peak'])>=float(r['p99'])>0,r
assert len(data['tiers'])==12 and len(data['gpu'])==2
for item in data['gpu']:
    assert all(math.isfinite(float(item[key])) and float(item[key])>0 for key in ('fps','gpu_ms','p99'))
for item in data['tiers']:
    assert float(item['near'])>float(item['mid'])>float(item['far'])>0 and float(item['driver'])>0
js='window.lab179='+json.dumps(data,ensure_ascii=False,separators=(',',':'))+';\n'
if not preview:
    if not opt.check:(d/'data.js').write_bytes(js.encode())
    assert (d/'data.js').read_text('utf8')==js
pagefile=d/'Review.html'
assert pagefile.is_file()
if preview:
    # Only in memory. The preview does not create an HTML, frame, or data file.
    content=(here/'Review.html').read_text('utf8').replace('<script src="data.js"></script>','<script>'+js+'</script>')
    aliases=dict(Seat0='RoadLamp',Seat9='RoadLamp',Seat10='RoadLamp',Seat11='RoadLamp',TailLens='Tail',Pipes='Tail',Apron='Haunch',Corner='Lens',Cluster='Pilot',Gleam='Side',
                 Cab9='Coach',Cab10='Sky',Cab11='Gms',Avenue76='RoadLamp',Avenue225='RoadArch',Avenue314='RoadLamp')
    import re
    for key,value in aliases.items():
        content=content.replace("['"+key+"',","['"+value+"',")
    content=content.replace('Repeat179.csv','Repeat177.csv')
errors=[]
seen=set()
with sync_playwright() as p:
    b=p.chromium.launch(channel='chrome',headless=True)
    page=b.new_page(viewport={'width':1440,'height':900})
    if preview:
        page.route(pagefile.as_uri(),lambda route:route.fulfill(status=200,content_type='text/html; charset=utf-8',body=content))
    page.on('pageerror',lambda err:errors.append(str(err)))
    page.on('requestfailed',lambda req:errors.append(req.url))
    page.goto(pagefile.as_uri())
    def valid():
        page.wait_for_function('Array.from(document.images).length===19&&Array.from(document.images).every(x=>x.complete&&x.naturalWidth>0)',timeout=8000)
        assert page.locator('.fault:visible').count()==0
        for path in page.locator('[src]').evaluate_all("a=>a.map(x=>x.getAttribute('src'))"):
            assert (d/path).is_file(),path
            if path.startswith(('Frames/','QA/SeatWheel179')):seen.add(path)
        for href in page.locator('a[href]').evaluate_all("a=>a.map(x=>x.getAttribute('href'))"):
            if href.startswith('#'):assert page.locator(href).count()==1,href
            else:assert (d/href).is_file(),href
        assert page.evaluate("Array.from(document.querySelectorAll('.preview')).every(x=>{let [a,b]=x.querySelectorAll('img');return a.naturalWidth===b.naturalWidth&&a.naturalHeight===b.naturalHeight})")
    valid()
    for group,total in [('bodyPoses',21),('entryMode',7),('coachPoses',6),('reflectMode',2),('roadPoses',18),('lightPoses',10),('weather179',3),('seaShots',7),('tierMode',2)]:
        controls=page.locator('#'+group+' button')
        assert controls.count()==total,(group,controls.count())
        for j in range(total):
            item=controls.nth(j)
            item.evaluate('x=>x.click()')
            assert item.get_attribute('aria-pressed')=='true'
            valid()
    for i in range(12):
        page.locator('#vehicle179 button').nth(i).evaluate('x=>x.click()')
        for j in range(3):
            page.locator('#ticks179 button').nth(j).evaluate('x=>x.click()')
            valid()
    for i in range(3):
        page.locator('#weather179 button').nth(i).evaluate('x=>x.click()')
        for j in range(10):
            page.locator('#lightPoses button').nth(j).evaluate('x=>x.click()')
            valid()
    assert page.locator('#gpuRows tr').count()==2
    for j in range(3):
        page.locator('#trialMode button').nth(j).evaluate('e=>e.click()')
        assert page.locator('#gpuRows tr').count()==2
        for k,match in enumerate([r for r in data['trials'] if int(r['run'])==j+1]):
            assert f"{float(match['fps']):.2f}" in page.locator('#gpuRows tr').nth(k).inner_text()
        valid()
    assert page.locator('#mounts tr').count()==12 and page.locator('#mounts i').count()==48
    assert page.locator('#mounts tr:first-child td').nth(1).inner_text()=='100.0%'
    page.locator('#tierMode button').first.evaluate('x=>x.click()')
    assert '%' not in page.locator('#mounts').inner_text()
    for stage in range(3):
        page.locator('#seaStage button').nth(stage).evaluate('e=>e.click()')
        for scenario in range(3):
            page.locator('#seaRun button').nth(scenario).evaluate('e=>e.click()')
            for measure in range(5):
                page.locator('#seaMetric button').nth(measure).evaluate('e=>e.click()')
                count=page.locator('#seaRows tr').count()
                assert count>=2 and page.locator('.seaLane').count()==count
                assert 'ms' in page.locator('#worst').inner_text()
    assert len(seen)==(56 if preview else 230),len(seen)
    for root in ('dash','passage','body','road','climate','reflect','mask','entry','car'):
        slider=page.locator('#'+root+' input')
        for j,v in enumerate(('100','50','0')):
            page.locator('#'+root+' .tools button').nth(j).evaluate('x=>x.click()')
            assert slider.input_value()==v
        slider.press('Home')
        slider.press('ArrowRight')
        assert slider.input_value()=='1'
        assert page.locator('#'+root+' .preview').evaluate("x=>x.style.getPropertyValue('--split')")=='1%'
    for width in (320,375,390,640,768,1024,1440):
        page.set_viewport_size({'width':width,'height':860})
        valid()
        dims=page.evaluate("({max:document.documentElement.scrollWidth,width:innerWidth,clipped:Array.from(document.querySelectorAll('td,th')).filter(c=>c.scrollWidth>c.clientWidth+1).length})")
        assert dims['max']<=dims['width']+1 and dims['clipped']==0,dims
    b.close()
assert not errors,errors
print('PREVIEW ONLY' if preview else 'R14.39',len(seen),'unique local images. Verified 9 comparisons, 36 instrument pairs, 30 lighting states, 45 sea states, GPU and 12 wheel rows, 7 viewport widths.')
