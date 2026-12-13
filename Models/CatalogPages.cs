using System.Globalization;

namespace PatiTakip.Models;

public record PetsCatalogPage(List<PetDto> Pets, bool CanManage, bool IsVet, DateOnly Today);
public record VetCatalogEntry(int Id, string Name, string Specialty, List<ServiceDto> Services);
public record VetsCatalogPage(List<VetCatalogEntry> Vets, List<ServiceDto> Services, bool CanManage, bool CanBook);
public record ServicesCatalogPage(List<ServiceDto> Services, bool CanManage, bool CanBook);

public record VaccineCatalogPage(
    List<PetDto> Pets,
    List<VaccineDto> Records,
    int? PetId,
    DateOnly Today,
    DateOnly Month,
    bool Calendar
)
{
    public string MonthKey => Month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public IEnumerable<VaccineDto> Upcoming => Records.Where(v => v.NextDose >= Today).OrderBy(v => v.NextDose).ThenBy(v => v.Id);
    public IEnumerable<VaccineDto> History => Records.OrderByDescending(v => v.GivenDate).ThenBy(v => v.Id);

    public ILookup<DateOnly, VaccineCalendarEvent> MonthEvents() => Records
        .SelectMany(v => v.NextDose is DateOnly next
            ? new[] { new VaccineCalendarEvent(v, v.GivenDate, false), new VaccineCalendarEvent(v, next, true) }
            : [new VaccineCalendarEvent(v, v.GivenDate, false)])
        .Where(e => e.Day.Year == Month.Year && e.Day.Month == Month.Month)
        .OrderBy(e => e.IsDose).ThenBy(e => e.Record.Id)
        .ToLookup(e => e.Day);
}

public record VaccineCalendarEvent(VaccineDto Record, DateOnly Day, bool IsDose);

public static class CatalogText
{
    public static CultureInfo Turkish { get; } = CultureInfo.GetCultureInfo("tr-TR");

    public static string Age(DateOnly birth, DateOnly today)
    {
        if (birth > today) return "—";
        var years = today.Year - birth.Year;
        if (birth.AddYears(years) > today) years--;
        if (years > 0) return $"{years} yaş";
        var months = (today.Year - birth.Year) * 12 + today.Month - birth.Month;
        if (birth.AddMonths(months) > today) months--;
        return months > 0 ? $"{months} aylık" : "1 aydan küçük";
    }

    public static string ServiceIcon(string name)
    {
        var key = name.ToLower(Turkish);
        return key.Contains("aşı") ? "syringe" : key.Contains("cerrahi") ? "scissors"
            : key.Contains("diş") ? "shield-plus" : key.Contains("muayene") ? "heart-pulse" : "activity";
    }
}
