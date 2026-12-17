using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.AspNetCore;
using PatiTakip.Mcp;
using PatiTakip.Models;
using PatiTakip.Services;

// HTML number/date alanları noktalı ISO değer gönderir; Türkçe Windows kültürü 3.5'i 35 olarak okuyamaz.
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System
    .Globalization
    .CultureInfo
    .InvariantCulture;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture =
    System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews(o =>
{
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    o.ModelMetadataDetailsProviders.Add(new TurkishMessages.MetadataProvider());
    TurkishMessages.ConfigureBinding(o.ModelBindingMessageProvider);
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddAntiforgery(o => o.HeaderName = "X-CSRF-TOKEN");
// SQLite dosyası App_Data klasöründe tutulur.
var database = builder.Configuration["DatabasePath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "patitakip.db");
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(database))!);
builder.Services.AddDbContext<AppDb>(o =>
    o.UseSqlite($"Data Source={database};Default Timeout=30")
);
builder
    .Services.AddIdentityApiEndpoints<AppUser>(o =>
    {
        o.Password.RequiredLength = 8;
        o.Password.RequireDigit = true;
        o.Password.RequireNonAlphanumeric = true;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddRoles<IdentityRole>()
    .AddErrorDescriber<TurkishIdentityErrors>()
    .AddEntityFrameworkStores<AppDb>();
// Keep cookie + bearer authentication, but send anonymous browser users to login.
builder.Services.AddAuthentication(o =>
{
    o.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
});
builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/Denied";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Events.OnRedirectToLogin = c =>
    {
        if (c.Request.Path.StartsWithSegments("/api") || c.Request.Path.StartsWithSegments("/mcp"))
        {
            c.Response.StatusCode = 401;
            return Task.CompletedTask;
        }
        c.Response.Redirect(c.RedirectUri);
        return Task.CompletedTask;
    };
    o.Events.OnRedirectToAccessDenied = c =>
    {
        c.Response.StatusCode = 403;
        return Task.CompletedTask;
    };
});
// Servis katmanı ve MCP sunucusu
builder.Services.AddScoped<ClinicService>();
builder
    .Services.AddMcpServer()
    .WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateless)
    .WithTools<VetTools>()
    .AddAuthorizationFilters();
var app = builder.Build();
app.Use(
    async (ctx, next) =>
    {
        try
        {
            await next();
        }
        catch (DomainException ex)
        {
            ctx.Response.StatusCode = ex.Status;
            if (
                ctx.Request.Path.StartsWithSegments("/api")
                || ctx.Request.Path.StartsWithSegments("/mcp")
            )
                await ctx.Response.WriteAsJsonAsync(new { error = ex.Message });
            else
            {
                ctx.Response.ContentType = "text/html; charset=utf-8";
                await ctx.Response.WriteAsync(
                    $"<!doctype html><html lang='tr'><meta charset='utf-8'><title>İşlem yapılamadı</title><body style='font-family:system-ui;background:#f7f5ed;padding:4rem;color:#164c43'><h1>İşlem yapılamadı</h1><p>{System.Net.WebUtility.HtmlEncode(ex.Message)}</p><a href='javascript:history.back()'>Geri dön</a> · <a href='/'>Ana sayfa</a></body></html>"
                );
            }
        }
    }
);
// Ara katmanlar: statik dosyalar, yönlendirme, kimlik doğrulama, yetki
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Bearer kullanan CLI istemcileri CSRF'ye açık değildir. Cookie ile yazma istekleri token zorunludur.
app.Use(
    async (ctx, next) =>
    {
        if (
            (
                ctx.Request.Path.StartsWithSegments("/mcp")
                || ctx.Request.Path.StartsWithSegments("/api")
            ) && HttpMethods.IsPost(ctx.Request.Method)
            || ctx.Request.Path.StartsWithSegments("/api")
                && (
                    HttpMethods.IsPut(ctx.Request.Method)
                    || HttpMethods.IsDelete(ctx.Request.Method)
                )
        )
        {
            if (
                !ctx
                    .Request.Headers.Authorization.ToString()
                    .StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            )
            {
                try
                {
                    await ctx
                        .RequestServices.GetRequiredService<IAntiforgery>()
                        .ValidateRequestAsync(ctx);
                }
                catch (AntiforgeryValidationException)
                {
                    ctx.Response.StatusCode = 400;
                    await ctx.Response.WriteAsJsonAsync(
                        new { error = "Güvenlik doğrulaması başarısız. Sayfayı yenileyin." }
                    );
                    return;
                }
            }
        }
        await next();
    }
);
var auth = app.MapGroup("/auth");
auth.AddEndpointFilter(
    async (context, next) =>
    {
        var result = await next(context);
        var registration = context
            .Arguments.OfType<Microsoft.AspNetCore.Identity.Data.RegisterRequest>()
            .FirstOrDefault();
        if (registration != null)
        {
            var manager = context.HttpContext.RequestServices.GetRequiredService<
                UserManager<AppUser>
            >();
            var user = await manager.FindByEmailAsync(registration.Email);
            if (user != null && (await manager.GetRolesAsync(user)).Count == 0)
                await manager.AddToRoleAsync(user, "Uye");
        }
        return result;
    }
);
auth.MapIdentityApi<AppUser>();
app.MapMcp("/mcp").RequireAuthorization();
app.MapControllers();
app.MapControllerRoute("default", "{controller=Portal}/{action=Index}/{id?}");
await Seed.Run(app.Services, app.Configuration);
app.Run();

public partial class Program { }
