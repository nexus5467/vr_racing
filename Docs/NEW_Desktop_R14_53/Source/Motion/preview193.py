"""Offline desktop and mobile QA for Coach193.html."""
import sys
from pathlib import Path
from playwright.sync_api import sync_playwright
dest=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else Path(__file__).with_name('Coach193.html').resolve()
with sync_playwright() as pw:
    chrome=pw.chromium.launch(channel='chrome',headless=True,args=['--disable-gpu'])
    page=chrome.new_page(viewport=dict(width=1120,height=920))
    issues=[]
    page.on("pageerror",lambda e:issues.append(str(e)))
    page.on('request',lambda r: issues.append(r.url) if not r.url.startswith('file:') else None)
    page.goto(dest.as_uri())
    page.wait_for_timeout(230)
    assert not issues,issues
    def drawn():
        page.wait_for_function("!scheduled")
        return page.evaluate("()=>{let n=0,c=document.querySelector('canvas'),p=c.getContext('2d').getImageData(0,0,c.width,c.height).data;for(let k=0;k<p.length;k+=16)n+=p[k+1]>30;return n}")
    def select(group,n):
        page.locator('#'+group+' button').nth(n).click()
    def move(name,val):
        page.locator('#'+name).evaluate("(el,x)=>{el.value=x;el.dispatchEvent(new Event('input'))}",val)
    if len(sys.argv)>2:
        path=Path(sys.argv[2])
        path.mkdir(exist_ok=True,parents=True)
        for k in [0,1,2]:
            select("style",k);drawn()
            page.screenshot(path=str(path/('Body'+str(k)+'.png')))
        page.locator("#schematic").evaluate("el=>el.scrollIntoView({block:'end'})")
        page.screenshot(path=str(path/'Glass.png'))
    for width in [1440,1040,720,375,320]:
        page.set_viewport_size(dict(width=width,height=900))
        assert page.evaluate('document.documentElement.scrollWidth<=innerWidth'),width
        assert drawn()>900,width
        print('PASS layout',width)
    page.set_viewport_size(dict(width=920,height=700))
    for car in [0,1]:
        select('car',car)
        for side in [0,1]:
            select('side',side)
            for near in ['near','aft','reset']:
                page.click('#'+near)
                counts=[]
                for mode in [0,1,2,3]:
                    select('style',mode)
                    counts.append(drawn())
                    assert page.locator('#split').is_disabled()==(mode>=2)
                assert min(counts)>6500,counts
                print('PASS model,side,zoom,pixels/4',car,side,near,counts)
    select('style',0)
    for p in [0,100,42]:
        move('split',p);move('phase',p-50)
        assert drawn()>6000
    page.focus('#scan')
    for key in ('ArrowRight','ArrowLeft','ArrowUp','ArrowDown','+','-','Home'):
        page.keyboard.press(key)
    for area in (0,1):
        select('zone',area)
        assert page.locator('#angles tr').count()==5
        assert ('门后半' if area else '门前半') in page.locator('#scope').inner_text()
    assert page.locator('#angles tr').count()==5
    assert page.locator('#results tr').count()==5
    assert 'undefined' not in page.locator('body').inner_text()
    for angle in range(11):
        move('angle',angle)
        assert page.locator('#schematic polyline').count()==2 and 'NaN' not in page.locator('#schematic').inner_html()
        value=lambda x:float(page.locator('#'+x).inner_text().split()[0])
        for coord in [0,1,15,25,50,87,100]:
            move('coord',coord)
            assert abs(value('newmm'))<=7.47 and abs(value('oldmm'))<=14
            if coord==50:assert abs(value('newmm'))<.001
            assert 'NaN' not in page.locator('#status').inner_text()
        ver=page.locator('#atm').inner_text()
        print('PASS optical angle',ver, 'at rim',value('newmm'))
    assert not issues,issues
    chrome.close()
    print('PASS local resources, controls and optical responses')
