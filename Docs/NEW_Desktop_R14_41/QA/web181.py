"""Check the unpacked NEW R14.41 review. Run with a local Chrome and Playwright.
Usage: python -B web181.py [path-to-review-folder]
"""
from pathlib import Path
import sys,math,re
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
    data=page.evaluate('window.review181')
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
    cover=data.get('hero') or 'Frames/NewFront.png'
    assert loaded('#cover')==[cover]
    loaded('main .preview img')
    assert page.locator('.group').count()==len(groups)
    count=0
    for j,g in enumerate(groups):
        q='#gallery'+str(j+1)
        for k,item in enumerate(g['items']):
            click(q+' .switch button',k)
            actual=loaded(q+' .preview img')
            assert actual==[item['old'],item['new']],item
            count+=1
    viewers=page.locator('main figure')
    assert viewers.count()==len(groups)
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
    rowcount=chartrows=0
    plots=[t for t in tables if t.get('chart') is True]
    plain=[t for t in tables if t.get('chart') is not True]
    assert page.locator('#gpu .plot').count()==len(plots)
    def value(x):
        if x is None:return None
        v=re.sub(r'\s*(?:ms|毫秒)$','',str(x).strip(),flags=re.I)
        if not v:return None
        try:f=float(v)
        except ValueError:return None
        return f if f>=0 and math.isfinite(f) else None
    for j,t in enumerate(plots+plain):
        tab=page.locator('table').nth(j)
        chart=j<len(plots)
        cols=len(t['columns'])
        if chart:
            assert cols in (3,4),t['columns']
            cols=max([cols]+[len(row) for row in t['rows']])
            plot=page.locator('#gpu .plot').nth(j)
            assert plot.locator('.graph').count()==len(t['rows'])
            values=[[value(x) for x in row[1:3]] for row in t['rows']]
            highest=max([0]+[x for pair in values for x in pair if x is not None])
            for index,pair in enumerate(values):
                g=plot.locator('.graph').nth(index)
                bars=g.locator('.fill').evaluate_all('nodes=>nodes.map(n=>parseFloat(n.style.width))')
                assert len(bars)==2 and len(pair)==2
                for actual,x in zip(bars,pair):
                    expected=100*x/highest if x is not None and highest>0 else 0
                    assert abs(actual-expected)<.0002,(actual,expected)
                if None not in pair:
                    style='lower' if pair[1]<pair[0] else 'higher' if pair[1]>pair[0] else ''
                    assert style in g.locator('.delta').get_attribute('class')
                if len(t['rows'][index])==4 and t['rows'][index][3]:
                    assert g.locator('.memo').text_content()==str(t['rows'][index][3])
            chartrows+=len(values)
            for mode in (1,2,0):
                plot.locator('.order button').nth(mode).evaluate('b=>b.click()')
                def score(index):
                    old,new=values[index]
                    if mode==0:return -index
                    if new is None or (mode==2 and old is None):return -math.inf
                    return new if mode==1 else new-old
                expected=[str(t['rows'][idx][0]) for idx in sorted(range(len(values)),key=score,reverse=True)]
                assert plot.locator('.graph .name').all_text_contents()==expected
            click('#gpu summary',j)
            assert tab.is_visible()
        assert cols==tab.locator('th').count() and cols
        assert len(t['rows'])==tab.locator('tbody tr').count()
        for row in t['rows']:assert len(row)==cols or (chart and cols==4 and len(row)==3),row
        rowcount+=len(t['rows'])
    for dest in page.locator('a[href]').evaluate_all('a=>a.map(e=>e.getAttribute("href"))'):
        if dest.startswith('#'):
            assert page.locator(dest).count()==1,dest
        else:local(dest)
    for width in (320,375,390,640,768,1024,1440,1920):
        page.set_viewport_size({"width":width,"height":890})
        dims=page.evaluate("""()=>[document.documentElement.scrollWidth,innerWidth,
           [...document.querySelectorAll('td,button,.preview,.graph')].filter(x=>x.scrollWidth>x.clientWidth+3).map(x=>x.tagName)]""")
        assert dims[0]<=dims[1]+1 and not dims[2],(width,dims)
        if groups and width in (320,768,1440):
            click('#gallery1 .enlarge',0)
            assert page.locator('dialog').evaluate("e=>e.scrollWidth<=e.clientWidth+1")
            click('dialog .close',0)
    browser.close()
assert not errors,errors
print('NEW R14.41 passed.',len(seen),'unique images,',count,'pairs,',len(groups),'comparison sliders and magnifiers,',chartrows,'GPU items,',rowcount,'table rows, 8 viewport widths.')
