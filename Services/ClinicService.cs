using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PatiTakip.Models;

namespace PatiTakip.Services;

// MVC, REST ve MCP aynı kuralları çağırır. Kimlik yalnızca doğrulanmış taleplerden gelir.
public class ClinicService(
    AppDb db,
    UserManager<AppUser> users,
    IHttpContextAccessor accessor,
    IWebHostEnvironment env
)
{
    ClaimsPrincipal Actor => accessor.HttpContext?.User ?? new ClaimsPrincipal();
    string UserId =>
        Actor.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new DomainException(401, "Oturum açın.");
    bool Admin => Actor.IsInRole("Admin");
    bool Vet => Actor.IsInRole("Veteriner");

    public void RequireAdmin()
    {
        _ = UserId;
        if (!Admin)
            throw new DomainException(403, "Bu işlem yalnızca yöneticiye açıktır.");
    }

    // DataAnnotations kurallarını çalıştırır; hata mesajları Türkçe verilir.
    public static void Validate(object model)
    {
        var errors = new List<string>();
        foreach (var prop in model.GetType().GetProperties())
        {
            var display =
                prop.GetCustomAttributes(typeof(DisplayAttribute), true)
                    .Cast<DisplayAttribute>()
                    .FirstOrDefault()
                    ?.Name ?? prop.Name;
            var value = prop.GetValue(model);
            var context = new ValidationContext(model) { MemberName = prop.Name, DisplayName = display };
            foreach (var attr in prop.GetCustomAttributes(typeof(ValidationAttribute), true).Cast<ValidationAttribute>())
            {
                TurkishMessages.Apply(attr);
                var result = attr.GetValidationResult(value, context);
                if (result != ValidationResult.Success && result?.ErrorMessage != null)
                    errors.Add(result.ErrorMessage);
            }
        }
        if (errors.Count > 0)
            throw new DomainException(400, string.Join(" ", errors));
    }

    const long MaxPhotoBytes = 2 * 1024 * 1024;

    // Fotoğrafı doğrular (uzantı, boyut, dosya imzası) ve wwwroot/uploads/pets içine kaydeder.
    async Task<string?> StorePhoto(IFormFile? photo)
    {
        if (photo == null || photo.Length == 0)
            return null;
        if (photo.Length > MaxPhotoBytes)
            throw new DomainException(400, "Fotoğraf en fazla 2 MB olabilir.");
        var ext = Path.GetExtension(photo.FileName).ToLowerInvariant();
        await using var stream = photo.OpenReadStream();
        var head = new byte[12];
        var read = await stream.ReadAsync(head);
        bool ok = ext switch
        {
            ".jpg" or ".jpeg" => read >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF,
            ".png" => read >= 8 && head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47,
            ".webp" => read >= 12 && head[0] == 'R' && head[1] == 'I' && head[2] == 'F' && head[3] == 'F' && head[8] == 'W' && head[9] == 'E' && head[10] == 'B' && head[11] == 'P',
            _ => false,
        };
        if (!ok)
            throw new DomainException(400, "Fotoğraf jpg, png veya webp biçiminde olmalıdır.");
        var dir = Path.Combine(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), "uploads", "pets");
        Directory.CreateDirectory(dir);
        var name = Guid.NewGuid().ToString("N") + ext;
        stream.Position = 0;
        await using var file = File.Create(Path.Combine(dir, name));
        await stream.CopyToAsync(file);
        return name;
    }

    void RemovePhoto(string? name)
    {
        if (string.IsNullOrEmpty(name) || name != Path.GetFileName(name))
            return;
        var path = Path.Combine(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), "uploads", "pets", name);
        if (File.Exists(path))
            File.Delete(path);
    }

    // Yetki kontrolünün temeli: herkes sadece görebileceği kayıtları sorgular.
    // Admin hepsini, veteriner kendi hastalarını, üye kendi hayvanlarını görür.
    IQueryable<Pet> VisiblePets()
    {
        var uid = UserId;
        return Admin ? db.Pets
            : Vet
                ? db.Pets.Where(p =>
                    db.Appointments.Any(a => a.PetId == p.Id && a.Veterinarian.UserId == uid)
                )
            : db.Pets.Where(p => p.OwnerId == uid);
    }

    IQueryable<Appointment> VisibleAppointments()
    {
        var uid = UserId;
        return Admin ? db.Appointments
            : Vet ? db.Appointments.Where(a => a.Veterinarian.UserId == uid)
            : db.Appointments.Where(a => a.Pet.OwnerId == uid);
    }

    // Başkasının hayvanı istenirse "bulunamadı" (404) döner.
    async Task<Pet> PetEntity(int id, bool write = false)
    {
        var p = await VisiblePets().FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new DomainException(404, "Evcil hayvan bulunamadı.");
        if (write && !Admin && p.OwnerId != UserId)
            throw new DomainException(403, "Hayvan profilini yalnızca sahibi düzenleyebilir.");
        return p;
    }

    static PetDto ToPet(Pet p) =>
        new(
            p.Id,
            p.Name,
            p.Species,
            p.Breed,
            p.BirthDate,
            p.Weight,
            p.PhotoFile == null ? null : "/uploads/pets/" + p.PhotoFile
        );

    static VaccineDto ToVaccine(Vaccine v) =>
        new(v.Id, v.PetId, v.Pet.Name, v.Name, v.GivenDate, v.NextDose);

    static AppointmentDto ToAppointment(Appointment a) =>
        new(
            a.Id,
            a.PetId,
            a.Pet.Name,
            a.ServiceId,
            a.Service.Name,
            a.VeterinarianId,
            a.Veterinarian.Name,
            a.StartsAt,
            a.DurationMinutes,
            a.Price,
            a.Status.ToString(),
            a.Notes
        );

    public async Task<List<PetDto>> Pets() =>
        (await VisiblePets().OrderBy(x => x.Name).ToListAsync()).Select(ToPet).ToList();

    public async Task<PetDto> Pet(int id) => ToPet(await PetEntity(id));

    // id yoksa yeni kayıt, varsa güncelleme.
    public async Task<PetDto> SavePet(int? id, PetInput input)
    {
        Validate(input);
        if (
            input.BirthDate > DateOnly.FromDateTime(DateTime.Today)
            || input.BirthDate < DateOnly.FromDateTime(DateTime.Today.AddYears(-100))
        )
            throw new DomainException(400, "Doğum tarihi geçersiz.");
        if (Vet && !Admin)
            throw new DomainException(403, "Hayvan kaydı üyeler içindir.");
        var p = id.HasValue ? await PetEntity(id.Value, true) : new Pet { OwnerId = UserId };
        p.Name = input.Name.Trim();
        p.Species = input.Species;
        p.Breed = input.Breed;
        p.BirthDate = input.BirthDate;
        p.Weight = input.Weight;
        var oldPhoto = p.PhotoFile;
        var newPhoto = await StorePhoto(input.Photo);
        if (newPhoto != null)
            p.PhotoFile = newPhoto;
        if (!id.HasValue)
            db.Pets.Add(p);
        await db.SaveChangesAsync();
        if (newPhoto != null)
            RemovePhoto(oldPhoto);
        return ToPet(p);
    }

    public async Task DeletePet(int id)
    {
        var p = await PetEntity(id, true);
        if (await db.Appointments.AnyAsync(x => x.PetId == id))
            throw new DomainException(409, "Randevu kaydı bulunan hayvan silinemez; kayıtlar için yöneticiye başvurun.");
        db.Pets.Remove(p);
        await db.SaveChangesAsync();
        RemovePhoto(p.PhotoFile);
    }

    public async Task<List<VaccineDto>> Vaccines(int? petId = null, string? name = null)
    {
        var q = db.Vaccines.Include(x => x.Pet).Where(x => VisiblePets().Any(p => p.Id == x.PetId));
        if (petId.HasValue)
        {
            await PetEntity(petId.Value);
            q = q.Where(x => x.PetId == petId);
        }
        if (!string.IsNullOrWhiteSpace(name))
            q = q.Where(x => x.Pet.Name == name);
        return (await q.OrderBy(x => x.NextDose).ThenByDescending(x => x.GivenDate).ToListAsync())
            .Select(ToVaccine)
            .ToList();
    }

    public async Task<VaccineDto> Vaccine(int id) =>
        (await Vaccines()).FirstOrDefault(x => x.Id == id)
        ?? throw new DomainException(404, "Aşı kaydı bulunamadı.");

    // Sonraki doz tarihi uygulama tarihinden sonra olmak zorunda.
    public async Task<VaccineDto> SaveVaccine(int? id, VaccineInput input)
    {
        Validate(input);
        var pet = await PetEntity(input.PetId);
        if (
            input.GivenDate > DateOnly.FromDateTime(DateTime.Today)
            || input.GivenDate < pet.BirthDate
            || input.NextDose <= input.GivenDate
        )
            throw new DomainException(
                400,
                "Aşı tarihlerini kontrol edin; sonraki doz uygulamadan sonra olmalıdır."
            );
        Vaccine v;
        if (id.HasValue)
        {
            await Vaccine(id.Value);
            v = await db.Vaccines.FindAsync(id.Value)
                ?? throw new DomainException(404, "Aşı bulunamadı.");
        }
        else
            v = new Vaccine();
        v.Pet = pet;
        v.Name = input.Name;
        v.GivenDate = input.GivenDate;
        v.NextDose = input.NextDose;
        if (!id.HasValue)
            db.Vaccines.Add(v);
        await db.SaveChangesAsync();
        return ToVaccine(v);
    }

    public async Task DeleteVaccine(int id)
    {
        await Vaccine(id);
        db.Vaccines.Remove((await db.Vaccines.FindAsync(id))!);
        await db.SaveChangesAsync();
    }

    public Task<List<ServiceDto>> Services() =>
        db
            .Services.OrderBy(x => x.Id)
            .Select(x => new ServiceDto(x.Id, x.Name, x.DurationMinutes, x.Price, x.Description))
            .ToListAsync();

    public async Task<ServiceDto> SaveService(int? id, ServiceInput input)
    {
        RequireAdmin();
        Validate(input);
        var s = id.HasValue ? await db.Services.FindAsync(id) : new Service();
        if (s == null)
            throw new DomainException(404, "Hizmet bulunamadı.");
        s.Name = input.Name;
        s.DurationMinutes = input.DurationMinutes;
        s.Price = input.Price;
        s.Description = input.Description ?? "";
        if (!id.HasValue)
            db.Services.Add(s);
        await db.SaveChangesAsync();
        return new(s.Id, s.Name, s.DurationMinutes, s.Price, s.Description);
    }

    public async Task DeleteService(int id)
    {
        RequireAdmin();
        var s = await db.Services.FindAsync(id)
            ?? throw new DomainException(404, "Hizmet bulunamadı.");
        if (await db.Appointments.AnyAsync(x => x.ServiceId == id))
            throw new DomainException(409, "Randevularda kullanılan hizmet silinemez.");
        db.Services.Remove(s);
        await db.SaveChangesAsync();
    }

    public async Task<List<VetDto>> Vets() =>
        (
            await db
                .Veterinarians.Include(x => x.User)
                .Include(x => x.Services)
                .OrderBy(x => x.Name)
                .ToListAsync()
        )
            .Select(x => new VetDto(
                x.Id,
                x.Name,
                x.Specialty,
                x.User.Email!,
                x.Services.Select(y => y.ServiceId).ToArray()
            ))
            .ToList();

    // Hekim kaydedilirken giriş hesabı yoksa oluşturulur ve hizmetleri bağlanır.
    public async Task<VetDto> SaveVet(int? id, VetInput input)
    {
        RequireAdmin();
        Validate(input);
        if (
            input.ServiceIds.Length == 0
            || await db.Services.CountAsync(x => input.ServiceIds.Contains(x.Id))
                != input.ServiceIds.Distinct().Count()
        )
            throw new DomainException(400, "En az bir geçerli hizmet seçin.");
        var v = id.HasValue
            ? await db
                .Veterinarians.Include(x => x.Services)
                .Include(x => x.User)
                .FirstOrDefaultAsync(x => x.Id == id)
            : new Veterinarian();
        if (v == null)
            throw new DomainException(404, "Hekim bulunamadı.");
        var account = await users.FindByEmailAsync(input.Email);
        if (account != null && !await users.IsInRoleAsync(account, "Veteriner"))
            throw new DomainException(400, "Bu e-posta başka bir role ait.");
        if (account == null)
        {
            account = new AppUser
            {
                UserName = input.Email,
                Email = input.Email,
                FullName = input.Name,
                EmailConfirmed = true,
            };
            var result = await users.CreateAsync(account, "Pati123!");
            if (!result.Succeeded)
                throw new DomainException(
                    400,
                    string.Join(" ", result.Errors.Select(x => x.Description))
                );
            await users.AddToRoleAsync(account, "Veteriner");
        }
        if (await db.Veterinarians.AnyAsync(x => x.UserId == account.Id && x.Id != (id ?? 0)))
            throw new DomainException(409, "Bu hesap zaten bir hekim kaydına bağlı.");
        account.FullName = input.Name;
        v.UserId = account.Id;
        v.User = account;
        v.Name = input.Name;
        v.Specialty = input.Specialty;
        db.VetServices.RemoveRange(v.Services);
        v.Services = input
            .ServiceIds.Distinct()
            .Select(s => new VetService { ServiceId = s })
            .ToList();
        if (!id.HasValue)
            db.Veterinarians.Add(v);
        await db.SaveChangesAsync();
        return new(v.Id, v.Name, v.Specialty, input.Email, input.ServiceIds);
    }

    public async Task DeleteVet(int id)
    {
        RequireAdmin();
        var v = await db.Veterinarians.Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new DomainException(404, "Hekim bulunamadı.");
        if (await db.Appointments.AnyAsync(x => x.VeterinarianId == id))
            throw new DomainException(409, "Randevusu bulunan hekim silinemez.");
        var account = v.User;
        db.Veterinarians.Remove(v);
        await db.SaveChangesAsync();
        // Hekim kaydıyla birlikte yalnızca hekim rolündeki giriş hesabı da kaldırılır.
        var roles = await users.GetRolesAsync(account);
        if (roles.Count == 1 && roles[0] == "Veteriner")
            await users.DeleteAsync(account);
    }

    public async Task<ClinicInput> Clinic()
    {
        var c = await db.Clinics.SingleAsync();
        return new()
        {
            Name = c.Name,
            Address = c.Address,
            Phone = c.Phone,
        };
    }

    public async Task SaveClinic(ClinicInput input)
    {
        RequireAdmin();
        Validate(input);
        var c = await db.Clinics.SingleAsync();
        c.Name = input.Name;
        c.Address = input.Address;
        c.Phone = input.Phone;
        await db.SaveChangesAsync();
    }

    static string Clock(int minutes) => $"{minutes / 60:00}:{minutes % 60:00}";

    public async Task<List<HourDto>> Hours()
    {
        var list = (await db.ClinicHours.OrderBy(x => x.Day).ToListAsync())
            .Select(x => new HourDto(
                x.Id,
                null,
                "Klinik",
                x.Day,
                Clock(x.OpenMinute),
                Clock(x.CloseMinute)
            ))
            .ToList();
        list.AddRange(
            (
                await db
                    .VetHours.Include(x => x.Veterinarian)
                    .OrderBy(x => x.VeterinarianId)
                    .ThenBy(x => x.Day)
                    .ToListAsync()
            ).Select(x => new HourDto(
                x.Id,
                x.VeterinarianId,
                x.Veterinarian.Name,
                x.Day,
                Clock(x.OpenMinute),
                Clock(x.CloseMinute)
            ))
        );
        return list;
    }

    public async Task SaveHour(int? id, HourInput input)
    {
        RequireAdmin();
        Validate(input);
        int open = (int)TimeOnly.Parse(input.Open).ToTimeSpan().TotalMinutes,
            close = (int)TimeOnly.Parse(input.Close).ToTimeSpan().TotalMinutes;
        if (open >= close)
            throw new DomainException(400, "Kapanış, açılıştan sonra olmalıdır.");
        if (input.VeterinarianId.HasValue)
        {
            if (!await db.Veterinarians.AnyAsync(x => x.Id == input.VeterinarianId))
                throw new DomainException(404, "Hekim bulunamadı.");
            if (
                await db.VetHours.AnyAsync(x =>
                    x.VeterinarianId == input.VeterinarianId
                    && x.Day == input.Day
                    && x.Id != (id ?? 0)
                    && x.OpenMinute < close
                    && x.CloseMinute > open
                )
            )
                throw new DomainException(409, "Çalışma aralıkları çakışıyor.");
            var h = id.HasValue ? await db.VetHours.FindAsync(id) : new VetHour();
            if (h == null)
                throw new DomainException(404, "Çalışma saati bulunamadı.");
            h.VeterinarianId = input.VeterinarianId.Value;
            h.Day = input.Day;
            h.OpenMinute = open;
            h.CloseMinute = close;
            if (!id.HasValue)
                db.VetHours.Add(h);
        }
        else
        {
            if (await db.ClinicHours.AnyAsync(x => x.Day == input.Day && x.Id != (id ?? 0)))
                throw new DomainException(409, "Bu günün klinik saati zaten var; düzenleyin.");
            var h = id.HasValue ? await db.ClinicHours.FindAsync(id) : new ClinicHour();
            if (h == null)
                throw new DomainException(404, "Çalışma saati bulunamadı.");
            h.Day = input.Day;
            h.OpenMinute = open;
            h.CloseMinute = close;
            if (!id.HasValue)
                db.ClinicHours.Add(h);
        }
        await db.SaveChangesAsync();
    }

    public async Task DeleteHour(int id, bool vet)
    {
        RequireAdmin();
        if (vet)
        {
            var h = await db.VetHours.FindAsync(id)
                ?? throw new DomainException(404, "Saat bulunamadı.");
            db.VetHours.Remove(h);
        }
        else
        {
            var h = await db.ClinicHours.FindAsync(id)
                ?? throw new DomainException(404, "Saat bulunamadı.");
            db.ClinicHours.Remove(h);
        }
        await db.SaveChangesAsync();
    }

    public async Task<List<AppointmentDto>> Appointments() =>
        (
            await VisibleAppointments()
                .Include(x => x.Pet)
                .Include(x => x.Service)
                .Include(x => x.Veterinarian)
                .OrderByDescending(x => x.StartsAt)
                .ToListAsync()
        )
            .Select(ToAppointment)
            .ToList();

    public async Task<AppointmentDto> Appointment(int id) =>
        (await Appointments()).FirstOrDefault(x => x.Id == id)
        ?? throw new DomainException(404, "Randevu bulunamadı.");

    // Randevu kuralları: geçmiş tarih olmaz, hekim o hizmeti vermeli,
    // çalışma saatine sığmalı ve başka randevuyla çakışmamalı.
    async Task CheckSlot(int vetId, Service service, DateTime start, int? exclude = null)
    {
        if (start.Kind != DateTimeKind.Unspecified)
            throw new DomainException(
                400,
                "Klinik yerel saatini saat dilimi eki olmadan gönderin."
            );
        var now = DateTime.Now;
        if (start <= now)
            throw new DomainException(400, "Geçmiş bir zamana randevu alınamaz.");
        if (start.Date > now.Date.AddYears(1))
            throw new DomainException(400, "Bugün ile bir yıl sonrası arasında bir tarih seçin.");
        if (start.Second != 0 || start.Millisecond != 0 || start.Minute % 10 != 0)
            throw new DomainException(400, "Randevu 10 dakikalık adımlarla seçilmelidir.");
        var end = start.AddMinutes(service.DurationMinutes);
        int day = (int)start.DayOfWeek,
            minute = start.Hour * 60 + start.Minute,
            endMinute = minute + service.DurationMinutes;
        if (
            !await db.VetServices.AnyAsync(x =>
                x.VeterinarianId == vetId && x.ServiceId == service.Id
            )
        )
            throw new DomainException(409, "Hekim bu hizmeti vermiyor.");
        if (
            !await db.ClinicHours.AnyAsync(x =>
                x.Day == day && x.OpenMinute <= minute && x.CloseMinute >= endMinute
            )
            || !await db.VetHours.AnyAsync(x =>
                x.VeterinarianId == vetId
                && x.Day == day
                && x.OpenMinute <= minute
                && x.CloseMinute >= endMinute
            )
        )
            throw new DomainException(409, "Klinik veya hekim çalışma saatleri dışında.");
        if (
            await db.Appointments.AnyAsync(x =>
                x.VeterinarianId == vetId
                && x.Id != (exclude ?? 0)
                && x.Status != AppointmentStatus.Reddedildi
                && x.Status != AppointmentStatus.IptalEdildi
                && x.StartsAt < end
                && x.EndsAt > start
            )
        )
            throw new DomainException(409, "Bu saat başka bir randevu ile çakışıyor.");
    }

    // Boş saatler 10 dakikalık adımlarla hesaplanır.
    public async Task<List<SlotDto>> Slots(
        int serviceId, DateOnly date, int? vetId = null, int? petId = null, int? appointmentId = null
    )
    {
        _ = UserId;
        if (petId.HasValue)
            _ = await PetEntity(petId.Value, true);
        if (appointmentId.HasValue)
        {
            var appointment = await Appointment(appointmentId.Value);
            if (!AppointmentPresentation.IsUpcoming(appointment, DateTime.Now))
                throw new DomainException(409, "Yalnızca yaklaşan randevular yeniden planlanabilir.");
        }
        var s = await db.Services.FindAsync(serviceId)
            ?? throw new DomainException(404, "Hizmet bulunamadı.");
        if (
            date < DateOnly.FromDateTime(DateTime.Today)
            || date > DateOnly.FromDateTime(DateTime.Today.AddYears(1))
        )
            throw new DomainException(400, "Bugün ile bir yıl sonrası arasında bir tarih seçin.");
        int day = (int)date.DayOfWeek;
        var clinic = await db.ClinicHours.FirstOrDefaultAsync(x => x.Day == day);
        var result = new List<SlotDto>();
        if (clinic == null)
            return result;
        var vets = await db
            .Veterinarians.Include(x => x.Hours)
            .Where(x => (!vetId.HasValue || x.Id == vetId) && x.Services.Any(y => y.ServiceId == serviceId))
            .ToListAsync();
        var startDay = date.ToDateTime(TimeOnly.MinValue);
        var endDay = startDay.AddDays(1);
        var booked = await db
            .Appointments.Where(x =>
                x.StartsAt < endDay
                && x.EndsAt > startDay
                && x.Status != AppointmentStatus.Reddedildi
                && x.Status != AppointmentStatus.IptalEdildi
                && x.Id != (appointmentId ?? 0)
            )
            .ToListAsync();
        foreach (var v in vets)
        foreach (var h in v.Hours.Where(x => x.Day == day))
            for (
                int m = ((Math.Max(h.OpenMinute, clinic.OpenMinute) + 9) / 10) * 10;
                m + s.DurationMinutes <= Math.Min(h.CloseMinute, clinic.CloseMinute);
                m += 10
            )
            {
                var start = startDay.AddMinutes(m);
                if (
                    start > DateTime.Now
                    && !booked.Any(x =>
                        (x.VeterinarianId == v.Id || x.PetId == petId)
                        && x.StartsAt < start.AddMinutes(s.DurationMinutes)
                        && x.EndsAt > start
                    )
                )
                    result.Add(new(v.Id, v.Name, start, s.DurationMinutes, s.Price));
            }
        return result.OrderBy(x => x.StartsAt).ToList();
    }

    // SQLite BEGIN IMMEDIATE (serializable) işlemi aynı anda gelen yazmaları sıraya koyar.
    // Saat kontrolü ve ekleme aynı transaction içindedir; process-içi kilide güvenilmez.
    public async Task<AppointmentDto> SaveAppointment(int? id, AppointmentInput input)
    {
        Validate(input);
        await using var tx = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable
        );
        try
        {
            var pet = await PetEntity(input.PetId, true);
            var service = await db.Services.FindAsync(input.ServiceId)
                ?? throw new DomainException(404, "Hizmet bulunamadı.");
            Appointment a;
            if (id.HasValue)
            {
                await Appointment(id.Value);
                a = await db.Appointments.FindAsync(id.Value)
                    ?? throw new DomainException(404, "Randevu bulunamadı.");
                if (a.Status == AppointmentStatus.Tamamlandi)
                    throw new DomainException(409, "Tamamlanmış randevu değiştirilemez.");
                if (a.Status == AppointmentStatus.IptalEdildi)
                    throw new DomainException(409, "İptal edilmiş randevu değiştirilemez.");
            }
            else
                a = new Appointment();
            await CheckSlot(input.VeterinarianId, service, input.StartsAt, id);
            if (
                await db.Appointments.AnyAsync(x =>
                    x.PetId == pet.Id
                    && x.Id != (id ?? 0)
                    && x.Status != AppointmentStatus.Reddedildi
                    && x.Status != AppointmentStatus.IptalEdildi
                    && x.StartsAt < input.StartsAt.AddMinutes(service.DurationMinutes)
                    && x.EndsAt > input.StartsAt
                )
            )
                throw new DomainException(409, "Hayvanın başka bir randevusu ile çakışıyor.");
            a.Pet = pet;
            a.Service = service;
            a.Veterinarian = (await db.Veterinarians.FindAsync(input.VeterinarianId))!;
            a.StartsAt = input.StartsAt;
            a.DurationMinutes = service.DurationMinutes;
            a.Price = service.Price;
            a.EndsAt = input.StartsAt.AddMinutes(service.DurationMinutes);
            a.Status = AppointmentStatus.Bekliyor;
            a.Notes = "";
            if (!id.HasValue)
                db.Appointments.Add(a);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return ToAppointment(a);
        }
        catch (Microsoft.Data.Sqlite.SqliteException)
        {
            throw new DomainException(
                409,
                "Aynı anda bir başka işlem yapıldı; saatleri yenileyin."
            );
        }
    }

    // Muayene notunu sadece randevunun veterineri yazabilir.
    public async Task<AppointmentDto> SetStatus(int id, StatusInput input)
    {
        Validate(input);
        await Appointment(id);
        if (!Admin && !Vet)
            throw new DomainException(
                403,
                "Yalnızca yönetici veya ilgili hekim durum değiştirebilir."
            );
        await using var tx = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable
        );
        var a = await db
            .Appointments.Include(x => x.Pet)
            .Include(x => x.Service)
            .Include(x => x.Veterinarian)
            .SingleAsync(x => x.Id == id);
        if (
            !Enum.TryParse<AppointmentStatus>(input.Status, out var status)
            || !Enum.IsDefined(status)
            || status is AppointmentStatus.Bekliyor or AppointmentStatus.IptalEdildi
        )
            throw new DomainException(400, "Geçerli bir karar seçin.");
        if (
            (status == AppointmentStatus.Tamamlandi || !string.IsNullOrWhiteSpace(input.Notes))
            && (!Vet || a.Veterinarian.UserId != UserId)
        )
            throw new DomainException(
                403,
                "Muayene notunu yalnızca randevuya atanan veteriner yazabilir ve muayeneyi tamamlayabilir."
            );
        if (a.Status == AppointmentStatus.Tamamlandi)
            throw new DomainException(409, "Tamamlanmış randevunun durumu değiştirilemez.");
        if (a.Status == AppointmentStatus.IptalEdildi)
            throw new DomainException(409, "İptal edilmiş randevunun durumu değiştirilemez.");
        if (
            status == AppointmentStatus.Tamamlandi
            && (a.Status != AppointmentStatus.Onaylandi || string.IsNullOrWhiteSpace(input.Notes))
        )
            throw new DomainException(400, "Önce onaylayın ve muayene notunu yazın.");
        if (status == AppointmentStatus.Onaylandi)
        {
            var snapshot = new Service { Id = a.ServiceId, DurationMinutes = a.DurationMinutes };
            await CheckSlot(a.VeterinarianId, snapshot, a.StartsAt, id);
        }
        a.Status = status;
        a.Notes = input.Notes ?? "";
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return ToAppointment(a);
    }

    public async Task CancelAppointment(int id)
    {
        if (Vet && !Admin)
            throw new DomainException(403, "Yalnızca hayvan sahibi veya yönetici randevuyu iptal edebilir.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var a = await VisibleAppointments().SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new DomainException(404, "Randevu bulunamadı.");
        if (a.StartsAt <= DateTime.Now || a.Status is not (AppointmentStatus.Bekliyor or AppointmentStatus.Onaylandi))
            throw new DomainException(409, "Yalnızca yaklaşan, bekleyen veya onaylı randevular iptal edilebilir.");
        a.Status = AppointmentStatus.IptalEdildi;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    // Kalıcı silme muayene geçmişini de yok eder; üye ve hekim yalnızca iptal/ret kullanır.
    public async Task DeleteAppointment(int id)
    {
        RequireAdmin();
        var a = await db.Appointments.FindAsync(id)
            ?? throw new DomainException(404, "Randevu bulunamadı.");
        db.Appointments.Remove(a);
        await db.SaveChangesAsync();
    }

    // LINQ GroupBy ile hizmet bazında rapor.
    public async Task<List<ReportDto>> Reports(DateOnly? from = null, DateOnly? to = null)
    {
        RequireAdmin();
        var q = db.Appointments.Include(x => x.Service).AsQueryable();
        if (from.HasValue)
            q = q.Where(x => x.StartsAt >= from.Value.ToDateTime(TimeOnly.MinValue));
        if (to.HasValue)
            q = q.Where(x => x.StartsAt < to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue));
        return (await q.ToListAsync())
            .GroupBy(x => x.Service.Name)
            .Select(g => new ReportDto(
                g.Key,
                g.Count(),
                g.Count(x => x.Status == AppointmentStatus.Tamamlandi),
                g.Where(x => x.Status == AppointmentStatus.Tamamlandi).Sum(x => x.Price)
            ))
            .ToList();
    }
}
