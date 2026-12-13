# PatiTakip — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| Öğrenci numarası | Adı soyadı |
|---|---|
| B241210059 | İlker Ahmet Söyük |
| B241210027 | Mehmet Emin Bilgin |

Ders grubu: 1. Öğretim B Şubesi  
GitHub bağlantısı: https://github.com/ilkersoyuk/webProgramlama

2026–2027 Güz Dönemi · Web Programlama Dersi Proje Raporu

> Bu dosya ödevde istenen ana rapordur.

## 1. Projenin amacı ve kapsamı

PatiTakip, hayvan sahiplerinin evcil hayvanlarının aşılarını izleyebildiği ve uygun saatlere randevu alabildiği, veterinerlerin kendilerine atanmış randevuları yönettiği bir web uygulamasıdır. Tek klinik üzerinden geliştirilmiştir; yönergede tek klinik uygulamalarına izin verilmektedir.

Hayvan sahibi birden fazla hayvan kaydedebilir; muayene ve aşı kayıtlarını, geçmiş ve yaklaşan randevularını görebilir. Yönetici hizmetleri, ücretleri, veterinerleri ve çalışma saatlerini düzenler. Veteriner kendisine atanmış randevuyu onaylar veya reddeder; tamamlanan muayeneye not yazar. Aynı işlemler korumalı REST API ve MCP sunucusu üzerinden de kullanılabilir.

Bu proje statik bir `index.html` sitesi değildir. ASP.NET Core MVC sunucusu Razor `.cshtml` sayfalarını HTML olarak üretir. Ana sayfanın dosyası `Views/Portal/Index.cshtml`, genel görünüm `Views/Shared/_Layout.cshtml` içindedir. Sayfalar dosyaya çift tıklayarak değil sunucu üzerinden açılır.

## 2. Kullanılan teknolojiler

| Alan | Kullanılan teknoloji |
|---|---|
| Sunucu | C#, ASP.NET Core MVC, .NET 10 |
| Veritabanı | SQLite, Entity Framework Core 10.0.16, LINQ |
| Şema yönetimi | Code First, gerçek EF Core migration, başlangıçta `MigrateAsync()` |
| Kimlik/yetki | ASP.NET Core Identity, cookie ve Identity bearer token, üç rol |
| MCP | Resmî `ModelContextProtocol.AspNetCore` 2.4.0, Streamable HTTP |
| Arayüz | HTML5, CSS3, JavaScript, Bootstrap 5, jQuery |
| Doğrulama | DataAnnotations, jQuery Validation ve unobtrusive validation |
| Otomatik test | Python HTTP testleri, gerçek SQLite ve Chrome/Playwright |

Bootstrap, jQuery ve doğrulama dosyaları yereldir. Arayüzün çalışması için harici CDN bağlantısı gerekmez. Paketlerin ilk geri yüklenmesinde internet bağlantısı gerekir. Ücretli yapay zekâ aboneliği gerekmez.

## 3. Kurulum ve çalıştırma

### Bu bilgisayarda

1. Proje klasöründeki `BASLAT.cmd` dosyasına çift tıklayın.
2. Komut penceresini açık tutun.
3. Tarayıcıdan `http://localhost:5080/Account/Login` adresini açın.
4. Aşağıdaki demo hesaplardan biriyle giriş yapın.
5. Durdurmak için sunucu penceresinde `Ctrl+C` kullanın.

Sunucu zaten çalışıyorsa ikinci kez başlatmayın. Adres çubuğunda doğrudan `/Account/Login` kullanın; oturum gerektiren bir adrese anonim erişim 401 döndürebilir.

### Başka bilgisayarda

.NET 10 SDK kurulu olmalıdır. Proje kökünde:

```text
dotnet restore
dotnet build
dotnet run --no-launch-profile --urls http://localhost:5080
```

Bu bilgisayardaki özel SDK yolu `%USERPROFILE%\.dotnet10\dotnet.exe` şeklindedir. Başlatma dosyası bunu bulur; bulunmazsa PATH üzerindeki `dotnet` komutunu kullanır. Eski .NET 8/9 SDK projenin `net10.0` hedefini derlemek için yeterli değildir.

