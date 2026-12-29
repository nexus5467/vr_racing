"""Inspect local Coach191.html with Playwright (Chrome channel), no network."""
import sys
from pathlib import Path
from playwright.sync_api import sync_playwright
dest=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else Path(__file__).with_name('Coach191.html').resolve()
with sync_playwright() as p:
 browser=p.chromium.launch(channel='chrome',headless=True)
 pg=browser.new_page(viewport=dict(width=1180,height=900))
 errors=[]
 pg.on('pageerror',lambda e:errors.append(str(e)))
 pg.on('request',lambda r: errors.append(r.url) if not r.url.startswith('file:') else None)
 pg.goto(dest.as_uri())
 pg.wait_for_timeout(300)
 assert not errors,errors
 def drawn():
  pg.wait_for_function('!scheduled')
  return pg.evaluate("()=>{let c=document.querySelector('canvas'), d=c.getContext('2d').getImageData(0,0,c.width,c.height).data,n=0;for(let j=0;j<d.length;j+=16)if(d[j+1]>25)n++;return n}")
 if '--show' in sys.argv:
  import base64
  print(base64.b64encode(pg.screenshot(type='jpeg',quality=79)).decode())
  sys.exit(0)
 for width in [1440,1040,720,375,320]:
  pg.set_viewport_size(dict(width=width,height=900))
  assert pg.evaluate('document.documentElement.scrollWidth<=innerWidth'),width
  assert drawn()>190,width
  print('PASS layout',width)
 pg.set_viewport_size(dict(width=1180,height=900))
 for i in [0,1]:
  pg.locator('#vehicle button').nth(i).click()
  for j in range(5):
   pg.locator('#zone button').nth(j).click()
   r=[]
   for k in range(4):
    pg.locator('#mode button').nth(k).click()
    r.append(drawn());assert r[-1]>700,(i,j,k,r)
   print('PASS model,region,pixels/4',i,j,r)
 pg.locator('#mode button').first.click()
 pg.locator('canvas').focus()
 for key in ('ArrowRight','ArrowLeft','ArrowUp','ArrowDown','+','-','Home'):pg.keyboard.press(key)
 for j in (0,1,80):
  pg.locator('#gain').evaluate("(e,x)=>{e.value=x;e.dispatchEvent(new Event('input'))}",j)
  assert drawn()>600
 for f in [0,1,2]:
  pg.locator('#foot button').nth(f).click()
  for ang in (0,45,88):
   pg.locator('#grazing').evaluate("(e,x)=>{e.value=x;e.dispatchEvent(new Event('input'))}",ang)
   assert pg.locator('#chart polyline').count()==2 and 'NaN' not in pg.locator('#chart').inner_html()
 assert not errors,errors
 browser.close()
 print('PASS controls and optical responses')
