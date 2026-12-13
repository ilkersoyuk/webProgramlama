# PatiTakip — teknik uygulama notları

Bu dosya çalışan uygulamanın teknik açıklamasıdır. Teslim raporunun README.md olarak hazırlanması ve gerçek öğrenci bilgileriyle tamamlanması gerekir. Öğrenci numarası, adı, ders grubu veya GitHub adresi uydurulmamıştır. GitHub deposu açılmadı; git init/commit/remote çalıştırılmadı.

## Çalıştırma

Proje kökünde .NET 10 SDK ile:

```text
dotnet restore
dotnet build
dotnet run --no-launch-profile --urls http://localhost:5080
```

Bu makinedeki SDK: `C:/Users/İlker Söyük/.dotnet10/dotnet.exe`. Kök dizindeki BASLAT.cmd bu SDK'yı bulur. URL `http://localhost:5080`. Giriş için `/Account/Login` adresini açın; oturumsuz doğrudan korumalı uçlara erişim 401 döndürebilir.

SQLite dosyası content root'a göre `App_Data/patitakip.db` içinde tutulur. `--DatabasePath <tam-yol>` parametresiyle değiştirilebilir. Başlangıçta **gerçek EF migration** `MigrateAsync()` ile uygulanır; `EnsureCreated` kullanılmaz. `Migrations/` Code First ilk migration ve snapshot dosyalarını içerir. Demo veriler yalnızca ilk açılışta eklenir.

## Demo hesaplar

| Rol | E-posta | Şifre |
|---|---|---|
| Admin | b241210059@sakarya.edu.tr | sau |
| Veteriner | veteriner@patitakip.local | Pati123! |
| İkinci veteriner | hekim@patitakip.local | Pati123! |
| Üye | uye@patitakip.local | Pati123! |
| Başka üye | diger@patitakip.local | Pati123! |

Admin adresi `Demo:AdminEmail` / `Demo__AdminEmail` ayarıyla değiştirilebilir. Ödevde istenen `sau` yalnızca seed yöneticisinin demo istisnasıdır. Yeni kullanıcılar en az 8 karakter, büyük/küçük harf, sayı ve özel karakter içeren şifre kullanır. Yeni kayıt daima Uye rolündedir; istemciden rol kabul edilmez. Yeni hekim hesabı yönetici ekranından demo `Pati123!` şifresiyle oluşturulur. Bunlar gerçek üretim kimlik bilgileri değildir; yayın öncesinde demo seed kaldırılmalı, şifreler değiştirilmeli ve HTTPS etkinleştirilmelidir.

## Katmanlar / kodu açıklama

- `Models/Domain.cs`: Identity kullanıcısı, ilişkisel varlıklar, giriş modelleri (DataAnnotations), çıkış DTO'ları ve DbContext.
- `Services/ClinicService.cs`: sahiplik/yetki, tarih/saat, çakışma, CRUD ve rapor kuralları. İş kuralları burada tek yerde bulunur.
- `Controllers/PortalController.cs`: MVC listeleri, detayları ve formları.
- `Controllers/ApiController.cs`: DTO kullanan REST HTTP uçları.
- `Controllers/AccountController.cs`: cookie tabanlı MVC giriş, kayıt, çıkış.
- `Mcp/VetTools.cs`: resmi SDK ile tanımlanmış üç MCP aracı; aynı ClinicService'i çağırır.
- `Views/Portal/Form.cshtml`: giriş modelinin DataAnnotations bilgisinden alanları ve yalnızca ilgili jQuery validation özniteliklerini üretir. Formlar ayrı sunucu action'larına ve tipli giriş modellerine bağlanır. Veritabanı entity'sine doğrudan bind edilmez.
- `wwwroot/css/pati.css`: yerel Bootstrap 5 üzerinde responsive yeşil/krem tema. JS, jQuery validation ve unobtrusive dosyaları yereldir; CDN zorunluluğu yoktur.

## Veritabanı ilişkileri

```mermaid
erDiagram
    AppUser ||--o{ Pet : owns
    AppUser ||--o| Veterinarian : account
    Pet ||--o{ Vaccine : vaccines
    Pet ||--o{ Appointment : appointments
    Veterinarian ||--o{ VetHour : availability
    Veterinarian ||--o{ VetService : offers
    Service ||--o{ VetService : offeredBy
    Veterinarian ||--o{ Appointment : assigned
    Service ||--o{ Appointment : selected
```

Tek Clinic ve haftalık ClinicHour kayıtları bulunur. Appointment ayrıca başlangıç/bitiş, durum, hekim, hayvan, hizmet, **kayıt anındaki süre ve ücret** ile notu saklar. Veteriner-hizmet ilişkisi çoktan çoğa VetService üzerinden kurulur. Day alanı .NET DayOfWeek kullanır: 0 Pazar, 1 Pazartesi … 6 Cumartesi. Çalışma saatleri dakika olarak saklanır; bir hekim için aynı gün ayrık aralıklar desteklenir.

## İş ve güvenlik kuralları

