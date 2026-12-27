"""Check the unpacked NEW R14.40 review. Run with a local Chrome and Playwright.
Usage: python -B web180.py [path-to-review-folder]
"""
from pathlib import Path
import sys,json
from urllib.parse import unquote,urlsplit
from playwright.sync_api import sync_playwright
here=Path(__file__).resolve().parent
root=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else here.parent if here.name=='QA' else here
html=root/'Review.html'
assert html.is_file() and (root/'data.js').is_file()
seen=set()
errors=[]
def local(name):
    u=urlsplit(name)
    assert not u.scheme and not u.netloc and u.path,name
    f=(root/unquote(u.path)).resolve()
    assert root in f.parents and f.is_file() and f.stat().st_size>0,name
    return f
with sync_playwright() as pw:
    browser=pw.chromium.launch(channel="chrome",headless=True)
    page=browser.new_page(viewport={"width":1440,"height":960})
    page.set_default_timeout(8000)
    page.on("pageerror",lambda e:errors.append(str(e)))
    page.on("requestfailed",lambda r:errors.append("Failed "+r.url))
    page.on("request",lambda r:errors.append("Remote "+r.url) if urlsplit(r.url).scheme not in ('file','data') else None)
    page.goto(html.as_uri(),wait_until="load")
    assert not errors,errors
    data=page.evaluate('window.review180')
    assert isinstance(data,dict)
    tables=data.get('tables',[])
    groups=[g for g in data.get('groups',[]) if g.get('items')]
    def click(query,n):
        page.locator(query).nth(n).evaluate("b=>b.click()")
    def loaded(query):
        result=page.locator(query).evaluate_all("""async images=>Promise.all(images.map(async im=>{
            await im.decode();
            return [im.getAttribute("src"),im.naturalWidth,im.naturalHeight]
        }))""")
        for name,w,h in result:
            assert w>0 and h>0,(name,w,h)
            if name not in seen:local(name)
            seen.add(name)
        return [n for n,w,h in result]
    cover=data.get('hero') or 'Frames/NewN0_Pilot.jpg'
    assert loaded('#cover')==[cover]
    loaded('main .preview img')
    assert page.locator('#fleet button').count()==12
    for j,key in enumerate(('D','N')):
        click('#period button',j)
        loaded('#driver img')
        for k in range(12):
            click('#fleet button',k)
            loaded('#driver img')
            for t,m in enumerate((58,115,206,'Pilot')):
                click('#moment button',t)
                pair=loaded('#driver img')
                expected=[f'Frames/{v}{key}{k}_{m}.jpg' for v in ('Old','New')]
                assert pair==expected,(pair,expected)
    assert page.locator('.group').count()==len(groups)
    count=0
    for j,g in enumerate(groups):
        q='#gallery'+str(j+2)
        for k,item in enumerate(g['items']):
            click(q+' .switch button',k)
            actual=loaded(q+' .preview img')
            assert actual==[item['old'],item['new']],item
            count+=1
    viewers=page.locator('main figure')
    assert viewers.count()==1+len(groups)
    for i in range(viewers.count()):
        view=viewers.nth(i)
        s=view.locator('input')
        for j,v in enumerate(('100','50','0')):
            view.locator('.actions button').nth(j).evaluate('b=>b.click()')
            assert s.input_value()==v
            assert view.locator('.preview').evaluate('e=>e.style.getPropertyValue("--cut")')==v+'%'
        s.press('ArrowRight')
        assert s.input_value()=='1'
        view.locator('.enlarge').evaluate('b=>b.click()')
        assert page.locator('dialog').is_visible()
        assert loaded('dialog img')==view.locator('img').evaluate_all('l=>l.map(i=>i.getAttribute("src"))')
        assert page.locator('dialog .originals a').evaluate_all('l=>l.map(i=>i.getAttribute("href"))')==loaded('dialog img')
        click('dialog .actions button',1)
        page.keyboard.press('Escape')
        page.wait_for_function('''index=>!document.querySelector("dialog").open &&
               document.querySelectorAll("main input")[index].value==="50"''',arg=i)
    assert len(tables)==page.locator('table').count()
    rowcount=0
    for j,t in enumerate(tables):
        tab=page.locator('table').nth(j)
        assert len(t['columns'])==tab.locator('th').count() and t['columns']
        assert len(t['rows'])==tab.locator('tbody tr').count()
        for row in t['rows']:assert len(row)==len(t['columns']),row
        rowcount+=len(t['rows'])
    for dest in page.locator('a').evaluate_all('a=>a.map(e=>e.getAttribute("href"))'):
        if dest.startswith('#'):
            assert page.locator(dest).count()==1,dest
        else:local(dest)
    for width in (320,375,390,640,768,1024,1440,1920):
        page.set_viewport_size({"width":width,"height":890})
        dims=page.evaluate("""()=>[document.documentElement.scrollWidth,innerWidth,
           [...document.querySelectorAll('td,button,.preview')].filter(x=>x.scrollWidth>x.clientWidth+3).map(x=>x.tagName)]""")
        assert dims[0]<=dims[1]+1 and not dims[2],(width,dims)
        if width in (320,768,1440):
            click('#driver .enlarge',0)
            assert page.locator('dialog').evaluate("e=>e.scrollWidth<=e.clientWidth+1")
            click('dialog .close',0)
    browser.close()
assert not errors,errors
print('NEW R14.40 passed.',len(seen),'unique local images, 12 cars x 2 conditions x 4 views,',count,'additional pairs,',len(groups)+1,'dividers and magnifiers,',rowcount,'table rows, 8 viewport widths.')
