using EntityLayer.Entity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DataAccessLayer.Concrete.Context;

public class PaymentContext : IdentityDbContext<ApplicationUser, ApplicationRole, int>
{
    public DbSet<Merchant> Merchants { get; set; }
    public DbSet<Payment> Payments { get; set; }
    public DbSet<PaymentDetail> PaymentDetails { get; set; }
    public DbSet<TransactionLog> TransactionLogs { get; set; }
    public DbSet<MerchantApiKey> MerchantApiKeys { get; set; }
    public DbSet<WebhookEndpoint> WebhookEndpoints { get; set; }
    public DbSet<PaymentLink> PaymentLinks { get; set; }
    public DbSet<Refund> Refunds { get; set; }
    public DbSet<Invoice> Invoices { get; set; }
    public DbSet<InvoiceItem> InvoiceItems { get; set; }
    public DbSet<MerchantMember> MerchantMembers { get; set; }
    public DbSet<LedgerEntry> LedgerEntries { get; set; }
    public DbSet<Payout> Payouts { get; set; }
    public DbSet<Subscription> Subscriptions { get; set; }
    public PaymentContext(DbContextOptions<PaymentContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
    }
}