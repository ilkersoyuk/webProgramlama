# PatiTakip - Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| Öğrenci numarası | Adı soyadı |
|---|---|
| B241210059 | İlker Ahmet Söyük |
| B241210027 | Mehmet Emin Bilgin |

**Ders grubu:** 1. Öğretim B Şubesi  
**GitHub bağlantısı:** https://github.com/ilkersoyuk/webProgramlama

2026-2027 Güz Dönemi - Web Programlama Dersi Proje Ödevi

## Proje hakkında

PatiTakip, bir veteriner kliniği için yaptığımız randevu ve hasta takip sitesidir. Tek klinik üzerinde çalışıyor.

- **Hayvan sahibi:** üye olur, hayvanlarını ekler, aşı tarihlerini görür, boş saate randevu alır.
- **Veteriner:** kendi randevularını onaylar veya reddeder, muayene notu yazar.
- **Admin:** hizmetleri, hekimleri, çalışma saatlerini ve klinik bilgilerini yönetir, rapor görür.

## Kullanılan teknolojiler

- ASP.NET Core MVC (.NET 10), C#
- SQLite, Entity Framework Core (Code First + Migration), LINQ
- ASP.NET Core Identity (3 rol: Admin, Veteriner, Uye)
- ModelContextProtocol.AspNetCore (MCP sunucusu)
- Bootstrap 5, HTML, CSS, JavaScript, jQuery

## Çalıştırma

.NET 10 SDK kurulu olmalı. `BASLAT.cmd` dosyasına çift tıklayın ya da şunu yazın:

```text
dotnet run --no-launch-profile --urls http://localhost:5080
```

Sonra `http://localhost:5080` adresine gidin. Veritabanı ilk açılışta kendisi oluşur ve örnek veriler eklenir.

### Demo hesaplar

| Rol | E-posta | Şifre |
|---|---|---|
| Admin | b241210059@sakarya.edu.tr | sau |
| Veteriner | veteriner@patitakip.local | Pati123! |
| Veteriner | hekim@patitakip.local | Pati123! |
| Üye | uye@patitakip.local | Pati123! |
| Üye | diger@patitakip.local | Pati123! |

## Roller ve yetkiler

| İşlem | Üye | Veteriner | Admin |
|---|---|---|---|
| Hayvan ve aşı görme | Kendi kayıtları | Kendi hastaları | Hepsi |
| Randevu alma | Evet | Hayır | Evet |
| Randevu onay / red | Hayır | Kendi randevuları | Evet |
| Muayene notu | Hayır | Evet | Hayır |
| Hizmet, hekim, saat yönetimi, rapor | Hayır | Hayır | Evet |
| Randevu silme | Hayır (iptal edebilir) | Hayır | Evet |

Bir üye adres çubuğunda id değiştirse bile başka üyenin hayvanını veya randevusunu göremez, "bulunamadı" (404) alır.

## Veritabanı modeli (ER diyagramı)

![ER diyagramı](docs/er-diyagrami.png)

- Bir kullanıcının birden çok hayvanı olur (`Pet.OwnerId`).
- Bir hayvanın birden çok aşısı ve randevusu olur.
- Hekim ve hizmet arasında çoka çok ilişki var (`VetService` tablosu).
- Randevu; hayvan, hizmet ve hekime bağlıdır. Süre ve ücret randevu alındığı andaki haliyle saklanır.
- Tek klinik olduğu için `Clinic` ve `ClinicHour` tablolarında klinik numarası yok.

## Proje yapısı

```text
Controllers/   MVC sayfaları, REST API, giriş-kayıt
Services/      İş kuralları (ClinicService), örnek veriler
Models/        Tablolar, form modelleri, DTO'lar
Views/         Razor sayfaları
Mcp/           MCP araçları
Migrations/    EF Core migration dosyaları
wwwroot/       CSS, JavaScript, görseller
```

MVC sayfaları, REST API ve MCP araçları aynı `ClinicService` sınıfını kullanır. Kurallar tek yerde yazıldı.

## Randevu kuralları

- Geçmiş saate randevu alınamaz. Saatler 10 dakikalık adımlarla seçilir.
- Hekim, seçilen hizmeti veriyor olmalı.
- Randevu klinik ve hekim çalışma saatine sığmalı.
- Hizmet süresi hesaba katılır, çakışan randevu engellenir.
- Yeni randevu "Bekliyor" olur. Admin veya ilgili veteriner onaylar ya da reddeder.

## Evcil hayvan fotoğrafı

Hayvan eklerken isteğe bağlı fotoğraf yüklenebilir (jpg, png, webp, en fazla 2 MB). Dosya `wwwroot/uploads/pets` klasörüne kaydedilir, veritabanında sadece dosya adı tutulur.

## REST API

API için önce `POST /auth/login` ile anahtar (token) alınır. Sonraki isteklere `Authorization: Bearer <anahtar>` eklenir.

| Adres | Ne yapar |
|---|---|
| `/api/pets` | Hayvan listele, ekle, güncelle, sil |
| `/api/vaccines` | Aşı işlemleri (`?petId=` veya `?name=` ile filtre) |
| `/api/services` | Hizmetler (değiştirmek sadece Admin) |
| `/api/veterinarians` | Hekimler (değiştirmek sadece Admin) |
| `/api/slots?serviceId=1&date=2026-12-21` | Boş saatler |
| `/api/appointments` | Randevu işlemleri (silmek sadece Admin) |
| `/api/appointments/{id}/status` | Onay, red, tamamlama |
| `/api/clinic`, `/api/hours` | Klinik bilgisi ve çalışma saatleri |
| `/api/reports` | Hizmete göre randevu sayısı ve ciro (Admin) |

Durum kodları: 200, 201, 400, 401, 403, 404, 409.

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

MCP adresi: `http://localhost:5080/mcp`. Giriş anahtarı olmadan erişilmez, her kullanıcı sadece kendi verisini görür.

| Araç | Parametreler | Ne yapar |
|---|---|---|
| `hayvanlarim` | yok | Hayvanları listeler |
| `hizmetler` | yok | Hizmet, süre ve ücretleri listeler |
| `uygun_saatler` | `hizmetId`, `tarih` | Boş hekim ve saatleri getirir |
| `asi_takvimi` | `hayvanAdi` | Geçmiş ve yaklaşan aşıları getirir |
| `randevu_olustur` | `hayvanId`, `hizmetId`, `veterinerId`, `tarihSaat` | "Bekliyor" randevusu oluşturur (veri yazar) |

### VS Code ile deneme

1. `BASLAT.cmd` ile siteyi çalıştırın.
2. `MCP-ANAHTAR-AL.cmd` dosyasını çalıştırın. Anahtar panoya kopyalanır (yaklaşık 1 saat geçerli).
3. Klasörü VS Code ile açın. `Ctrl+Shift+P` > `MCP: List Servers` > `patitakip` > `Start`. Sorulunca anahtarı yapıştırın.
4. Sohbete yazın: "Pamuk'un bir sonraki aşısı ne zaman?"

### MCP istemcisinden araç çağrısı

Araç listesi:

![MCP araç listesi](docs/ekran-goruntuleri/09-mcp-arac-kesfi.png)

`asi_takvimi` çağrısı ve cevabı:

![MCP aşı takvimi çağrısı](docs/ekran-goruntuleri/10-mcp-asi-cagrisi.png)

Sitede ayrıca **Klinik asistanı** sayfası var. Buradaki düğmeler aynı MCP araçlarını çağırır (sohbet botu değildir):

![Klinik asistanı](docs/ekran-goruntuleri/19-klinik-asistani.png)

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
