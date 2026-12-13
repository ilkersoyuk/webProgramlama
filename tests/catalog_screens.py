"""Authenticated catalog acceptance tests against a disposable ASP.NET instance.

Pass a privately built PatiTakip.dll. This script always starts its own server and
uses a new SQLite database; it never connects to a running portal instance.
"""
import argparse
from datetime import date
import os
from pathlib import Path
import socket
import subprocess
import tempfile
import time
from urllib.error import URLError
from urllib.request import urlopen

from playwright.sync_api import sync_playwright

ROOT = Path(__file__).resolve().parents[1]
CHROME = os.environ.get('CHROME_PATH', 'C:/Program Files/Google/Chrome/Application/chrome.exe')
SHOTS = Path(os.environ['PATI_CATALOG_SHOTS']) if 'PATI_CATALOG_SHOTS' in os.environ else None


def signed_in(browser, base, role='uye'):
    page = browser.new_page(viewport={'width': 1440, 'height': 950})
    page.goto(base + '/Account/Login')
    # Seeded fixture identity, used only on the isolated app.
    email, password = {
        'uye': ('uye@patitakip.local', 'Pati123!'),
        'other': ('diger@patitakip.local', 'Pati123!'),
        'admin': ('b241210059@sakarya.edu.tr', 'sau'),
        'vet': ('veteriner@patitakip.local', 'Pati123!'),
    }[role]
    token = page.locator('form input[name=__RequestVerificationToken]').first.input_value()
    response = page.request.post(base + '/Account/Login', form={
        'Email': email, 'Password': password, '__RequestVerificationToken': token,
    })
    assert response.ok and response.url.rstrip('/') == base, response.url
    page.goto(base)
    page.wait_for_url(base + '/')
    return page


def pets(page, base):
    page.goto(base + '/Portal/Pets')
    card = page.locator('main article').filter(has=page.get_by_role('heading', name='Pamuk', exact=True))
    assert card.count() == 1, 'Each pet should be presented as a profile article'
    assert 'British Shorthair' in card.inner_text() and '4,6 kg' in card.inner_text()
    assert 'yaş' in card.inner_text()
    assert card.get_by_role('link', name='Sağlık dosyasını aç').is_visible()
    assert page.get_by_role('heading', name='Tarçın', exact=True).count() == 0
    search = page.get_by_role('searchbox', name='Hayvan adı')
    search.fill('pamu')
    assert card.is_visible() and not page.get_by_role('heading', name='Zeytin').is_visible()
    page.get_by_label('Tür', exact=True).select_option('Köpek')
    assert not card.is_visible() and page.get_by_text('Filtrelere uygun evcil hayvan bulunamadı.').is_visible()
    page.get_by_label('Tür', exact=True).select_option('')
    card.get_by_role('button', name='Sil', exact=True).click()
    dialog = page.get_by_role('dialog')
    assert dialog.get_by_role('heading', name='Pamuk silinsin mi?').is_visible()
    page.keyboard.press('Escape')
    assert not dialog.is_visible() and card.is_visible()
    assert card.get_by_role('button', name='Sil', exact=True).evaluate('(e) => e === document.activeElement')
    card.get_by_role('link', name='Sağlık dosyasını aç').click()
    assert page.get_by_role('heading', name='Pamuk', exact=True).is_visible()


def pet_choices(page, base):
    page.goto(base + '/Portal/Pets')
    page.get_by_role('link', name='Yeni dost ekle').click()
    species, breed = page.locator('select#Species'), page.locator('select#Breed')
    assert species.count() == breed.count() == 1, 'Species and breed must use controlled choices'
    species.select_option('Köpek')
    assert 'Golden Retriever' in breed.inner_text() and 'British Shorthair' not in breed.inner_text()
    breed.select_option('Golden Retriever')
    species.select_option('Kedi')
    assert breed.input_value() == '' and 'British Shorthair' in breed.inner_text()
    page.goto(base + '/Portal/Pets')
    page.locator('article').filter(has=page.get_by_role('heading', name='Pamuk')).get_by_role('link', name='Düzenle').click()
    assert species.input_value() == 'Kedi' and breed.input_value() == 'British Shorthair'


