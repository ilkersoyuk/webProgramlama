"""pati.txt kabul testi: gerçek Chrome, yalnızca ayrı test veritabanlı sunucu.
Ödev: MVC görünümü, form doğrulama, rol bazlı menü ve responsive arayüz.
PATI_URL=http://127.0.0.1:5097; PATI_SHOTS ekran görüntüsü klasörünü seçer.
"""
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

BASE = os.environ.get('PATI_URL', 'http://127.0.0.1:5097').rstrip('/')
SHOTS = Path(os.environ.get('PATI_SHOTS', str(Path(__file__).resolve().parents[1] / 'docs' / 'pati-brief-render')))
CHROME = os.environ.get('CHROME_PATH', 'C:/Program Files/Google/Chrome/Application/chrome.exe')


def run():
    SHOTS.mkdir(parents=True, exist_ok=True)
    with sync_playwright() as p:
        browser = p.chromium.launch(executable_path=CHROME, headless=True)
        page = browser.new_page(viewport={'width': 1440, 'height': 1000})
        errors = []
        page.on('pageerror', lambda e: errors.append(str(e)))
        assert page.goto(BASE + '/Account/Login').status == 200
        page.evaluate('document.fonts.ready')
        assert page.evaluate("Array.from(document.fonts).some(f => f.family.replaceAll('\"', '') === 'Inter' && f.status === 'loaded')"), 'Yerel Inter fontu gerçekten yüklenmeli; fallback yeterli değil'
        page.screenshot(path=str(SHOTS / 'login-desktop.png'), full_page=True)
        ratio = page.locator('.auth-art').bounding_box()['width'] / page.locator('.auth-shell').bounding_box()['width']
        assert .32 <= ratio <= .34, f'Sol panel üçte bir olmalı, mevcut oran: {ratio:.3f}'
        width = page.locator('.auth-form form').bounding_box()['width']
        assert 380 <= width <= 400, f'Form 380–400px olmalı: {width}'
        assert page.locator('.auth-story, .auth-topics, .auth-caption, .auth-form .eyebrow').count() == 0
        assert page.get_by_text('Hayvan sahibi portalı', exact=True).is_visible()
        posts = []
        page.on('request', lambda r: posts.append(r.url) if r.method == 'POST' else None)
        page.get_by_role('button', name='Giriş yap', exact=True).click()
        assert not posts, 'Boş form istemci doğrulamasından geçmemeli'
        page.get_by_role('button', name='Demo hesabıyla dene', exact=True).click()
        assert not posts, 'Demo düğmesi yalnızca doldurmalı, otomatik giriş yapmamalı'
        assert page.locator('#Email').input_value() == 'uye@patitakip.local'
        assert not page.locator('.validation-summary-errors').is_visible(), 'Geçerli demo doldurulunca eski hata özeti temizlenmeli'
        page.get_by_role('button', name='Şifreyi göster', exact=True).click()
        assert page.locator('#Password').get_attribute('type') == 'text'
        page.get_by_role('button', name='Şifreyi gizle', exact=True).click()
        assert page.locator('#Password').get_attribute('type') == 'password'
        page.screenshot(path=str(SHOTS / 'login-desktop.png'), full_page=True)
        page.get_by_role('button', name='Giriş yap', exact=True).click()
        page.wait_for_url(BASE + '/')
        assert page.locator('main section').first.get_by_role('heading', name='Sıradaki randevu', exact=True).is_visible()
        assert page.locator('.stats').count() == 0, 'Eşit sayaçlar yerine randevu öncelikli olmalı'
        from datetime import datetime
        response = page.request.get(BASE + '/api/appointments')
        assert response.status == 200
        upcoming = sorted((a for a in response.json() if a['status'] in ('Bekliyor', 'Onaylandi') and datetime.fromisoformat(a['startsAt']) >= datetime.now()), key=lambda a: a['startsAt'])
        assert int(page.locator('#agenda .record-count').inner_text()) == len(upcoming), 'Sayaç API ile aynı yaklaşan kuralını kullanmalı'
        assert page.locator('#agenda .appointment-row').count() == min(5, len(upcoming))
        assert page.locator('#agenda .appointment-list .Tamamlandi, #agenda .appointment-list .Reddedildi').count() == 0
        if upcoming:
            first = upcoming[0]
            next_card = page.locator('.next-appointment')
            for text in [first['petName'], first['veterinarianName'], datetime.fromisoformat(first['startsAt']).strftime('%H:%M')]:
                assert text in next_card.inner_text(), (text, next_card.inner_text())
            assert next_card.get_by_role('link', name='Randevu detayları', exact=False).get_attribute('href') == '/Portal/AppointmentDetails/' + str(first['id'])
        assert page.locator('#pets').bounding_box()['y'] < page.locator('#agenda').bounding_box()['y']
        assert page.locator('#pets .pet-species').count() >= 2
        assert page.locator('#pets').get_by_role('link', name='Sağlık kayıtları', exact=True).count() >= 2
        vaccines = page.locator('.vaccine-panel .vaccine-line')
        if vaccines.count():
            assert page.get_by_text('Planlanmış aşı yok.', exact=True).count() == 0
            assert vaccines.first.locator('strong').last.inner_text().strip(), 'Aşı tarihinde hayvan adı görünmeli'
            assert vaccines.first.locator('time').get_attribute('datetime')
        else:
            assert page.get_by_text('Planlanmış aşı yok.', exact=True).count() == 1
        assert page.locator('a[href="/Portal/AppointmentForm"]').count() == 1, 'Tek Randevu al bağlantısı'
        for name in ['Hayvanlarım', 'Randevular', 'Aşı takvimi', 'Klinik']:
            assert page.get_by_role('navigation', name='Ana menü').get_by_role('link', name=name, exact=True).is_visible()
        assert page.get_by_role('link', name='MCP asistanı', exact=False).count() == 1
        page.screenshot(path=str(SHOTS / 'portal-desktop.png'), full_page=True)
        for width in [768, 390, 320]:
            page.set_viewport_size({'width': width, 'height': 844})
            assert page.evaluate('document.documentElement.scrollWidth <= innerWidth'), f'{width}px yatay taşma'
            page.screenshot(path=str(SHOTS / f'portal-{width}.png'), full_page=True)
        page.set_viewport_size({'width': 1440, 'height': 1000})
        assert page.goto(BASE + '/Portal/Clinic').status == 200
        assert page.locator('a[href="/Portal/ClinicForm"], a[href="/Portal/Hours"]').count() == 0
        assert page.get_by_role('heading', name='Klinik', exact=True).is_visible()
        page.screenshot(path=str(SHOTS / 'clinic-member.png'), full_page=True)
        assert page.goto(BASE + '/Portal/Mcp').status == 200
        page.locator('#teknik summary').click();page.locator('#discover').click()
        page.wait_for_function("document.querySelector('#mcp-state').textContent.includes('5 gerçek araç')")
        page.locator('#call').click()
        page.wait_for_function("document.querySelector('#mcp-log').textContent.includes('Karma')")
        assert page.locator('#mcp-error').inner_text() == ''
        guest = browser.new_page(viewport={'width': 390, 'height': 844}, is_mobile=True, has_touch=True)
        for route, name in [('Login', 'login'), ('Register', 'register')]:
            assert guest.goto(BASE + '/Account/' + route).status == 200
            assert guest.evaluate('document.documentElement.scrollWidth <= innerWidth')
            if route == 'Register':
                assert guest.locator('#Password').get_attribute('data-val-length-min') == '8', 'Üyelikte istemci parola uzunluk doğrulaması korunmalı'
            assert guest.locator('.auth-art').bounding_box()['y'] < guest.locator('.auth-form').bounding_box()['y']
            guest.get_by_role('button', name='Şifreyi göster', exact=True).tap()
            assert guest.locator('#Password').get_attribute('type') == 'text'
            guest.get_by_role('button', name='Şifreyi gizle', exact=True).tap()
            guest.screenshot(path=str(SHOTS / f'{name}-mobile.png'), full_page=True)
        admin = browser.new_page(viewport={'width': 1440, 'height': 1000})
        admin.goto(BASE + '/Account/Login')
        admin.locator('#Email').fill('b241210059@sakarya.edu.tr')
        admin.locator('#Password').fill('sau')
        admin.get_by_role('button', name='Giriş yap', exact=True).click()
        admin.wait_for_url(BASE + '/')
        assert admin.goto(BASE + '/Portal/Clinic').status == 200
        assert admin.locator('a[href="/Portal/ClinicForm"]').is_visible()
        assert admin.locator('a[href="/Portal/Hours"]').is_visible()
        admin.screenshot(path=str(SHOTS / 'clinic-admin.png'), full_page=True)
        assert not errors, errors
        browser.close()
    print('PASS: pati.txt masaüstü/mobil form, güvenli demo, panel önceliği, menü, Klinik rolü ve gerçek MCP; render:', SHOTS)


if __name__ == '__main__':
    run()
