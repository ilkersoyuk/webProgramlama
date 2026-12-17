using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace PatiTakip.Models;

// Veritabanı tabloları (entity), form modelleri ve DTO sınıfları bu dosyada.
public class AppUser : IdentityUser
{
    public string FullName { get; set; } = "";
}

public class Clinic
{
    public int Id { get; set; }
    public string Name { get; set; } = "PatiTakip Veteriner Kliniği";
    public string Address { get; set; } = "Serdivan, Sakarya";
    public string Phone { get; set; } = "0264 000 00 00";
}

public class ClinicHour
{
    public int Id { get; set; }
    public int Day { get; set; }
    public int OpenMinute { get; set; }
    public int CloseMinute { get; set; }
}

public class Service
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public string Description { get; set; } = "";
}

public class Veterinarian
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    public string Name { get; set; } = "";
    public string Specialty { get; set; } = "";
    public List<VetService> Services { get; set; } = [];
    public List<VetHour> Hours { get; set; } = [];
}

public class VetService
{
    public int VeterinarianId { get; set; }
    public Veterinarian Veterinarian { get; set; } = null!;
    public int ServiceId { get; set; }
    public Service Service { get; set; } = null!;
}

public class VetHour
{
    public int Id { get; set; }
    public int VeterinarianId { get; set; }
    public Veterinarian Veterinarian { get; set; } = null!;
    public int Day { get; set; }
    public int OpenMinute { get; set; }
    public int CloseMinute { get; set; }
}

public class Pet
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public AppUser Owner { get; set; } = null!;
    public string Name { get; set; } = "";
    public string Species { get; set; } = "";
    public string Breed { get; set; } = "";
    public DateOnly BirthDate { get; set; }
    public decimal Weight { get; set; }
    // wwwroot/uploads/pets altındaki dosya adı (isteğe bağlı fotoğraf).
    public string? PhotoFile { get; set; }
}

public class Vaccine
{
    public int Id { get; set; }
    public int PetId { get; set; }
    public Pet Pet { get; set; } = null!;
    public string Name { get; set; } = "";
    public DateOnly GivenDate { get; set; }
    public DateOnly? NextDose { get; set; }
}

public enum AppointmentStatus
{
    Bekliyor,
    Onaylandi,
    Reddedildi,
    Tamamlandi,
    IptalEdildi,
}

public class Appointment
{
    public int Id { get; set; }
    public int PetId { get; set; }
    public Pet Pet { get; set; } = null!;
    public int ServiceId { get; set; }
    public Service Service { get; set; } = null!;
    public int VeterinarianId { get; set; }
    public Veterinarian Veterinarian { get; set; } = null!;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public AppointmentStatus Status { get; set; }
    public string Notes { get; set; } = "";
}

// EF Core bağlantı sınıfı. İlişkiler ve indeksler OnModelCreating içinde.
public class AppDb(DbContextOptions<AppDb> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Clinic> Clinics => Set<Clinic>();
    public DbSet<ClinicHour> ClinicHours => Set<ClinicHour>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Veterinarian> Veterinarians => Set<Veterinarian>();
    public DbSet<VetService> VetServices => Set<VetService>();
    public DbSet<VetHour> VetHours => Set<VetHour>();
    public DbSet<Pet> Pets => Set<Pet>();
    public DbSet<Vaccine> Vaccines => Set<Vaccine>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<VetService>().HasKey(x => new { x.VeterinarianId, x.ServiceId });
        b.Entity<Appointment>().HasIndex(x => new { x.VeterinarianId, x.StartsAt });
        b.Entity<ClinicHour>().HasIndex(x => x.Day).IsUnique();
        b.Entity<Veterinarian>().HasIndex(x => x.UserId).IsUnique();
        b.Entity<Appointment>().HasOne(x => x.Pet).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.Entity<Appointment>()
            .HasOne(x => x.Veterinarian)
            .WithMany()
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Appointment>().HasOne(x => x.Service).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

// Aşağıdaki DataAnnotations hem sunucuda hem tarayıcıda doğrulama yapar.
public class PetInput
{
    [Required, StringLength(60), Display(Name = "Adı")]
    public string Name { get; set; } = "";

    [Required, StringLength(50), Display(Name = "Türü")]
    public string Species { get; set; } = "";

    [Required, StringLength(60), Display(Name = "Irkı")]
    public string Breed { get; set; } = "";

    [Required, DataType(DataType.Date), Display(Name = "Doğum tarihi")]
    public DateOnly BirthDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddYears(-1));

    [Range(0.01, 1000), Display(Name = "Kilo (kg)")]
    public decimal Weight { get; set; }

    // İsteğe bağlı fotoğraf (jpg, png, webp; en fazla 2 MB). Yalnızca web formundan gelir.
    [System.Text.Json.Serialization.JsonIgnore, Display(Name = "Fotoğraf (isteğe bağlı)")]
    public IFormFile? Photo { get; set; }
}

