# PatiTakip — Kod üzerinden sunum rehberi

Bu rehberin kaynağı masaüstündeki `webodev.docx` yönergesidir. Resmî proje raporu kökteki README.md'dir; bu dosya sunum hazırlığı içindir. Gereksinimlerin ayrıntılı karşılıkları `gereksinim-matrisi.md` içindedir. GitHub işlemlerinin tamamı kullanıcıya aittir; bu çalışma depo/commit/push/yayın yapmaz.

## 1. Projeyi kısa tanıtma

“PatiTakip, tek veteriner kliniği için randevu ve hasta takibi uygulamasıdır. Hayvan sahibi birden fazla hayvanını kaydeder, uygun hizmet ve hekim saatini seçer. Randevu önce Bekliyor durumunda oluşur. İlgili veteriner veya Admin karar verir; muayeneyi ilgili veteriner not yazarak tamamlar. Aşı geçmişi ve sonraki dozlar saklanır. Aynı iş kuralları web sayfaları, REST API ve MCP araçlarından kullanılabilir.”

Tek klinik seçimi: yönergenin 1. bölümünde açıkça kabul edilir. Fotoğraf yükleme 3. bölümde isteğe bağlıdır; tür simgesi fotoğraf yüklemesi değildir.

## 2. MVC'yi gerçek dosyalarla anlatma

Model: `Models/Domain.cs` içindeki Pet, Vaccine, Appointment gibi sınıflar veritabanındaki alan ve ilişkileri ifade eder. `AppDb`, EF Core'un veritabanı bağlamıdır.

Giriş modeli: PetInput, AppointmentInput gibi sınıflar form/API'den kabul edilen alanlardır. Bunlar entity'lerden ayrıdır; örneğin hayvan sahibi kimliği kullanıcı isteğinden serbestçe alınmaz. DataAnnotations zorunluluk, uzunluk ve aralık kurallarını tanımlar.

DTO: PetDto, AppointmentDto gibi kayıtlar dışarıya gönderilen verinin şeklidir. Veritabanı entity'sini doğrudan döndürmek yerine istenen alanlar seçilir. Identity'nin parola hash'i gibi gereksiz alanları dışarı açılmaz.

ViewModel: `Models/Pages.cs` içindeki DashboardPage, FormPage, ListPage, PetPage gibi modeller ekranın ihtiyaç duyduğu verileri taşır. Bir sayfa bazen birden fazla DTO listesine ihtiyaç duyar.

View: `Views/Portal/Index.cshtml` gibi Razor dosyaları ViewModel'i HTML olarak gösterir. Genel menü ve yerel CSS/JS yüklemesi `_Layout.cshtml` içindedir. Formlar `Form.cshtml`, listeler `List.cshtml` üzerinden ortaklaşır. View veritabanı bağlantısı açmaz.

Controller: `PortalController` HTTP isteğini karşılar, girdiyi bağlar, ModelState'i denetler, servisi çağırır, ardından View veya yönlendirme üretir. `AccountController` giriş/kayıt/çıkış, `ApiController` HTTP API yanıtları içindir.

Servis katmanı: `Services/ClinicService.cs` iş kurallarını tek yerde tutar. Servis MVC'nin dördüncü harfi değildir; Controller'ı iş kurallarından ayıran uygulama katmanıdır. REST Controller ve MCP araçları da aynı servisi çağırdığı için randevu çakışmasını üç kez yazmayız.

Örnek akış:

    Tarayıcı -> GET /Portal/Pets -> PortalController.Pets
            -> ClinicService.Pets -> AppDb / LINQ / SQLite
            -> PetDto listesi -> ListPage -> Views/Portal/List.cshtml -> HTML

    Form POST -> anti-forgery + ModelState -> ClinicService.SavePet
              -> oturumdan sahip kimliği + iş doğrulaması -> SaveChangesAsync
              -> başarıda listeye yönlendirme; hatada aynı formda mesaj

## 3. Program.cs — Uygulama nasıl başlıyor?

Önce `PatiTakip.csproj` içindeki net10.0 hedefini ve paketleri göster. `Program.cs` servis kayıtlarını, DbContext/Identity'yi, MVC ve MCP kurulumunu içerir. Dependency injection, Controller veya araç istediğinde ClinicService/AppDb örneklerini sağlar.