- Üye yalnızca kendi hayvanı, aşıları ve randevularına erişir. URL/JSON id değiştirme, listede filtrelemeden bağımsız olarak detay/yazma/silmede tekrar kontrol edilir. Başka sahibin kaydı 404 döner.
- Veteriner yalnızca kendisine atanmış randevuları ve bu randevulara ait hastaları görür. Başka hekimin randevusunu onaylayamaz. Muayene notunu yalnızca **atanmış veteriner** yazar; Admin dahi muayene notu yazıp tamamlayamaz. Admin onay/red ve diğer yönetim işlerini yapar.
- Randevu geçmişe alınamaz. 10 dakikalık seçim adımları kullanılır. Hizmet süresi bütünüyle hem klinik hem hekim çalışma aralığına sığmalıdır; hekim seçilen hizmeti sunmalıdır.
- Çakışma formülü: `öncekiBaşlangıç < yeniBitiş && öncekiBitiş > yeniBaşlangıç`. Bir randevu bittiği anda yenisi başlayabilir. Aynı hayvanın eşzamanlı farklı hekim randevusu da engellenir.
- Bekleyen/onaylanan/tamamlanan randevular saati kapatır. Reddedilen randevu saati serbest bırakır. Yeniden onaylama uygunluğu yeniden denetler.
- Yeni/düzenlenen randevu Bekliyor olur. Düzenleme süre/ücreti güncel hizmetten yeniden alır ve tüm kontrolleri tekrar çalıştırır. Hizmetin sonradan fiyatının değişmesi önceki randevu snapshot'ını değiştirmez.
- SQLite serializable / BEGIN IMMEDIATE transaction, uygunluk kontrolünü ve randevu kaydını birleştirir. Aynı saate paralel iki gerçek istek testinde biri 201 diğeri 409 döner; process içi bir liste/kilide güvenilmez.
- Cookie ile MVC yazmaları anti-forgery zorunludur. `/api` ve `/mcp` cookie yazmaları X-CSRF-TOKEN header'ı ister. Harici istemci doğrulanmış Identity Bearer token kullanır. Sahip kimliği araç argümanı/JSON'dan değil HttpContext.User taleplerinden alınır.
- HTML number/date alanları invariant kültürde bind edilir; Türkçe Windows'ta 3.5'in 35 olarak okunması engellenir. Görsel tarihler ve para Türkçe biçimlenir.
- Randevusu bulunan hizmet/hekim/hayvan silinmek istenirse 409 ve açıklama döner; önce bağımlı randevular silinmelidir.

## MVC ekranları

`/` genel bakış; `/Portal/Pets`, `/Portal/PetDetails/{id}`, `/Portal/PetForm/{id?}`; `/Portal/Vaccines`, `/Portal/VaccineForm/{id?}`; `/Portal/Appointments`, `/Portal/AppointmentDetails/{id}`, `/Portal/AppointmentForm/{id?}`; `/Portal/Vets`, `/Portal/VetForm/{id?}`; `/Portal/Services`, `/Portal/ServiceForm/{id?}`; `/Portal/Clinic`, `/Portal/ClinicForm`, `/Portal/Hours`, `/Portal/HourForm/{id?}`; `/Portal/Reports`; `/Portal/Mcp`.

Düzenleme ve silme listelerde bulunur; silme POST + anti-forgery + kullanıcı onayı ister. Hekim/hizmet/saat/klinik/rapor yönetimi Admin rolüne açıktır. Randevu formu gerçekten `/api/slots` çağırır; bir uygun saate tıklamak hekim ve tarihi doldurur. Rapor ekranı gerçekten `/api/reports` çağırır.

## REST API

Korumalı API için önce `POST /auth/login` gövdesi `{"email":"uye@patitakip.local","password":"Pati123!"}` gönderilir. Yanıttaki `accessToken` sonraki isteklere `Authorization: Bearer <token>` olarak eklenir. Bu Identity'nin opaque bearer token'ıdır; JWT olduğu varsayılmamalıdır. `/auth/register` yeni Uye oluşturur; `/auth/refresh` token yeniler.

| Yol | Metotlar / açıklama |
|---|---|
| `/api/me` | GET: mevcut e-posta ve roller |
| `/api/pets` / `/api/pets/{id}` | GET list/detail, POST create, PUT update, DELETE |
| `/api/vaccines` / `/api/vaccines/{id}` | GET list/detail, POST, PUT, DELETE; `?petId=1` veya `?name=Pamuk` LINQ filtresi |
| `/api/services` / `/api/services/{id}` | GET list/detail; Admin POST/PUT/DELETE |
| `/api/veterinarians` / `/api/veterinarians/{id}` | GET list/detail; Admin POST/PUT/DELETE |
| `/api/slots?serviceId=1&date=yyyy-MM-dd` | GET: hizmet, klinik/hekim saatleri ve dolulukla uygun seçenekler |
| `/api/appointments` / `/api/appointments/{id}` | GET list/detail, POST, PUT, DELETE |
| `/api/appointments/{id}/status` | PUT: `{"status":"Onaylandi","notes":""}`; onay/red/tamamlama |
| `/api/clinic` | GET; Admin PUT |
| `/api/hours` / `/api/hours/{id}` | GET liste, Admin POST/PUT/DELETE; DELETE hekim saati için `?vet=true` |
| `/api/reports?from=yyyy-MM-dd&to=yyyy-MM-dd` | Admin GET: hizmet bazlı sayılar ve yalnızca tamamlanan randevuların snapshot fiyatlarından ciro |

