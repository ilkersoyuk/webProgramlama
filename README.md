# PatiTakip — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| Öğrenci numarası | Adı soyadı |
|---|---|
| B241210059 | İlker Ahmet Söyük |
| B241210027 | Mehmet Emin Bilgin |

**Ders grubu:** 1. Öğretim B Şubesi  
**GitHub bağlantısı:** https://github.com/ilkersoyuk/webProgramlama

2026–2027 Güz Dönemi · Web Programlama Dersi Proje Ödevi

## Proje hakkında

PatiTakip, bir veteriner kliniği için ASP.NET Core MVC ile yaptığımız randevu ve hasta takip sitesidir. Hayvan sahibi hayvanlarını kaydeder, aşı tarihlerini görür ve boş saatlerden randevu alır. Veteriner kendi randevularını onaylar veya reddeder, muayene notu yazar. Yönetici hizmetleri, hekimleri ve çalışma saatlerini düzenler. Projeyi tek klinik üzerinden yaptık.

## Kullandığımız teknolojiler

- ASP.NET Core MVC (.NET 10) ve C#
- SQLite, Entity Framework Core (Code First + Migration), LINQ
- ASP.NET Core Identity (üç rol: Admin, Veteriner, Uye)
- ModelContextProtocol.AspNetCore (MCP sunucusu)
- Bootstrap 5, HTML, CSS, JavaScript, jQuery

## Çalıştırma

.NET 10 SDK kurulu olmalıdır. `BASLAT.cmd` dosyasına çift tıklayın ya da proje klasöründe şunu yazın:

```text
dotnet run --no-launch-profile --urls http://localhost:5080
```

Sonra tarayıcıdan `http://localhost:5080` adresine gidin. Veritabanı ilk açılışta kendiliğinden oluşur ve örnek veriler eklenir.

### Demo hesaplar

| Rol | E-posta | Şifre |
|---|---|---|
| Admin | b241210059@sakarya.edu.tr | sau |
| Veteriner | veteriner@patitakip.local | Pati123! |
| Veteriner | hekim@patitakip.local | Pati123! |
| Üye | uye@patitakip.local | Pati123! |
| Üye | diger@patitakip.local | Pati123! |

## Roller

| İşlem | Üye | Veteriner | Admin |
|---|---|---|---|
| Hayvan ve aşı görme | Kendi kayıtları | Kendi hastaları | Hepsi |
| Randevu alma | Evet | Hayır | Evet |
| Randevu onay / red | Hayır | Kendi randevuları | Evet |
| Muayene notu | Hayır | Evet | Hayır |
| Hizmet, hekim, saat yönetimi ve rapor | Hayır | Hayır | Evet |
| Randevu kaydını silme | Hayır (iptal edebilir) | Hayır | Evet |

Bir üye adres çubuğunda id değiştirse bile başka üyenin kaydını göremez, "bulunamadı" hatası alır.

## Veritabanı modeli

![ER diyagramı](docs/er-diyagrami.png)

- Bir kullanıcının birden çok hayvanı olabilir (`Pet.OwnerId`).
- Her hayvanın birden çok aşısı ve randevusu olabilir.
- Hekimler ile hizmetler arasında çoka çok ilişki vardır (`VetService` tablosu).
- Randevu; hayvan, hizmet ve hekime bağlıdır. Süre ve ücret randevu alındığı andaki değerle saklanır.
- Tek klinik olduğu için `Clinic` ve `ClinicHour` tablolarında ayrıca klinik numarası yoktur.

## Proje yapısı

```text
Controllers/   Sayfalar (MVC), REST API ve giriş-kayıt
Services/      İş kuralları (ClinicService) ve örnek veriler
Models/        Tablolar, form modelleri ve DTO'lar
Views/         Razor sayfaları
Mcp/           MCP araçları
Migrations/    EF Core migration dosyaları
wwwroot/       CSS, JavaScript ve görseller
```

Doğrulama mesajları (form, REST API, MCP ve kayıt sayfası) Türkçedir (`Services/TurkishMessages.cs`).

Sayfalar, REST API ve MCP araçları aynı `ClinicService` sınıfını kullanır. Böylece kurallar tek yerde yazılmış olur.

## Evcil hayvan fotoğrafı

Hayvan eklerken veya düzenlerken isteğe bağlı fotoğraf yüklenebilir (jpg, png, webp; en fazla 2 MB). Sunucu uzantıyı, boyutu ve dosya imzasını denetler. Dosyalar `wwwroot/uploads/pets` klasörüne kaydedilir (depoya eklenmez), veritabanında yalnızca dosya adı (`Pet.PhotoFile`) tutulur. Hayvan silinince veya fotoğraf değişince eski dosya da silinir.

## Randevu kuralları

- Geçmiş bir saate randevu alınamaz, saatler 10 dakikalık adımlarla seçilir.
- Hekim seçilen hizmeti veriyor olmalıdır.
- Randevu hem klinik hem hekim çalışma saatine sığmalıdır.
- Hizmet süresi hesaba katılarak çakışan randevu engellenir.
- Yeni randevu "Bekliyor" durumunda oluşur; Admin veya ilgili veteriner onaylar ya da reddeder.

