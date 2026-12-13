"""Backend regresyonları: gerçek controller/EF ve izole HTTP sunucusu.
.NET 10 kullanır; hiçbir test App_Data'ya veya ana sunucuya dokunmaz.
Kullanım: python tests/dashboard_rules.py dashboard|home|clinic|csrf|pet_reapproval|suite|all
"""
import pathlib, os, sys, subprocess, tempfile, time, urllib.request, urllib.error, json, datetime, http.cookiejar
ROOT = pathlib.Path(__file__).resolve().parents[1]
DOTNET = os.environ.get('DOTNET_EXE', str(pathlib.Path.home()/'.dotnet10/dotnet.exe'))
SCRATCH = pathlib.Path.home()/'AppData/Local/hermes/cache/scratch'
SCRATCH.mkdir(parents=True, exist_ok=True)

HARNESS = r'''
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PatiTakip.Controllers;
using PatiTakip.Models;
using PatiTakip.Services;
var options = new DbContextOptionsBuilder<AppDb>().UseSqlite("Data Source=" + args[0]).Options;
await using var db = new AppDb(options);
await db.Database.EnsureCreatedAsync();
var owner = new AppUser { Id = "test-owner", UserName = "owner" };
var doctor = new Veterinarian { Name = "Hekim", User = owner };
var pet = new Pet { Name = "Hasta", Owner = owner, Species = "Kedi", Breed = "Tekir" };
var service = new Service { Name = "Muayene", DurationMinutes = 30, Price = 100 };
db.Clinics.Add(new Clinic());
var now = DateTime.Now;
foreach (var item in new[] {
    (AppointmentStatus.Bekliyor, now.AddDays(1)),
    (AppointmentStatus.Onaylandi, now.AddDays(2)),
    (AppointmentStatus.Tamamlandi, now.AddDays(3)),
    (AppointmentStatus.Reddedildi, now.AddDays(4)),
    (AppointmentStatus.Bekliyor, now.AddDays(-1)) })
    db.Appointments.Add(new Appointment { Pet = pet, Service = service, Veterinarian = doctor,
        StartsAt = item.Item2, EndsAt = item.Item2.AddMinutes(30), Status = item.Item1 });
await db.SaveChangesAsync();
var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
accessor.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(new[] {
    new Claim(ClaimTypes.NameIdentifier, owner.Id), new Claim(ClaimTypes.Role, "Uye") }, "test"));
var controller = new PortalController(new ClinicService(db, null!, accessor));
var result = (ViewResult)await controller.Index();
var model = (DashboardPage)result.Model!;
var property = typeof(DashboardPage).GetProperty("UpcomingAppointments");
if (property == null) throw new Exception("ASSERT: Index yaklaşan kümesini ViewModel içinde tek sefer hazırlamalı; UpcomingAppointments yok.");
var upcoming = ((IEnumerable<AppointmentDto>)property.GetValue(model)!).ToList();
if (upcoming.Count != 2 || upcoming.Any(x => x.Status is not ("Bekliyor" or "Onaylandi") || x.StartsAt <= now))
    throw new Exception("ASSERT: yalnızca gelecekteki Bekliyor/Onaylandi randevuları yaklaşan olmalı.");
if (model.Appointments.Count != 5) throw new Exception("ASSERT: geçmiş/tamamlanan randevu istatistiği korunmalı.");
if (upcoming[0].StartsAt > upcoming[1].StartsAt) throw new Exception("ASSERT: yaklaşanlar tarih sıralı olmalı.");
Console.WriteLine("PASS: real PortalController.Index + SQLite: future active only; history preserved; ordered single subset.");
'''

def dashboard():
    with tempfile.TemporaryDirectory(prefix='pati-dashboard-', dir=SCRATCH) as temp:
        p = pathlib.Path(temp)
        import xml.sax.saxutils
        project = xml.sax.saxutils.escape(str(ROOT/'PatiTakip.csproj'))
        (p/'Check.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{project}" /></ItemGroup></Project>', encoding='utf-8')
        (p/'Program.cs').write_text(HARNESS, encoding='utf-8')
        subprocess.run([DOTNET, 'run', '--project', str(p/'Check.csproj'), '-p:UseAppHost=false', '--', str(p/'test.db')], cwd=ROOT, check=True)

