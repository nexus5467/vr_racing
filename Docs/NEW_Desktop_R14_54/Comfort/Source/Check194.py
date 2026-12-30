"""Optional headless UI checks for the offline replay. Requires playwright + Chrome."""
from playwright.sync_api import sync_playwright
from pathlib import Path
import sys

report = Path(sys.argv[1]).resolve() if len(sys.argv)>1 else Path(__file__).resolve().parents[1]/"Comfort194.html"
with sync_playwright() as p:
    browser=p.chromium.launch(channel="chrome", headless=True, args=["--disable-gpu","--disable-background-networking"])
    page=browser.new_page(viewport={"width":1366,"height":900})
    errors=[]
    page.on("pageerror",lambda e:errors.append(str(e)))
    page.goto(report.as_uri(),wait_until="load")
    assert not errors, errors
    assert "0.956" in page.locator("#low").inner_text()
    print(page.locator("#live").inner_text())
    count=page.evaluate("""()=>{
        let n=0,sel=document.getElementById("scenario");
        for(let item of sel.options){
            sel.value=item.value;sel.onchange();
            for(let hz of document.querySelectorAll("#hz button")){
                hz.click();
                for(let metric of document.querySelectorAll("#metric button")){
                    metric.click();
                    let slider=document.getElementById("scrub");
                    slider.value=slider.max;slider.oninput();
                    if(!document.getElementById("live").innerText.includes("6.0"))throw new Error(item.value);
                    n++;
                }
            }
        }
        return n;
    }""")
    assert count==180 and not errors,(count,errors)
    for w in (1366,768,390,320):
        page.set_viewport_size({"width":w,"height":880})
        page.select_option("#scenario","chain")
        page.locator("#scrub").press("Home")
        page.locator("#scrub").press("ArrowRight")
        assert page.locator("#scrub").input_value()=="1"
        page.locator("#plot").click(position={"x":125,"y":90})
        assert int(page.locator("#scrub").input_value())>2
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth"),w
        print(w,"overflow / slider / chart passed")
    assert not errors,errors
    print(count,"views checked")
    browser.close()