## REST API

API uçları giriş ister. Önce `POST /auth/login` ile anahtar alınır ve sonraki isteklere `Authorization: Bearer <anahtar>` olarak eklenir.

| Adres | Ne yapar |
|---|---|
| `/api/pets` | Hayvan listeleme, ekleme, güncelleme, silme |
| `/api/vaccines` | Aşı işlemleri (`?petId=` veya `?name=` ile filtre) |
| `/api/services` | Hizmetler (değiştirme sadece Admin) |
| `/api/veterinarians` | Hekimler (değiştirme sadece Admin) |
| `/api/slots?serviceId=1&date=2026-12-14` | Boş saatler |
| `/api/appointments` | Randevu işlemleri (silme sadece Admin) |
| `/api/appointments/{id}/status` | Onay, red, tamamlama |
| `/api/clinic`, `/api/hours` | Klinik bilgisi ve çalışma saatleri |
| `/api/reports` | Hizmete göre randevu sayısı ve ciro (Admin) |

Uygun durum kodları döner: 200, 201, 400, 401, 403, 404, 409.

### Örnek istek ve cevap

```http
GET /api/vaccines?name=Pamuk
Authorization: Bearer <anahtar>
```

```json
[
  { "id": 1, "petId": 1, "petName": "Pamuk", "name": "Karma aşı", "givenDate": "2026-01-13", "nextDose": "2026-12-27" },
  { "id": 2, "petId": 1, "petName": "Pamuk", "name": "Kuduz", "givenDate": "2026-06-13", "nextDose": "2027-06-13" }
]
```

## MCP (yapay zekâ asistanı bağlantısı)

MCP adresi `http://localhost:5080/mcp`. Giriş anahtarı olmadan erişilemez ve her kullanıcı yalnızca kendi verisini görür.

| Araç | Parametreler | Ne yapar |
|---|---|---|
| `hayvanlarim` | yok | Hayvanları listeler |
| `hizmetler` | yok | Hizmet, süre ve ücretleri listeler |
| `uygun_saatler` | `hizmetId`, `tarih` | Boş hekim ve saatleri getirir |
| `asi_takvimi` | `hayvanAdi` | Geçmiş ve yaklaşan aşıları getirir |
| `randevu_olustur` | `hayvanId`, `hizmetId`, `veterinerId`, `tarihSaat` | "Bekliyor" randevusu oluşturur (veri yazar) |

### VS Code ile deneme

1. `BASLAT.cmd` ile siteyi çalıştırın.
2. `MCP-ANAHTAR-AL.cmd` dosyasını çalıştırın; anahtar panoya kopyalanır (yaklaşık 1 saat geçerli).
3. Klasörü VS Code ile açın, `Ctrl+Shift+P` → `MCP: List Servers` → `patitakip` → `Start`, sorulunca anahtarı yapıştırın.
4. Copilot sohbetine yazın: "Pamuk'un bir sonraki aşısı ne zaman?"

### Sitedeki Klinik asistanı sayfası

Ek program kurmadan denemek için menüden **Klinik asistanı** sayfası açılır. Buradaki düğmeler aynı MCP araçlarını çağırır. Bu sayfa bir sohbet botu değildir.

![Klinik asistanı](docs/ekran-goruntuleri/19-klinik-asistani.png)

### MCP istemcisinden araç çağrısı

Araç listesi:

![MCP araç listesi](docs/ekran-goruntuleri/09-mcp-arac-kesfi.png)

`asi_takvimi` çağrısı ve cevabı:

![MCP aşı takvimi çağrısı](docs/ekran-goruntuleri/10-mcp-asi-cagrisi.png)

## Ekran görüntüleri

### Giriş ve kayıt
![Giriş](docs/ekran-goruntuleri/01-giris.png)
![Kayıt](docs/ekran-goruntuleri/02-kayit.png)

### Hayvan sahibi
![Genel bakış](docs/ekran-goruntuleri/03-uye-paneli.png)
![Hayvanlar](docs/ekran-goruntuleri/04-hayvanlar.png)
![Hayvan detayı](docs/ekran-goruntuleri/05-hayvan-detayi.png)
![Aşı takvimi](docs/ekran-goruntuleri/06-asilar.png)
![Randevular](docs/ekran-goruntuleri/07-randevular.png)
![Uygun saatler](docs/ekran-goruntuleri/08-uygun-saatler.png)
![Mobil görünüm](docs/ekran-goruntuleri/11-mobil.png)

### Yönetici
![Yönetici paneli](docs/ekran-goruntuleri/12-yonetici-paneli.png)
![Hizmetler](docs/ekran-goruntuleri/13-hizmetler.png)
![Veterinerler](docs/ekran-goruntuleri/14-veterinerler.png)
![Klinik](docs/ekran-goruntuleri/15-klinik.png)
![Çalışma saatleri](docs/ekran-goruntuleri/16-calisma-saatleri.png)
![Raporlar](docs/ekran-goruntuleri/17-rest-raporlari.png)

### Veteriner
![Veteriner randevu ekranı](docs/ekran-goruntuleri/18-veteriner-randevu.png)
