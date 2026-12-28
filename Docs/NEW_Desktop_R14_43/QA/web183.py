from pathlib import Path
from urllib.parse import unquote
import sys
from playwright.sync_api import sync_playwright
base=Path(__file__).resolve().parent.parent if len(sys.argv)==1 else Path(sys.argv[1]).resolve()
errors=[]
with sync_playwright() as pw:
 browser=pw.chromium.launch(channel='chrome',headless=True)
 page=browser.new_page(viewport={'width':1440,'height':960})
 page.on('pageerror',lambda e:errors.append(str(e)))
 page.on('request',lambda r:errors.append(r.url) if not r.url.startswith(('file:','data:')) else None)
 page.on('requestfailed',lambda r:errors.append(r.url+' '+str(r.failure)) if not(r.url.endswith('.mp4') and r.failure=='net::ERR_ABORTED') else None)
 page.set_default_timeout(12000)
 page.goto((base/'Review.html').as_uri(),wait_until='domcontentloaded')
 assert page.locator('#grid tbody tr').count()==12
 assert page.locator('#finish tbody tr').count()==5 and page.locator('#turns tbody tr').count()==3
 assert page.locator('#timing tbody tr').count()==6
 for k in ['early','vr','throttle','flip','rate']:
  page.locator('[data-pair='+k+']').evaluate('b=>b.click()')
  assert page.locator('#a').input_value()!=page.locator('#b').input_value()
 assert page.locator('#a option').count()==26
 page.locator('#go').evaluate('el=>el.click()')
 page.wait_for_function('Number(document.querySelector("#time").value)>650')
 page.locator('#go').evaluate('el=>el.click()')
 page.locator('#time').evaluate("el=>{el.value=256;el.dispatchEvent(new Event('input'))}")
 assert page.locator('#ms').inner_text()=='256 ms'
 for weather in ('wet','dry'):
  page.locator('#'+weather).evaluate('b=>b.click()')
  assert page.locator('#images button').count()==8
  for i in range(8):
   page.locator('#images button').nth(i).evaluate('b=>b.click()')
   assert page.locator('#plate').evaluate('async im=>{await im.decode();return im.naturalWidth>=1280}')
   for name in ('full','cabin'):
    pic=base/page.locator('#'+name).get_attribute('href')
    assert pic.is_file() and pic.stat().st_size>10000
 for href in page.locator('a[href]').evaluate_all("items=>items.map(a=>a.getAttribute('href'))"):
  if href.startswith('#'):assert page.locator(href).count()==1
  else:
   target=(base/unquote(href)).resolve()
   assert base in target.parents and target.is_file(),target
 for width in [320,375,390,640,768,1024,1440,1920]:
  page.set_viewport_size({'width':width,'height':960})
  assert page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'),width
  if width==1440 and 'preview' in sys.argv:
   page.locator('[data-pair=early]').evaluate('b=>b.click()')
   page.screenshot(path='Review183.png')
 v=page.locator('video')
 page.wait_for_function("document.querySelector('video').readyState>=1")
 assert v.evaluate('el=>el.duration')==18
 v.evaluate('el=>{el.muted=true;el.currentTime=3.1;return el.play()}')
 page.wait_for_function("document.querySelector('video').currentTime>=3.55")
 assert v.evaluate('el=>!el.error&&el.videoWidth==1440&&el.videoHeight==1024')
 v.evaluate('el=>{el.currentTime=17.6;return el.play()}')
 page.wait_for_function("document.querySelector('video').ended")
 browser.close()
assert not errors,errors
print('Passed 8 layouts, 5 charts presets, 26 input traces, 12 cars, 5 races, 16 pairs of cameras, 18 s playback, local resources')
