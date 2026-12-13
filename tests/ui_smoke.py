"""Gerçek Chrome UI testi. Gereksinim: pip install playwright; Chrome kurulu."""
from datetime import date, timedelta
from playwright.sync_api import sync_playwright
import os,uuid
NAME='UI Pati '+uuid.uuid4().hex[:8]
BASE=os.environ.get('PATI_URL','http://localhost:5080')
CHROME=os.environ.get('CHROME_PATH','C:/Program Files/Google/Chrome/Application/chrome.exe')
def open_day():
    # Klinik pazar günleri kapalı: yarından başlayarak ilk açık günü seç.
    day=date.today()+timedelta(days=1)
    while day.weekday()==6: day+=timedelta(days=1)
    return day.isoformat()
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=CHROME,headless=True)
    page=browser.new_page(viewport={'width':1440,'height':1000})
    errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    page.goto(BASE+'/Account/Login')
    page.wait_for_function("typeof $.validator.unobtrusive==='object'")
    posts=[];page.on('request',lambda r:posts.append(r.url) if r.method=='POST' else None)
    page.get_by_role('button',name='Giriş yap').click()
    assert not posts,'Invalid form submitted to server instead of client validation'
    assert page.locator('.field-validation-error').count()>0,'Client validation missing'
    page.locator('#Email').fill('uye@patitakip.local');page.locator('#Password').fill('Pati123!');page.get_by_role('button',name='Giriş yap').click();page.wait_for_url(BASE+'/')
    # Cookie writes require anti-forgery; a fake Bearer header must never bypass it.
    assert page.request.post(BASE+'/api/pets',data={'name':'CSRF','species':'Kedi','breed':'Tekir','birthDate':'2024-01-01','weight':3}).status==400
    assert page.request.post(BASE+'/api/pets',headers={'Authorization':'Bearer invalid'},data={'name':'CSRF','species':'Kedi','breed':'Tekir','birthDate':'2024-01-01','weight':3}).status==401
    for route in ['/Portal/Pets','/Portal/Vaccines','/Portal/Appointments','/Portal/Services','/Portal/Vets','/Portal/PetForm','/Portal/VaccineForm','/Portal/AppointmentForm','/Portal/PetDetails/1','/Portal/AppointmentDetails/1']:
        response=page.goto(BASE+route);assert response.status==200,(route,response.status);assert page.locator('h1').count()>0
    page.goto(BASE+'/Portal/AppointmentForm');page.locator('#ServiceId').select_option('1');page.locator('#appointment-date').fill(open_day());page.locator('#load-slots').click();page.wait_for_function("document.querySelector('#slot-message').textContent.includes('uygun seçenek')")
    page.locator('.slot').first.click();assert page.locator('#VeterinarianId').input_value()!=''
    page.goto(BASE+'/Portal/Mcp');page.locator('#teknik summary').click();page.locator('#discover').click();page.wait_for_function("document.querySelector('#mcp-state').textContent.includes('5 gerçek araç')")
    page.locator('#call').click();page.wait_for_function("document.querySelector('#mcp-log').textContent.includes('Karma')")
    assert page.locator('#mcp-error').inner_text()==''
    # UI create/edit/delete: forms, cookie, anti-forgery, model binding and server rules.
    page.goto(BASE+'/Portal/PetForm');page.locator('#Name').fill(NAME);page.locator('#Species').select_option('Kedi');page.locator('#Breed').select_option('Tekir');page.locator('#Weight').fill('3.25');page.get_by_role('button',name='Kaydet',exact=False).click();page.wait_for_url('**/Portal/Pets')
    card=page.locator('article').filter(has=page.get_by_role('heading',name=NAME,exact=True));assert card.is_visible()
    card.get_by_role('link',name='Düzenle').click();page.locator('#Weight').fill('3.5');page.get_by_role('button',name='Kaydet',exact=False).click();page.wait_for_url('**/Portal/Pets');assert '3,5 kg' in card.inner_text()
    card.get_by_role('button',name='Sil',exact=True).click();dialog=page.get_by_role('dialog');assert dialog.get_by_role('heading',name=NAME+' silinsin mi?').is_visible();dialog.get_by_role('button',name='Sil',exact=True).click();page.wait_for_url('**/Portal/Pets');assert card.count()==0
    page.set_viewport_size({'width':390,'height':844});page.goto(BASE+'/');assert page.evaluate('document.documentElement.scrollWidth<=window.innerWidth'), 'Mobile overflow'
    assert not errors,errors
    page.set_viewport_size({'width':1440,'height':1000})
    # Fresh admin browser context.
    admin=browser.new_page(viewport={'width':1440,'height':1000});admin.goto(BASE+'/Account/Login');admin.locator('#Email').fill('b241210059@sakarya.edu.tr');admin.locator('#Password').fill('sau');admin.get_by_role('button',name='Giriş yap').click();admin.wait_for_url(BASE+'/')
    for route in ['/Portal/Clinic','/Portal/Hours','/Portal/Reports','/Portal/ServiceForm','/Portal/VetForm','/Portal/HourForm','/Portal/ClinicForm']:
        response=admin.goto(BASE+route);assert response.status==200,(route,response.status)
    admin.goto(BASE+'/Portal/Reports');admin.wait_for_function("document.querySelector('#report-status').textContent.includes('hizmet grubu')")
    vet=browser.new_page();vet.on('pageerror',lambda e:errors.append(str(e)));vet.goto(BASE+'/Account/Login');vet.locator('#Email').fill('veteriner@patitakip.local');vet.locator('#Password').fill('Pati123!');vet.get_by_role('button',name='Giriş yap').click();vet.wait_for_url(BASE+'/');vet.goto(BASE+'/Portal/AppointmentDetails/2')
    vet.locator('#Status').select_option('Onaylandi');vet.get_by_role('button',name='Kararı kaydet').click();vet.wait_for_load_state();assert 'Onaylandı' in vet.locator('.pill').first.inner_text()
    vet.locator('#Status').select_option('Tamamlandi');vet.get_by_role('button',name='Kararı kaydet').click();assert vet.locator('#Notes').evaluate('element => element.validity.valueMissing');assert 'Onaylandı' in vet.locator('.pill').first.inner_text()
    vet.locator('#Notes').fill('Chrome testi: muayene tamamlandı.');vet.get_by_role('button',name='Kararı kaydet').click();vet.wait_for_load_state();assert 'Tamamlandı' in vet.locator('.pill').first.inner_text();assert 'Chrome testi' in vet.locator('.notes').inner_text();assert not errors,errors
    browser.close();print('PASS: Chrome login, client validation, all MVC pages, real REST slot/report UI, real MCP page, pet form CRUD, mobile width')
