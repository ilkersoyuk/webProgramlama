"""Read-only visual acceptance and screenshots against running local app."""
from pathlib import Path
import os, json
from playwright.sync_api import sync_playwright
ROOT=Path(__file__).resolve().parents[1]
OUT=Path(os.environ.get("PATI_RENDER", ROOT/"docs"/"arayuz-kontrol")); OUT.mkdir(parents=True,exist_ok=True)
BASE=os.environ.get('PATI_URL','http://localhost:5080')
MODE=os.environ.get('VISUAL_MODE','check')
OUT.mkdir(exist_ok=True)
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path='C:/Program Files/Google/Chrome/Application/chrome.exe',headless=True)
    page=browser.new_page(viewport={'width':1440,'height':1000})
    errors=[]
    page.on('pageerror',lambda e: errors.append(str(e)))
    page.goto(BASE+'/Account/Login')
    page.screenshot(path=str(OUT/(MODE+'-login.png')),full_page=True)
    if MODE=='check':
        assert page.locator('.hero-illustration').count()==0,'Decorative generated illustration still present'
    page.locator('#Email').fill('uye@patitakip.local')
    page.locator('#Password').fill('Pati123!')
    page.get_by_role('button',name='Giriş yap').click()
    page.wait_for_url(BASE+'/')
    measures=[]
    for width,height in [(1440,1000),(820,1180),(390,844),(360,800)]:
        page.set_viewport_size({'width':width,'height':height})
        page.goto(BASE+'/')
        page.screenshot(path=str(OUT/(MODE+'-dashboard-'+str(width)+'.png')),full_page=True)
        measures.append(page.evaluate('({width:innerWidth,scrollWidth:document.documentElement.scrollWidth,main:document.querySelector(".main-content").getBoundingClientRect().toJSON()})'))
        if MODE=='check':
            assert page.locator('.hero').count()==0,'Dashboard must prioritize records, not a marketing hero'
            assert page.evaluate('document.documentElement.scrollWidth<=innerWidth'),f'Overflow at {width}'
            if width <= 800:
                menu = page.get_by_role('button', name='Menü')
                assert not page.locator('#portal-menu').is_visible()
                menu.click()
            assert page.locator('.nav-item').first.bounding_box()['height']>=44,'Navigation touch target too small'
            assert page.locator('.logout').is_visible(),'Mobile logout inaccessible'
    if MODE=='check':
        for route in ['/Account/Register','/Portal/Pets','/Portal/Vaccines','/Portal/Appointments','/Portal/AppointmentForm','/Portal/PetDetails/1','/Portal/Mcp']:
            page.goto(BASE+route)
            assert page.evaluate('document.documentElement.scrollWidth<=innerWidth'),f'Overflow: {route}'
        assert not errors,errors
    (OUT/(MODE+'-measurements.json')).write_text(json.dumps(measures,indent=2),encoding='utf-8')
    browser.close()
print('PASS: visual acceptance, responsive layout, navigation, JS errors' if MODE=='check' else 'Baseline captured')