Veritabanı `App_Data/patitakip.db` içinde tutulur. İlk açılışta migration ve demo seed uygulanır. `Migrations/20261119110121_InitialCreate.cs` ilk şemayı, `AppDbModelSnapshot.cs` model anlık görüntüsünü içerir. `EnsureCreated` kullanılmaz. Mevcut kullanıcı verisini kaybetmemek için veritabanını silmeyin. İzole testler kendi geçici veritabanlarını kullanır.

### Demo hesaplar

| Rol | E-posta | Şifre |
|---|---|---|
| Admin | b241210059@sakarya.edu.tr | sau |
| Veteriner | veteriner@patitakip.local | Pati123! |
| İkinci veteriner | hekim@patitakip.local | Pati123! |
| Üye | uye@patitakip.local | Pati123! |
| Diğer üye | diger@patitakip.local | Pati123! |

Yönergedeki `ogrencinumarasi@sakarya.edu.tr` biçimi öğrenci numarasıyla (b241210059) karşılanmıştır. Admin seed adresi `Demo__AdminEmail` ortam değişkeniyle değiştirilebilir (`Services/Seed.cs`).

`sau` yalnızca yönergede istenen demo admin hesabı için kullanılan istisnadır. Yeni üyeler en az 8 karakter, büyük/küçük harf, sayı ve özel karakter içeren şifre kullanır. Yeni kayıtlar yalnızca `Uye` rolüne atanır. Demo şifreler gerçek üretimde kullanılmamalıdır; internete açmadan önce demo seed kaldırılmalı, şifreler değiştirilmeli ve HTTPS yapılandırılmalıdır.

## 4. Roller ve kullanım akışları

| İşlem | Üye | Veteriner | Admin |
|---|---|---|---|
| Hayvan ve aşı görüntüleme | Kendi kayıtları | Atanan hastalar | Tüm kayıtlar |
| Hayvan/randevu işlemleri | Sahiplik ve durum kurallarıyla | Atanmış kayıtlar ve rol sınırlarıyla | Yönetim yetkileriyle |
| Randevu kaydını kalıcı silme | Hayır (iptal edebilir) | Hayır | Evet |
| Randevu onay/red | Hayır | Kendi randevuları | Evet |
| Muayene notu ve tamamlama | Hayır | Yalnızca atanmış hekim | Hekim yerine not yazamaz |
| Hizmet/hekim/klinik/saat yönetimi | Hayır | Hayır | Evet |
| Hizmet bazlı ciro raporu | Hayır | Hayır | Evet |
| MCP araçları | Kendi verileri | Yetkili olduğu veriler | Yetkisi kapsamındaki veriler |

### Hayvan sahibi

Kayıt ol → giriş yap → evcil hayvan ekle → hizmet seç → uygun saatleri getir → hekim/saat seç → randevu oluştur. Yeni randevu `Bekliyor` durumundadır. Kendi hayvanının aşı geçmişi ve sonraki doz tarihleri Aşı Takvimi ekranından izlenir.

### Veteriner

Giriş yap → kendi randevusunu aç → onayla/reddet → muayene sonrasında not girip tamamla. Farklı hekime atanmış randevuya id değiştirerek erişilemez. Tamamlama için muayene notu gerekir.

### Yönetici

Hizmet ve fiyatları belirle → hekimleri ve sunabildikleri hizmetleri tanımla → klinik/hekim saatlerini düzenle → bekleyen randevuları yönet → raporları incele. Tek klinik tasarımında klinik bilgisi düzenlenir; birden fazla klinik CRUD modülü bulunmaz ve yönerge bunu zorunlu tutmaz.

## 5. Veritabanı modeli ve ER diyagramı

![Veritabanı ER diyagramı](docs/er-diyagrami.png)

Diyagramın vektörel sürümü: [er-diyagrami.svg](docs/er-diyagrami.svg).

