"""Real Chrome acceptance for the düzenle.txt shell on an isolated server."""
import os, pathlib
from playwright.sync_api import sync_playwright, expect

BASE = os.environ['PATI_URL']
OUT = pathlib.Path(os.environ['PATI_RENDER']) if 'PATI_RENDER' in os.environ else None

with sync_playwright() as p:
    browser = p.chromium.launch(executable_path='C:/Program Files/Google/Chrome/Application/chrome.exe')
    page = browser.new_page(viewport={'width': 1440, 'height': 900}, has_touch=True)
    errors = []
    page.on('pageerror', lambda error: errors.append(str(error)))
    page.goto(BASE + '/Account/Login')
    print('Before/after login form, story boxes:', page.locator('.auth-form').bounding_box(), page.locator('.auth-art').bounding_box())
    expect(page.locator('.auth-topics img')).to_have_count(3)
    expect(page.get_by_text('Ödev sunumu için demo')).to_be_visible()
    page.get_by_label('E-posta').fill('uye@patitakip.local')
    page.locator('#Password').fill('wrong')
    page.get_by_role('button', name='Şifreyi göster').click()
    expect(page.locator('#Password')).to_have_attribute('type', 'text')
    page.get_by_role('button', name='Şifreyi gizle').click()
    expect(page.locator('#Password')).to_have_attribute('type', 'password')
    page.locator('#Password').evaluate("e=>e.dispatchEvent(new KeyboardEvent('keydown',{modifierCapsLock:true,bubbles:true}))")
    expect(page.locator('#caps-lock')).to_be_visible()
    page.get_by_role('button', name='Giriş yap', exact=True).click()
    expect(page.locator('[data-valmsg-for=Password]')).to_contain_text('E-posta veya şifre hatalı.')
    page.locator('#Password').fill('Pati123!')
    page.locator('#login-form').evaluate("form => form.addEventListener('submit', () => { const b = form.querySelector('button[type=submit]'); sessionStorage.setItem('login-pending', String(b.disabled) + ':' + b.textContent); })")
    page.get_by_role('button', name='Giriş yap', exact=True).click()
    page.wait_for_url(BASE + '/')
    assert page.evaluate("sessionStorage.getItem('login-pending')") == 'true:Giriş yapılıyor…'
    expect(page.locator('nav[aria-label="Ana menü"] .nav-item img')).to_have_count(7)
    expect(page.locator('main section').first.get_by_role('heading', name='Sıradaki randevu')).to_be_visible()
    expect(page.locator('.page-head .eyebrow')).to_have_count(0)
    pet = page.locator('#dashboard-pet')
    options = pet.locator('option').evaluate_all('els => els.map(e=>e.value)')
    assert len(options) > 1
    for value in options[1:]:
        pet.select_option(value)
        assert page.locator('[data-dashboard-record]:visible').evaluate_all('(els,key)=>els.every(e=>e.dataset.pet===key)', value)
    pet.select_option('')
    page.reload()
    expect(page.locator('#dashboard-pet')).to_have_value('')
    if OUT:
        OUT.mkdir(parents=True, exist_ok=True)
        page.screenshot(path=str(OUT/'dashboard-1440.png'),full_page=True)
    for width in (360,390,768):
        page.set_viewport_size({'width':width,'height':900})
        for path in ('/','/Portal/Pets','/Portal/Appointments','/Portal/Vaccines','/Portal/Vets','/Portal/Services','/Portal/Mcp','/Portal/AppointmentForm'):
            response=page.goto(BASE+path)
            assert response.status==200, (path,response.status)
            assert page.evaluate('document.documentElement.scrollWidth===innerWidth'),(path,width)
            if OUT and width==390:
                page.screenshot(path=str(OUT/((path.split('/')[-1] or 'dashboard')+'-390.png')),full_page=True)
        nav=page.get_by_role('button',name='Menü')
        expect(nav).to_have_attribute('aria-expanded','false')
        nav.tap()
        expect(nav).to_have_attribute('aria-expanded','true')
        page.keyboard.press('Escape')
        expect(nav).to_be_focused()
        expect(nav).to_have_attribute('aria-expanded','false')
        nav.tap()
        page.get_by_role('link',name='Klinik asistanı',exact=True).tap()
        page.wait_for_url(BASE+'/Portal/Mcp')
        expect(page.get_by_role('heading',name='Örnek komutlar')).to_be_visible()
    page.get_by_role('button',name='Menü').tap()
    page.locator('.logout').tap()
    page.wait_for_url(BASE+'/Account/Login')
    assert page.locator('.auth-form').bounding_box()['y'] < page.locator('.auth-art').bounding_box()['y']
    if OUT: page.screenshot(path=str(OUT/'login-mobile.png'),full_page=True)
    assert not errors, errors
    browser.close()
print('PASS: login, shared navigation, dashboard, assistant and responsive routes')
