"""Çalışan uygulamadan README için gerçek ekran görüntüleri alır; veri değiştirmez."""
from datetime import date, timedelta
from pathlib import Path
import json, os
from playwright.sync_api import sync_playwright
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'docs'/'ekran-goruntuleri'
OUT.mkdir(parents=True,exist_ok=True)
BASE=os.environ.get('PATI_URL','http://localhost:5080')
def open_day():
    # Klinik pazar günleri kapalı: yarından başlayarak ilk açık günü seç.
    day=date.today()+timedelta(days=1)
    while day.weekday()==6: day+=timedelta(days=1)
    return day.isoformat()
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('CHROME_PATH','C:/Program Files/Google/Chrome/Application/chrome.exe'),headless=True)
    page=browser.new_page(viewport={'width':1440,'height':1050},device_scale_factor=1)
    def shot(name):
        page.screenshot(path=str(OUT/(name+'.png')),full_page=True)
    def login(email,password):
        page.goto(BASE+'/Account/Login')
        page.locator('#Email').fill(email);page.locator('#Password').fill(password)
        page.get_by_role('button',name='Giriş yap').click();page.wait_for_url(BASE+'/')
    page.goto(BASE+'/Account/Login');shot('01-giris')
    page.goto(BASE+'/Account/Register');shot('02-kayit')
    login('uye@patitakip.local','Pati123!');shot('03-uye-paneli')
    for route,name in [('Pets','04-hayvanlar'),('PetDetails/1','05-hayvan-detayi'),('Vaccines','06-asilar'),('Appointments','07-randevular')]:
        assert page.goto(BASE+'/Portal/'+route).status==200
        shot(name)
    page.goto(BASE+'/Portal/AppointmentForm');page.locator('#ServiceId').select_option('1');page.locator('#appointment-date').fill(open_day());page.locator('#load-slots').click();page.wait_for_function("document.querySelector('#slot-message').textContent.includes('uygun seçenek')");shot('08-uygun-saatler')
    page.goto(BASE+'/Portal/Mcp');page.locator('#ask-vaccine').click();page.wait_for_selector('#vaccine-answer:visible');shot('19-klinik-asistani')
    page.goto(BASE+'/Portal/Mcp');page.locator('#teknik summary').click();page.locator('#discover').click();page.wait_for_function("document.querySelector('#mcp-state').textContent.includes('5 gerçek araç')");shot('09-mcp-arac-kesfi')
    page.locator('#call').click();page.wait_for_function("document.querySelector('#mcp-log').textContent.includes('Karma')");assert not page.locator('#mcp-error').inner_text();shot('10-mcp-asi-cagrisi')
    (ROOT/'docs'/'mcp-gercek-oturum.txt').write_text(page.locator('#mcp-log').inner_text(),encoding='utf-8')
    page.set_viewport_size({'width':390,'height':844});page.goto(BASE+'/');assert page.evaluate('document.documentElement.scrollWidth<=innerWidth');shot('11-mobil')
    page.close();page=browser.new_page(viewport={'width':1440,'height':1050});login('b241210059@sakarya.edu.tr','sau');shot('12-yonetici-paneli')
    for route,name in [('Services','13-hizmetler'),('Vets','14-veterinerler'),('Clinic','15-klinik'),('Hours','16-calisma-saatleri'),('Reports','17-rest-raporlari')]:
        assert page.goto(BASE+'/Portal/'+route).status==200
        if route=='Reports':page.wait_for_function("document.querySelector('#report-status').textContent.includes('hizmet grubu')")
        shot(name)
    page.close();page=browser.new_page(viewport={'width':1440,'height':1050});login('veteriner@patitakip.local','Pati123!');page.goto(BASE+'/Portal/AppointmentDetails/2');shot('18-veteriner-randevu')
    browser.close()
print(json.dumps({'screenshots':[f.name for f in sorted(OUT.glob('*.png'))]},ensure_ascii=False))
