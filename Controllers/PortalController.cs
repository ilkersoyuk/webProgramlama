using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PatiTakip.Models;
using PatiTakip.Services;

namespace PatiTakip.Controllers;

// Site sayfalarını açan controller. Veritabanı işlemleri ClinicService üzerinden yapılır.
[Authorize]
public partial class PortalController : Controller
{
    readonly ClinicService service;
    public PortalController(ClinicService service) => this.service = service;

    bool Admin => User.IsInRole("Admin");
    bool Vet => User.IsInRole("Veteriner");

    public static string Day(int d) =>
        new[] { "Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi" }[d];

    static List<SelectListItem> Options<T>(
        IEnumerable<T> values,
        Func<T, string> text,
        Func<T, string> key
    ) => values.Select(x => new SelectListItem(text(x), key(x))).ToList();

    async Task<Dictionary<string, List<SelectListItem>>> Choices(
        IReadOnlyList<ServiceDto> services, IReadOnlyList<VetDto> vets
    ) =>
        new()
        {
            ["PetId"] = Options(await service.Pets(), x => x.Name, x => x.Id.ToString()),
            ["ServiceId"] = Options(
                services,
                x => x.Name,
                x => x.Id.ToString()
            ),
            ["VeterinarianId"] = Options(vets, x => x.Name, x => x.Id.ToString()),
            ["ServiceIds"] = Options(services, x => x.Name, x => x.Id.ToString()),
            ["Day"] = Enumerable
                .Range(0, 7)
                .Select(x => new SelectListItem(Day(x), x.ToString()))
                .ToList(),
            ["Status"] = new List<SelectListItem>
            {
                new SelectListItem("Onayla", "Onaylandi"),
                new SelectListItem("Reddet", "Reddedildi"),
                new SelectListItem("Tamamlandı (not zorunlu)", "Tamamlandi"),
            },
        };

    // Ortak form sayfasını hazırlar (hayvan, aşı, hizmet, hekim...).
    async Task<IActionResult> Form(
        string title,
        string subtitle,
        string action,
        object input,
        string back,
        string? hint = null
    )
    {
        var services = await service.Services();
        var vets = await service.Vets();
        var options = await Choices(services, vets);
        if (input is AppointmentInput)
        {
            ViewData["AppointmentServices"] = services;
            ViewData["AppointmentVets"] = vets;
        }
        if (input is PetInput pet)
            ConfigurePetChoices(options, pet);
        return View("Form", new FormPage(title, subtitle, action, input, options, back, hint));
    }

    partial void ConfigurePetChoices(Dictionary<string, List<SelectListItem>> options, PetInput input);

    // Kaydetmeyi dener; iş kuralı hatası olursa mesaj formda gösterilir.
    async Task<bool> Save(Func<Task> action)
    {
        if (!ModelState.IsValid)
            return false;
        try
        {
            await action();
            TempData["Success"] = "Değişiklikler kaydedildi.";
            return true;
        }
        catch (DomainException ex) when (ex.Status == 400 || ex.Status == 409)
        {
            ModelState.AddModelError("", ex.Message);
            Response.StatusCode = ex.Status;
            return false;
        }
    }

    public async Task<IActionResult> Index() =>
        View(
            new DashboardPage(
                await service.Pets(),
                await service.Appointments(),
                await service.Vaccines(),
                await service.Clinic(),
                await service.Services()
            )
        );


    public async Task<IActionResult> PetDetails(int id)
    {
        var p = await service.Pet(id);
        return View(
            new PetPage(
                p,
                await service.Vaccines(id),
                (await service.Appointments()).Where(x => x.PetId == id).ToList()
            )
        );
    }

