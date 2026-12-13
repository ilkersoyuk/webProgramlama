"""Read-only, real-browser regression for the shared frontend across all roles."""
from pathlib import Path
import json, os
from playwright.sync_api import sync_playwright
ROOT=Path(__file__).resolve().parents[1]
BASE=os.environ.get('PATI_URL','http://localhost:5080')
OUT=Path(os.environ.get("PATI_RENDER", ROOT/"docs"/"arayuz-kontrol")); OUT.mkdir(parents=True,exist_ok=True)
results=[]
errors=[]
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path='C:/Program Files/Google/Chrome/Application/chrome.exe',headless=True)
    for role,email,password in [('uye','uye@patitakip.local','Pati123!'),('admin','b241210059@sakarya.edu.tr','sau'),('veteriner','veteriner@patitakip.local','Pati123!')]:
        context=browser.new_context(viewport={'width':1440,'height':1000},has_touch=True)
        page=context.new_page()
        page.on('pageerror',lambda e:errors.append(str(e)))
        page.goto(BASE+'/Account/Login')
        if role=='uye':
            for route in ['/Account/Login','/Account/Register']:
                page.goto(BASE+route)
                for width in [1440,820,390,360]:
                    page.set_viewport_size({'width':width,'height':900})
                    assert page.evaluate('document.documentElement.scrollWidth<=innerWidth'),(route,width)
                    page.screenshot(path=str(OUT/('auth-'+route.split('/')[-1]+'-'+str(width)+'.png')),full_page=True)
        page.set_viewport_size({'width':1440,'height':1000})
        page.goto(BASE+'/Account/Login')
        page.locator('#Email').fill(email)
        page.locator('#Password').fill(password)
        page.get_by_role('button',name='Giriş yap').click()
        page.wait_for_url(BASE+'/')
        routes=['/','/Portal/Pets','/Portal/Appointments','/Portal/Vaccines','/Portal/Vets','/Portal/Services','/Portal/Mcp']
        if role=='uye': routes+=['/Portal/PetForm','/Portal/VaccineForm','/Portal/AppointmentForm','/Portal/PetDetails/1','/Portal/AppointmentDetails/1']
        if role=='admin': routes+=['/Portal/Clinic','/Portal/Hours','/Portal/Reports','/Portal/ClinicForm','/Portal/HourForm','/Portal/ServiceForm','/Portal/VetForm']
        for width in [1440,820,390,360]:
            page.set_viewport_size({'width':width,'height':900})
            for route in routes:
                response=page.goto(BASE+route)
                assert response.status==200,(role,route,response.status)
                if route=='/Portal/Reports':
                    page.wait_for_function("document.getElementById('report-status').textContent.includes('hizmet grubu')")
                assert page.evaluate('document.documentElement.scrollWidth<=innerWidth'),(role,route,width,'document overflow')
                if width <= 800:
                    assert not page.locator('.logout').is_visible() and page.get_by_role('button',name='Menü').is_visible(),(role,route,width,'menu')
                else:
                    assert page.locator('.logout').is_visible(),(role,route,width,'logout')
                if route=='/':
                    arrow=page.locator('.row-arrow').first
                    if arrow.count():
                        box=arrow.bounding_box()
                        assert box['width']>=44 and box['height']>=44,('Row detail touch target',width,box)
                results.append({'role':role,'width':width,'route':route,'status':response.status})
                if width in [1440,390] and (role=='admin' or route in ['/Portal/AppointmentForm','/Portal/Pets']):
                    page.screenshot(path=str(OUT/(role+'-'+route.strip('/').replace('/','-')+'-'+str(width)+'.png')),full_page=True)
        # Exercise the collapsed navigation via touch, including logout.
        page.set_viewport_size({'width':390,'height':844})
        page.goto(BASE+'/')
        page.get_by_role('button',name='Menü').tap()
        page.locator('a.nav-item[href="/Portal/Mcp"]').tap()
        page.wait_for_url(BASE+'/Portal/Mcp')
        page.get_by_role('button',name='Menü').tap()
        page.locator('.logout').tap()
        page.wait_for_url(BASE+'/Account/Login')
        context.close()
    browser.close()
assert not errors,errors
(OUT/'frontend-regression.json').write_text(json.dumps({'checks':results,'pageErrors':errors},indent=2),encoding='utf-8')
print(f'PASS: {len(results)} role/route/viewport checks; mobile touch navigation and logout; no JavaScript errors.')
