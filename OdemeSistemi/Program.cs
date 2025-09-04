using BusinessLayer.Manager;
using BusinessLayer.Models;
using BusinessLayer.Providers;
using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using DataAccessLayer.Repositories;
using EntityLayer.Entity;
using Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OdemeSistemi.Models;
using System.Security.Claims;
using Helpers;
using Workers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<PaymentContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.LogoutPath = "/Account/Logout";
    options.SlidingExpiration = true;
});
// Add services to the container.

builder.Services.AddIdentity<ApplicationUser, ApplicationRole>()
    .AddEntityFrameworkStores<PaymentContext>()
    .AddDefaultTokenProviders();

builder.Services.AddScoped<IUserDal, EfUserDal>();
builder.Services.AddScoped<IMerchantDal, EfMerchantDal>();
builder.Services.AddScoped<IPaymentDal, EfPaymentDal>();
builder.Services.AddScoped<IPaymentDetailDal, EfPaymentDetailDal>();
builder.Services.AddScoped<ITransactionLogDal, EfTransactionLogDal>();
builder.Services.AddScoped<IUserService, UserManager>();
builder.Services.AddScoped<IMerchantService, MerchantManager>();
builder.Services.AddScoped<IPaymentService, PaymentManager>();
builder.Services.AddScoped<IPaymentDetailService, PaymentDetailManager>();
builder.Services.AddScoped<ITransactionLogService, TransactionLogManager>();
builder.Services.AddScoped<ILedgerService, LedgerManager>();
builder.Services.AddSingleton<IPaymentProvider, FakePayTRAdapter>();
builder.Services.AddSingleton<IPaymentProviderResolver, PaymentProviderResolver>();
builder.Services.AddScoped<ISubscriptionDal, EfSubscriptionDal>();
builder.Services.AddHttpClient("webhook");
builder.Services.AddScoped<IWebhookNotifier, WebhookNotifier>();
builder.Services.AddScoped<IWebhookEndpointDal, EfWebhookEndpointDal>();
builder.Services.AddScoped<IMerchantApiKeyDal, EfMerchantApiKeyDal>();
builder.Services.AddScoped<IPaymentLinkDal, EfPaymentLinkDal>();
builder.Services.AddScoped<IRefundDal, EfRefundDal>();
builder.Services.AddScoped<IInvoiceDal, EfInvoiceDal>();
builder.Services.AddScoped<IInvoiceItemDal, EfInvoiceItemDal>();
builder.Services.AddScoped<IMerchantMemberDal, EfMerchantMemberDal>();
builder.Services.AddScoped<IInstallmentPlanDal, EfInstallmentPlanDal>();
builder.Services.AddScoped<IInstallmentItemDal, EfInstallmentItemDal>();
builder.Services.AddScoped<IInstallmentPaymentDal, EfInstallmentPaymentDal>();
builder.Services.AddScoped<IPaymentRoutingDal, EfPaymentRoutingDal>();
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddSingleton<IEmailSender, MailKitEmailSender>();
builder.Services.AddScoped<ILedgerEntryDal, EfLedgerEntryDal>();
builder.Services.AddScoped<IPayoutDal, EfPayoutDal > ();
builder.Services.AddSingleton<IReceiptRenderer, QuestPdfReceiptRenderer>();
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<IInstallmentService, InstallmentManager>();
builder.Services.AddScoped<IMonthlyStatementDal, EfMonthlyStatementDal>();
builder.Services.AddScoped<IMonthlyStatementLineDal, EfMonthlyStatementLineDal>();
builder.Services.AddScoped<IStatementService, StatementManager>();
builder.Services.AddScoped<TenantGuard>();
builder.Services.Configure<PayTROptions>(builder.Configuration.GetSection("PaymentProviders:PayTR"));
builder.Services.AddHttpClient<PayTRAdapter>();
builder.Services.AddSingleton<IPaymentProvider>(sp =>
{
    // Fake provider
    return new FakePayTRAdapter(); // Aşağıdaki sınıf
});
builder.Services.AddScoped<IReminderService, ReminderService>();
builder.Services.AddScoped<IReminderTaskDal, EfReminderTaskDal>();
builder.Services.AddSingleton<ISmsSender, NullSmsSender>();
builder.Services.AddSingleton<IWhatsAppSender, NullWhatsAppSender>();
builder.Services.AddHostedService<ReminderWorker>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Events.OnValidatePrincipal = async context =>
    {
        try
        {
            var userMgr = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
            var db = context.HttpContext.RequestServices.GetRequiredService<PaymentContext>();

            var idStr = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(idStr)) return;
            if (!int.TryParse(idStr, out var userId)) return;

            var user = await userMgr.FindByIdAsync(idStr);
            if (user?.SubscriptionId is not int sid) return; // abonelik yoksa serbest

            var sub = await db.Subscriptions.FindAsync(sid);
            var now = DateTime.UtcNow;
            var expired = (sub == null) || !sub.IsActive || (sub.EndAt.HasValue && sub.EndAt.Value <= now);
            if (expired)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            }
        }
        catch { /* loglayabilirsin */ }
    };
});