| Varlık | Önemli alanlar | İlişki |
|---|---|---|
| AppUser / AspNetUsers | Id, Email, FullName, Identity alanları | Bir sahip N hayvan; kullanıcı 0/1 veteriner profili |
| Pet | Id, OwnerId, Name, Species, Breed, BirthDate, Weight | Sahibe bağlı; N aşı ve N randevu |
| Vaccine | Id, PetId, Name, GivenDate, NextDose | Tek hayvana bağlı; NextDose isteğe bağlı |
| Veterinarian | Id, UserId, Name, Specialty | Identity hesabına, N saate ve N hizmete bağlı |
| Service | Id, Name, Description, DurationMinutes, Price | N hekim tarafından sunulabilir |
| VetService | VeterinarianId, ServiceId | Bileşik anahtar; hekim–hizmet N:N bağlantısı |
| VetHour | Id, VeterinarianId, Day, OpenMinute, CloseMinute | Hekimin haftalık müsaitlik aralığı |
| Appointment | PetId, ServiceId, VeterinarianId, StartsAt, EndsAt, DurationMinutes, Price, Status, Notes | Hayvan, hizmet ve hekime bağlı |
| Clinic | Id, Name, Address, Phone | Tek klinik bilgisi |
| ClinicHour | Id, Day, OpenMinute, CloseMinute | Gün bazlı tek klinik çalışma ayarı |

Gerçek modelde `ClinicHour` içinde `ClinicId` bulunmaz: uygulama tek klinik olduğundan bu kayıtlar ortak klinik ayarlarıdır. Diyagramda olmayan bir FK varmış gibi gösterilmemiştir. Identity rol ilişkisi `AspNetUsers → AspNetUserRoles ← AspNetRoles` üzerinden N:N'dir. Identity claims/login/token yardımcı tabloları diyagramda okunabilirlik için ayrı ayrı çizilmemiştir.

Hekimin `UserId` alanı ve klinik saatinin `Day` alanı benzersiz indekslidir. Randevunun hekim/başlangıç alanında indeks bulunur. Randevuya bağlı hayvan, hizmet ve hekim silinmek istenirse ilişki korunur ve uygulama açıklamalı 409 döndürür; bu durumda randevu kaydını yalnızca yönetici silebilir. `Day` alanı .NET `DayOfWeek` değeridir: Pazar 0, Pazartesi 1 … Cumartesi 6. Saatler gece yarısından itibaren dakika olarak tutulur.

Randevu ücreti ve süresi, oluşturulduğu anda hizmetten kopyalanır. Böylece hizmet fiyatı değişse bile eski randevunun kayıtlı bedeli değişmez. Randevu yeniden düzenlenirse güncel hizmete göre tekrar hesaplanır.

## 6. Mimari ve iş kuralları

```text
MVC sayfaları ── PortalController ──┐
REST /api ────── ApiController ─────┼── ClinicService ── AppDb/EF Core ── SQLite
MCP /mcp ─────── VetTools ──────────┘
                     Identity: kimlik, rol ve erişim kontrolü
```

- `Models/Domain.cs`: entity'ler, DbContext, DataAnnotations giriş modelleri ve DTO'lar.
- `Services/ClinicService.cs`: iş kuralları, CRUD, sahiplik, çakışma ve rapor sorguları.
- `Controllers/PortalController.cs`: Razor sayfaları ve form işlemleri.
- `Controllers/ApiController.cs`: DTO üreten HTTP uçları.
- `Controllers/AccountController.cs`: web giriş/kayıt/çıkış.
- `Mcp/VetTools.cs`: aynı servisi kullanan beş gerçek MCP aracı.
- `Views/Portal/`: liste, detay, formlar, rapor ve MCP istemcisi.
- `wwwroot/`: yerel CSS, JavaScript, Bootstrap ve jQuery.
- `tests/`: gerçek HTTP, iş kuralı, güvenlik ve Chrome testleri.

### Randevu uygunluğu

1. Hayvan erişim yetkisi doğrulanır.
2. Tarih geçmişte olamaz; seçimler 10 dakikalık adımlardadır.
3. Hekim seçilen hizmeti sunabilmelidir.
4. Hizmetin tamamı klinik ve hekim çalışma aralığına sığmalıdır.
5. Önceki randevuların süreleri dikkate alınır. Çakışma koşulu:

```csharp
oncekiBaslangic < yeniBitis && oncekiBitis > yeniBaslangic
```

