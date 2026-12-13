"""Gerçek HTTP + SQLite entegrasyon testleri. Önce uygulamayı başlatın."""
import urllib.request, urllib.error, json, datetime, concurrent.futures, os
BASE=os.environ.get('PATI_URL','http://localhost:5080')
def request(path, data=None, token=None, method=None):
    h={'Content-Type':'application/json'}
    if token: h['Authorization']='Bearer '+token
    req=urllib.request.Request(BASE+path, data=None if data is None else json.dumps(data).encode(), headers=h, method=method)
    try:
        with urllib.request.urlopen(req,timeout=30) as r: return r.status, json.loads(r.read() or b'null')
    except urllib.error.HTTPError as e:
        raw=e.read().decode();
        try: raw=json.loads(raw)
        except: pass
        return e.code,raw

def login(email,password='Pati123!'):
    code,body=request('/auth/login',{'email':email,'password':password})
    assert code==200,(code,body)
    return body['accessToken']

def test_booking_rules():
    a=login('uye@patitakip.local'); other=login('diger@patitakip.local'); vet=login('veteriner@patitakip.local'); admin=login('b241210059@sakarya.edu.tr','sau')
    code,pet=request('/api/pets',{'name':'Test Pati','species':'Kedi','breed':'Tekir','birthDate':'2023-01-01','weight':4.2},a); assert code==201,(code,pet)
    pid=pet['id']
    assert request(f'/api/pets/{pid}',token=other)[0]==404
    assert request(f'/api/pets/{pid}',{'name':'Çalınan','species':'Kedi','breed':'Tekir','birthDate':'2023-01-01','weight':4},other,'PUT')[0]==404
    tomorrow=datetime.date.today()+datetime.timedelta(days=1)
    while tomorrow.weekday()==6: tomorrow+=datetime.timedelta(days=1)
    code,slots=request(f'/api/slots?serviceId=1&date={tomorrow}',token=a); assert code==200 and slots,(code,slots)
    slot=[s for s in slots if s['veterinarianId']==1][-1]
    body={'petId':pid,'serviceId':1,'veterinarianId':slot['veterinarianId'],'startsAt':slot['startsAt']}
    code,appt=request('/api/appointments',body,a); assert code==201,(code,appt)
    assert appt['status']=='Bekliyor' and appt['durationMinutes']>0 and appt['price']>0
    aid=appt['id']
    assert request('/api/appointments',body,a)[0]==409
    assert request(f'/api/appointments/{aid}',token=other)[0]==404
    assert request(f'/api/appointments/{aid}/status',{'status':'Onaylandi','notes':''},other,'PUT')[0]==404
    assert request(f'/api/appointments/{aid}/status',{'status':'Onaylandi','notes':''},a,'PUT')[0]==403
    assert request(f'/api/appointments/{aid}/status',{'status':'Onaylandi','notes':''},vet,'PUT')[0]==200
    assert request(f'/api/appointments/{aid}/status',{'status':'Tamamlandi','notes':'Muayene tamamlandı.'},vet,'PUT')[0]==200
    assert request('/api/appointments',{**body,'startsAt':'2020-01-01T10:00:00'},a)[0]==400
    assert request('/api/appointments',{**body,'startsAt':f'{tomorrow}T03:00:00'},a)[0]==409
    assert request('/api/reports',token=a)[0]==403
    assert request('/api/reports',token=admin)[0]==200
    assert request(f'/api/appointments/{aid}',token=a,method='DELETE')[0]==403
    assert request(f'/api/appointments/{aid}',token=vet,method='DELETE')[0]==403
    assert request(f'/api/appointments/{aid}',token=admin,method='DELETE')[0]==200
    assert request(f'/api/pets/{pid}',token=a,method='DELETE')[0]==200
    print('PASS: booking, snapshots, overlap, past/hours, owner IDOR, vet transitions, reports, delete')
if __name__=='__main__': test_booking_rules()
