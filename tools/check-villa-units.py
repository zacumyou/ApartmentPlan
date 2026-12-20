"""Check the compiled villa sliders in the existing interactive preview."""
import os
from pathlib import Path
from subprocess import run
from tempfile import TemporaryDirectory
from playwright.sync_api import sync_playwright

def checker(name):
    source = Path("ui/units", name + ".cjs").read_text(encoding="utf8")
    return "(" + source.split("module.exports",1)[1].split("=",1)[1].strip().rstrip(";") + ")"

with TemporaryDirectory() as tmp, sync_playwright() as pw:
    html = Path(tmp, "villa.html")
    browser = pw.chromium.launch()
    page = browser.new_page(viewport={"width": 1280, "height": 1080})
    for lang in ("ko-KR", "en-US"):
        run(["node", "tools/build-interactive.cjs"], check=True,
            env=dict(os.environ, AP_PREVIEW_LANG=lang, AP_UNIT_PREVIEW=str(html)))
        page.goto(html.as_uri())
        rotation = page.locator('[role=slider][aria-valuemax="360"]')
        rotation.wait_for(timeout=8000)
        assert rotation.get_attribute("aria-valuemin") == "0"
        sliders = page.locator('[role=slider]:not([aria-valuemax="360"])')
        sliders.nth(4).wait_for(timeout=8000)
        page.evaluate("document.documentElement.style.fontSize='1.25px'")
        values = page.locator("[role=slider] [data-ui-quantity]")
        assert values.count() == 6
        values.evaluate_all(checker("check-layout"))
        for slider in page.locator("[role=slider]").all():
            slider.evaluate(checker("check-displayed"), {})
        assert sliders.nth(1).get_attribute("aria-valuenow") == "0.8"
        page.locator('[role=progressbar]').first.wait_for(state="hidden",timeout=5000)
        assert page.locator('input[aria-label="'+rotation.get_attribute('aria-label')+'"]').count()==0
        rotation.press("End")
        assert rotation.get_attribute("aria-valuenow")=="360"
        rotation.press("ArrowLeft")
        assert rotation.get_attribute("aria-valuenow")=="359"
        rotation.press("Home")
        overflow = sliders.nth(3)
        assert overflow.get_attribute("aria-valuenow") == "0"
        overflow.press("ArrowRight")
        page.locator('[role=slider][aria-valuenow="0.1"]').first.wait_for(timeout=1500)
        sliders.nth(1).press("ArrowRight")
        page.locator('[role=slider][aria-valuenow="0.9"]').first.wait_for(timeout=1500)
    browser.close()