public class VaccineInput
{
    [Range(1, int.MaxValue), Display(Name = "Evcil hayvan")]
    public int PetId { get; set; }

    [Required, StringLength(100), Display(Name = "Aşı adı")]
    public string Name { get; set; } = "";

    [Required, DataType(DataType.Date), Display(Name = "Uygulama tarihi")]
    public DateOnly GivenDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [DataType(DataType.Date), Display(Name = "Sonraki doz")]
    public DateOnly? NextDose { get; set; }
}

public class AppointmentInput
{
    [Range(1, int.MaxValue), Display(Name = "Evcil hayvan")]
    public int PetId { get; set; }

    [Range(1, int.MaxValue), Display(Name = "Hizmet")]
    public int ServiceId { get; set; }

    [Range(1, int.MaxValue), Display(Name = "Veteriner hekim")]
    public int VeterinarianId { get; set; }

    [Required, Display(Name = "Randevu tarihi / saati"), DataType(DataType.DateTime)]
    public DateTime StartsAt { get; set; } = DateTime.Today.AddDays(1).AddHours(10);
}

public class ServiceInput
{
    [Required, StringLength(100), Display(Name = "Hizmet adı")]
    public string Name { get; set; } = "";

    [Range(10, 480), Display(Name = "Süre (dakika)")]
    public int DurationMinutes { get; set; } = 30;

    [Range(0, 1000000), Display(Name = "Ücret (₺)")]
    public decimal Price { get; set; }

    [StringLength(500), Display(Name = "Açıklama")]
    public string Description { get; set; } = "";
}

public class VetInput
{
    [Required, StringLength(100), Display(Name = "Hekim adı")]
    public string Name { get; set; } = "";

    [Required, StringLength(200), Display(Name = "Uzmanlık alanları")]
    public string Specialty { get; set; } = "";

    [Required, EmailAddress, Display(Name = "Hesap e-postası")]
    public string Email { get; set; } = "";

    [Required, MinLength(1), Display(Name = "Hizmetler")]
    public int[] ServiceIds { get; set; } = [];
}

public class HourInput
{
    [Range(0, 6), Display(Name = "Gün")]
    public int Day { get; set; }

    [Required, RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$"), Display(Name = "Açılış")]
    public string Open { get; set; } = "09:00";

    [Required, RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$"), Display(Name = "Kapanış")]
    public string Close { get; set; } = "18:00";

    [Display(Name = "Veteriner hekim (klinik için boş bırakın)")]
    public int? VeterinarianId { get; set; }
}

public class ClinicInput
{
    [Required, StringLength(120), Display(Name = "Klinik adı")]
    public string Name { get; set; } = "";

    [Required, StringLength(300), Display(Name = "Adres")]
    public string Address { get; set; } = "";

    [Required, Phone, Display(Name = "Telefon")]
    public string Phone { get; set; } = "";
}

public class StatusInput
{
    [Required, Display(Name = "Durum")]
    public string Status { get; set; } = "Onaylandi";

    [StringLength(3000), Display(Name = "Muayene notu")]
    public string Notes { get; set; } = "";
}

public class LoginInput
{
    [Required, EmailAddress, Display(Name = "E-posta")]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password), Display(Name = "Şifre")]
    public string Password { get; set; } = "";
}

public class RegisterInput : LoginInput
{
    [Required, StringLength(100), Display(Name = "Ad soyad")]
    public string FullName { get; set; } = "";
}

public record PetDto(
    int Id,
    string Name,
    string Species,
    string Breed,
    DateOnly BirthDate,
    decimal Weight,
    string? PhotoUrl = null
);

public record VaccineDto(
    int Id,
    int PetId,
    string PetName,
    string Name,
    DateOnly GivenDate,
    DateOnly? NextDose
);

public record AppointmentDto(
    int Id,
    int PetId,
    string PetName,
    int ServiceId,
    string ServiceName,
    int VeterinarianId,
    string VeterinarianName,
    DateTime StartsAt,
    int DurationMinutes,
    decimal Price,
    string Status,
    string Notes
);

public record ServiceDto(
    int Id,
    string Name,
    int DurationMinutes,
    decimal Price,
    string Description
);

public record VetDto(int Id, string Name, string Specialty, string Email, int[] ServiceIds);

public record SlotDto(
    int VeterinarianId,
    string VeterinarianName,
    DateTime StartsAt,
    int DurationMinutes,
    decimal Price
);

public record HourDto(
    int Id,
    int? VeterinarianId,
    string VeterinarianName,
    int Day,
    string Open,
    string Close
);

public record ReportDto(string Service, int Count, int Completed, decimal Revenue);

public class DomainException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
