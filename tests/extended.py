"""Ek gerçek HTTP testleri: CRUD, vet izolasyonu, MCP, eşzamanlılık."""
from integration import *
import urllib.request, uuid

def mcp(payload,token=None):
    headers={'Content-Type':'application/json','Accept':'application/json, text/event-stream','MCP-Protocol-Version':'2025-06-18'}
    if token: headers['Authorization']='Bearer '+token
    req=urllib.request.Request(BASE+'/mcp',json.dumps(payload).encode(),headers=headers)
    try:
        with urllib.request.urlopen(req,timeout=30) as r:
            text=r.read().decode();code=r.status
            if text.startswith('event:') or text.startswith('data:'): text='\n'.join(x[5:].strip() for x in text.splitlines() if x.startswith('data:'))
            return code,json.loads(text)
    except urllib.error.HTTPError as e:return e.code,e.read().decode()

def test_all_crud_and_security():
    a=login('uye@patitakip.local');b=login('diger@patitakip.local');v=login('veteriner@patitakip.local');v2=login('hekim@patitakip.local');admin=login('b241210059@sakarya.edu.tr','sau')
    assert request('/api/pets')[0]==401
    p={'name':'CRUD Test','species':'Kedi','breed':'Tekir','birthDate':'2024-01-01','weight':3.3}
    status,pet=request('/api/pets',p,a);assert status==201,(status,pet);pid=pet['id']
    assert request(f'/api/pets/{pid}',{**p,'weight':3.4},a,'PUT')[1]['weight']==3.4
    assert request('/api/pets',{**p,'weight':-1},a)[0]==400
    assert request(f'/api/pets/{pid}',token=v)[0]==404
    vaccine={'petId':pid,'name':'Karma test','givenDate':datetime.date.today().isoformat(),'nextDose':(datetime.date.today()+datetime.timedelta(days=30)).isoformat()}
    code,vac=request('/api/vaccines',vaccine,a);assert code==201,(code,vac);vid=vac['id']
    assert request(f'/api/vaccines/{vid}',token=b)[0]==404
    assert request(f'/api/vaccines/{vid}',{**vaccine,'name':'Karma güncel'},a,'PUT')[1]['name']=='Karma güncel'
    assert request('/api/vaccines',{**vaccine,'nextDose':'2020-01-01'},a)[0]==400
    assert request(f'/api/vaccines/{vid}',token=a,method='DELETE')[0]==200
    service={'name':'Test hizmet','durationMinutes':30,'price':100,'description':'Test açıklaması'}
    assert request('/api/services',service,a)[0]==403
    code,s=request('/api/services',service,admin);assert code==201,(code,s);sid=s['id']
    assert request(f'/api/services/{sid}',{**service,'price':120},admin,'PUT')[1]['price']==120
    vet={'name':'Test Hekim','email':'test-'+uuid.uuid4().hex[:8]+'@patitakip.local','specialty':'Test uzmanlık','serviceIds':[sid]}
    code,doctor=request('/api/veterinarians',vet,admin);assert code==201,(code,doctor);did=doctor['id']
    assert request(f'/api/veterinarians/{did}',{**vet,'specialty':'Güncel uzmanlık'},admin,'PUT')[1]['specialty']=='Güncel uzmanlık'
    day=datetime.date.today()+datetime.timedelta(days=2)
    while day.weekday()==6:day+=datetime.timedelta(days=1)
    h={'veterinarianId':did,'day':(day.weekday()+1)%7,'open':'09:00','close':'18:00'}
    assert request('/api/hours',h,admin)[0]==201
    hours=request('/api/hours',token=admin)[1];hid=next(x['id'] for x in hours if x['veterinarianId']==did)
    assert request(f'/api/hours/{hid}',{**h,'close':'17:00'},admin,'PUT')[0]==200
    slots=request(f'/api/slots?serviceId={sid}&date={day}',token=a)[1];assert slots
    body={'petId':pid,'serviceId':sid,'veterinarianId':did,'startsAt':slots[0]['startsAt']}
    code,appt=request('/api/appointments',body,a);assert code==201,(code,appt);aid=appt['id']
    assert request(f'/api/appointments/{aid}/status',{'status':'Onaylandi','notes':''},v,'PUT')[0]==404
    assert request(f'/api/appointments/{aid}',{**body,'startsAt':slots[-1]['startsAt']},a,'PUT')[0]==200
    assert request(f'/api/appointments/{aid}',token=b,method='DELETE')[0]==403
    assert request(f'/api/appointments/{aid}/status',{'status':'Onaylandi','notes':''},admin,'PUT')[0]==200
    assert request(f'/api/appointments/{aid}/status',{'status':'Tamamlandi','notes':'Admin cannot write exam notes'},admin,'PUT')[0]==403
    assert request(f'/api/appointments/{aid}',token=a,method='DELETE')[0]==403
    assert request(f'/api/appointments/{aid}',token=v,method='DELETE')[0]==403
    assert request(f'/api/appointments/{aid}',token=admin,method='DELETE')[0]==200
    assert request(f'/api/hours/{hid}?vet=true',token=admin,method='DELETE')[0]==200
    assert request(f'/api/veterinarians/{did}',token=admin,method='DELETE')[0]==200
    assert request(f'/api/services/{sid}',token=admin,method='DELETE')[0]==200
    assert request(f'/api/pets/{pid}',token=a,method='DELETE')[0]==200
    print('PASS: all entity CRUD, validation, API authorization, assigned-vet-only notes')