Bir randevunun bittiği anda diğeri başlayabilir. Aynı hayvanın aynı anda başka bir hekimden randevu alması da engellenir. Bekleyen, onaylanan ve tamamlanan randevular ilgili saati kapatır; reddedilen randevu saati serbest bırakır. Yeniden onay ve düzenlemede uygunluk tekrar kontrol edilir. SQLite transaction, kontrol ve kaydı tek işlemde tutar. Paralel iki gerçek rezervasyonda bir isteğin 201, diğerinin 409 döndüğü test edilmiştir.

Durumlar: `Bekliyor`, `Onaylandi`, `Reddedildi`, `Tamamlandi`, `IptalEdildi`. Üye veya yönetici yaklaşan randevuyu iptal edebilir; iptal edilen kayıt geçmişte kalır ve saati boşalır. Kalıcı silme yalnızca yöneticiye açıktır. Muayene notu yalnızca ilgili hekimin tamamlamasında yazılır.

### Güvenlik ve doğrulama

Sahiplik yalnızca listeyi süzerek değil, detay/güncelleme/silme işlemlerinde de kontrol edilir. Başka üyeye ait id ile erişim 404 döndürür. Araç veya formdan gönderilen kullanıcı kimliğine güvenilmez; kimlik doğrulanmış oturumdan alınır.

MVC formlarında anti-forgery; cookie ile yapılan API/MCP yazmalarında `X-CSRF-TOKEN` zorunludur. Harici istemciler doğrulanmış bearer token kullanır. Yanlış bearer token güvenlik kontrolünü atlatmaz. Formlar entity'lere doğrudan bağlanmaz; tipli giriş modelleri kullanılır. DataAnnotations hem sunucu hem jQuery istemci doğrulamasına temel olur. Türkçe sistemde ondalıklı kilo/tutarın yanlış yorumlanmaması için HTML sayı/tarih girdileri invariant kültürle işlenir; gösterimler Türkçe biçimlendirilir.

## 7. REST API ve LINQ kullanımı

Tüm iş uçları kimlik doğrulaması ister. Önce `POST /auth/login` ile token alınır:

```http
POST /auth/login
Content-Type: application/json

{"email":"uye@patitakip.local","password":"Pati123!"}
```

Yanıttaki `accessToken` sonraki isteklere `Authorization: Bearer <accessToken>` şeklinde eklenir. Token Identity opaque token'dır; JWT olarak çözümlenmesi beklenmez. `/auth/register` üye kaydı, `/auth/refresh` token yenilemesi içindir. Token'lar rapora veya kaynak koda kaydedilmez.

| Uç | Yöntem ve amaç |
|---|---|
| `/api/me` | GET: mevcut kullanıcı/roller |
| `/api/pets`, `/api/pets/{id}` | GET liste/detay, POST oluşturma, PUT düzenleme, DELETE silme |
| `/api/vaccines`, `/api/vaccines/{id}` | GET/POST/PUT/DELETE; `?petId=1` veya `?name=Pamuk` filtreleri |
| `/api/services`, `/api/services/{id}` | GET; Admin POST/PUT/DELETE |
| `/api/veterinarians`, `/api/veterinarians/{id}` | GET; Admin POST/PUT/DELETE |
| `/api/slots?serviceId=1&date=yyyy-MM-dd` | GET: uygun hekim ve saatler |
| `/api/appointments`, `/api/appointments/{id}` | GET/POST/PUT; DELETE yalnızca Admin |
| `/api/appointments/{id}/status` | PUT: onay/red/tamamlama, ilgili rol sınırları |
| `/api/clinic` | GET; Admin PUT |
| `/api/hours`, `/api/hours/{id}` | GET; Admin POST/PUT/DELETE; hekim saati silmede `?vet=true` |
| `/api/reports?from=yyyy-MM-dd&to=yyyy-MM-dd` | Admin GET: hizmet bazlı randevu sayısı ve tamamlanan randevulardan ciro |

