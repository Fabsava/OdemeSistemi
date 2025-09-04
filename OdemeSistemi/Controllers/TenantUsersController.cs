using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace OdemeSistemi.Controllers;
[Authorize(Roles = "Admin,Merchant")]
public class TenantUsersController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly RoleManager<ApplicationRole> _roles;
    private readonly TenantGuard _guard;
    private readonly IEmailSender _email;
    private readonly ISubscriptionDal _subDal;

    public TenantUsersController(UserManager<ApplicationUser> users, RoleManager<ApplicationRole> roles,
        TenantGuard guard, IEmailSender email, ISubscriptionDal subDal)
    {
        _users = users; _roles = roles; _guard = guard; _email = email; _subDal = subDal;
    }

    public async Task<IActionResult> Index()
    {
        // HERKES görebilir
        var list = _users.Users.OrderBy(u => u.Id).ToList();

        var (me, sid, isSysAdmin, isTenantAdmin) = await _guard.WhoAmI(User);
        ViewBag.MySid = sid;
        ViewBag.CanManage = isSysAdmin;   // sadece Admin işlem yapar
        ViewBag.IsSysAdmin = isSysAdmin;

        return View(list);
    }
    [Authorize(Roles = "Admin")]
    [HttpGet]
    public IActionResult Create()
    {
        ViewBag.Subscriptions = _subDal.GetAll().OrderBy(s => s.SubscriptionId).ToList();
        return View();
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string email, string fullName, string role, bool isTenantAdmin, bool sendEmail = false, string? companyName = null, int? subscriptionId = null)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            ViewBag.Subscriptions = _subDal.GetAll().OrderBy(s => s.SubscriptionId).ToList();
            ModelState.AddModelError("", "Email zorunlu.");
            return View();
        }
        if (subscriptionId is null || subscriptionId <= 0)
        {
            ViewBag.Subscriptions = _subDal.GetAll().OrderBy(s => s.SubscriptionId).ToList();
            ModelState.AddModelError("", "Abonelik seçilmelidir.");
            return View();
        }

        var exists = await _users.FindByEmailAsync(email);
        if (exists != null)
        {
            ViewBag.Subscriptions = _subDal.GetAll().OrderBy(s => s.SubscriptionId).ToList();
            ModelState.AddModelError("", "Bu email zaten kayıtlı.");
            return View();
        }

        bool isCompany = string.Equals(role, "Merchant", StringComparison.OrdinalIgnoreCase);

        var user = new ApplicationUser
        {
            Email = email,
            UserName = email,
            EmailConfirmed = true,
            FullName = string.IsNullOrWhiteSpace(fullName) ? email : fullName,
            SubscriptionId = subscriptionId,        // << aboneye bağla
            IsTenantAdmin = isTenantAdmin,
            IsCompany = isCompany,
            CompanyName = !string.IsNullOrWhiteSpace(companyName) ? companyName : (isCompany ? "Firma" : "Bireysel"),
            MustChangePassword = true
        };

        var password = GenerateStrongPassword();
        var cr = await _users.CreateAsync(user, password);
        if (!cr.Succeeded)
        {
            ViewBag.Subscriptions = _subDal.GetAll().OrderBy(s => s.SubscriptionId).ToList();
            ModelState.AddModelError("", string.Join("; ", cr.Errors.Select(e => e.Description)));
            return View();
        }

        await _users.AddToRoleAsync(user, isTenantAdmin ? "Admin" : (isCompany ? "Merchant" : "Customer"));

        if (sendEmail && !string.IsNullOrWhiteSpace(user.Email))
        {
            try
            {
                var html = $@"<p>Merhaba {user.FullName},</p>
<p>Sisteme erişim için geçici şifreniz: <b>{password}</b></p>
<p>Giriş yaptıktan sonra şifrenizi değiştirmenizi öneririz.</p>";
                await _email.SendAsync(user.Email, "Hesabınız Oluşturuldu", html, "Gecici sifreniz", default);
            }
            catch (Exception ex) { TempData["err"] = "E-posta gönderilemedi: " + ex.Message; }
        }

        TempData["msg"] = $"Kullanıcı oluşturuldu. Geçici şifre: {password}";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var u = await _users.FindByIdAsync(id.ToString());
        if (u is null) return NotFound();
        return View(u);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ApplicationUser input, string role, bool isTenantAdmin)
    {
        var u = await _users.FindByIdAsync(input.Id.ToString());
        if (u is null) return NotFound();

        u.FullName = input.FullName;
        u.IsTenantAdmin = isTenantAdmin;
        await _users.UpdateAsync(u);

        var roles = await _users.GetRolesAsync(u);
        var target = (role is "Merchant" or "Customer") ? role : "Customer";
        foreach (var r in roles) await _users.RemoveFromRoleAsync(u, r);
        await _users.AddToRoleAsync(u, target);

        TempData["msg"] = "Kullanıcı güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(int id, bool sendEmail = false)
    {
        var (me, sid, isSysAdmin, isTenantAdminFlag) = await _guard.WhoAmI(User);
        var u = await _users.FindByIdAsync(id.ToString());
        if (u is null) return NotFound();
        if (!(isSysAdmin || (isTenantAdminFlag && sid == u.SubscriptionId))) return Forbid();

        var newPass = GenerateStrongPassword();
        var token = await _users.GeneratePasswordResetTokenAsync(u);
        var res = await _users.ResetPasswordAsync(u, token, newPass);
        if (!res.Succeeded)
        {
            TempData["err"] = string.Join("; ", res.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Index));
        }

        // Zorunlu değişim aktif
        u.MustChangePassword = true;
        await _users.UpdateAsync(u);

        TempData["msg"] = $"Şifre yenilendi. Yeni geçici şifre: {newPass}";

        if (sendEmail && !string.IsNullOrWhiteSpace(u.Email))
        {
            try
            {
                var html = $@"<p>Merhaba {u.FullName},</p>
<p>Yeni geçici şifreniz: <b>{newPass}</b></p>
<p>Giriş yaptıktan sonra şifrenizi değiştiriniz.</p>";
                await _email.SendAsync(u.Email, "Şifreniz Yenilendi", html, "Yeni gecici sifre", default);
            }
            catch { }
        }

        return RedirectToAction(nameof(Index));
    }

    // Basit güçlü şifre üretici
    private static string GenerateStrongPassword(int length = 12)
    {
        const string lowers = "abcdefghijkmnopqrstuvwxyz";
        const string uppers = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string digits = "23456789";
        const string symbols = "!@#$%^&*()-_=+";
        var rnd = System.Security.Cryptography.RandomNumberGenerator.Create();
        string Pick(string s)
        {
            var bytes = new byte[4]; rnd.GetBytes(bytes);
            var i = BitConverter.ToUInt32(bytes, 0) % (uint)s.Length;
            return s[(int)i].ToString();
        }
        // En az birer karakter
        var parts = new List<string> { Pick(lowers), Pick(uppers), Pick(digits), Pick(symbols) };
        var all = lowers + uppers + digits + symbols;
        while (parts.Count < length) parts.Add(Pick(all));
        // karıştır
        return new string(parts.OrderBy(_ => Guid.NewGuid()).SelectMany(x => x).ToArray());
    }
}