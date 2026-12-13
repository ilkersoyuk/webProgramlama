using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PatiTakip.Models;

namespace PatiTakip.Controllers;

public partial class PortalController
{
    partial void ConfigurePetChoices(Dictionary<string, List<SelectListItem>> options, PetInput input) =>
        PetChoices.Apply(options, input);

    public async Task<IActionResult> Pets() =>
        View(new PetsCatalogPage(await service.Pets(), !Vet || Admin, Vet, DateOnly.FromDateTime(DateTime.Today)));

    public async Task<IActionResult> Vaccines(int? petId, string? gorunum, string? ay)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var month = new DateOnly(today.Year, today.Month, 1);
        if (DateOnly.TryParseExact(ay + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var requested))
            month = requested;
        var pets = await service.Pets();
        var selected = pets.Any(p => p.Id == petId) ? petId : null;
        return View(new VaccineCatalogPage(pets, await service.Vaccines(selected), selected, today, month,
            string.Equals(gorunum, "takvim", StringComparison.OrdinalIgnoreCase)));
    }

    public async Task<IActionResult> Vets()
    {
        var services = await service.Services();
        var vets = (await service.Vets()).Select(v => new VetCatalogEntry(v.Id, v.Name, v.Specialty,
            services.Where(s => v.ServiceIds.Contains(s.Id)).ToList())).ToList();
        return View(new VetsCatalogPage(vets, services, Admin, !Vet || Admin));
    }

    public async Task<IActionResult> Services() =>
        View(new ServicesCatalogPage(await service.Services(), Admin, !Vet || Admin));
}