def legacy_pet_and_delete(page, base):
    page.goto(base + '/Portal/PetForm')
    token = page.locator('#record-form input[name=__RequestVerificationToken]').first.input_value()
    # Existing API/MVC records can still contain free-text values.
    response = page.request.post(base + '/Portal/SavePet', form={
        '__RequestVerificationToken': token, 'Name': 'Örnek test kaydı',
        'Species': 'Dog', 'Breed': 'Eski ırk', 'BirthDate': date.today().isoformat(), 'Weight': '1.25',
    })
    assert response.ok and response.url.endswith('/Portal/Pets'), response.url
    page.goto(response.url)
    card = page.locator('article').filter(has=page.get_by_role('heading', name='Örnek test kaydı', exact=True))
    card.get_by_role('link', name='Düzenle').click()
    species, breed = page.locator('select#Species'), page.locator('select#Breed')
    assert species.input_value() == 'Dog' and breed.input_value() == 'Eski ırk'
    assert 'Golden Retriever' in breed.inner_text() and 'British Shorthair' not in breed.inner_text()
    page.goto(base + '/Portal/Pets')
    card.get_by_role('button', name='Sil', exact=True).click()
    dialog = page.get_by_role('dialog')
    assert dialog.get_by_role('button', name='Vazgeç').evaluate('(e) => e === document.activeElement')
    dialog.get_by_role('button', name='Vazgeç').click()
    assert card.is_visible()
    card.get_by_role('button', name='Sil', exact=True).click()
    with page.expect_response(lambda r: '/Portal/DeletePet/' in r.url and r.request.method == 'POST') as deleted:
        dialog.get_by_role('button', name='Sil', exact=True).click()
    assert deleted.value.status == 302
    page.wait_for_url(base + '/Portal/Pets')
    assert card.count() == 0


def vaccines(page, base):
    page.goto(base + '/Portal/Vaccines')
    assert page.get_by_role('heading', name='Yaklaşan dozlar').count() == 1, 'Upcoming doses need a distinct section'
    assert page.get_by_role('heading', name='Geçmiş aşılar').count() == 1
    upcoming = page.get_by_role('region', name='Yaklaşan dozlar')
    past = page.get_by_role('region', name='Geçmiş aşılar')
    for section, ascending in [(upcoming, True), (past, False)]:
        days = section.locator('time').evaluate_all('(items) => items.map(x => x.dateTime)')
        assert days and days == sorted(days, reverse=not ascending), days
    page.get_by_label('Evcil hayvan', exact=True).select_option(label='Pamuk')
    page.get_by_role('button', name='Uygula', exact=True).click()
    assert 'Zeytin' not in upcoming.inner_text() + past.inner_text()
    # Move to the first upcoming date, which can lie outside the current month.
    day = date.fromisoformat(upcoming.locator('time').first.get_attribute('datetime'))
    page.get_by_role('link', name='Takvim', exact=True).click()
    if day.month != date.today().month:
        page.get_by_role('link', name='Sonraki ay').click()
    assert page.get_by_role('heading', name=day.strftime('%Y'), exact=False).count() == 1
    assert page.get_by_label('Evcil hayvan', exact=True).input_value() != ''
    event = page.locator('[data-vaccine-event]').first
    assert event.is_visible(), 'Month calendar must contain genuine vaccine events'
    event.locator('summary').click()
    assert event.get_by_text('Sonraki doz', exact=True).is_visible()
    page.get_by_role('link', name='Liste', exact=True).click()
    assert upcoming.is_visible()