Dönüşler entity yerine DTO'dur. Sahiplik ve ad/hayvan/tarih filtreleri ile rapor gruplamaları `ClinicService` içindeki LINQ sorgularında uygulanır. Randevu formundaki uygun saatler `/api/slots` çağrısıyla gelir. Rapor ekranı `/api/reports` çağrısı yapar; sonuçlar sayfada JavaScript ile gösterilir. Böylece API yalnızca tanımlanmış değildir; arayüz tarafından gerçekten tüketilir.

HTTP durumları: 200 başarılı okuma/güncelleme/silme, 201 oluşturma ve kaynak yolu, 400 doğrulama hatası, 401 kimlik yok/geçersiz, 403 rol uygun değil, 404 kayıt yok veya kullanıcıya görünmez, 409 randevu çakışması veya ilişkili kayıt nedeniyle işlem yapılamaması.

### Gerçek istek/cevap örneği

Aşağıdaki cevap 12 Aralık 2026 tarihinde çalışan uygulamadan alınmıştır; [ham kayıt](docs/rest-gercek-ornek.json) dosyasında da bulunur. Demo verilerdeki tarihlerdir; kullanıcıya yönelik tıbbi öneri değildir.

```http
GET /api/vaccines?name=Pamuk
Authorization: Bearer <accessToken>
Accept: application/json
```

```http
HTTP/1.1 200 OK
Content-Type: application/json
```

```json
[
  {
    "id": 1,
    "petId": 1,
    "petName": "Pamuk",
    "name": "Karma aşı",
    "givenDate": "2026-01-12",
    "nextDose": "2026-12-26"
  },
  {
    "id": 2,
    "petId": 1,
    "petName": "Pamuk",
    "name": "Kuduz",
    "givenDate": "2026-06-12",
    "nextDose": "2027-06-12"
  }
]
```

Randevu yazma gövdesi aşağıdaki biçimdedir; tarih/saat önce `/api/slots` sonucundan seçilmelidir. Bu şema açıklamasındaki tarih alanı sabit bir örnek randevu değildir:

```text
POST /api/appointments
{"petId":1,"serviceId":1,"veterinarianId":1,"startsAt":"<uygun-saat-yanıtındaki-ISO-değeri>"}
```

## 8. MCP sunucusu ve istemci testi

MCP ucu `http://localhost:5080/mcp` adresindedir ve `RequireAuthorization()` ile korunur. Resmî C# SDK'nın HTTP transport ve authorization filters desteği kullanılır. `VetTools`, MVC/REST ile aynı `ClinicService` katmanını çağırır; iş kuralları kopyalanmaz.

| Araç | Parametreler | Sonuç |
|---|---|---|
| `hayvanlarim` | yok | Erişilebilen hayvanlar ve `hayvanId` değerleri |
| `hizmetler` | yok | Hizmetler, süre, ücret ve `hizmetId` değerleri |
| `uygun_saatler` | `hizmetId`, `tarih` (yyyy-MM-dd) | Hizmet süresi ve dolulukla uygun hekim/saatler |
| `asi_takvimi` | `hayvanAdi` | Kullanıcının erişebildiği hayvanın aşı kayıtları/sonraki dozları |
| `randevu_olustur` | `hayvanId`, `hizmetId`, `veterinerId`, `tarihSaat` | Veritabanına gerçek `Bekliyor` randevusu yazar |

Harici Streamable HTTP istemcisinde adres `/mcp`, kimlik header'ı `Authorization: Bearer <accessToken>` şeklindedir. Token `/auth/login` üzerinden alınır. Kullanıcı id'si araç argümanı değildir; doğrulanmış kimlikten alınır. İş kuralı hataları `isError: true` ve açıklamalı mesaj üretir. Araçlar başka kullanıcının hayvan veya randevusunu göstermez.

### Sitedeki Klinik asistanı sayfasıyla deneme (ek program gerekmez)

1. Üye hesabıyla giriş yapın ve sol menüden **Klinik asistanı** ekranını açın (`/Portal/Mcp`).
2. Hayvanı seçip **Aşı zamanını söyle** düğmesine basın.
3. Hizmet ve tarih seçip **Boş saatleri göster** düğmesine basın.
4. Bir saat seçip **Randevuyu oluştur** deyin. Bu işlem veritabanına gerçek `Bekliyor` kaydı yazar.
5. Gönderilen MCP istekleri ve yanıtları için **Teknik ayrıntılar** bölümünü açın.

