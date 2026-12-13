namespace PatiTakip.Models;

public static class AppointmentPresentation
{
    public static IReadOnlyDictionary<string, string> StatusLabels { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [nameof(AppointmentStatus.Bekliyor)] = "Onay bekliyor",
            [nameof(AppointmentStatus.Onaylandi)] = "Onaylandı",
            [nameof(AppointmentStatus.Tamamlandi)] = "Tamamlandı",
            [nameof(AppointmentStatus.Reddedildi)] = "Reddedildi",
            [nameof(AppointmentStatus.IptalEdildi)] = "İptal edildi",
        };

    public static bool IsUpcoming(AppointmentDto appointment, DateTime now) =>
        appointment.StartsAt > now && appointment.Status is "Bekliyor" or "Onaylandi";

    public static string StatusLabel(string status) => StatusLabels.GetValueOrDefault(status, status);
}

public record AppointmentsPage(
    IReadOnlyList<AppointmentDto> Rows,
    IReadOnlyList<PetDto> Pets,
    string Period,
    int? PetId,
    string? Status,
    bool CanBook,
    DateTime Now
);

public record AppointmentDetailsPage(AppointmentDto Appointment, bool CanManage, string? Result);
