using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PatiTakip.Models;

namespace PatiTakip.Controllers;

// Giriş, kayıt ve çıkış işlemleri (ASP.NET Core Identity kullanılıyor).
public class AccountController(UserManager<AppUser> users, SignInManager<AppUser> signIn)
    : Controller
{
    [HttpGet]
    public IActionResult Login() => View(new LoginInput());

    // 5 hatalı denemeden sonra hesap bir süre kilitlenir.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginInput input)
    {
        if (ModelState.IsValid)
        {
            var result = await signIn.PasswordSignInAsync(input.Email, input.Password, false, true);
            if (result.Succeeded)
                return RedirectToAction("Index", "Portal");
            ModelState.AddModelError(
                nameof(LoginInput.Password),
                result.IsLockedOut
                    ? "Hesap geçici olarak kilitlendi. Birkaç dakika sonra tekrar deneyin."
                    : "E-posta veya şifre hatalı."
            );
        }
        return View(input);
    }

    [HttpGet]
    public IActionResult Register() => View(new RegisterInput());

    // Siteden kayıt olan herkes "Uye" rolünü alır.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterInput input)
    {
        if (ModelState.IsValid)
        {
            var u = new AppUser
            {
                Email = input.Email,
                UserName = input.Email,
                FullName = input.FullName,
            };
            var result = await users.CreateAsync(u, input.Password);
            if (result.Succeeded)
            {
                await users.AddToRoleAsync(u, "Uye");
                await signIn.SignInAsync(u, false);
                return RedirectToAction("Index", "Portal");
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
        }
        return View(input);
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction("Login");
    }

    public IActionResult Denied()
    {
        Response.StatusCode = 403;
        return View();
    }
}