def test_mcp_and_race():
    a=login('uye@patitakip.local');b=login('diger@patitakip.local');admin=login('b241210059@sakarya.edu.tr','sau')
    init={'jsonrpc':'2.0','id':1,'method':'initialize','params':{'protocolVersion':'2025-06-18','capabilities':{},'clientInfo':{'name':'Integration Tests','version':'1.0'}}}
    assert mcp(init)[0] in (400,401)
    code,result=mcp(init,a);assert code==200,(code,result)
    code,result=mcp({'jsonrpc':'2.0','id':2,'method':'tools/list','params':{}},a);assert code==200,(code,result)
    tools={t['name'] for t in result['result']['tools']};assert tools=={'hayvanlarim','hizmetler','uygun_saatler','asi_takvimi','randevu_olustur'},tools
    call=lambda name,token:mcp({'jsonrpc':'2.0','id':6,'method':'tools/call','params':{'name':name,'arguments':{}}},token)[1]['result']['content'][0]['text']
    assert 'Pamuk' in call('hayvanlarim',a) and 'Pamuk' not in call('hayvanlarim',b)
    assert 'Genel muayene' in call('hizmetler',a)
    code,result=mcp({'jsonrpc':'2.0','id':3,'method':'tools/call','params':{'name':'asi_takvimi','arguments':{'hayvanAdi':'Pamuk'}}},b)
    assert code==200 and 'Karma' not in json.dumps(result),(code,result)
    day=datetime.date.today()+datetime.timedelta(days=5)
    while day.weekday()==6:day+=datetime.timedelta(days=1)
    _,slots=request(f'/api/slots?serviceId=1&date={day}',token=a);slot=slots[0]
    _,pet=request('/api/pets',{'name':'Race test','species':'Kedi','breed':'Tekir','birthDate':'2024-01-01','weight':3},a);pid=pet['id']
    body={'petId':pid,'serviceId':1,'veterinarianId':slot['veterinarianId'],'startsAt':slot['startsAt']}
    with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool: results=list(pool.map(lambda _:request('/api/appointments',body,a),range(2)))
    assert sorted(x[0] for x in results)==[201,409],results
    aid=next(x[1]['id'] for x in results if x[0]==201)
    request(f'/api/appointments/{aid}',token=admin,method='DELETE')
    code,result=mcp({'jsonrpc':'2.0','id':4,'method':'tools/call','params':{'name':'randevu_olustur','arguments':{'hayvanId':pid,'hizmetId':1,'veterinerId':slot['veterinarianId'],'tarihSaat':slot['startsAt']}}},a)
    assert code==200 and not result['result'].get('isError'),(code,result)
    appointments=request('/api/appointments',token=a)[1];created=next(x for x in appointments if x['petId']==pid)
    assert created['status']=='Bekliyor'
    code,result=mcp({'jsonrpc':'2.0','id':5,'method':'tools/call','params':{'name':'randevu_olustur','arguments':{'hayvanId':pid,'hizmetId':1,'veterinerId':slot['veterinarianId'],'tarihSaat':slot['startsAt']}}},a)
    assert code==200 and result['result'].get('isError') and 'çakış' in json.dumps(result,ensure_ascii=False),(code,result)
    request(f"/api/appointments/{created['id']}",token=admin,method='DELETE');request(f'/api/pets/{pid}',token=a,method='DELETE')
    print('PASS: real MCP handshake/list/read/write, MCP IDOR and useful conflict, concurrent [201,409]')

if __name__=='__main__':test_all_crud_and_security();test_mcp_and_race()