Durumlar: `Bekliyor`, `Onaylandi`, `Reddedildi`, `Tamamlandi`. Başarı GET/PUT/DELETE 200, oluşturma 201 (+ kaynak yolları), veri doğrulama 400, yetkisiz 401/403, görünmeyen/yok kayıt 404, çakışma/bağımlılık 409. API entity nesnesi yerine DTO döndürür. Randevu oluşturma gövdesi:

```json
{"petId":1,"serviceId":1,"veterinarianId":1,"startsAt":"uygun-saatler-yanitindaki-yerel-ISO-deger"}
```

Örnekteki tarih sabit bir geçmiş tarih olmamalıdır; önce uygun saat yanıtından değer seçilir.

## MCP

Resmi `ModelContextProtocol.AspNetCore` **2.4.0** paketi; `AddMcpServer().WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateless).WithTools<VetTools>().AddAuthorizationFilters()`; `MapMcp("/mcp").RequireAuthorization()`.

| Araç | Parametreler | İş |
|---|---|---|
| `uygun_saatler` | `hizmetId`, `tarih` (yyyy-MM-dd) | Müsait hekim ve başlangıçlar |
| `asi_takvimi` | `hayvanAdi` | Erişilebilir hayvanın geçmiş ve sonraki dozları |
| `randevu_olustur` | `hayvanId`, `hizmetId`, `veterinerId`, `tarihSaat` | Gerçek veritabanına Bekliyor randevusu |

Harici istemcide Streamable HTTP adresi `http://localhost:5080/mcp`; Authorization header yukarıdaki bearer token. Testler ve tarayıcı istemcisi uyumlu `2025-06-18` protokolünü negotiate eder. `initialize`, `tools/list`, `tools/call` gerçek sunucuya gider; SSE veya JSON yanıtı çözülür. Beklenen iş kuralı hataları MCP `isError: true` ve Türkçe açıklama olarak döner; iç exception ayrıntıları açılmaz.

`/Portal/Mcp` ücretli API gerektirmeyen **gerçek MCP tarayıcı istemcisidir**. Bağlan & araçları keşfet düğmesiyle araç şemaları; Aracı çalıştır ile gerçek aşı yanıtı/uygun saatler; yazma aracı için açık onay kutusu ile gerçek randevu oluşturma denenebilir. İstek/yanıt günlüğü ekran görüntüsüne uygundur. API sonucu taklit edilmez.

## Testler ve doğrulama

```text
dotnet build
python tests/run_all.py
```

`run_all.py` 5098 portunda ayrı gerçek uygulama başlatır, scratch altında yeni SQLite dosyasında gerçek migration ve seed uygular; test sonunda kapatıp geçici dosyaları temizler. Demo DB'ye dokunmaz. Python standart kütüphanesi HTTP testleri için yeterlidir. UI testi Playwright ve Chrome kullanır: `pip install playwright`; `UI_PYTHON` ve `CHROME_PATH` ortam değişkenleriyle konumlar değiştirilebilir. Bu makinede UI Python: `C:/ProgramData/anaconda3/python.exe`, Chrome: `C:/Program Files/Google/Chrome/Application/chrome.exe`.

- `integration.py`: kayıt, IDOR, çakışma, geçmiş/saat reddi, rol, hekim onay/tamamlama, silme.
- `extended.py`: tüm temel varlıklarda CRUD, aşı tarihleri, hekim izolasyonu, gerçek MCP list/read/write/IDOR ve açıklamalı çakışma; paralel `[201,409]` testi.
- `rules.py`: kısmi çakışma, kapanışa sığmama, yanlış hekim/hizmet, seçim adımı, snapshot korunması, düzenlemede yeniden hesaplama, bitişe bitişik randevu, reddin saati açması, tekrar onay çakışması.
- `registration.py`: Identity API kaydında yalnızca Uye rolü, bearer kimliği.
- `ui_smoke.py`: gerçek Chrome ile giriş; geçersiz formun ağ isteği olmadan istemcide durması; tüm MVC sayfaları; API saat seçimi/raporu; gerçek MCP tarayıcı çağrısı; formdan hayvan ekle/düzenle/sil; mobil genişlik; CSRF; atanan veterinerin koşullu not doğrulaması ve onay/tamamlama akışı.

NuGet güvenlik taramasında bilinen açık paket bulunmadı. İlk SQLite native paket uyarısı `SQLitePCLRaw.bundle_e_sqlite3` 3.0.5 yükseltmesiyle giderildi. Son teslim raporu kökteki README.md dosyasındadır; gerçek öğrenci bilgileri kullanıcı tarafından tamamlanmalıdır. Gerçek ekran görüntüleri docs/ekran-goruntuleri/ altında, ER görseli docs/er-diyagrami.png içindedir.
