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

            // 1) ROLLER
            var roles = new[] { "Admin", "Merchant", "Customer" };
            foreach (var r in roles)
            {
                if (!await roleManager.RoleExistsAsync(r))
                    await roleManager.CreateAsync(new ApplicationRole { Name = r, NormalizedName = r.ToUpperInvariant() });
            }

            // helper: kullanıcı oluştur/varsa getir (ve role ekle)
            async Task<ApplicationUser> EnsureUserAsync(
                string email, string userName, string fullName, string role,
                int? subscriptionId = null, bool isCompany = false, string company = "Bireysel",
                bool isTenantAdmin = false, string password = "")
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
                        CompanyName = company,
                        SubscriptionId = subscriptionId,
                        IsTenantAdmin = isTenantAdmin
                    };
                    var pass = string.IsNullOrWhiteSpace(password)
                        ? (role == "Admin" ? "Admin123*" : "User123*")
                        : password;

                    var cr = await userManager.CreateAsync(u, pass);
                    if (!cr.Succeeded)
                        throw new Exception("User create failed: " + string.Join("; ", cr.Errors.Select(e => e.Description)));
                    await userManager.AddToRoleAsync(u, role);
                }
                else
                {
                    // eksikse tenant/flag set et
                    if (u.SubscriptionId != subscriptionId) u.SubscriptionId = subscriptionId;
                    if (u.IsTenantAdmin != isTenantAdmin) u.IsTenantAdmin = isTenantAdmin;
                    if (string.IsNullOrWhiteSpace(u.CompanyName)) u.CompanyName = company;
                    ctx.Users.Update(u);
                    await ctx.SaveChangesAsync();

                    // rol yoksa ekle
                    if (!await userManager.IsInRoleAsync(u, role))
                        await userManager.AddToRoleAsync(u, role);
                }
                return u;
            }

            // 2) ABONELİKLER (2 adet)
            Subscription subA, subB;
            if (!await ctx.Subscriptions.AnyAsync())
            {
                subA = new Subscription
                {
                    Name = "Demo Abone A",
                    MaxMerchants = 10,
                    MaxUsers = 30,
                    StartAt = DateTime.UtcNow,
                    EndAt = DateTime.UtcNow.AddMonths(12),
                    IsActive = true,
                    Notes = "A kiracısı"
                };
                subB = new Subscription
                {
                    Name = "Demo Abone B",
                    MaxMerchants = 5,
                    MaxUsers = 15,
                    StartAt = DateTime.UtcNow,
                    EndAt = DateTime.UtcNow.AddMonths(6),
                    IsActive = true,
                    Notes = "B kiracısı"
                };
                ctx.Subscriptions.AddRange(subA, subB);
                await ctx.SaveChangesAsync();
            }
            else
            {
                var all = await ctx.Subscriptions.OrderBy(s => s.SubscriptionId).ToListAsync();
                subA = all.First();
                subB = all.Skip(1).FirstOrDefault() ?? new Subscription
                {
                    Name = "Demo Abone B",
                    MaxMerchants = 5,
                    MaxUsers = 15,
                    StartAt = DateTime.UtcNow,
                    EndAt = DateTime.UtcNow.AddMonths(6),
                    IsActive = true
                };
                if (subB.SubscriptionId == 0)
                {
                    ctx.Subscriptions.Add(subB);
                    await ctx.SaveChangesAsync();
                }
            }

            // 3) KULLANICILAR
            // Global Admin (tenant bağlı değil)
            var admin = await EnsureUserAsync("admin2@ornek.com", "admin2", "Sistem Yöneticisi", "Admin",
                                              subscriptionId: null, isCompany: false, company: "Bireysel", isTenantAdmin: false);

            // A kiracısı: tenant admin, staff, müşteri
            var aAdmin = await EnsureUserAsync("a.admin@example.com", "aadmin", "A Tenant Admin", "Merchant",
                                                subscriptionId: subA.SubscriptionId, isCompany: true,
                                                company: "A Holding", isTenantAdmin: true);
            var aStaff = await EnsureUserAsync("a.staff@example.com", "astaff", "A Kasa Personeli", "Merchant",
                                                subscriptionId: subA.SubscriptionId, isCompany: true,
                                                company: "A Holding", isTenantAdmin: false);
            var aCust = await EnsureUserAsync("a.customer@example.com", "acust", "A Müşteri", "Customer",
                                                subscriptionId: subA.SubscriptionId, isCompany: false,
                                                company: "Bireysel");

            // B kiracısı: tenant admin, staff, müşteri
            var bAdmin = await EnsureUserAsync("b.admin@example.com", "badmin", "B Tenant Admin", "Merchant",
                                                subscriptionId: subB.SubscriptionId, isCompany: true,
                                                company: "B Teknoloji", isTenantAdmin: true);
            var bStaff = await EnsureUserAsync("b.staff@example.com", "bstaff", "B Kasa Personeli", "Merchant",
                                                subscriptionId: subB.SubscriptionId, isCompany: true,
                                                company: "B Teknoloji", isTenantAdmin: false);
            var bCust = await EnsureUserAsync("b.customer@example.com", "bcust", "B Müşteri", "Customer",
                                                subscriptionId: subB.SubscriptionId, isCompany: false,
                                                company: "Bireysel");

            // 4) MERCHANTS (A: 2 firma, B: 1 firma)
            Merchant mA1, mA2, mB1;
            if (!await ctx.Merchants.AnyAsync())
            {
                mA1 = new Merchant
                {
                    SubscriptionId = subA.SubscriptionId,
                    MerchantName = "İstanbul Lezzet Market",
                    ApiKey = "FAKE-API-KEY-A1",
                    CallbackUrl = "/payments/callback/paytr",
                    OkUrl = "/Payments/Result",
                    FailUrl = "/Payments/Result",
                    ProviderType = (int)PaymentDtos.PaymentProviderType.PayTR,
                    IsActive = true,
                    CreatedAt = DateTime.Now,
                    NotificationEmail = "a.admin@example.com",
                    NotifyOnPayment = true,
                    SettlementIban = "TR120006200000000123456789",
                    FeeRatePercent = 2.90m,
                    FixedFee = 0.49m
                };
                mA2 = new Merchant
                {
                    SubscriptionId = subA.SubscriptionId,
                    MerchantName = "Anadolu Kırtasiye",
                    ApiKey = "FAKE-API-KEY-A2",
                    CallbackUrl = "/payments/callback/paytr",
                    OkUrl = "/Payments/Result",
                    FailUrl = "/Payments/Result",
                    ProviderType = (int)PaymentDtos.PaymentProviderType.PayTR,
                    IsActive = true,
                    CreatedAt = DateTime.Now,
                    NotificationEmail = "a.staff@example.com",
                    NotifyOnPayment = true,
                    SettlementIban = "TR330006200000000987654321",
                    FeeRatePercent = 2.50m,
                    FixedFee = 0.39m
                };
                mB1 = new Merchant
                {
                    SubscriptionId = subB.SubscriptionId,
                    MerchantName = "Ege Teknoloji",
                    ApiKey = "FAKE-API-KEY-B1",
                    CallbackUrl = "/payments/callback/paytr",
                    OkUrl = "/Payments/Result",
                    FailUrl = "/Payments/Result",
                    ProviderType = (int)PaymentDtos.PaymentProviderType.PayTR,
                    IsActive = true,
                    CreatedAt = DateTime.Now,
                    NotificationEmail = "b.admin@example.com",
                    NotifyOnPayment = true,
                    SettlementIban = "TR540006200000000111222333",
                    FeeRatePercent = 3.20m,
                    FixedFee = 0.59m
                };
                ctx.Merchants.AddRange(mA1, mA2, mB1);
                await ctx.SaveChangesAsync();
            }
            else
            {
                mA1 = await ctx.Merchants.FirstAsync();
                mA2 = await ctx.Merchants.Skip(1).FirstOrDefaultAsync() ?? mA1;
                mB1 = await ctx.Merchants.OrderByDescending(x => x.MerchantId).FirstAsync();
            }

            // 5) MERCHANT MEMBERS (tenant admin + staff)
            async Task EnsureMemberAsync(Merchant m, ApplicationUser u, string role)
            {
                if (!await ctx.MerchantMembers.AnyAsync(mm => mm.MerchantId == m.MerchantId && mm.UserId == u.Id))
                {
                    ctx.MerchantMembers.Add(new MerchantMember
                    {
                        MerchantId = m.MerchantId,
                        UserId = u.Id,
                        Role = role, // "Admin" / "Staff"
                        IsActive = true
                    });
                }
            }

            await EnsureMemberAsync(mA1, aAdmin, "Admin");
            await EnsureMemberAsync(mA1, aStaff, "Staff");
            await EnsureMemberAsync(mA2, aAdmin, "Admin");
            await EnsureMemberAsync(mA2, aStaff, "Staff");

            await EnsureMemberAsync(mB1, bAdmin, "Admin");
            await EnsureMemberAsync(mB1, bStaff, "Staff");

            await ctx.SaveChangesAsync();

            // 6) WEBHOOK / API KEY / PAYMENT LINK — her merchant için
            async Task EnsureWebhookAsync(Merchant m, string url, string secret)
            {
                if (!await ctx.WebhookEndpoints.AnyAsync(w => w.MerchantId == m.MerchantId))
                {
                    ctx.WebhookEndpoints.Add(new WebhookEndpoint
                    {
                        MerchantId = m.MerchantId,
                        Url = url,
                        Secret = secret,
                        IsActive = true
                    });
                }
            }
            async Task EnsureApiKeyAsync(Merchant m, string display, string rawKey)
            {
                var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(rawKey)));
                if (!await ctx.MerchantApiKeys.AnyAsync(k => k.MerchantId == m.MerchantId && k.KeyHash == hash))
                {
                    ctx.MerchantApiKeys.Add(new MerchantApiKey
                    {
                        MerchantId = m.MerchantId,
                        KeyHash = hash,
                        DisplayName = display
                    });
                }
            }
            async Task EnsurePayLinkAsync(Merchant m, string slug, decimal amount, string desc)
            {
                if (!await ctx.PaymentLinks.AnyAsync(p => p.MerchantId == m.MerchantId && p.Slug == slug))
                {
                    ctx.PaymentLinks.Add(new PaymentLink
                    {
                        MerchantId = m.MerchantId,
                        Slug = slug,
                        Amount = amount,
                        Description = desc
                    });
                }
            }

            await EnsureWebhookAsync(mA1, "https://webhook.site/a-a-a", "WHSEC-A1");
            await EnsureWebhookAsync(mA2, "https://webhook.site/a-a-b", "WHSEC-A2");
            await EnsureWebhookAsync(mB1, "https://webhook.site/b-b-1", "WHSEC-B1");

            await EnsureApiKeyAsync(mA1, "A1 Anahtar", "a1_api_key_demo");
            await EnsureApiKeyAsync(mA2, "A2 Anahtar", "a2_api_key_demo");
            await EnsureApiKeyAsync(mB1, "B1 Anahtar", "b1_api_key_demo");

            await EnsurePayLinkAsync(mA1, "a1-kahve", 49.90m, "Kahve Aboneliği (A1)");
            await EnsurePayLinkAsync(mA2, "a2-kirtasiye", 29.90m, "Kırtasiye Ürün Paketi (A2)");
            await EnsurePayLinkAsync(mB1, "b1-saas", 99.90m, "SaaS Aylık Üyelik (B1)");

            await ctx.SaveChangesAsync();

            // 7) FATURALAR (her tenant için 1 örnek)
            async Task EnsureInvoiceAsync(Merchant m, ApplicationUser customer, string title, decimal total, string currency = "TL")
            {
                if (!await ctx.Invoices.AnyAsync(i => i.MerchantId == m.MerchantId && i.UserId == customer.Id && i.Title == title))
                {
                    var inv = new Invoice
                    {
                        MerchantId = m.MerchantId,
                        UserId = customer.Id,
                        Title = title,
                        Total = total,
                        Currency = currency,
                        Status = "Unpaid",
                        CreatedAt = DateTime.Now
                    };
                    ctx.Invoices.Add(inv);
                    await ctx.SaveChangesAsync();

                    ctx.InvoiceItems.Add(new InvoiceItem
                    {
                        InvoiceId = inv.InvoiceId,
                        Name = "Hizmet Bedeli",
                        Quantity = 1,
                        UnitPrice = total
                    });
                    await ctx.SaveChangesAsync();
                }
            }

            await EnsureInvoiceAsync(mA1, aCust, "A-001 Hizmet Bedeli", 500.00m);
            await EnsureInvoiceAsync(mB1, bCust, "B-001 Hizmet Bedeli", 350.00m);

            // 8) ÖRNEK ÖDEME (opsiyonel: Pending)
            async Task EnsurePaymentAsync(Merchant m, ApplicationUser user, decimal amount, string currency = "TL")
            {
                if (!await ctx.Payments.AnyAsync(p => p.MerchantId == m.MerchantId && p.UserId == user.Id && p.Amount == amount && p.Status == "Pending"))
                {
                    var pay = new Payment
                    {
                        MerchantId = m.MerchantId,
                        UserId = user.Id,
                        Amount = amount,
                        Currency = currency,
                        Status = "Pending",
                        PaymentMethod = "Kart",
                        CreatedAt = DateTime.Now,
                        MerchantOid = $"P{Guid.NewGuid():N}".ToUpper()[..20]
                    };
                    ctx.Payments.Add(pay);
                    await ctx.SaveChangesAsync();

                    ctx.TransactionLogs.Add(new TransactionLog
                    {
                        PaymentId = pay.PaymentId,
                        Message = "Seed: Ödeme kaydı oluşturuldu",
                        LogDate = DateTime.Now
                    });
                    await ctx.SaveChangesAsync();
                }
            }

            await EnsurePaymentAsync(mA1, aCust, 149.90m);
            await EnsurePaymentAsync(mB1, bCust, 59.90m);

            // BİTTİ
        }
    }
}
