using EntityLayer.Entity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using OdemeSistemi.Models;
using System.ComponentModel.DataAnnotations;

namespace OdemeSistemi.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly UserManager<ApplicationUser> _userManager;

    public AccountController(SignInManager<ApplicationUser> signIn, UserManager<ApplicationUser> userManager)
    {
        _signIn = signIn;
        _userManager = userManager;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
        => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await _userManager.FindByEmailAsync(vm.Email);
        if (user == null)
        {
            ModelState.AddModelError("", "E-posta veya şifre hatalı.");
            return View(vm);
        }

        var result = await _signIn.PasswordSignInAsync(user.UserName!, vm.Password, vm.RememberMe, lockoutOnFailure: false);
        if (result.Succeeded)
        {
            if (!string.IsNullOrWhiteSpace(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
                return Redirect(vm.ReturnUrl);
            return RedirectToAction("Index", "MyInvoices"); // girişten sonra default
        }

        ModelState.AddModelError("", "E-posta veya şifre hatalı.");
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        return RedirectToAction("Login", "Account");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    public class ChangePasswordVm
    {
        [Required, DataType(DataType.Password)]
        public string OldPassword { get; set; }

        [Required, DataType(DataType.Password), MinLength(6)]
        public string NewPassword { get; set; }

        [Required, DataType(DataType.Password), Compare(nameof(NewPassword))]
        public string ConfirmPassword { get; set; }

        public bool Forced { get; set; }
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> ChangePassword(bool force = false)
    {
        var u = await _userManager.GetUserAsync(User);
        if (u is null) return RedirectToAction("Login");

        // Eğer zorunlu değilse ama gelmişse yine gösterebiliriz
        return View(new ChangePasswordVm { Forced = force || (u.MustChangePassword) });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var u = await _userManager.GetUserAsync(User);
        if (u is null) return RedirectToAction("Login");

        var res = await _userManager.ChangePasswordAsync(u, vm.OldPassword, vm.NewPassword);
        if (!res.Succeeded)
        {
            foreach (var e in res.Errors) ModelState.AddModelError("", e.Description);
            return View(vm);
        }

        // Bayrağı kaldır, login’i tazele
        u.MustChangePassword = false;
        await _userManager.UpdateAsync(u);
        await _signIn.RefreshSignInAsync(u);

        TempData["msg"] = "Şifreniz güncellendi.";
        return RedirectToAction("Index", "Home"); // veya MyInvoices vs.
    }
}