"""Anonymous browser routes must redirect to login, not return a blank 401."""
import os
import urllib.request
import urllib.error
from urllib.parse import urlparse, parse_qs

BASE = os.environ.get('PATI_URL', 'http://localhost:5080')

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None

client = urllib.request.build_opener(NoRedirect)
for route in ['/', '/Portal/Pets']:
    try:
        response = client.open(BASE + route, timeout=10)
    except urllib.error.HTTPError as error:
        response = error
    assert response.code == 302, f'{route}: expected login redirect 302, got {response.code}'
    target = urlparse(response.headers['Location'])
    assert target.path == '/Account/Login', target
    assert parse_qs(target.query)['ReturnUrl'] == [route], target
with urllib.request.urlopen(BASE + '/Account/Login', timeout=10) as response:
    assert response.status == 200
    assert b'<form' in response.read()
print('PASS: anonymous homepage and protected page redirect to working login form.')