    public async Task<IActionResult> PetForm(int? id)
    {
        PetInput input = new();
        if (id.HasValue)
        {
            var p = await service.Pet(id.Value);
            input = new()
            {
                Name = p.Name,
                Species = p.Species,
                Breed = p.Breed,
                BirthDate = p.BirthDate,
                Weight = p.Weight,
            };
        }
        return await Form(
            id.HasValue ? "Dostunun bilgilerini düzenle" : "Yeni bir dost ekle",
            "Profil bilgileri sağlık takibinin ilk adımı.",
            "/Portal/SavePet/" + id,
            input,
            "/Portal/Pets"
        );
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePet(int? id, PetInput input)
    {
        if (
            await Save(async () =>
            {
                await service.SavePet(id, input);
            })
        )
            return RedirectToAction("Pets");
        return await Form(
            "Evcil hayvan bilgileri",
            "Bilgileri kontrol ederek tekrar kaydedin.",
            "/Portal/SavePet/" + id,
            input,
            "/Portal/Pets"
        );
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePet(int id)
    {
        await service.DeletePet(id);
        TempData["Success"] = "Evcil hayvan silindi.";
        return RedirectToAction("Pets");
    }


    public async Task<IActionResult> VaccineForm(int? id, int? petId)
    {
        VaccineInput input = new() { PetId = petId ?? 0 };
        if (id.HasValue)
        {
            var v = await service.Vaccine(id.Value);
            input = new()
            {
                PetId = v.PetId,
                Name = v.Name,
                GivenDate = v.GivenDate,
                NextDose = v.NextDose,
            };
        }
        return await Form(
            "Aşı kaydı",
            "Koruyucu bakım, sağlıklı bir geleceğin başlangıcı.",
            "/Portal/SaveVaccine/" + id,
            input,
            "/Portal/Vaccines"
        );
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveVaccine(int? id, VaccineInput input)
    {
        if (
            await Save(async () =>
            {
                await service.SaveVaccine(id, input);
            })
        )
            return RedirectToAction("Vaccines");
        return await Form(
            "Aşı kaydı",
            "Tarihleri ve bilgileri kontrol edin.",
            "/Portal/SaveVaccine/" + id,
            input,
            "/Portal/Vaccines"
        );
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteVaccine(int id)
    {
        await service.DeleteVaccine(id);
        return RedirectToAction("Vaccines");
    }

    // Randevu listesi: yaklaşan / geçmiş / tümü filtresi.
    [HttpGet]
    public async Task<IActionResult> Appointments(string? period, int? petId, string? status)
    {
        period = period is "history" or "all" ? period : "upcoming";
        status = status is not null && AppointmentPresentation.StatusLabels.ContainsKey(status) ? status : null;
        var now = DateTime.Now;
        var rows = (await service.Appointments()).Where(a =>
            (period == "all" || AppointmentPresentation.IsUpcoming(a, now) == (period == "upcoming"))
            && (!petId.HasValue || a.PetId == petId)
            && (status is null || a.Status == status));
        return View(new AppointmentsPage(
            (period == "upcoming" ? rows.OrderBy(a => a.StartsAt) : rows.OrderByDescending(a => a.StartsAt)).ToList(),
            await service.Pets(), period, petId, status, !Vet || Admin, now));
    }

    [HttpGet]
    public async Task<IActionResult> AppointmentDetails(int id)
    {
        var appointment = await service.Appointment(id);
        var result = TempData.Peek("AppointmentResultId") is int resultId && resultId == id
            ? TempData["AppointmentResult"] as string
            : null;
        if (result is not null)
            TempData.Remove("AppointmentResultId");
        return View(new AppointmentDetailsPage(appointment, !Vet || Admin, result));
    }

    [HttpGet, Authorize(Roles = "Admin,Uye")]
    public async Task<IActionResult> AppointmentSlots(int serviceId, DateOnly date, int? vetId, int? petId, int? appointmentId)
    {
        if (!ModelState.IsValid || serviceId < 1 || date == default)
            return BadRequest(new { error = "Geçerli bir hizmet ve tarih seçin." });
        try
        {
            return Json(await service.Slots(serviceId, date, vetId, petId, appointmentId));
        }
        catch (DomainException ex)
        {
            return StatusCode(ex.Status, new { error = ex.Message });
        }
    }

    [HttpGet, Authorize(Roles = "Admin,Uye")]
    public async Task<IActionResult> AppointmentForm(int? id, int? serviceId, int? vetId)
    {
        AppointmentInput input = new() { StartsAt = default };
        if (id.HasValue)
        {
            var a = await service.Appointment(id.Value);
            if (!AppointmentPresentation.IsUpcoming(a, DateTime.Now))
                throw new DomainException(409, "Yalnızca yaklaşan randevular yeniden planlanabilir.");
            input = new()
            {
                PetId = a.PetId,
                ServiceId = a.ServiceId,
                VeterinarianId = a.VeterinarianId,
                StartsAt = a.StartsAt,
            };
        }
        else
        {
            if (serviceId.HasValue && (await service.Services()).Any(s => s.Id == serviceId))
                input.ServiceId = serviceId.Value;
            if (vetId.HasValue && (await service.Vets()).Any(v =>
                v.Id == vetId && (input.ServiceId == 0 || v.ServiceIds.Contains(input.ServiceId))))
                input.VeterinarianId = vetId.Value;
        }
        return await ShowAppointmentForm(id, input);
    }

    Task<IActionResult> ShowAppointmentForm(int? id, AppointmentInput input)
    {
        ViewData["AppointmentId"] = id;
        return Form(
            id.HasValue ? "Randevuyu düzenle" : "Yeni randevu",
            "Dostunuzu ve hizmeti seçin, ardından uygun bir saat belirleyin.",
            Url.Action(nameof(SaveAppointment), new { id })!, input,
            "/Portal/Appointments",
            "Randevu, klinik onayına gönderilir. Süre ve ücret kaydettiğiniz anda geçerli hizmete göre belirlenir.");
    }

    [Authorize(Roles = "Admin,Uye"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAppointment(int? id, AppointmentInput input)
    {
        if (id.HasValue && !AppointmentPresentation.IsUpcoming(await service.Appointment(id.Value), DateTime.Now))
            throw new DomainException(409, "Yalnızca yaklaşan randevular yeniden planlanabilir.");
        if (!ModelState.ContainsKey(nameof(AppointmentInput.StartsAt)))
        {
            input.StartsAt = default;
            ModelState.AddModelError(nameof(AppointmentInput.StartsAt), "Uygun bir saat seçin.");
        }
        if (ModelState.IsValid)
        {
            try
            {
                var saved = await service.SaveAppointment(id, input);
                TempData["AppointmentResultId"] = saved.Id;
                TempData["AppointmentResult"] = id.HasValue ? "Randevunuz güncellendi" : "Randevunuz oluşturuldu";
                return RedirectToAction(nameof(AppointmentDetails), new { id = saved.Id });
            }
            catch (DomainException ex) when (ex.Status is 400 or 409)
            {
                ModelState.AddModelError("", ex.Message);
                Response.StatusCode = ex.Status;
            }
        }
        else
            Response.StatusCode = 400;
        return await ShowAppointmentForm(id, input);
    }

    [Authorize(Roles = "Admin,Uye"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelAppointment(int id)
    {
        await service.CancelAppointment(id);
        TempData["Success"] = "Randevu iptal edildi. Kayıt, randevu geçmişinde durur.";
        return RedirectToAction(nameof(AppointmentDetails), new { id });
    }

    [Authorize(Roles = "Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAppointment(int id)
    {
        await service.DeleteAppointment(id);
        TempData["Success"] = "Randevu kaydı kalıcı olarak silindi.";
        return RedirectToAction(nameof(Appointments), new { period = "all" });
    }

    // Onaylama, reddetme ve tamamlama.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Status(int id, StatusInput input)
    {
        try
        {
            await service.SetStatus(id, input);
            TempData["Success"] = "Randevu durumu güncellendi.";
        }
        catch (DomainException ex) when (ex.Status == 400 || ex.Status == 409)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction("AppointmentDetails", new { id });
    }


    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ServiceForm(int? id)
    {
        ServiceInput input = new();
        if (id.HasValue)
        {
            var s = (await service.Services()).FirstOrDefault(x => x.Id == id)
                ?? throw new DomainException(404, "Hizmet bulunamadı.");
            input = new()
            {
                Name = s.Name,
                DurationMinutes = s.DurationMinutes,
                Price = s.Price,
                Description = s.Description,
            };
        }
        return await Form(
            "Hizmet bilgileri",
            "Süre, tüm randevu çakışma hesaplarında kullanılır.",
            "/Portal/SaveService/" + id,
            input,
            "/Portal/Services"
        );
    }

    [Authorize(Roles = "Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveService(int? id, ServiceInput input)
    {
        if (
            await Save(async () =>
            {
                await service.SaveService(id, input);
            })
        )
            return RedirectToAction("Services");
        return await Form(
            "Hizmet bilgileri",
            "Alanları kontrol edin.",
            "/Portal/SaveService/" + id,
            input,
            "/Portal/Services"
        );
    }

    [Authorize(Roles = "Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteService(int id)
    {
        await service.DeleteService(id);
        return RedirectToAction("Services");
    }


    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> VetForm(int? id)
    {
        VetInput input = new();
        if (id.HasValue)
        {
            var v = (await service.Vets()).FirstOrDefault(x => x.Id == id)
                ?? throw new DomainException(404, "Hekim bulunamadı.");
            input = new()
            {
                Name = v.Name,
                Email = v.Email,
                Specialty = v.Specialty,
                ServiceIds = v.ServiceIds,
            };
        }
        return await Form(
            "Hekim profili",
            "Uzmanlık, hizmetler ve hekim hesabı.",
            "/Portal/SaveVet/" + id,
            input,
            "/Portal/Vets",
            "Yeni hekim hesabı Pati123! demo şifresiyle oluşturulur. Çalışma saatlerini Klinik & saatler bölümünde ekleyin."
        );
    }

    [Authorize(Roles = "Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveVet(int? id, VetInput input)
    {
        if (
            await Save(async () =>
            {
                await service.SaveVet(id, input);
            })
        )
            return RedirectToAction("Vets");
        return await Form(
            "Hekim profili",
            "Alanları kontrol edin.",
            "/Portal/SaveVet/" + id,
            input,
            "/Portal/Vets"
        );
    }

    [Authorize(Roles = "Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteVet(int id)
    {
        await service.DeleteVet(id);
        return RedirectToAction("Vets");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Clinic() => View(await service.Clinic());

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ClinicForm() =>
        await Form(
            "Klinik bilgileri",
            "Tek kliniğin temel bilgileri.",
            "/Portal/SaveClinic",
            await service.Clinic(),
            "/Portal/Clinic"
        );

    [Authorize(Roles = "Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveClinic(ClinicInput input)
    {
        if (await Save(() => service.SaveClinic(input)))
            return RedirectToAction("Clinic");
        return await Form(
            "Klinik bilgileri",
            "Alanları kontrol edin.",
            "/Portal/SaveClinic",
            input,
            "/Portal/Clinic"
        );
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Hours() =>
        View(
            "List",
            new ListPage(
                "Çalışma saatleri",
                "Klinik ve hekim haftalık müsaitlik aralıkları. Tanımsız günler kapalıdır.",
                ["Klinik / Hekim", "Gün", "Başlangıç", "Bitiş"],
                (await service.Hours())
                    .Select(h => new ListRow(
                        h.Id,
                        [h.VeterinarianName, Day(h.Day), h.Open, h.Close],
                        $"/Portal/HourForm/{h.Id}?vet={h.VeterinarianId.HasValue.ToString().ToLower()}",
                        null,
                        $"/Portal/DeleteHour/{h.Id}?vet={h.VeterinarianId.HasValue.ToString().ToLower()}"
                    ))
                    .ToList(),
                "/Portal/HourForm",
                "Saat aralığı ekle"
            )
        );

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> HourForm(int? id, bool vet = false)
    {
        HourInput input = new();
        if (id.HasValue)
        {
            var h = (await service.Hours()).FirstOrDefault(x =>
                x.Id == id && x.VeterinarianId.HasValue == vet
            ) ?? throw new DomainException(404, "Saat bulunamadı.");
            input = new()
            {
                VeterinarianId = h.VeterinarianId,
                Day = h.Day,
                Open = h.Open,
                Close = h.Close,
            };
        }
        return await Form(
            "Çalışma aralığı",
            "Klinik seçimi için hekim alanını boş bırakın.",
            "/Portal/SaveHour/" + id,
            input,
            "/Portal/Hours"
        );
    }

    [Authorize(Roles = "Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveHour(int? id, HourInput input)
    {
        if (await Save(() => service.SaveHour(id, input)))
            return RedirectToAction("Hours");
        return await Form(
            "Çalışma aralığı",
            "Alanları kontrol edin.",
            "/Portal/SaveHour/" + id,
            input,
            "/Portal/Hours"
        );
    }

    [Authorize(Roles = "Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteHour(int id, bool vet = false)
    {
        await service.DeleteHour(id, vet);
        return RedirectToAction("Hours");
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Reports() => View();

    public IActionResult Mcp() => View();
}
