"""Hizmet süresi, randevu düzenleme, snapshot ve ret/onay yarış kuralları."""
from integration import *
a=login('uye@patitakip.local');v=login('veteriner@patitakip.local');admin=login('b241210059@sakarya.edu.tr','sau')
_,p=request('/api/pets',{'name':'Rule test','species':'Kedi','breed':'Tekir','birthDate':'2024-01-01','weight':3.5},a);pid=p['id']
day=datetime.date.today()+datetime.timedelta(days=8)
while day.weekday()==6:day+=datetime.timedelta(days=1)
_,services=request('/api/services',token=a);original=next(x for x in services if x['id']==1)
body={'petId':pid,'serviceId':1,'veterinarianId':1,'startsAt':f'{day}T09:00:00'}
ids=[]
try:
    code,first=request('/api/appointments',body,a);assert code==201,(code,first);aid=first['id'];ids.append(aid)
    assert request('/api/appointments',{**body,'startsAt':f'{day}T09:10:00'},a)[0]==409,'Partial overlap ignored'
    assert request('/api/appointments',{**body,'startsAt':f'{day}T17:50:00'},a)[0]==409,'Service ends after clinic hours'
    assert request('/api/appointments',{**body,'serviceId':3,'startsAt':f'{day}T12:00:00'},a)[0]==409,'Vet does not offer surgery'
    assert request('/api/appointments',{**body,'startsAt':f'{day}T09:05:00'},a)[0]==400
    changed={**original,'durationMinutes':50,'price':999}
    assert request('/api/services/1',changed,admin,'PUT')[0]==200
    snapshot=request(f'/api/appointments/{aid}',token=a)[1]
    assert snapshot['price']==original['price'] and snapshot['durationMinutes']==30,'Existing snapshot changed with service'
    code,edited=request(f'/api/appointments/{aid}',body,a,'PUT');assert code==200 and edited['price']==999 and edited['durationMinutes']==50,(code,edited)
    assert request('/api/appointments',{**body,'startsAt':f'{day}T09:40:00'},a)[0]==409,'Edit did not revalidate new duration'
    code,adjacent=request('/api/appointments',{**body,'startsAt':f'{day}T09:50:00'},a);assert code==201,(code,adjacent);ids.append(adjacent['id'])
    assert request(f'/api/appointments/{aid}',{**body,'startsAt':f'{day}T09:40:00'},a,'PUT')[0]==409,'Edit overlap ignored'
    assert request(f'/api/appointments/{aid}/status',{'status':'Reddedildi','notes':''},v,'PUT')[0]==200
    code,replacement=request('/api/appointments',body,a);assert code==201,(code,replacement);ids.append(replacement['id'])
    assert request(f'/api/appointments/{aid}/status',{'status':'Onaylandi','notes':''},v,'PUT')[0]==409,'Rejected appointment reactivated into occupied slot'
    assert request('/api/services/1',token=admin,method='DELETE')[0]==409
    print('PASS: partial overlap, boundary end, unsupported service, time grid, immutable snapshots, edit refresh/revalidation, adjacent slots, rejection frees slot, reapproval conflict')
finally:
    for i in ids:request(f'/api/appointments/{i}',token=admin,method='DELETE')
    request('/api/services/1',original,admin,'PUT');request(f'/api/pets/{pid}',token=a,method='DELETE')
