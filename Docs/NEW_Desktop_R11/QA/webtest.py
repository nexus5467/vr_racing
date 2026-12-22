from pathlib import Path
from playwright.sync_api import sync_playwright
f=Path('../../VR_Art/R11_NEW/Review.html').resolve()
with sync_playwright() as p:
 b=p.chromium.launch(channel='chrome',headless=True)
 for w in [1450,390]:
  pg=b.new_page(viewport={'width':w,'height':930})
  errors=[]
  pg.on('pageerror',lambda e:errors.append(str(e)))
  pg.on('requestfailed',lambda req:errors.append(req.url.split('/')[-1]+' '+req.failure) if 'ERR_ABORTED' not in req.failure else None)
  pg.set_default_timeout(6000)
  pg.goto(f.as_uri(),wait_until="domcontentloaded")
  assert not errors,errors
  assert pg.locator('#cars button').count()==20
  assert pg.evaluate("document.documentElement.scrollWidth<=innerWidth"),w
  for n in range(20):
   pg.locator('#cars button').nth(n).evaluate('e=>e.click()')
   for j in range(3):
    pg.locator('#mode button').nth(j).evaluate('e=>e.click()')
    pg.eval_on_selector('#primary','e=>e.decode()')
    assert pg.eval_on_selector('#primary','e=>e.naturalWidth===1280&&e.naturalHeight===720')
  for j in range(8):
   pg.locator('#angle').select_option(index=j)
   pg.evaluate('()=>Promise.all(Array.from(document.images).map(i=>i.decode()))')
  for j,length in enumerate([40,60,60,15]):
   pg.locator('#playlist button').nth(j).evaluate('e=>e.click()')
   pg.wait_for_function("document.querySelector('video').readyState>=1")
   assert pg.eval_on_selector('video','e=>Math.round(e.duration)')==length
   pg.eval_on_selector('video','e=>{e.currentTime=2.5;e.muted=true;return e.play()}')
   pg.wait_for_function("document.querySelector('video').currentTime>2.6")
   pg.eval_on_selector('video','e=>e.pause()')
  pg.evaluate("display(0,0);movie(0);window.scrollTo(0,0)")
  pg.eval_on_selector('#primary','e=>e.decode()')
  pg.screenshot(path=f'review{w}.jpg')
  assert not errors,errors
  print(w,'20 x 3, 8 pairs, 4 films decoded and seeked')
  pg.close()
 b.close()
