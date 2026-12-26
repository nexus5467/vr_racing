"""Check the R14.17 offline booklet using VRwork/py and Chrome.
The default run checks the release files, all views, layout, touch and playback.
--preview intercepts still images in memory only and skips video playback.
"""
import argparse,csv
import base64
from pathlib import Path
from urllib.parse import unquote, urlsplit
from playwright.sync_api import sync_playwright

here=Path(__file__).resolve().parent
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument("folder",nargs="?",type=Path,default=here.parents[1]/"VR_Art"/"R14_17_NEW")
parser.add_argument("--preview",action="store_true")
parser.add_argument("--view",type=int,help="Print a JPEG preview of this viewport width to stdout before testing")
args=parser.parse_args()
root=args.folder.resolve()
cars=[f"{i:02d}" for i in range(12)]
names=["812 GTS","V8 FASTBACK","ELECTRIC GT","HYPERCAR","POCKET ROCKET","RALLY HATCH",
       "TARGA","TRACK DAY","WIDEBODY","PG86","S34","GMS 4×4"]

angles=['front','swing','door','sill','edge']
special=['head','tail','wing','quarter','seam']
movies=['NEW_R14_17_Entry.mp4','NEW_R14_17_Drive.mp4','NEW_R14_17_Ride.mp4']
audio={f'Sound/{v}{i}.wav' for i in cars for v in ('Before','After')}
stills={f'{v}_{k}{i}.jpg' for i in cars for k in angles for v in ('Before','After')}
stills.update(f'{v}_{k}.jpg' for k in special for v in ('Before','After'))
assert len(stills)==130 and len(audio)==24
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

assert (root/"Review.html").is_file(),root
if not args.preview:
    images={f"Frames/{name}" for name in stills}
    missing=sorted(p for p in images.union(movies,audio) if not (root/p).is_file())
    if missing:raise FileNotFoundError(f"Missing {len(missing)} release files: "+", ".join(missing))
    for i,file in enumerate(movies):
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
        if args.preview and url.lower().endswith(".jpg"):
            name=Path(unquote(urlsplit(url).path)).name
            if name not in stills:errors.append("Unknown still: "+name)
            prefix,suffix=name.split("_",1)
            if suffix=="seam.jpg":suffix="door.jpg"
            hall=suffix[:-6] in angles[1:]
            candidate=here/(("Hall" if hall else "")+prefix+"157")/suffix
            fallback=here/(("Hall" if hall else "")+"Before157")/suffix
            return route.fulfill(path=candidate if candidate.is_file() else fallback,content_type="image/jpeg")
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
        available=angles+(special if i==0 else [])
        assert loc("#angles button:visible").count()==len(available)
        for key in available:
            click(f'[data-view="{key}"]')
            filename=key+("" if key in special else c)+".jpg"
            pair("Before_"+filename,"After_"+filename)
    assert checked==stills,sorted(stills-checked)
    pick(0)
    click('[data-view="head"]')
    page.keyboard.press("ArrowRight")
    pair("Before_front01.jpg","After_front01.jpg")
    click('[data-view="door"]')
    page.keyboard.press("ArrowLeft")
    pair("Before_door00.jpg","After_door00.jpg")
    click("#prev")
    pair("Before_door11.jpg","After_door11.jpg")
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
        for tab in ("sound","film","photo"):
            section(tab)
            layout(width)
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
    assert "程序合成" in loc("#listen").inner_text()
    assert loc("#motion").is_visible()
    assert page.evaluate("motionData.length===12 && motionData.every(pair=>pair.length===2 && pair.every(samples=>samples.length===694 && samples[38]===0 && samples[39]===0))")
    player=loc("#audio")
    play_audio=all((root/f).is_file() for f in audio)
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
                with (root/f"Reports/Telemetry/{prefix}_motion{c}.csv").open(encoding="utf-8-sig") as file:
                    samples=list(csv.DictReader(file))
                expected=[round((float(d[x])-float(samples[19][x]))*10000) for d in samples for x in ("tilt","lean")]
                assert page.evaluate(f"motionData[{i}][{k}]")==expected
                heard.add(name)
    if play_audio:
        assert heard==audio
        pick(0)
        player.evaluate("v=>{v.pause();v.currentTime=129/30}")
        page.wait_for_function("()=>document.querySelector('#roll').textContent==='左倾 0.37°'")
        player.evaluate("v=>v.currentTime=169/30")
        page.wait_for_function("()=>document.querySelector('#roll').textContent.includes('右倾')")
        player.evaluate("v=>v.currentTime=231/30")
        page.wait_for_function("()=>document.querySelector('#pitch').textContent.includes('点头')")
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
        if i==2:assert all(key in loc("#description").inner_text() for key in ("812 GTS","RALLY HATCH","GMS 4×4","加速与制动","游戏实声"))
        if not args.preview:
            video.evaluate("v=>{v.muted=true;return v.play()}")
            page.wait_for_function("()=>document.querySelector('video').currentTime>.25",timeout=15000)
            print(name,video.evaluate("v=>[v.duration,v.videoWidth,v.videoHeight]"))
    section("photo")
    assert loc("#movie").evaluate("v=>v.paused")
    assert not errors,errors
    browser.close()
print("PASS", "PREVIEW ONLY, image fixtures, movies not played" if args.preview else
      "RELEASE, 130 decoded JPEGs, three videos with audio",
      "| 12 cars, 65 pairs,",len(heard),"WAVs and 30 Hz motion checked, keyboard, mouse, touch, 12 widths")
