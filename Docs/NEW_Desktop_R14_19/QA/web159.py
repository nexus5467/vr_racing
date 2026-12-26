"""Check the R14.19 offline booklet using VRwork/py and Chrome.
The default run checks the release files, all views, layout, touch and playback.
--preview uses temporary still images in memory and skips video playback.
--embed-only writes the 12 actual R14.19 telemetry tracks into the offline page.
"""
import argparse,csv,json,re,wave
import base64
from pathlib import Path
from urllib.parse import unquote, urlsplit
from playwright.sync_api import sync_playwright

here=Path(__file__).resolve().parent
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument("folder",nargs="?",type=Path,default=here.parents[1]/"VR_Art"/"R14_19_NEW")
parser.add_argument("--embed",action="store_true",help="Update the page with the 12 release telemetry CSVs before checking")
parser.add_argument("--embed-only",action="store_true",help="Embed release telemetry, then exit")
parser.add_argument("--preview",action="store_true")
parser.add_argument("--skip-video",action="store_true",help="Check release stills, WAVs and telemetry before movies are ready")
parser.add_argument("--view",type=int,help="Print a JPEG preview of this viewport width to stdout before testing")
args=parser.parse_args()
root=args.folder.resolve()
cars=[f"{i:02d}" for i in range(12)]
names=["812 GTS","V8 FASTBACK","ELECTRIC GT","HYPERCAR","POCKET ROCKET","RALLY HATCH",
       "TARGA","TRACK DAY","WIDEBODY","PG86","S34","GMS 4×4"]

angles='driver wheel grip gear pads carpet door tunnel welcome sillwell seat shut'.split()
beams=['off','low','high','tail','brake']
movies=['NEW_R14_19_Entry.mp4','NEW_R14_19_Drive.mp4','NEW_R14_19_Cockpit.mp4']
audio={f'Sound/{v}{i}.wav' for i in cars for v in ('Before','After')}
stills={f'{v}_{k}{i}.jpg' for i in cars for k in angles for v in ('Before','After')}
stills.update(f'{v}_route{i}.jpg' for i in cars for v in ('Before','After'))
stills.update(f'Beam_{b}.jpg' for b in beams)
assert len(stills)==317 and len(audio)==24
def streams(path):
    """Read MP4 media handler types without depending on a system ffprobe."""
    with path.open("rb") as file:
        def chunks(start,end):
            while start+8<=end:
                file.seek(start)
                size=int.from_bytes(file.read(4),"big")
                tag=file.read(4)
                if size==1:size=int.from_bytes(file.read(8),"big")
                if size==0:size=end-start
                pos=file.tell()
                assert pos<=start+size<=end,(path,tag,size)
                if tag in (b"moov",b"trak",b"mdia"):
                    yield from chunks(pos,start+size)
                elif tag==b"hdlr":
                    file.seek(pos+8)
                    yield file.read(4)
                start+=size
        return list(chunks(0,path.stat().st_size))

pagefile=root/"Review.html"
assert pagefile.is_file(),root
layer_fields="idleOrRolling inductionOrWhine exhaustOrDrive coastOrRegen".split()
fields="speed gear rpm h0 h1 h2 h3 throttle turn brake".split()
def load_csv(folder):
    result=[]
    for num in cars:
        path=folder/"Reports"/"Telemetry"/("After_motion"+num+".csv")
        with path.open(encoding="utf-8-sig",newline="") as fp:
            rows=list(csv.DictReader(fp))
        assert len(rows)>30 and all(int(row["frame"])==j for j,row in enumerate(rows)),path
        layer_path=path.with_name("After_layers"+num+".csv")
        with layer_path.open(encoding="utf-8-sig",newline="") as fp:
            layers=list(csv.DictReader(fp))
        assert len(layers)==len(rows) and all(int(row["frame"])==j for j,row in enumerate(layers)),layer_path
        result.append([[float(row[col]) if col!="gear" else int(row[col]) for col in fields]
                       +[float(layer[col]) for col in layer_fields] for row,layer in zip(rows,layers)])
    return result
assert not (args.preview and (args.embed or args.embed_only)), "Preview telemetry must never be published"
telemetry=load_csv(root)
raw=pagefile.read_text(encoding="utf-8-sig")
embedded="const motionData="+json.dumps(telemetry,separators=(",",":"),allow_nan=False)+";"
page_text,count=re.subn(r"^const motionData=.*?;$",embedded,raw,flags=re.M)
assert count==1
if args.embed or args.embed_only:
    if raw!=page_text:pagefile.write_bytes(page_text.encode("utf-8"))
    print("Embedded",sum(map(len,telemetry)),"R14.19 frames using After_motion00..11 & After_layers00..11",flush=True)
    if args.embed_only:raise SystemExit()
