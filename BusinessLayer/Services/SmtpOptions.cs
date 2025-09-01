namespace BusinessLayer.Services;

public class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Pass { get; set; } = "";
    public string FromEmail { get; set; } = "noreply@example.com";
    public string FromName { get; set; } = "Ödeme Sistemi";
    public bool UseSsl { get; set; } = false; // STARTTLS için false
}