def vaccine_empty_state(browser, base):
    owner = signed_in(browser, base, 'other')
    owner.goto(base + '/Portal/Vaccines')
    assert owner.get_by_role('heading', name='Henüz aşı kaydı eklenmedi').is_visible()
    add = owner.get_by_role('link', name='Aşı kaydı ekle')
    assert add.count() == 1 and add.get_attribute('href') == '/Portal/VaccineForm'
    assert owner.get_by_text('Pamuk', exact=True).count() == 0


def vets(page, base):
    page.goto(base + '/Portal/Vets')
    cards = page.locator('main article')
    assert cards.count() == 2, 'Veterinarians should be shown as profile cards'
    deniz = cards.filter(has=page.get_by_role('heading', name='Dr. İlker Söyük', exact=True))
    assert 'Genel muayene' in deniz.inner_text() and 'Aşı uygulaması' in deniz.inner_text()
    assert 'veteriner@patitakip.local' not in page.locator('main').inner_text()
    assert page.get_by_role('link', name='Düzenle', exact=True).count() == 0
    page.get_by_label('Hizmet', exact=True).select_option(label='Cerrahi danışmanlık')
    assert not deniz.is_visible() and page.get_by_role('heading', name='Dr. Mehmet Bilgin').is_visible()
    link = page.get_by_role('link', name='Bu hekimle randevu al').filter(visible=True)
    assert link.get_attribute('href').startswith('/Portal/AppointmentForm?vetId=')
    link.click()
    assert page.locator('#VeterinarianId option:checked').inner_text() == 'Dr. Mehmet Bilgin'


def services(page, base):
    page.goto(base + '/Portal/Services')
    article = page.locator('main article')
    assert article.count() == 4, 'All seeded services should be shown as cards'
    width = article.first.bounding_box()['width']
    assert article.nth(0).bounding_box()['y'] == article.nth(1).bounding_box()['y']
    assert article.nth(1).bounding_box()['x'] >= article.nth(0).bounding_box()['x'] + width
    assert article.nth(2).bounding_box()['x'] == article.nth(0).bounding_box()['x']
    vaccine = article.filter(has=page.get_by_role('heading', name='Aşı uygulaması'))
    assert '650 ₺' in vaccine.inner_text() and '20 dk' in vaccine.inner_text()
    assert vaccine.locator('img').evaluate('(e) => e.complete && e.naturalWidth > 0')
    link = vaccine.get_by_role('link', name='Bu hizmete randevu al')
    assert link.get_attribute('href').startswith('/Portal/AppointmentForm?serviceId=')
    link.click()
    assert page.locator('#ServiceId option:checked').inner_text().startswith('Aşı uygulaması')