// Resolver (önceki gibi)
builder.Services.AddSingleton<IPaymentProviderResolver, PaymentProviderResolver>();
builder.Services.AddSignalR();

var app = builder.Build();

app.MapGet("/fake/paytr/checkout", (int paymentId, string token, IPaymentDal paymentDal) =>
{
    var payment = paymentDal.GetById(paymentId);
    if (payment is null) return Results.NotFound("payment not found");

    if (string.IsNullOrWhiteSpace(payment.MerchantOid))
    {
        payment.MerchantOid = $"P{payment.PaymentId}{DateTime.UtcNow:yyyyMMddHHmmssfff}";
        paymentDal.Update(payment);
    }

    var amountKurus = (int)Math.Round(payment.Amount * 100m);
    var html = $@"<!doctype html>
<html><head><meta charset='utf-8'><title>FAKE PayTR</title></head>
<body>
  <h3>🧪 Fake Checkout</h3>
  <p>PaymentId: <b>{payment.PaymentId}</b> | Tutar: <b>{payment.Amount:0.00} {payment.Currency}</b></p>

  <!-- BAŞARILI -->
  <form method='post' action='/payments/callback/paytr' style='display:inline'>
    <input type='hidden' name='merchant_oid' value='{payment.MerchantOid}' />
    <input type='hidden' name='status' value='success' />
    <input type='hidden' name='total_amount' value='{amountKurus}' />
    <input type='hidden' name='hash' value='FAKE' />
    <button type='submit'>Ödemeyi Başarılı Tamamla</button>
  </form>

  <!-- BAŞARISIZ -->
  <form method='post' action='/payments/callback/paytr' style='display:inline'>
    <input type='hidden' name='merchant_oid' value='{payment.MerchantOid}' />
    <input type='hidden' name='status' value='failed' />
    <input type='hidden' name='total_amount' value='{amountKurus}' />
    <input type='hidden' name='hash' value='FAKE' />
    <button type='submit'>Ödemeyi Başarısız Et</button>
  </form>
</body></html>";
    return Results.Content(html, "text/html; charset=utf-8");
});



// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path.Value?.ToLowerInvariant() ?? "";
    bool allow =
        path.StartsWith("/account/login")
        || path.StartsWith("/account/logout")
        || path.StartsWith("/account/changepassword")
        || path.StartsWith("/identity") // varsa
        || path.StartsWith("/css")
        || path.StartsWith("/js")
        || path.StartsWith("/lib")
        || path.StartsWith("/images")
        || path.StartsWith("/hubs")   // SignalR
        || path.StartsWith("/favicon")
        || path.StartsWith("/assets");

    if (ctx.User?.Identity?.IsAuthenticated == true && !allow)
    {
        var um = ctx.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var u = await um.GetUserAsync(ctx.User);
        if (u?.MustChangePassword == true)
        {
            ctx.Response.Redirect("/Account/ChangePassword?force=1");
            return;
        }
    }

    await next();
});
app.UseAuthorization();

app.UseStaticFiles();
app.MapHub<Hubs.PaymentHub>("/hubs/payment");

app.MapStaticAssets();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=MyInvoices}/{action=Index}/{id?}");

await SeedManager.SeedAsync(app.Services);

app.Run();
