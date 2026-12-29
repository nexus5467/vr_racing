"""Check the self-contained response inspector with Playwright and Chrome."""
from pathlib import Path
import argparse
from playwright.sync_api import sync_playwright
p=argparse.ArgumentParser()
p.add_argument('file',type=Path,nargs='?',default=Path(__file__).with_name('Response193.html'))
p.add_argument('--screenshot',type=Path)
p.add_argument('--strict',action='store_true')
a=p.parse_args()
errors=[]
with sync_playwright() as pw:
 browser=pw.chromium.launch(channel='chrome',headless=True)
 page=browser.new_page(viewport={'width':1250,'height':960},device_scale_factor=1.0)
 page.on('pageerror',lambda e:errors.append(str(e)))
 page.on('requestfailed',lambda r:errors.append(r.url))
 page.goto(a.file.resolve().as_uri())
 assert not errors,errors
 count=page.locator('#course option').count()
 print('runs',count)
 assert count>0
 if a.strict:assert count==12
 checked=0
 for n in range(count):
  page.select_option('#course',index=n)
  assert page.locator('#summary tr').count()==2
  for actor in ['#b','#a']:
   page.click(actor)
   assert page.locator(actor).get_attribute('aria-pressed')=='true'
   assert not page.locator('#readings').inner_text().count('NaN')
  for i in range(1,page.locator('#cuts button').count()):
   page.locator('#cuts button').nth(i).click()
   assert page.locator('#cuts button').nth(i).get_attribute('aria-pressed')=='true'
   page.click('#pump')
   page.click('#snap')
   assert '鳃盖' in page.locator('#readings').inner_text() and '排水' in page.locator('#cue').inner_text()
   assert page.evaluate("""()=>{let e=events.find(q=>q.button.getAttribute('aria-pressed')==='true');let col=25+4*actor;return series[+slider.value][col]===Math.max(...series.slice(e.i,e.i+31).map(q=>q[col]))}""")
   page.click('#sight')
   page.click('#snap')
   assert '主眼' in page.locator('#readings').inner_text()
   expected=page.evaluate("""()=>{let e=events.find(q=>q.button.getAttribute('aria-pressed')==='true');let col=18+4*actor;return series[+slider.value][col]===Math.max(...series.slice(e.i,e.i+31).map(q=>q[col]))}""")
   assert expected
   page.click('#body')
   assert '甩尾' in page.locator('#readings').inner_text()
   page.locator('#cursor').evaluate("q=>{q.value=q.min;q.dispatchEvent(new Event('input'))}")
   page.click('#snap')
   assert page.locator('#body').get_attribute('aria-pressed')=='true'
   page.click('#pump')
   checked+=1
 print('events',checked)
 if a.strict or page.locator('#frames').is_visible():
  shots=set()
  for action in ('blinkEye','openEye','primaryJaw','companionJaw'):
   page.click('#'+action)
   assert page.locator('#'+action).get_attribute('aria-pressed')=='true'
   shots.add(page.locator('#detail').evaluate("async im=>{await im.decode();if(im.naturalWidth!==1440)throw Error('resolution');return im.src.length}"))
  assert len(shots)==4
  print('PASS four runtime frames')
 for width in (320,375,720,768,1440):
  page.set_viewport_size({'width':width,'height':984})
  page.wait_for_function("document.documentElement.scrollWidth<=innerWidth")
  assert page.locator('canvas').evaluate("e=>e.width>150&&e.height>170")
  print('PASS width',width)
 if a.screenshot:
  page.locator('#cuts button').nth(1).click()
  page.screenshot(path=str(a.screenshot))
 browser.close()
assert not errors,errors
print('PASS capture events, chart modes, selection and peak lookup')
