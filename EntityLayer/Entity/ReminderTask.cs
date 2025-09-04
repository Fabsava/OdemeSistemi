using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class ReminderTask
{
    [Key]
    public int ReminderTaskId { get; set; }

    public int InvoiceId { get; set; }
    public int MerchantId { get; set; }
    public int UserId { get; set; }

    // Email / Sms / WhatsApp
    public string Channel { get; set; } = "Email";

    // VadeMinus3, VadeDay, Plus3, Plus10
    public string Stage { get; set; } = "VadeMinus3";

    // Planlanan gönderim zamanı (yerel saat)
    public DateTime PlannedAt { get; set; }

    // Durum: Planned, Sent, Canceled, Failed
    public string Status { get; set; } = "Planned";

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? SentAt { get; set; }
    public string? Error { get; set; }
}