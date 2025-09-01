using BusinessLayer.Models;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure
{
    public static class SeedManager
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<PaymentContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

            // 0) Migrate
            await ctx.Database.MigrateAsync();

            // 1) Roller
            var roles = new[] { "Admin", "Merchant", "Customer" }; // tek tip isim kullan
            foreach (var r in roles)
                if (!await roleManager.RoleExistsAsync(r))
                    await roleManager.CreateAsync(new ApplicationRole { Name = r, NormalizedName = r.ToUpperInvariant() });

            // 2) Kullanıcılar (admin, merchant, staff, customer)
            async Task<ApplicationUser> EnsureUserAsync(string email, string userName, string fullName, string role, bool isCompany = false, string company = "Bireysel")
            {
                var u = await userManager.FindByEmailAsync(email);
                if (u == null)
                {
                    u = new ApplicationUser
                    {
                        Email = email,
                        UserName = userName,
                        EmailConfirmed = true,
                        FullName = fullName,
                        IsCompany = isCompany,
                        CompanyName = company
                    };
                    await userManager.CreateAsync(u, role == "Admin" ? "Admin123*" : "User123*");
                    await userManager.AddToRoleAsync(u, role);
                }
                return u;
            }
            if (!ctx.Subscriptions.Any())
            {
                ctx.Subscriptions.Add(new Subscription
                {
                    Name = "Demo Abone",
                    MaxMerchants = 10,
                    MaxUsers = 30,
                    StartAt = DateTime.UtcNow,
                    EndAt = DateTime.UtcNow.AddMonths(6),
                    IsActive = true
                });
                await ctx.SaveChangesAsync();
            }
            var sub = ctx.Subscriptions.First();
            foreach (var u in ctx.Users.Where(u => u.SubscriptionId == null)) u.SubscriptionId = sub.SubscriptionId;
            foreach (var m in ctx.Merchants.Where(m => m.SubscriptionId == 0)) m.SubscriptionId = sub.SubscriptionId;
            await ctx.SaveChangesAsync();
            var admin = await EnsureUserAsync("admin2@ornek.com", "admin2", "Sistem Yöneticisi", "Admin");
            var merchantU = await EnsureUserAsync("merchant@example.com", "merchant1", "Firma Yöneticisi", "Merchant", true, "İstanbul Lezzet Market");
            var staffU = await EnsureUserAsync("kasa.personel@example.com", "kasapersonel", "Kasa Personeli", "Merchant", true, "İstanbul Lezzet Market");
            var customerU = await EnsureUserAsync("fansa.123.abd@gmail.com", "fabsa", "Abdulvahap Fansa", "Customer");

            // 3) Merchant(lar) – önce firma kayıtları
            if (!await ctx.Merchants.AnyAsync())
            {
                ctx.Merchants.AddRange(
                    new Merchant
                    {
                        MerchantName = "İstanbul Lezzet Market",
                        ApiKey = "FAKE-API-KEY-1",
                        CallbackUrl = "/payments/callback/paytr",
                        OkUrl = "/Payments/Result",
                        FailUrl = "/Payments/Result",
                        ProviderType = (int)PaymentDtos.PaymentProviderType.PayTR,
                        IsActive = true,
                        CreatedAt = DateTime.Now,
                        NotificationEmail = "merchant@example.com",
                        NotifyOnPayment = true
                    },
                    new Merchant
                    {
                        MerchantName = "Anadolu Kırtasiye",
                        ApiKey = "FAKE-API-KEY-2",
                        CallbackUrl = "/payments/callback/paytr",
                        OkUrl = "/Payments/Result",
                        FailUrl = "/Payments/Result",
                        ProviderType = (int)PaymentDtos.PaymentProviderType.PayTR,
                        IsActive = true,
                        CreatedAt = DateTime.Now
                    }
                );
                await ctx.SaveChangesAsync();
            }

            // 4) Üyelikler (çoktan-çoğa) – NULL guard + predicate'te null yok
            var firm = await ctx.Merchants.FirstOrDefaultAsync();
            if (firm != null)
            {
                if (merchantU != null && !await ctx.MerchantMembers.AnyAsync(m => m.MerchantId == firm.MerchantId && m.UserId == merchantU.Id))
                    ctx.MerchantMembers.Add(new MerchantMember { MerchantId = firm.MerchantId, UserId = merchantU.Id, Role = "Admin", IsActive = true });

                if (staffU != null && !await ctx.MerchantMembers.AnyAsync(m => m.MerchantId == firm.MerchantId && m.UserId == staffU.Id))
                    ctx.MerchantMembers.Add(new MerchantMember { MerchantId = firm.MerchantId, UserId = staffU.Id, Role = "Staff", IsActive = true });

                await ctx.SaveChangesAsync();
            }

            // 5) Webhook / ApiKey / PaymentLink (yoksa ekle) – firmayı null kontrol et
            if (!await ctx.WebhookEndpoints.AnyAsync() && firm != null)
            {
                ctx.WebhookEndpoints.Add(new WebhookEndpoint
                {
                    MerchantId = firm.MerchantId,
                    Url = "https://webhook.site/xxxx-xxxx-xxxx",
                    Secret = "WHSEC-TEST-SECRET",
                    IsActive = true
                });
            }

            if (!await ctx.MerchantApiKeys.AnyAsync() && firm != null)
            {
                string apiKey = "demo_api_key";
                string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(apiKey)));
                ctx.MerchantApiKeys.Add(new MerchantApiKey
                {
                    MerchantId = firm.MerchantId,
                    KeyHash = hash,
                    DisplayName = "Demo Anahtar"
                });
            }

            if (!await ctx.PaymentLinks.AnyAsync() && firm != null)
            {
                ctx.PaymentLinks.Add(new PaymentLink
                {
                    MerchantId = firm.MerchantId,
                    Slug = "ilk-link",
                    Amount = 49.90m,
                    Description = "Kahve Aboneliği (Aylık)"
                });
            }
            await ctx.SaveChangesAsync();

            // 6) Örnek fatura (yoksa)
            if (!await ctx.Invoices.AnyAsync() && firm != null && customerU != null)
            {
                var inv = new Invoice
                {
                    MerchantId = firm.MerchantId,
                    UserId = customerU.Id,
                    Title = "Hizmet Bedeli - Ağustos",
                    Total = 500.00m,
                    Currency = "TL",
                    Status = "Unpaid",
                    CreatedAt = DateTime.Now
                };
                ctx.Invoices.Add(inv);
                await ctx.SaveChangesAsync();

                ctx.InvoiceItems.Add(new InvoiceItem
                {
                    InvoiceId = inv.InvoiceId,
                    Name = "Danışmanlık Ücreti",
                    Quantity = 1,
                    UnitPrice = 500.00m
                });
                await ctx.SaveChangesAsync();
            }

            // 7) Örnek payments (opsiyonel)
            if (!await ctx.Payments.AnyAsync() && firm != null)
            {
                var userId = (customerU ?? admin)!.Id;
                var p1 = new Payment
                {
                    MerchantId = firm.MerchantId,
                    UserId = userId,
                    Amount = 149.90m,
                    Currency = "TL",
                    Status = "Pending",
                    PaymentMethod = "Kart",
                    CreatedAt = DateTime.Now,
                    MerchantOid = $"P{Guid.NewGuid():N}".ToUpper()[..20]
                };
                ctx.Payments.Add(p1);
                await ctx.SaveChangesAsync();

                ctx.PaymentDetails.Add(new PaymentDetail
                {
                    PaymentId = p1.PaymentId,
                    CardHolderName = "ALI VELI",
                    CardNumberMasked = "**** **** **** 4242",
                    ExpiryMonth = "12",
                    ExpiryYear = "29",
                    CvvHash = "***"
                });
                ctx.TransactionLogs.Add(new TransactionLog { PaymentId = p1.PaymentId, Message = "Seed: Ödeme kaydı oluşturuldu", LogDate = DateTime.Now });
                await ctx.SaveChangesAsync();
            }
        }

    }
}