Sayfa bir dil modeli veya sohbet arayüzü değildir; düğmeler MCP araçlarını çağırır ve sonucu Türkçe gösterir.

![Klinik asistanı sayfası](docs/ekran-goruntuleri/19-klinik-asistani.png)

### Yapay zekâ asistanıyla deneme (VS Code)

VS Code ve GitHub Copilot sohbeti gerekir. Ayar dosyası hazırdır: [.vscode/mcp.json](.vscode/mcp.json).

1. `BASLAT.cmd` ile uygulamayı çalıştırın.
2. `MCP-ANAHTAR-AL.cmd` dosyasını çalıştırın. Demo üyenin erişim anahtarı panoya kopyalanır (yaklaşık 1 saat geçerlidir).
3. Proje klasörünü VS Code ile açın, `.vscode/mcp.json` dosyasında sunucunun üstündeki **Start** bağlantısına basın ve anahtarı yapıştırın.
4. Copilot sohbetinde **Agent** modunu seçip sorun: “Pamuk'un bir sonraki aşısı ne zaman?”
5. Asistan araç çalıştırmak için izin istediğinde onaylayın.

Başka bir MCP istemcisinde de aynı adres ve `Authorization: Bearer <anahtar>` başlığı kullanılır.

Araç keşfi ekranı:

![Gerçek MCP araç keşfi](docs/ekran-goruntuleri/09-mcp-arac-kesfi.png)

Gerçek `asi_takvimi` çağrısı, parametreleri ve HTTP 200 cevabı:

![Gerçek MCP istemcisinden aşı takvimi çağrısı](docs/ekran-goruntuleri/10-mcp-asi-cagrisi.png)

İstek/yanıt oturumunun metin kaydı: [mcp-gercek-oturum.txt](docs/mcp-gercek-oturum.txt). Bu dosya gerçek sunucu yanıtıdır; örnek cevap uydurulmamıştır.

## 9. Uygulama ekran görüntüleri

Aşağıdaki ekranlar 12 Aralık 2026 tarihinde çalışan uygulamada gerçek Chrome ile alınmıştır. Görseller mockup değildir. Bütün görüntüler `docs/ekran-goruntuleri/` klasöründedir.

### Giriş ve üyelik

![Giriş ekranı](docs/ekran-goruntuleri/01-giris.png)
![Kayıt ekranı](docs/ekran-goruntuleri/02-kayit.png)

### Üye paneli, hayvanlar ve sağlık kayıtları

![Üye paneli](docs/ekran-goruntuleri/03-uye-paneli.png)
![Hayvan listesi](docs/ekran-goruntuleri/04-hayvanlar.png)
![Hayvan detayı](docs/ekran-goruntuleri/05-hayvan-detayi.png)
![Aşı takvimi](docs/ekran-goruntuleri/06-asilar.png)

### Randevu ve uygun saat seçimi

![Randevular](docs/ekran-goruntuleri/07-randevular.png)
![REST API üzerinden uygun saatler](docs/ekran-goruntuleri/08-uygun-saatler.png)

### Yönetim paneli ve tanımlamalar

![Admin paneli](docs/ekran-goruntuleri/12-yonetici-paneli.png)
![Hizmet yönetimi](docs/ekran-goruntuleri/13-hizmetler.png)
![Veteriner yönetimi](docs/ekran-goruntuleri/14-veterinerler.png)
![Klinik bilgileri](docs/ekran-goruntuleri/15-klinik.png)
![Klinik ve hekim çalışma saatleri](docs/ekran-goruntuleri/16-calisma-saatleri.png)
![REST API kullanan rapor ekranı](docs/ekran-goruntuleri/17-rest-raporlari.png)

### Veteriner ekranı ve mobil görünüm

![Atanan veterinerin randevu ekranı](docs/ekran-goruntuleri/18-veteriner-randevu.png)
![Mobil görünüm](docs/ekran-goruntuleri/11-mobil.png)

## 10. Testler ve doğrulama sonuçları

12 Aralık 2026 tarihinde gerçek çalıştırmayla kontrol edildi:

