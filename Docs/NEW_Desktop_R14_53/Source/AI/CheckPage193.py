"""Check local interactive charts without network access."""
from pathlib import Path
from playwright.sync_api import sync_playwright
import sys
p=Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).with_name('Duel193.html')
with sync_playwright() as w:
 browser=w.chromium.launch(channel='chrome',headless=True,args=['--disable-gpu'])
 page=browser.new_page(viewport={'width':1440,'height':940},offline=True)
 errors=[]
 page.on('pageerror',lambda error:errors.append(str(error)))
 page.on('requestfailed',lambda request:errors.append(request.url))
 page.goto(p.resolve().as_uri())
 assert not errors,errors
 count=page.locator('#race option').count()
 assert count==(11 if p.name=='Duel193.html' else count) and count>0
 assert page.locator('#zones button').count()==9
 assert page.locator('#rows tr').count()==count
 for n in range(count):
  page.select_option('#race',index=n)
  for i in range(9):
   page.locator('#zones button').nth(i).evaluate('b=>b.click()')
   page.locator('#cursor').evaluate("e=>{e.value=e.max;e.dispatchEvent(new Event('input'))}")
   assert '米' in page.locator('#focus').inner_text()
   assert page.locator('#paths #pin').count()==1
   assert page.locator('#near path').count()>=1
   side=page.locator('#beside')
   if side.is_enabled():
    side.evaluate('b=>b.click()')
    assert '辆车' in page.locator('#nearNote').inner_text()
 for i in range(5):
  page.select_option('#step',index=i)
  assert page.locator('#caseRows tr').count()==4 and '秒' in page.locator('#caseNote').inner_text()
 assert '回正' in page.locator('#release').inner_text()
 for i in range(4):
  page.locator('#keyframe button').nth(i).evaluate('b=>b.click()')
  assert ('漂移进攻中','漂移进攻中','已达标','已收手')[i] in page.locator('#delta').inner_text()
 assert '4.90' in page.locator('#delta').inner_text()
 for width in [1440,1024,720,375,320]:
  page.set_viewport_size({'width':width,'height':900})
  page.evaluate("window.dispatchEvent(new Event('resize'))")
  assert page.evaluate('document.documentElement.scrollWidth<=innerWidth'),width
  assert page.locator('#raceGap path').count()>=10
  assert page.evaluate("Array.from(document.querySelectorAll('svg')).every(s=>!s.outerHTML.includes('NaN'))")
  if len(sys.argv)>2 and width in (1440,375):
   page.locator('#exit').screenshot(path=str(Path(sys.argv[2])/('Pass193_'+str(width)+'.png')))
 assert not errors,errors
 print(count,'races × 9 route windows, 5 simulation steps, 4 drift milestones, 5 viewport sizes OK')
 browser.close()
