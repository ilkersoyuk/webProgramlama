"""Real MVC appointment journey; builds and starts its own isolated app/SQLite DB.
Run: python tests/appointment_journey.py [entry|booking|cancel|all|browser|legacy]
"""
import datetime as dt
import html
import http.cookiejar
from html.parser import HTMLParser
import json
import os
from pathlib import Path
import re
import socket
import subprocess
import sys
import tempfile
import time
from urllib import error, parse, request

ROOT = Path(__file__).resolve().parents[1]
DOTNET = os.environ.get('DOTNET_EXE', str(Path.home() / '.dotnet10/dotnet.exe'))
SCRATCH = Path.home() / 'AppData/Local/hermes/cache/scratch'


class Selects(HTMLParser):
    def __init__(self, markup):
        super().__init__()
        self.name = None
        self.selected = {}
        self.feed(markup)

    def handle_starttag(self, tag, attributes):
        attrs = dict(attributes)
        if tag == 'select':
            self.name = attrs.get('name')
        if tag == 'option' and self.name and 'selected' in attrs:
            self.selected[self.name] = attrs.get('value')

    def handle_endtag(self, tag):
        if tag == 'select':
            self.name = None


class Client:
    def __init__(self, base, email):
        self.base = base
        self.opener = request.build_opener(request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        self.call('/auth/login?useCookies=true', {'email': email, 'password': 'Pati123!'}, json_body=True)

    def call(self, path, fields=None, json_body=False, status=200):
        data = None if fields is None else (json.dumps(fields) if json_body else parse.urlencode(fields)).encode()
        req = request.Request(self.base + path, data, {'Content-Type': 'application/json' if json_body else 'application/x-www-form-urlencoded'})
        try:
            response = self.opener.open(req, timeout=20)
        except error.HTTPError as exc:
            response = exc
        with response:
            body = response.read().decode()
            assert response.status == status, (path, response.status, status, body[:350])
            return parse.urlparse(response.url).path, body

    @staticmethod
    def csrf(markup):
        return html.unescape(re.search(r'name="__RequestVerificationToken"[^>]+value="([^"]+)"', markup)[1])


def entry(member, vet):
    _, form = member.call('/Portal/AppointmentForm?serviceId=2')
    assert Selects(form).selected.get('ServiceId') == '2', 'Service card must preselect its service'
    _, form = member.call('/Portal/AppointmentForm?vetId=2')
    assert Selects(form).selected.get('VeterinarianId') == '2', 'Vet card must preselect its vet'
    _, form = member.call('/Portal/AppointmentForm?serviceId=2&vetId=2')
    assert not Selects(form).selected.get('VeterinarianId'), 'Mismatched prefill must not select an incompatible vet'
    _, form = member.call('/Portal/AppointmentForm?serviceId=99999&vetId=99999')
    assert not any(Selects(form).selected.get(key) for key in ('ServiceId', 'VeterinarianId'))
    vet.call('/Portal/AppointmentForm', status=403)
    print('PASS: catalog prefill, invalid IDs, vet booking role')


def booking(member, day):
    _, page = member.call('/Portal/AppointmentForm?serviceId=1&vetId=1')
    token = member.csrf(page)
    _, data = member.call(f'/Portal/AppointmentSlots?serviceId=1&petId=1&vetId=1&date={day}')
    slots = json.loads(data)
    assert slots and {x['veterinarianId'] for x in slots} == {1}
    slot = slots[0]
    fields = {'__RequestVerificationToken': token, 'PetId': 1, 'ServiceId': 1, 'VeterinarianId': 1, 'StartsAt': slot['startsAt']}
    member.call('/Portal/SaveAppointment', {**fields, 'StartsAt': ''}, status=400)
    member.call('/Portal/SaveAppointment', {key: value for key, value in fields.items() if key != 'StartsAt'}, status=400)
    member.call('/Portal/SaveAppointment', {**fields, 'StartsAt': f'{day + dt.timedelta(days=371)}T10:00'}, status=400)
    member.call('/Portal/SaveAppointment', {**fields, 'StartsAt': f'{day}T03:00'}, status=409)
    path, summary = member.call('/Portal/SaveAppointment', fields)
    assert re.fullmatch(r'/Portal/AppointmentDetails/\d+', path), path
    assert 'Randevunuz oluşturuldu' in html.unescape(summary) and 'Pamuk' in summary and 'Genel muayene' in summary
    appointment_id = int(path.rsplit('/', 1)[1])
    _, home = member.call('/')
    assert f'/Portal/AppointmentDetails/{appointment_id}' in home, 'New reservation must appear on dashboard'
    _, data = member.call(f'/Portal/AppointmentSlots?serviceId=1&petId=1&date={day}')
    assert all(x['startsAt'] != slot['startsAt'] for x in json.loads(data)), 'Slots must exclude pet overlaps across vets'
    _, data = member.call(f'/Portal/AppointmentSlots?serviceId=1&petId=1&vetId=1&date={day}&appointmentId={appointment_id}')
    assert any(x['startsAt'] == slot['startsAt'] for x in json.loads(data)), 'Editing must keep its own slot available'
    _, upcoming = member.call('/Portal/Appointments?period=upcoming')
    assert f'data-appointment-id="{appointment_id}"' in upcoming
    _, history = member.call('/Portal/Appointments?period=history')
    assert f'data-appointment-id="{appointment_id}"' not in history
    _, other_pet = member.call('/Portal/Appointments?period=all&petId=2')
    assert f'data-appointment-id="{appointment_id}"' not in other_pet
    print('PASS: filtered slots, tamper/conflict validation, booking result and dashboard, date/pet filters')
    return appointment_id, slot


def cancel(member, foreign, vet, day, appointment_id=2, slot=None):
    _, details = member.call(f'/Portal/AppointmentDetails/{appointment_id}')
    action = f'/Portal/CancelAppointment/{appointment_id}'
    assert action in details and '/Portal/DeleteAppointment' not in details, 'Active appointment must offer safe cancellation'
    member.call(action, {}, status=400)
    foreign.call(f'/Portal/AppointmentSlots?serviceId=1&date={day}&appointmentId={appointment_id}', status=404)
    for actor, expected in ((foreign, 404), (vet, 403)):
        _, page = actor.call('/Portal/Appointments')
        actor.call(action, {'__RequestVerificationToken': actor.csrf(page)}, status=expected)
    token = member.csrf(details)
    path, cancelled = member.call(action, {'__RequestVerificationToken': token})
    assert path == f'/Portal/AppointmentDetails/{appointment_id}' and 'İptal edildi' in html.unescape(cancelled)
    assert action not in cancelled
    member.call(action, {'__RequestVerificationToken': token}, status=409)
    _, persisted = member.call(f'/api/appointments/{appointment_id}')
    assert json.loads(persisted)['status'] == 'IptalEdildi', 'Cancellation must persist status instead of deleting the record'
    _, history = member.call('/Portal/Appointments?period=history&status=IptalEdildi')
    assert f'data-appointment-id="{appointment_id}"' in history
    member.call('/Portal/CancelAppointment/1', {'__RequestVerificationToken': token}, status=409)
    _, vet_details = vet.call(f'/Portal/AppointmentDetails/{appointment_id}')
    vet.call(f'/Portal/Status/{appointment_id}', {'__RequestVerificationToken': vet.csrf(vet_details), 'Status': 'Onaylandi'})
    _, persisted = member.call(f'/api/appointments/{appointment_id}')
    assert json.loads(persisted)['status'] == 'IptalEdildi', 'Cancelled appointment must not be reactivated'
    if slot:
        _, data = member.call(f'/Portal/AppointmentSlots?serviceId=1&petId=1&vetId=1&date={day}')
        assert any(x['startsAt'] == slot['startsAt'] for x in json.loads(data)), 'Cancellation must free the slot'
        new_url, _ = member.call('/Portal/SaveAppointment', {'__RequestVerificationToken': token, 'PetId': 1, 'ServiceId': 1, 'VeterinarianId': 1, 'StartsAt': slot['startsAt']})
        assert new_url != path, 'Freed slot must allow a new appointment, without replacing the cancelled row'
    print('PASS: cancellation owner/role/CSRF, history retention, terminal status and slot release')


def browser_journey(base, day):
    from playwright.sync_api import expect, sync_playwright

    chrome = os.environ.get('PATI_CHROME', 'C:/Program Files/Google/Chrome/Application/chrome.exe')
    with sync_playwright() as p:
        browser = p.chromium.launch(executable_path=chrome)
        page = browser.new_page(viewport={'width': 1440, 'height': 950})
        errors = []
        page.on('pageerror', lambda error: errors.append(str(error)))
        response = page.request.post(base + '/auth/login?useCookies=true', data={
            'email': 'uye@patitakip.local', 'password': 'Pati123!',
        })
        assert response.ok
        page.goto(base + '/Portal/Services')
        page.locator('a[href="/Portal/AppointmentForm?serviceId=2"]').click()
        expect(page.locator('#ServiceId')).to_have_value('2')
        expect(page.locator('[data-service-duration]')).to_have_text('20 dk')
        expect(page.locator('[data-service-price]')).to_have_text('650,00 ₺')
        expect(page.locator('#VeterinarianId option[value="2"]')).to_be_disabled()
        page.locator('#appointment-date').fill(str(day))
        page.locator('#PetId').select_option('1')
        expect(page.locator('#slot-message')).to_contain_text('uygun seçenek')
        expect(page.locator('#slots button').first).to_contain_text('İlker')
        page.locator('#slots button').first.press('Enter')
        expect(page.locator('#slots button[aria-pressed=true]')).to_have_count(1)
        assert page.locator('#StartsAt').input_value().startswith(str(day))
        page.locator('#ServiceId').select_option('1')
        expect(page.locator('#StartsAt')).to_have_value('')
        expect(page.locator('#slot-message')).to_contain_text('uygun seçenek')
        page.locator('#record-form button[type=submit]').click()
        expect(page.locator('#slot-message')).to_contain_text('uygun bir saat seçin')
        page.locator('#VeterinarianId').select_option('2')
        expect(page.locator('#slot-message')).to_contain_text('uygun seçenek')
        assert all('Mehmet' in text for text in page.locator('#slots button').all_text_contents())
        page.locator('#slots button').first.click()
        page.locator('#record-form button[type=submit]').click()
        expect(page.get_by_role('heading', name='Randevunuz oluşturuldu')).to_be_visible()
        detail = page.url
        appointment_id = detail.rsplit('/', 1)[-1]
        page.once('dialog', lambda dialog: dialog.dismiss())
        page.get_by_role('button', name='Randevuyu iptal et').click()
        expect(page.get_by_text('Onay bekliyor', exact=True)).to_be_visible()
        page.once('dialog', lambda dialog: dialog.accept())
        page.get_by_role('button', name='Randevuyu iptal et').click()
        expect(page.get_by_text('İptal edildi', exact=True)).to_be_visible()
        page.goto(base + '/Portal/Appointments?period=all')
        expect(page.locator(f'[data-appointment-id="{appointment_id}"]')).to_be_visible()
        page.locator('#appointment-pet').select_option('1')
        page.locator('#appointment-status').select_option('IptalEdildi')
        page.get_by_role('button', name='Filtrele').click()
        expect(page.locator('[data-appointment-id]')).to_have_count(1)
        expect(page.locator(f'[data-appointment-id="{appointment_id}"]')).to_be_visible()
        page.goto(base + '/Portal/Vets')
        page.locator('a[href="/Portal/AppointmentForm?vetId=2"]').click()
        expect(page.locator('#VeterinarianId')).to_have_value('2')
        for width in (360, 390, 768, 1440):
            page.set_viewport_size({'width': width, 'height': 950})
            for path in ('/Portal/Appointments?period=all', parse.urlparse(detail).path, '/Portal/AppointmentForm?vetId=2'):
                page.goto(base + path)
                assert page.evaluate('document.documentElement.scrollWidth <= window.innerWidth'), (width, path)
            if width <= 768:
                page.goto(base + '/Portal/Appointments?period=all')
                assert page.locator('[data-appointment-id]').first.evaluate('(row) => getComputedStyle(row).display') == 'grid'
        assert not errors, errors
        browser.close()
    print('PASS: Chrome slot refresh, keyboard selection, prefill, validation, confirmation and responsive layout at 360/390/768/1440 px')


def run(mode):
    SCRATCH.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='pati-journey-', dir=SCRATCH) as temp:
        folder = Path(temp)
        out = folder / 'build'
        subprocess.run([DOTNET, 'build', str(ROOT / 'PatiTakip.csproj'), '-p:UseAppHost=false', '--artifacts-path', str(folder / 'artifacts'), '-o', str(out), '--nologo'], cwd=ROOT, check=True)
        with socket.socket() as sock:
            sock.bind(('127.0.0.1', 0))
            base = f'http://127.0.0.1:{sock.getsockname()[1]}'
        logfile = folder / 'server.log'
        with logfile.open('w', encoding='utf-8') as log:
            app = subprocess.Popen([DOTNET, str(out / 'PatiTakip.dll'), '--urls', base, '--DatabasePath', str(folder / 'journey.db')], cwd=ROOT, stdout=log, stderr=subprocess.STDOUT)
            try:
                for _ in range(150):
                    if app.poll() is not None:
                        raise RuntimeError(logfile.read_text(encoding='utf-8'))
                    try:
                        request.urlopen(base + '/Account/Login', timeout=1).close()
                        break
                    except (OSError, error.URLError):
                        time.sleep(.15)
                else:
                    raise RuntimeError('Isolated server startup timeout')
                member = Client(base, 'uye@patitakip.local')
                foreign = Client(base, 'diger@patitakip.local')
                vet = Client(base, 'veteriner@patitakip.local')
                day = dt.date.today() + dt.timedelta(days=4)
                while day.weekday() == 6:
                    day += dt.timedelta(days=1)
                if mode in ('entry', 'all'):
                    entry(member, vet)
                result = booking(member, day) if mode in ('booking', 'all') else ()
                if mode in ('cancel', 'all'):
                    cancel(member, foreign, vet, day, *result)
                if mode == 'browser':
                    browser_journey(base, day)
                if mode == 'legacy':
                    for name in ('anonymous_navigation.py', 'integration.py', 'extended.py', 'rules.py', 'registration.py'):
                        subprocess.run([sys.executable, str(ROOT / 'tests' / name)], cwd=ROOT, env={**os.environ, 'PATI_URL': base}, check=True)
            finally:
                app.terminate()
                try:
                    app.wait(timeout=10)
                except subprocess.TimeoutExpired:
                    app.kill()
                    app.wait()


if __name__ == '__main__':
    run(sys.argv[1] if len(sys.argv) > 1 else 'all')