- `dotnet build --no-restore`: **0 uyarı, 0 hata**.
- `dotnet list package --vulnerable --include-transitive`: o anda kullanılan NuGet kaynaklarında bilinen açık bildirilmedi; gelecekteki güvenlik durumuna dair garanti değildir.
- `python tests/run_all.py`: **exit code 0, bütün test betikleri başarılı**.

Ham çıktılar: [test-sonuclari.txt](docs/test-sonuclari.txt), [build-ve-paket-kontrolu.txt](docs/build-ve-paket-kontrolu.txt).

| Test dosyası | Doğrulanan başlıklar |
|---|---|
| `tests/integration.py` | Gerçek HTTP ile kayıt, rezervasyon, ücret/süre, sahiplik, hekim kararları, rapor ve silme |
| `tests/extended.py` | Temel varlıkların CRUD'u, rol izolasyonu, gerçek MCP initialize/list/read/write, MCP IDOR, paralel rezervasyonda 201/409 |
| `tests/rules.py` | Kısmi çakışma, kapanış, yanlış hekim/hizmet, seçim adımı, fiyat snapshot'ı, düzenlemede tekrar hesaplama, bitişe bitişik randevu, ret/yeniden onay |
| `tests/registration.py` | Identity API kaydında yalnızca Uye rolü ve bearer yetkisi |
| `tests/ui_smoke.py` | Chrome giriş, istemcide hatalı formun durdurulması, MVC sayfaları, REST uygun saat/rapor ekranı, gerçek MCP çağrısı, hayvan form CRUD, mobil taşma, CSRF, veteriner not doğrulaması |

Testleri tekrar çalıştırma:

```text
dotnet build
python tests/run_all.py
```

HTTP testleri Python standart kütüphanesini kullanır. UI testleri için Playwright ve Chrome gerekir. `UI_PYTHON` ve `CHROME_PATH` değişkenleriyle konumlar ayarlanabilir. Bu bilgisayarda UI Python `C:/ProgramData/anaconda3/python.exe`, Chrome `C:/Program Files/Google/Chrome/Application/chrome.exe` şeklindedir.

Test çalıştırıcısı ayrı 5098 portu ve geçici SQLite dosyası kullanır; migration ve seed gerçekten uygulanır. Test sonunda sunucu kapanır; kullanıcının normal demo veritabanı değiştirilmez. Ekran görüntülerini yeniden almak için Playwright bulunan Python ile `tests/capture_report.py` çalıştırılabilir; bu betik normal veritabanında yalnızca okuma işlemleri yapar.

## 11. Yönerge karşılığı ve teslim durumu

| Gereksinim | Projedeki karşılık |
|---|---|
| Klinik ve hizmetler/süre/ücret | Clinic, ClinicHour, Service; Admin ekranları |
| Hekim, uzmanlık, hizmet ve müsaitlik | Veterinarian, VetService, VetHour; yönetim formları |
| Üyelik ve çoklu hayvan | Identity + Pet CRUD |
| Aşı ve muayene notu | Vaccine CRUD + ilgili hekim randevu ekranı |
| Süreli randevu, çakışma, onay | ClinicService + Appointment CRUD/durum işlemleri |
| LINQ/DTO REST ve gerçek tüketim | `/api/*`, uygun saat ve rapor ekranları |
| En az 3 MCP aracı ve veri yazma | `/mcp`, VetTools ve gerçek tarayıcı istemcisi |
| Ortak servis ve yetki | ClinicService, Identity, rol/sahiplik testleri |
| Ön yüz ve istemci/sunucu validation | Razor + Bootstrap/jQuery + DataAnnotations |
| Code First migration | Migrations + başlangıç MigrateAsync |
| README/ER/görseller/API/MCP kanıtı | Bu dosya + docs görselleri ve ham çıktılar |

Fotoğraf yükleme isteğe bağlıdır; bu sürümde bulunmaz. Tek klinik seçimi yönergede kabul edilir.

Yönergenin yerel metni: [odev-yonergesi.txt](docs/odev-yonergesi.txt). Ayrıntılı geliştirici notları: [gelistirici-notlari.md](docs/gelistirici-notlari.md).