def http_case(case):
    with tempfile.TemporaryDirectory(prefix='pati-security-', dir=SCRATCH) as temp:
        p=pathlib.Path(temp)
        with (p/'server.log').open('w',encoding='utf-8') as log:
            app=subprocess.Popen([DOTNET,str(ROOT/'bin/Debug/net10.0/PatiTakip.dll'),'--urls','http://localhost:5096','--DatabasePath',str(p/'test.db')],cwd=ROOT,stdout=log,stderr=subprocess.STDOUT)
            try:
                base='http://localhost:5096'
                for _ in range(100):
                    if app.poll() is not None: raise RuntimeError((p/'server.log').read_text(encoding='utf-8'))
                    try:
                        urllib.request.urlopen(base+'/Account/Login',timeout=1).close();break
                    except Exception:time.sleep(.2)
                else:raise RuntimeError('Isolated server startup timeout')
                import integration
                integration.BASE=base
                request=integration.request;login=integration.login
                if case=='suite':
                    env={**os.environ,'PATI_URL':base}
                    for script in ('anonymous_navigation.py','integration.py','extended.py','rules.py','registration.py'):
                        subprocess.run([sys.executable,str(ROOT/'tests'/script)],cwd=ROOT,env=env,check=True)
                    from extended import mcp
                    token=login('uye@patitakip.local')
                    day=datetime.date.today()+datetime.timedelta(days=15)
                    while day.weekday()==6:day+=datetime.timedelta(days=1)
                    def tool(name,arguments):
                        status,result=mcp({'jsonrpc':'2.0','id':40,'method':'tools/call','params':{'name':name,'arguments':arguments}},token)
                        assert status==200,(status,result)
                        return result['result']
                    slots=tool('uygun_saatler',{'hizmetId':1,'tarih':str(day)})
                    assert not slots.get('isError'),slots
                    assert json.loads(slots['content'][0]['text'])==request(f'/api/slots?serviceId=1&date={day}',token=token)[1]
                    assert tool('uygun_saatler',{'hizmetId':1,'tarih':'invalid-date'}).get('isError')
                    vaccines=tool('asi_takvimi',{'hayvanAdi':'Pamuk'})
                    assert json.loads(vaccines['content'][0]['text'])==request('/api/vaccines?name=Pamuk',token=token)[1]
                    foreign=tool('randevu_olustur',{'hayvanId':3,'hizmetId':1,'veterinerId':1,'tarihSaat':f'{day}T10:00:00'})
                    assert foreign.get('isError'),foreign
                    print('PASS: all three MCP tools exercised; read outputs equal REST, invalid date and foreign-pet write denied')
                    print('PASS: existing backend HTTP/SQLite regression suite')
                if case=='home':
                    for path,expected in [('/Home/Error',200),('/Home/Index',404),('/Home/Privacy',404)]:
                        try:code=urllib.request.urlopen(base+path).status
                        except urllib.error.HTTPError as e:code=e.code
                        assert code==expected,('Only genuine error endpoint should remain',path,code,expected)
                    print('PASS: real Error page preserved; unused template routes removed')
                if case=='clinic':
                    for email,pwd in [('uye@patitakip.local','Pati123!'),('veteriner@patitakip.local','Pati123!'),('b241210059@sakarya.edu.tr','sau')]:
                        token=login(email,pwd)
                        req=urllib.request.Request(base+'/Portal/Clinic',headers={'Authorization':'Bearer '+token})
                        try:code=urllib.request.urlopen(req).status
                        except urllib.error.HTTPError as e:code=e.code
                        assert code==200,('Clinic read must allow authenticated role',email,code)
                        for protected in ('/Portal/ClinicForm','/Portal/Hours'):
                            try:
                                response=urllib.request.urlopen(urllib.request.Request(base+protected,headers={'Authorization':'Bearer '+token}));protected_code=response.status;response.close()
                            except urllib.error.HTTPError as e:protected_code=e.code
                            expected=200 if email=='b241210059@sakarya.edu.tr' else 403
                            assert protected_code==expected,(protected,email,protected_code,expected)
                    assert request('/api/clinic',{'name':'Bad','address':'Bad','phone':'02640000000'},login('uye@patitakip.local'),'PUT')[0]==403
                    print('PASS: clinic read all roles, write still Admin-only')
                if case=='csrf':
                    jar=http.cookiejar.CookieJar();opener=urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))
                    raw=json.dumps({'email':'uye@patitakip.local','password':'Pati123!'}).encode()
                    opener.open(urllib.request.Request(base+'/auth/login?useCookies=true',raw,{'Content-Type':'application/json'})).close()
                    assert any('Identity.Application' in c.name for c in jar),'Cookie login failed'
                    body={'name':'CSRF sentinel','species':'Kedi','breed':'Tekir','birthDate':'2024-01-01','weight':3}
                    for header in [None,'Bearer ', 'Bearer invalid']:
                        headers={'Content-Type':'application/json'}
                        if header is not None:headers['Authorization']=header
                        try:
                            r=opener.open(urllib.request.Request(base+'/api/pets',json.dumps(body).encode(),headers));code=r.status;r.close()
                        except urllib.error.HTTPError as e:code=e.code
                        assert code in (400,401),('Cookie write without CSRF allowed via header',repr(header),code)
                    # Cookie kullanan MCP POST da token olmadan çalışmamalıdır.
                    payload={'jsonrpc':'2.0','id':1,'method':'tools/list','params':{}}
                    try:
                        r=opener.open(urllib.request.Request(base+'/mcp',json.dumps(payload).encode(),{'Content-Type':'application/json','Accept':'application/json, text/event-stream'}));code=r.status;r.close()
                    except urllib.error.HTTPError as e:code=e.code
                    assert code==400,('MCP cookie request without CSRF',code)
                    # Koruma yalnız engellemekle kalmamalı: gerçek sayfa tokenıyla yazma başarılı olmalı.
                    import re, html
                    page=opener.open(base+'/Portal/PetForm').read().decode()
                    match=re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"',page)
                    assert match,'Real MVC anti-forgery input missing'
                    csrf=html.unescape(match.group(1))
                    headers={'Content-Type':'application/json','X-CSRF-TOKEN':csrf}
                    with opener.open(urllib.request.Request(base+'/api/pets',json.dumps(body).encode(),headers)) as response:
                        assert response.status==201
                        pet=json.loads(response.read())
                    # PUT ve DELETE de cookie + token olmadan reddedilir; geçerli tokenla silinebilir.
                    for verb in ('PUT','DELETE'):
                        raw=json.dumps(body).encode() if verb=='PUT' else None
                        try:
                            r=opener.open(urllib.request.Request(base+f"/api/pets/{pet['id']}",raw,{'Content-Type':'application/json'},method=verb));code=r.status;r.close()
                        except urllib.error.HTTPError as e:code=e.code
                        assert code==400,(verb,'CSRF token required',code)
                    with opener.open(urllib.request.Request(base+f"/api/pets/{pet['id']}",headers=headers,method='DELETE')) as response:
                        assert response.status==200
                    # MVC mutasyonları da global API middleware dışında action filtresiyle korunur.
                    try:
                        r=opener.open(urllib.request.Request(base+'/Portal/SavePet',b'name=NoToken',{'Content-Type':'application/x-www-form-urlencoded'}));code=r.status;r.close()
                    except urllib.error.HTTPError as e:code=e.code
                    assert code==400,('MVC POST without CSRF',code)
                    print('PASS: MVC/API/MCP cookie CSRF, fake Bearer rejection; valid token POST/DELETE succeeds')
                if case=='pet_reapproval':
                    a=login('uye@patitakip.local');v=login('veteriner@patitakip.local')
                    day=datetime.date.today()+datetime.timedelta(days=12)
                    while day.weekday()==6:day+=datetime.timedelta(days=1)
                    body={'petId':1,'serviceId':1,'veterinarianId':1,'startsAt':f'{day}T10:00:00'}
                    code,first=request('/api/appointments',body,a);assert code==201,(code,first)
                    aid=first['id']
                    assert request(f'/api/appointments/{aid}/status',{'status':'Reddedildi','notes':''},v,'PUT')[0]==200
                    code,second=request('/api/appointments',{**body,'veterinarianId':2},a);assert code==201,(code,second)
                    code,result=request(f'/api/appointments/{aid}/status',{'status':'Onaylandi','notes':''},v,'PUT')
                    assert code==409,('Same pet cannot be reapproved at two vets simultaneously',code,result)
                    print('PASS: rejected booking cannot reactivate over same pet appointment at another vet')
            finally:
                app.terminate()
                try:app.wait(timeout=10)
                except subprocess.TimeoutExpired:app.kill();app.wait()

if __name__=='__main__':
    case=sys.argv[1] if len(sys.argv)>1 else 'all'
    if case in ('dashboard','all'):dashboard()
    for name in ('home','clinic','csrf','pet_reapproval','suite'):
        if case in (name,'all'):http_case(name)