Migration ile şema hazırlanır; demo seed roller ve örnek kayıtları oluşturur. Migration bir klasör ismi değil, gerçek şema değişikliği kaydıdır. EF entity'leri Code First modeldir; SQLite gerçek veritabanıdır. Normal demo veritabanını silerek “kurulum” yapma.

Kimlik doğrulama kim olduğunu, yetkilendirme ise o işlemi yapmaya hakkın olup olmadığını belirler. Giriş yapmış olmak her hayvana erişim hakkı vermez.

## 4. Veritabanını ER üzerinden anlatma

`docs/er-diyagrami.png` dosyasını aç.

- Bir sahip birçok Pet kaydına sahip olabilir.
- Bir Pet birçok Vaccine ve Appointment kaydına bağlanabilir.
- Appointment bir Pet, Service ve Veterinarian kaydına bağlıdır.
- Veterinarian ile Service çoktan çoğa ilişkilidir; VetService ara tablosunda bileşik anahtar bulunur.
- Hekimin haftalık müsaitliği VetHour, tek kliniğin çalışma saatleri ClinicHour ile saklanır.
- Identity kullanıcısının veteriner profili varsa Veterinarian.UserId üzerinden bağlanır.
- Randevunun süre ve fiyatı kayıt anında kopyalanır. Hizmet fiyatı değişince geçmiş randevunun bedeli kendiliğinden değişmez.

Bilinçli ayrım: tek klinik uygulamasında ClinicHour'da ClinicId yoktur; ER diyagramında gerçekte olmayan FK varmış gibi anlatma. İlişkili kayıt silme kısıtları geçmiş randevu bütünlüğünü korur.

## 5. Randevu çakışmasını koddan anlatma

`ClinicService` içindeki uygunluk ve SaveAppointment/SetStatus akışını aç. Yönergenin 4. bölümünde hizmet süresinin çakışmaya dahil edilmesi istenir.

İki zaman aralığı şu durumda kesişir:

    eskiBaslangic < yeniBitis && eskiBitis > yeniBaslangic

Sadece başlangıç saatlerini eşitlik ile karşılaştırmak yetmez; uzun bir hizmet diğerinin ortasına denk gelebilir. Birinin bitişi diğerinin başlangıcına eşitse çakışma yoktur.

Sıralı açıklama:

1. Kullanıcı bu hayvana erişebiliyor mu?
2. Hizmet ve hekim mevcut mu, hekim o hizmeti sunuyor mu?
3. Seçim geçmişte mi; uygulamadaki saat adımına uygun mu?
4. Hizmetin tamamı klinik ve hekim saatlerine sığıyor mu?
5. Hekimin veya hayvanın aynı zaman aralığında engelleyici randevusu var mı?
6. Süre/ücret hizmetten alınarak Bekliyor kaydı yazılır.
7. Düzenleme ve yeniden onayda uygunluk tekrar kontrol edilir.

Kontrol/kayıt işlemlerinin transaction içinde yapılması eşzamanlı rezervasyon riskini yönetir; bunu yalnızca ekrandaki butonun devre dışı olmasıyla açıklama.

## 6. Roller ve ID değiştirerek erişim denemesi

Üye: kendi hayvanları ve kayıtları.
Veteriner: kendisine atanmış hastalar/randevular; kendi randevusuna karar ve not.
Admin: klinik, hekim, hizmet, çalışma saatleri, randevu yönetimi ve raporlar. Admin'in yönetici olması hekim yerine muayene notu yazması anlamına gelmez.

Kodda önce oturumdan kullanıcı kimliğinin alındığını, sonra sorgu ve kayıt bazında sahiplik/atanmış hekim kontrolünü göster. Listeyi filtrelemek tek başına yeterli değildir; detay, düzenleme ve silme de kontrol edilmelidir. Başka üyeye ait id ile istek 404 dönebilir; bu, kayıt varlığını da gizler.

Menüde bir düğmeyi saklamak güvenlik değildir. İstek doğrudan API'ye veya MCP aracına gelse de servis denetler.

CSRF: cookie oturumunda tarayıcı çerezi otomatik gönderir; anti-forgery token sahte yazma isteğine karşı korunmak içindir. MVC formunda token, cookie API/MCP yazmasında X-CSRF-TOKEN kullanılır. Harici istemci doğrulanmış bearer token gönderir. Geçersiz Authorization header güvenlik kontrolünü atlatmamalıdır.