if not args.preview:
    assert page_text==raw,"Telemetry not current. Run with --embed"
    assert (root/"RECORDINGS.md").is_file()
    for item in sorted(audio):
        with wave.open(str(root/item),"rb") as source:
            assert source.getframerate()==48000 and source.getnchannels()==2,item
            assert source.getnframes()/48000>1,item
            if "After" in item:
                car_index=int(Path(item).stem[-2:])
                assert abs(source.getnframes()/48000-len(telemetry[car_index])/30)<.05,item

if not args.preview:
    images={f"Frames/{name}" for name in stills}
    missing=sorted(p for p in images.union([] if args.skip_video else movies,audio) if not (root/p).is_file())
    if missing:raise FileNotFoundError(f"Missing {len(missing)} release files: "+", ".join(missing))
    for i,file in enumerate([] if args.skip_video else movies):
        media=streams(root/file)
        assert b"vide" in media and b"soun" in media,(file,media)

with sync_playwright() as pw:
    browser=pw.chromium.launch(channel="chrome",headless=True)
    page=browser.new_page(viewport={"width":1380,"height":900})
    page.set_default_timeout(6500)
    errors=[]
    checked=set()
    page.on("pageerror",lambda err:errors.append(str(err)))
    def guard(route):
        url=route.request.url
        if urlsplit(url).scheme in ("http","https"):
            errors.append("Nonlocal request "+url)
            route.abort()
            return
        if args.preview and url.lower().endswith("review.html"):
            return route.fulfill(body=page_text,content_type="text/html;charset=utf-8")
        if args.preview and url.lower().endswith(".jpg"):
            name=Path(unquote(urlsplit(url).path)).name
            if name not in stills:errors.append("Unknown still: "+name)
            candidate=root/"Frames"/name
            if not candidate.is_file() and not name.startswith("Beam_"):
                prefix,suffix=name.split("_",1)
                scene="Hall" if suffix[:-6] in angles[8:] else "Trim"
                candidate=here/(scene+prefix+"159")/suffix
            if not candidate.is_file():candidate=here/"TrimBefore159"/"wheel00.jpg"
            return route.fulfill(path=candidate,content_type="image/jpeg")
        route.continue_()
    page.route("**/*",guard)
    page.goto((root/"Review.html").as_uri())
    loc=page.locator
    def resize(width):page.set_viewport_size({"width":width,"height":900})
    def click(s):loc(s).click()
    def section(key):click(f'[data-tab="{key}"]')
    def pick(i):
        c=cars[i]
        if loc("#pick").is_visible():loc("#pick").select_option(str(i))
        else:click(f'[data-car="{c}"]')
        assert loc("#name").inner_text()==names[i]
        assert loc('#cars [aria-pressed="true"]').get_attribute("data-car")==c
    def image(selector,link,name):
        src="Frames/"+name
        node=loc(selector)
        assert node.get_attribute("src")==src and loc(link).get_attribute("href")==src,src
        assert node.is_visible() and loc(link).is_visible(),src
        node.evaluate("e=>e.decode()")
        assert node.evaluate("e=>[e.naturalWidth,e.naturalHeight]")==[1440,810],src
        assert loc("#missing").is_hidden(),src
        checked.add(name)
    def pair(left,right):
        assert loc("#sweep").is_visible() and loc("#rail").is_visible()
        image("#old","#a",left)
        image("#fresh","#b",right)
    def layout(width):
        assert page.evaluate("document.documentElement.scrollWidth")<=width,width
        overflow=page.evaluate("""()=>Array.from(document.querySelectorAll('button,h1'))
          .filter(b=>b.clientWidth>0&&b.scrollWidth>b.clientWidth+1).map(b=>b.textContent)""")
        assert not overflow,(width,overflow)
    assert loc("#cars button").count()==12
    assert loc("#pick option").count()==12
    if args.view:
        resize(args.view)
        print(base64.b64encode(page.screenshot(type="jpeg",quality=83)).decode(),flush=True)
        resize(1380)
    assert loc("#audio").get_attribute("src") is None and loc("#movie").get_attribute("src") is None
    for i,c in enumerate(cars):
        pick(i)
        available=angles
        assert loc("#angles button:visible").count()==len(available)
        for key in available:
            click(f'[data-view="{key}"]')
            filename=key+c+".jpg"
            pair("Before_"+filename,"After_"+filename)
    section("light")
    for i,c in enumerate(cars):
        click(f'button[data-route="{c}"]')
        pair(f"Before_route{c}.jpg",f"After_route{c}.jpg")
    for index,(a,b) in enumerate([("off","low"),("low","high"),("off","high"),("tail","brake")],1):
        click(f'[data-beam="{index}"]')
        pair(f"Beam_{a}.jpg",f"Beam_{b}.jpg")
    assert checked==stills,sorted(stills-checked)
    click("#next")
    pair("Before_route00.jpg","After_route00.jpg")
    section("photo")
    pick(0)
    click('[data-view="driver"]')
    page.keyboard.press("ArrowRight")
    pair("Before_driver01.jpg","After_driver01.jpg")
    click('[data-view="seat"]')
    page.keyboard.press("ArrowLeft")
    pair("Before_seat00.jpg","After_seat00.jpg")
    click("#prev")
    pair("Before_seat11.jpg","After_seat11.jpg")
    click("#next")
    for mode in ("old","new","split"):
        click(f'[data-mode="{mode}"]')
        assert loc("#fresh").is_hidden()==(mode=="old")
        assert loc("#old").is_hidden()==(mode=="new")
        assert loc("#sweep").is_visible()==(mode=="split")
    slider=loc("#sweep")
    slider.focus()
    page.keyboard.press("ArrowRight")
    assert slider.input_value()=="44"
    slider.press("Home")
    assert loc("#left").is_hidden() and loc("#right").is_visible()
    slider.press("End")
    assert loc("#left").is_visible() and loc("#right").is_hidden()
    for width in (1536,1380,1121,1081,1024,921,768,540,430,390,360,320):
        resize(width)
        for i in (0,4,11):
            pick(i)
            layout(width)
        pick(0)
        slider.scroll_into_view_if_needed()
        box=slider.bounding_box()
        y=box["y"]+box["height"]*.5
        page.mouse.move(box["x"]+box["width"]*.23,y)
        page.mouse.down()
        page.mouse.move(box["x"]+box["width"]*.72,y,steps=5)
        page.mouse.up()
        assert abs(int(slider.input_value())-72)<2,(width,slider.input_value())
        assert loc("#stage").evaluate("e=>e.style.getPropertyValue('--cut')")==slider.input_value()+"%"
        for tab in ("light","sound","film","photo"):
            section(tab)
            layout(width)
            if tab=="light":
                click('[data-beam="4"]')
                layout(width)
                click('[data-beam="0"]')
    resize(390)
    slider.scroll_into_view_if_needed()
    box=slider.bounding_box()
    session=page.context.new_cdp_session(page)
    session.send("Emulation.setTouchEmulationEnabled",{"enabled":True})
    for j,portion in enumerate((.72,.63,.54,.45,.36,.27)):
        session.send("Input.dispatchTouchEvent",{"type":"touchMove" if j else "touchStart",
            "touchPoints":[{"x":box["x"]+portion*box["width"],"y":box["y"]+box["height"]*.5}]})
    session.send("Input.dispatchTouchEvent",{"type":"touchEnd","touchPoints":[]})
    page.wait_for_function("()=>Math.abs(document.querySelector('#sweep').value-27)<3")
    session.send("Emulation.setTouchEmulationEnabled",{"enabled":False})
    session.detach()
    section("sound")
    assert slider.is_hidden() and loc("#old").is_hidden()
    assert "48 kHz" in loc("#listen").inner_text()
    assert loc('#listen a[href="RECORDINGS.md"]').is_visible()
    assert loc("#motion").is_visible()
    assert page.evaluate("motionData")==telemetry
    player=loc("#audio")
    play_audio=True
    player.evaluate("v=>v.muted=true")
    heard=set()
    for i,c in enumerate(cars):
        pick(i)
        assert player.evaluate("v=>v.paused")
        for k,prefix in enumerate(("Before","After")):
            click(f'[data-sound="{k}"]')
            name=f"Sound/{prefix}{c}.wav"
            assert player.get_attribute("src")==name and loc("#wave").get_attribute("href")==name
            if play_audio:
                if k==0:
                    player.evaluate("v=>{v.muted=true;return v.play()}")
                    page.wait_for_function("()=>document.querySelector('audio').currentTime>.06")
                    player.evaluate("v=>v.currentTime=Math.min(1.2,v.duration*.4)")
                    before=player.evaluate("v=>v.currentTime")
                else:
                    page.wait_for_function("t=>{let v=document.querySelector('audio');return !v.paused && v.currentTime>=t-.05}",arg=before)
                    assert player.evaluate("v=>v.currentTime")<before+1.8
                assert player.evaluate("v=>v.duration>0")
                assert loc("#soundHint").is_hidden()
                assert loc("#csv").get_attribute("href")==f"Reports/Telemetry/After_motion{c}.csv"
                assert loc("#fresh").get_attribute("src")==f"Frames/After_driver{c}.jpg"
                assert loc("#layerCsv").get_attribute("href")==f"Reports/Telemetry/After_layers{c}.csv"
                assert ("制动回收" if i==2 else "排气") in loc("#levels").inner_text()
                heard.add(name)
        player.evaluate("v=>v.pause()")
        rows=telemetry[i]
        assert loc('[data-jump="4"]').is_visible()==(i!=2)
        if i!=2:
            click('[data-jump="4"]')
            frame=int(loc("#motion").get_attribute("data-frame"))
            assert rows[frame][1]>rows[frame-1][1]>0
        for index,field in enumerate([7,8,7,9]):
            click(f'[data-jump="{index}"]')
            frame=int(loc("#motion").get_attribute("data-frame"))
            row=rows[frame]
            assert abs(player.evaluate("v=>v.currentTime")-frame/30)<.035
            assert abs(float(loc("#speed").inner_text())-row[0]*3.6)<.051
            assert abs(float(loc("#rev").inner_text())-row[2])<.501
            assert loc("#gear").inner_text()==("R" if row[1]<0 else str(row[1] or "N"))
            assert (abs(row[field])>.01)==(index!=2),(i,index,row)
            base=next(n for n,z in enumerate(rows) if z[7]>.1)-1
            for wheel in range(4):
                level=float(loc("#layer"+str(wheel)).inner_text())
                assert abs(level-row[10+wheel])<.0000051,(i,wheel,level,row)
                value=float(loc("#h"+str(wheel)).inner_text())
                assert abs(value-(row[3+wheel]-rows[base][3+wheel])*1000)<.051
    assert heard==audio
    pick(0)
    assert "Superfast" in loc("#voice").inner_text()
    loc("#seek").focus()
    loc("#seek").press("Home")
    assert loc("#motion").get_attribute("data-frame")=="0"
    loc("#seek").press("ArrowRight")
    assert loc("#motion").get_attribute("data-frame")=="1"
    player.evaluate("v=>{v.pause();v.currentTime=3.23}")
    page.wait_for_function("()=>document.querySelector('#motion').dataset.frame==='96'")
    assert loc("#seek").input_value()=="96"
    click("#restart")
    assert player.evaluate("v=>v.currentTime<.8")
    section("film")
    assert player.evaluate("v=>v.paused")
    assert loc("[data-film]").count()==len(movies)==3
    for i,name in enumerate(movies):
        click(f'[data-film="{i}"]')
        layout(390)
        video=loc("#movie")
        assert video.get_attribute("src")==name and video.is_visible()
        assert loc("#openMovie").get_attribute("href")==name
        assert not video.evaluate("v=>v.defaultMuted")
        assert video.evaluate("v=>v.paused")
        if i==0:assert "模拟" in loc("#description").inner_text()
        if i==2:assert "机械" in loc("#description").inner_text()
        if not args.preview and not args.skip_video:
            video.evaluate("v=>{v.muted=true;return v.play()}")
            page.wait_for_function("()=>document.querySelector('video').currentTime>.25",timeout=15000)
            print(name,video.evaluate("v=>[v.duration,v.videoWidth,v.videoHeight]"))
    section("photo")
    assert loc("#movie").evaluate("v=>v.paused")
    assert not errors,errors
    browser.close()
print("PASS", "PREVIEW ONLY, test photos with release audio and telemetry, movies not played" if args.preview else
      "RELEASE, 317 decoded JPEGs, videos skipped" if args.skip_video else
      "RELEASE, 317 decoded JPEGs, three videos with audio",
      "| 12 cars, 156 pairs, 5 lamp samples,",len(heard),"WAVs and 30 Hz motion and 4 audio layers checked, keyboard, mouse, touch, 12 widths")
