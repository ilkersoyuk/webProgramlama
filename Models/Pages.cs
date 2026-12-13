using Microsoft.AspNetCore.Mvc.Rendering;

namespace PatiTakip.Models;

public record DashboardPage(
    List<PetDto> Pets,
    List<AppointmentDto> Appointments,
    List<VaccineDto> Vaccines,
    ClinicInput Clinic,
    List<ServiceDto> Services
)
{
    public DateTime LocalNow { get; } = DateTime.Now;

    public IReadOnlyList<AppointmentDto> UpcomingAppointments => Appointments
        .Where(a => a.StartsAt >= LocalNow && a.Status is ("Bekliyor" or "Onaylandi"))
        .OrderBy(a => a.StartsAt)
        .ToList();
}

public record FormPage(
    string Title,
    string Subtitle,
    string Action,
    object Input,
    Dictionary<string, List<SelectListItem>> Options,
    string Back = "/",
    string? Hint = null
);

public record ListRow(
    int Id,
    string[] Values,
    string? Edit = null,
    string? Details = null,
    string? Delete = null
);

public record ListPage(
    string Title,
    string Subtitle,
    string[] Columns,
    List<ListRow> Rows,
    string? Create = null,
    string? CreateLabel = null
);

public record PetPage(PetDto Pet, List<VaccineDto> Vaccines, List<AppointmentDto> Appointments);
