from pathlib import Path
import csv,json,sys
d=Path(__file__).resolve().parent
d=d.parent if d.name=="QA" else d.parents[1]/"VR_Art/R14_34_NEW"
def table(n):return list(csv.DictReader((d/'Reports'/(n+'174.csv')).read_text('utf-8-sig').splitlines()))
data=dict(tiers=table('Tiers'),gpu=table('GPU'),bridge=table('Bridge'))
assert len(data['gpu'])==2 and len(data['tiers'])==12 and len(data['bridge'])>=12
js='window.lab174='+json.dumps(data,ensure_ascii=False,separators=(',',':'))+';\n'
if '--check' not in sys.argv:(d/'data.js').write_bytes(js.encode())
assert (d/'data.js').read_text('utf-8')==js
from playwright.sync_api import sync_playwright
errors=[]
with sync_playwright() as p:
 b=p.chromium.launch(channel='chrome',headless=True)
 page=b.new_page(viewport={"width":1440,"height":910})
 page.on('pageerror',lambda err:errors.append(str(err)))
 page.on('requestfailed',lambda req:errors.append(req.url))
 page.goto((d/'Review.html').as_uri())
 def valid():
  page.wait_for_function("Array.from(document.images).every(x=>!x.getAttribute('src')||x.complete&&x.naturalWidth>0)",timeout=10000)
  assert page.locator('.fault:visible').count()==0
 valid()
 for name in ['bodyPoses','reflectMode','roadPoses','tierMode','conditions','percentiles']:
  buttons=page.locator('#'+name+' button');assert buttons.count(),name
  for j in range(buttons.count()):
   buttons.nth(j).evaluate('el=>el.click()');valid()
 assert page.locator('#gpuRows tr').count()==2
 assert page.locator('#mounts tr').count()==12
 assert page.locator('#road .rightImage').get_attribute('src')=='Frames/NewGrid.png'
 assert page.locator('#timing .horizontal').count()==7
 for width in [390,800,1366]:
  page.set_viewport_size({'width':width,'height':850});valid()
  assert page.evaluate('document.documentElement.scrollWidth<=innerWidth+1')
 for href in page.locator('a[href]').evaluate_all("a=>a.map(x=>x.getAttribute('href'))"):
  if href and not href.startswith('#'):assert (d/href).is_file(),href
 b.close()
assert not errors,errors
print('Review verified via headless Chrome, all image modes and 3 viewport widths.')
