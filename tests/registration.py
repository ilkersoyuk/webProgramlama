from integration import *
import uuid
email='test-register-'+uuid.uuid4().hex[:10]+'@patitakip.local'
code,result=request('/auth/register',{'email':email,'password':'Pati123!'})
assert code==200,(code,result)
token=login(email)
code,result=request('/api/me',token=token)
assert code==200 and result['roles']==['Uye'],(code,result)
assert request('/api/reports',token=token)[0]==403
print('PASS: Identity API registration creates Uye role only; bearer authorization')