def responsive_and_roles(browser, owner, base):
    if SHOTS is not None:
        SHOTS.mkdir(parents=True, exist_ok=True)
    for width in (1440, 360, 390, 768):
        owner.set_viewport_size({'width': width, 'height': 844})
        for route in ['Pets', 'Vaccines', 'Vaccines?gorunum=takvim', 'Vets', 'Services']:
            assert owner.goto(base + '/Portal/' + route).status == 200, route
            assert owner.evaluate('document.documentElement.scrollWidth <= innerWidth'), (width, route)
            assert owner.locator('main h1').count() == 1, route
            color = owner.locator('.catalog').evaluate("element => getComputedStyle(element).getPropertyValue('--catalog-text').trim()")
            assert color == '#1e2b26', (route, color, owner.locator('link[rel=stylesheet]').evaluate_all('(links) => links.map(l => l.href)'))
            if SHOTS is not None and width in (390, 1440):
                name = 'VaccinesCalendar' if '?' in route else route
                if '?' in route and not owner.locator('[data-vaccine-event]').count():
                    owner.get_by_role('link', name='Sonraki ay').click()
                owner.screenshot(path=str(SHOTS / f'{name}-{width}.png'), full_page=True)
        if width < 600:
            cards = owner.locator('main article')
            assert cards.count() == 4
            assert cards.first.bounding_box()['x'] == cards.nth(1).bounding_box()['x'], width
    vet = signed_in(browser, base, 'vet')
    vet.goto(base + '/Portal/Pets')
    assert vet.get_by_role('heading', name='Hastalarım').is_visible()
    for action in ['Sil', 'Düzenle', 'Yeni dost ekle']:
        assert vet.locator('main').get_by_role('button', name=action, exact=True).count() == 0
        assert vet.locator('main').get_by_role('link', name=action, exact=True).count() == 0
    for route, label in [('Services', 'Bu hizmete randevu al'), ('Vets', 'Bu hekimle randevu al')]:
        vet.goto(base + '/Portal/' + route)
        assert vet.get_by_role('link', name=label).count() == 0
    admin = signed_in(browser, base, 'admin')
    for route, label, count in [('Services', 'Hizmet ekle', 4), ('Vets', 'Hekim ekle', 2)]:
        admin.goto(base + '/Portal/' + route)
        assert admin.get_by_role('link', name=label).is_visible()
        assert admin.get_by_role('link', name='Düzenle', exact=True).count() == count
        assert admin.get_by_role('button', name='Sil', exact=True).count() == count


def run(dotnet, dll, scratch, names):
    with tempfile.TemporaryDirectory(prefix='pati-catalog-', dir=scratch) as tmp:
        with socket.socket() as sock:
            sock.bind(('127.0.0.1', 0))
            port = sock.getsockname()[1]
        base = f'http://127.0.0.1:{port}'
        log_path = Path(tmp) / 'server.log'
        with log_path.open('wb') as log:
            proc = subprocess.Popen([dotnet, dll, '--urls', base,
                                     '--DatabasePath', str(Path(tmp) / 'isolated.db')],
                                    cwd=ROOT, stdout=log, stderr=subprocess.STDOUT)
            try:
                for _ in range(120):
                    try:
                        with urlopen(base + '/Account/Login', timeout=1) as response:
                            assert response.status == 200
                        break
                    except (URLError, TimeoutError):
                        if proc.poll() is not None:
                            break
                        time.sleep(.25)
                else:
                    raise RuntimeError('Isolated app never became ready')
                assert proc.poll() is None, 'Isolated app exited'
                failures = []
                with sync_playwright() as p:
                    browser = p.chromium.launch(executable_path=CHROME, headless=True)
                    page = signed_in(browser, base)
                    errors = []
                    page.on('pageerror', lambda error: errors.append(str(error)))
                    for name in names:
                        try:
                            if name == 'responsive_and_roles':
                                responsive_and_roles(browser, page, base)
                            elif name == 'vaccine_empty_state':
                                vaccine_empty_state(browser, base)
                            else:
                                globals()[name](page, base)
                            print(f'PASS {name}', flush=True)
                        except Exception as failure:
                            import traceback
                            traceback.print_exc()
                            failures.append(name)
                    browser.close()
                    assert not errors, errors
                assert not failures, f'Failed catalog checks: {failures}'
            finally:
                proc.terminate()
                proc.wait(timeout=10)
                if proc.returncode not in (0, 1, 15):
                    print(log_path.read_text(encoding='utf-8', errors='replace')[-2000:])


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('dll')
    parser.add_argument('--dotnet', default=str(Path.home() / '.dotnet10' / 'dotnet.exe'))
    parser.add_argument('--scratch', default=str(Path(os.environ['LOCALAPPDATA']) / 'hermes' / 'cache' / 'scratch'))
    parser.add_argument('names', nargs='*', default=['pets', 'pet_choices', 'legacy_pet_and_delete', 'vaccines', 'vaccine_empty_state', 'vets', 'services', 'responsive_and_roles'])
    args = parser.parse_args()
    run(args.dotnet, args.dll, args.scratch, args.names)
