using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PatiTakip.Models;

namespace PatiTakip.Services;

// İlk açılışta veritabanını kurar ve örnek verileri ekler.
public static class Seed
{
    public static async Task Run(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { "Admin", "Veteriner", "Uye" })
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole(role));
        async Task<AppUser> User(
            string email,
            string name,
            string role,
            string password = "Pati123!"
        )
        {
            var u = await users.FindByEmailAsync(email);
            if (u == null)
            {
                u = new AppUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = name,
                };
                var r = await users.CreateAsync(u);
                if (!r.Succeeded)
                    throw new Exception(string.Join(";", r.Errors.Select(x => x.Description)));
                u.PasswordHash = users.PasswordHasher.HashPassword(u, password);
                await users.UpdateAsync(u);
            }
            if (!await users.IsInRoleAsync(u, role))
                await users.AddToRoleAsync(u, role);
            return u;
        }
        await User(
            config["Demo:AdminEmail"] ?? "b241210059@sakarya.edu.tr",
            "Klinik Yöneticisi",
            "Admin",
            "sau"
        );
        var vet = await User("veteriner@patitakip.local", "Dr. İlker Söyük", "Veteriner");
        var vet2 = await User("hekim@patitakip.local", "Dr. Mehmet Bilgin", "Veteriner");
        var member = await User("uye@patitakip.local", "Deneme Üye", "Uye");
        var other = await User("diger@patitakip.local", "Diğer Üye", "Uye");
        if (await db.Clinics.AnyAsync())
            return;
        db.Clinics.Add(new Clinic());
        for (int d = 1; d <= 6; d++)
            db.ClinicHours.Add(
                new()
                {
                    Day = d,
                    OpenMinute = 540,
                    CloseMinute = 1080,
                }
            );
        var exam = new Service
        {
            Name = "Genel muayene",
            DurationMinutes = 30,
            Price = 850,
            Description = "Dostunuzun genel sağlık değerlendirmesi ve koruyucu bakım danışmanlığı.",
        };
        var vaccine = new Service
        {
            Name = "Aşı uygulaması",
            DurationMinutes = 20,
            Price = 650,
            Description = "Yaşına ve ihtiyacına uygun koruyucu aşı uygulaması.",
        };
        var surgery = new Service
        {
            Name = "Cerrahi danışmanlık",
            DurationMinutes = 60,
            Price = 1800,
            Description = "Operasyon öncesi değerlendirme ve tedavi planlaması.",
        };
        var dental = new Service
        {
            Name = "Diş ve ağız bakımı",
            DurationMinutes = 40,
            Price = 1200,
            Description = "Ağız sağlığı kontrolü ve diş bakımı.",
        };
        db.Services.AddRange(exam, vaccine, surgery, dental);
        await db.SaveChangesAsync();
        var v = new Veterinarian
        {
            UserId = vet.Id,
            Name = vet.FullName,
            Specialty = "Küçük hayvan • Koruyucu hekimlik",
            Services = new[] { exam, vaccine, dental }
                .Select(s => new VetService { ServiceId = s.Id })
                .ToList(),
        };
        var v2 = new Veterinarian
        {
            UserId = vet2.Id,
            Name = vet2.FullName,
            Specialty = "Cerrahi • Dermatoloji",
            Services = new[] { exam, surgery, dental }
                .Select(s => new VetService { ServiceId = s.Id })
                .ToList(),
        };
        db.Veterinarians.AddRange(v, v2);
        await db.SaveChangesAsync();
        foreach (var doctor in new[] { v, v2 })
            for (int d = 1; d <= 6; d++)
                db.VetHours.Add(
                    new()
                    {
                        VeterinarianId = doctor.Id,
                        Day = d,
                        OpenMinute = 540,
                        CloseMinute = 1080,
                    }
                );
        var p = new Pet
        {
            OwnerId = member.Id,
            Name = "Pamuk",
            Species = "Kedi",
            Breed = "British Shorthair",
            BirthDate = DateOnly.FromDateTime(DateTime.Today.AddYears(-3)),
            Weight = 4.6m,
        };
        var p2 = new Pet
        {
            OwnerId = member.Id,
            Name = "Zeytin",
            Species = "Köpek",
            Breed = "Golden Retriever",
            BirthDate = DateOnly.FromDateTime(DateTime.Today.AddYears(-2)),
            Weight = 24.8m,
        };
        var p3 = new Pet
        {
            OwnerId = other.Id,
            Name = "Tarçın",
            Species = "Kedi",
            Breed = "Tekir",
            BirthDate = DateOnly.FromDateTime(DateTime.Today.AddYears(-1)),
            Weight = 3.1m,
        };
        db.Pets.AddRange(p, p2, p3);
        await db.SaveChangesAsync();
        db.Vaccines.AddRange(
            new Vaccine
            {
                PetId = p.Id,
                Name = "Karma aşı",
                GivenDate = DateOnly.FromDateTime(DateTime.Today.AddMonths(-11)),
                NextDose = DateOnly.FromDateTime(DateTime.Today.AddDays(14)),
            },
            new Vaccine
            {
                PetId = p.Id,
                Name = "Kuduz",
                GivenDate = DateOnly.FromDateTime(DateTime.Today.AddMonths(-6)),
                NextDose = DateOnly.FromDateTime(DateTime.Today.AddMonths(6)),
            },
            new Vaccine
            {
                PetId = p2.Id,
                Name = "Karma aşı",
                GivenDate = DateOnly.FromDateTime(DateTime.Today.AddMonths(-10)),
                NextDose = DateOnly.FromDateTime(DateTime.Today.AddDays(28)),
            }
        );
        db.Appointments.Add(
            new Appointment
            {
                PetId = p.Id,
                ServiceId = exam.Id,
                VeterinarianId = v.Id,
                StartsAt = DateTime.Today.AddDays(-7).AddHours(10),
                EndsAt = DateTime.Today.AddDays(-7).AddHours(10.5),
                DurationMinutes = 30,
                Price = 850,
                Status = AppointmentStatus.Tamamlandi,
                Notes =
                    "Genel durumu iyi. Düzenli kilo takibi ve yıllık aşı hatırlatması önerildi.",
            }
        );
        var next = DateTime.Today.AddDays(1);
        while (next.DayOfWeek == DayOfWeek.Sunday)
            next = next.AddDays(1);
        db.Appointments.Add(
            new Appointment
            {
                PetId = p2.Id,
                ServiceId = exam.Id,
                VeterinarianId = v.Id,
                StartsAt = next.AddHours(11),
                EndsAt = next.AddHours(11.5),
                DurationMinutes = 30,
                Price = 850,
                Status = AppointmentStatus.Bekliyor,
            }
        );
        await db.SaveChangesAsync();
    }
}