## 7. Validation — İki katmanı birlikte gösterme

`Domain.cs` içindeki bir Input modelinin Required/Range/StringLength kurallarını aç.

İstemci: jQuery Validation/unobtrusive form doldururken hızlı geri bildirim verir; zorunlu alan boşsa form gönderilmez.
Sunucu: ModelState/API doğrulaması aynı kuralları yeniden uygular. JavaScript kapatılabilir veya doğrudan HTTP isteği gönderilebilir; bu yüzden sunucu doğrulaması zorunludur.
İş kuralı: DataAnnotations hekimin o saatte dolu olduğunu bilemez. Bu kural ClinicService içindedir.

## 8. REST API'yi sadece URL listesi olarak bırakma

`Views/Portal/Form.cshtml` içindeki /api/slots fetch çağrısını, ardından `ApiController` ve servis LINQ sorgusunu göster. Rapor sayfası da /api/reports ucunu gerçekten tüketir. Böylece ödevin 5. bölümündeki API kullanımı ve LINQ şartının çalışan arayüz karşılığı görünür.

HTTP sonuçları: 200 başarılı, 201 oluşturuldu, 400 geçersiz girdi, 401 kimlik yok/geçersiz, 403 rol yetersiz, 404 yok/erişim dışında, 409 çakışma veya ilişkili kayıt engeli.

`docs/rest-gercek-ornek.json` tarihli gerçek örnektir; geçmiş kayıtların bugün alınmış gibi sunulmaması gerekir. Token'ı sunum ekran görüntüsüne, README'ye veya kaynağa yapıştırma.

## 9. MCP — Üç araç ve tek servis

`Mcp/VetTools.cs` dosyasını aç:

- uygun_saatler: seçilen hizmet ve günde uygun saatler.
- asi_takvimi: erişilebilen hayvanın aşıları ve sonraki dozları.
- randevu_olustur: gerçek veritabanına Bekliyor randevusu yazar.

MCP bir sohbet ekranının adı değil, araç keşfi ve çağrısı protokolüdür. Sunucu /mcp ucunda kimlik doğrulaması ister. Araç parametrelerindeki hayvan id'si oturumun yerine geçmez. Aynı ClinicService kullanıldığı için MVC'de reddedilen çakışma MCP üzerinden de geçmez.

Canlı gösterim: MCP asistanı -> Bağlan & araçları keşfet -> tools/list -> asi_takvimi -> araç parametresi ve gerçek tools/call yanıtı. Yazma aracı gerçek kayıt oluşturur; normal veride sırf sunum için gereksiz kayıt bırakma, izole test veritabanını kullan.

Bu sayfa bir LLM değildir. Yönerge ücretli AI API'si istemez; asıl şart çağrılabilir ve yetkili MCP sunucusudur.

## 10. pati.txt ile son arayüz kararları

Girişte büyük slogan yerine sade marka ve form; tek sans yazı ailesi, dar form ve mobil tek sütun. Üye panelinde ilk ihtiyaç sıradaki randevu, ardından hayvanların sağlık kayıtlarıdır. Yaklaşan liste ve sayı aynı gelecek + Bekliyor/Onaylandi kuralından üretilmelidir; tamamlanan kayıt sıradaki randevu olamaz. Aşı bilgisi bir yerde gösterilir. Klinik bilgisi üyeye okunur; yönetim işlemleri Admin'e kalır.

## 11. Sunumdan önce kontrol

- BASLAT.cmd ile sunucuyu aç; zaten açıksa ikinci sunucu başlatma.
- Üye, veteriner ve Admin oturumlarını ayrı göster; şifre/token'ı projeksiyonda gereksiz açık bırakma.
- Geçerli hayvan ve uygun gelecek tarih kullan; demo verilerin bugüne göre değişebileceğini unutma.
- Bir yanlış çakışma, bir başkasına erişim ve bir hatalı form örneği göster.
- ER, API örneği ve gerçek MCP ekranları README içinde açılsın.
- Test sonuçlarının tarihini ve hangi veritabanında çalıştığını belirt.
- Bilinmeyen öğrenci/grup/depo alanlarını kendi gerçek bilgilerinle tamamla.
- GitHub ve SABİS işlemleri tamamen kullanıcıya aittir; bu rehber teslimin yapıldığını iddia etmez.
