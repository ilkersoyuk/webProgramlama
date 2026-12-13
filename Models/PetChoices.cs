using Microsoft.AspNetCore.Mvc.Rendering;

namespace PatiTakip.Models;

public static class PetChoices
{
    static readonly Dictionary<string, string[]> Breeds = new()
    {
        ["Kedi"] = ["Tekir", "British Shorthair", "Scottish Fold", "Van Kedisi", "Ankara Kedisi", "Melez", "Diğer"],
        ["Köpek"] = ["Golden Retriever", "Labrador Retriever", "Alman Kurdu", "Poodle", "Terrier", "Kangal", "Melez", "Diğer"],
        ["Kuş"] = ["Muhabbet kuşu", "Kanarya", "Sultan papağanı", "Diğer"],
        ["Tavşan"] = ["Hollanda Lop", "Hollanda Cüce", "Ankara Tavşanı", "Melez", "Diğer"],
        ["Hamster"] = ["Suriye hamsterı", "Cüce hamster", "Diğer"],
        ["Diğer"] = ["Diğer"],
    };

    static string Family(string species) => species.Trim().ToLowerInvariant() switch
    {
        "cat" or "kedi" => "Kedi",
        "dog" or "köpek" or "kopek" => "Köpek",
        "bird" or "kuş" or "kus" => "Kuş",
        "rabbit" or "tavşan" or "tavsan" => "Tavşan",
        "hamster" => "Hamster",
        _ => "Diğer",
    };

    public static void Apply(Dictionary<string, List<SelectListItem>> options, PetInput input)
    {
        var choices = new Dictionary<string, string[]>(Breeds);
        if (!string.IsNullOrWhiteSpace(input.Species))
        {
            if (!choices.TryGetValue(input.Species, out var allowed))
                allowed = Breeds[Family(input.Species)];
            choices[input.Species] = string.IsNullOrWhiteSpace(input.Breed) || allowed.Contains(input.Breed)
                ? allowed
                : [..allowed, input.Breed];
        }
        options[nameof(PetInput.Species)] = choices.Keys.Select(name => new SelectListItem(name, name)).ToList();
        options[nameof(PetInput.Breed)] = choices.SelectMany(entry =>
        {
            var group = new SelectListGroup { Name = entry.Key };
            return entry.Value.Select(breed => new SelectListItem(breed, breed) { Group = group });
        }).ToList();
    }
}
