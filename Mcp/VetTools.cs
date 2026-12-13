using System.ComponentModel;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using PatiTakip.Models;
using PatiTakip.Services;

namespace PatiTakip.Mcp;

// Yapay zekâ asistanının çağırdığı MCP araçları.
// Sitedeki kurallarla aynı olsun diye hepsi ClinicService kullanıyor.
[McpServerToolType, Authorize]
public class VetTools(ClinicService service)
{
    // Yalnızca beklenen iş-kuralı hatalarını açıklarız; dahili exception bilgilerini sızdırmayız.
    static async Task<CallToolResult> Run(Func<Task<object>> action)
    {
        try
        {
            return new CallToolResult
            {
                Content =
                [
                    new TextContentBlock
                    {
                        Text = JsonSerializer.Serialize(
                            await action(),
                            new JsonSerializerOptions(JsonSerializerDefaults.Web)
                        ),
                    },
                ],
            };
        }
        catch (DomainException ex)
        {
            return new CallToolResult
            {
                IsError = true,
                Content = [new TextContentBlock { Text = ex.Message }],
            };
        }
    }

    [
        McpServerTool(Name = "hayvanlarim"),
        Description(
            "Erişiminiz olan evcil hayvanları adı, türü ve kimlik numarasıyla listeler. "
                + "randevu_olustur için gereken hayvanId buradan alınır."
        )
    ]
    public Task<CallToolResult> Pets() => Run(async () => await service.Pets());

    [
        McpServerTool(Name = "hizmetler"),
        Description(
            "Klinik hizmetlerini süre, ücret ve kimlik numarasıyla listeler. "
                + "uygun_saatler ve randevu_olustur için gereken hizmetId buradan alınır."
        )
    ]
    public Task<CallToolResult> Services() => Run(async () => await service.Services());

    [
        McpServerTool(Name = "uygun_saatler"),
        Description("Seçilen hizmet için klinik yerel saatinde uygun hekim ve saatleri getirir.")
    ]
    public Task<CallToolResult> Slots(
        [Description("Hizmet kimliği")] int hizmetId,
        [Description("yyyy-MM-dd biçiminde tarih")] string tarih
    ) =>
        Run(async () =>
        {
            if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", out var date))
                throw new DomainException(400, "Tarih yyyy-MM-dd olmalı.");
            return await service.Slots(hizmetId, date);
        });

    [
        McpServerTool(Name = "asi_takvimi"),
        Description(
            "Yalnızca erişiminiz olan evcil hayvanın geçmiş aşılarını ve sonraki dozlarını getirir."
        )
    ]
    public Task<CallToolResult> Vaccines(
        [Description("Evcil hayvanın tam adı")] string hayvanAdi
    ) => Run(async () => await service.Vaccines(name: hayvanAdi));

    [
        McpServerTool(Name = "randevu_olustur"),
        Description(
            "Kendi hayvanınız için çakışma ve çalışma saatlerini denetleyip Bekliyor durumunda randevu oluşturur."
        )
    ]
    public Task<CallToolResult> Create(
        int hayvanId,
        int hizmetId,
        int veterinerId,
        [Description("Klinik yerel saati: yyyy-MM-ddTHH:mm:ss, saat dilimi eki kullanmayın.")]
            string tarihSaat
    ) =>
        Run(async () =>
        {
            if (!DateTime.TryParse(tarihSaat, out var date))
                throw new DomainException(400, "Tarih/saat geçersiz.");
            return await service.SaveAppointment(
                null,
                new AppointmentInput
                {
                    PetId = hayvanId,
                    ServiceId = hizmetId,
                    VeterinarianId = veterinerId,
                    StartsAt = date,
                }
            );
        });
}
