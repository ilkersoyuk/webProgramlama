using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PatiTakip.Models;
using PatiTakip.Services;

namespace PatiTakip.Controllers;

// REST API uçları. Burada iş kuralı yok, hepsi ClinicService içinde.
// Entity yerine DTO döndürülüyor.
[ApiController, Route("api"), Authorize]
public class ApiController(ClinicService service) : ControllerBase
{
    [HttpGet("me")]
    public IActionResult Me() =>
        Ok(
            new
            {
                email = User.Identity?.Name,
                roles = User.FindAll(System.Security.Claims.ClaimTypes.Role)
                    .Select(x => x.Value)
                    .ToArray(),
            }
        );

    [HttpGet("pets")]
    public async Task<IActionResult> Pets() => Ok(await service.Pets());

    [HttpGet("pets/{id:int}")]
    public async Task<IActionResult> Pet(int id) => Ok(await service.Pet(id));

    // Yeni kayıtta 201 Created dönülür.
    [HttpPost("pets")]
    public async Task<IActionResult> CreatePet(PetInput input)
    {
        var p = await service.SavePet(null, input);
        return Created($"/api/pets/{p.Id}", p);
    }

    [HttpPut("pets/{id:int}")]
    public async Task<IActionResult> EditPet(int id, PetInput input) =>
        Ok(await service.SavePet(id, input));

    [HttpDelete("pets/{id:int}")]
    public async Task<IActionResult> DeletePet(int id)
    {
        await service.DeletePet(id);
        return Ok(new { message = "Hayvan silindi." });
    }

    [HttpGet("vaccines")]
    public async Task<IActionResult> Vaccines(int? petId, string? name) =>
        Ok(await service.Vaccines(petId, name));

    [HttpGet("vaccines/{id:int}")]
    public async Task<IActionResult> Vaccine(int id) => Ok(await service.Vaccine(id));

    [HttpPost("vaccines")]
    public async Task<IActionResult> CreateVaccine(VaccineInput input)
    {
        var v = await service.SaveVaccine(null, input);
        return Created($"/api/vaccines/{v.Id}", v);
    }

    [HttpPut("vaccines/{id:int}")]
    public async Task<IActionResult> EditVaccine(int id, VaccineInput input) =>
        Ok(await service.SaveVaccine(id, input));

    [HttpDelete("vaccines/{id:int}")]
    public async Task<IActionResult> DeleteVaccine(int id)
    {
        await service.DeleteVaccine(id);
        return Ok(new { message = "Aşı silindi." });
    }

    [HttpGet("services")]
    public async Task<IActionResult> Services() => Ok(await service.Services());

    [HttpGet("services/{id:int}")]
    public async Task<IActionResult> Service(int id) =>
        Ok(
            (await service.Services()).FirstOrDefault(x => x.Id == id)
                ?? throw new DomainException(404, "Hizmet bulunamadı.")
        );

    [HttpPost("services"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateService(ServiceInput input)
    {
        var s = await service.SaveService(null, input);
        return Created($"/api/services/{s.Id}", s);
    }

    [HttpPut("services/{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> EditService(int id, ServiceInput input) =>
        Ok(await service.SaveService(id, input));

    [HttpDelete("services/{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteService(int id)
    {
        await service.DeleteService(id);
        return Ok(new { message = "Hizmet silindi." });
    }

    [HttpGet("veterinarians")]
    public async Task<IActionResult> Vets() => Ok(await service.Vets());

    [HttpGet("veterinarians/{id:int}")]
    public async Task<IActionResult> Vet(int id) =>
        Ok(
            (await service.Vets()).FirstOrDefault(x => x.Id == id)
                ?? throw new DomainException(404, "Hekim bulunamadı.")
        );

    [HttpPost("veterinarians"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateVet(VetInput input)
    {
        var v = await service.SaveVet(null, input);
        return Created($"/api/veterinarians/{v.Id}", v);
    }

    [HttpPut("veterinarians/{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> EditVet(int id, VetInput input) =>
        Ok(await service.SaveVet(id, input));

    [HttpDelete("veterinarians/{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteVet(int id)
    {
        await service.DeleteVet(id);
        return Ok(new { message = "Hekim silindi." });
    }

    // Seçilen tarih ve hizmet için boş saatler.
    [HttpGet("slots")]
    public async Task<IActionResult> Slots(int serviceId, DateOnly date) =>
        Ok(await service.Slots(serviceId, date));

    [HttpGet("appointments")]
    public async Task<IActionResult> Appointments() => Ok(await service.Appointments());

    [HttpGet("appointments/{id:int}")]
    public async Task<IActionResult> Appointment(int id) => Ok(await service.Appointment(id));

    [HttpPost("appointments")]
    public async Task<IActionResult> CreateAppointment(AppointmentInput input)
    {
        var a = await service.SaveAppointment(null, input);
        return Created($"/api/appointments/{a.Id}", a);
    }

    [HttpPut("appointments/{id:int}")]
    public async Task<IActionResult> EditAppointment(int id, AppointmentInput input) =>
        Ok(await service.SaveAppointment(id, input));

    [HttpPut("appointments/{id:int}/status")]
    public async Task<IActionResult> Status(int id, StatusInput input) =>
        Ok(await service.SetStatus(id, input));

    // Randevuyu kalıcı silme sadece Admin'e açık.
    [HttpDelete("appointments/{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteAppointment(int id)
    {
        await service.DeleteAppointment(id);
        return Ok(new { message = "Randevu silindi." });
    }

    // Hizmete göre randevu sayısı ve ciro raporu.
    [HttpGet("reports"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Reports(DateOnly? from, DateOnly? to) =>
        Ok(await service.Reports(from, to));

    [HttpGet("clinic")]
    public async Task<IActionResult> Clinic() => Ok(await service.Clinic());

    [HttpPut("clinic"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Clinic(ClinicInput input)
    {
        await service.SaveClinic(input);
        return Ok(input);
    }

    [HttpGet("hours")]
    public async Task<IActionResult> Hours() => Ok(await service.Hours());

    [HttpPost("hours"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Hours(HourInput input)
    {
        await service.SaveHour(null, input);
        return StatusCode(201, new { message = "Saat eklendi." });
    }

    [HttpPut("hours/{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Hours(int id, HourInput input)
    {
        await service.SaveHour(id, input);
        return Ok(new { message = "Saat güncellendi." });
    }

    [HttpDelete("hours/{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Hours(int id, bool vet = false)
    {
        await service.DeleteHour(id, vet);
        return Ok(new { message = "Saat silindi." });
    }
}
