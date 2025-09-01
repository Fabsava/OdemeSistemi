using BusinessLayer.Services;
using EntityLayer.Entity;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using DataAccessLayer.Abstract;

namespace BusinessLayer.Manager;

public class WebhookNotifier : IWebhookNotifier
{
    private readonly IWebhookEndpointDal _whDal;
    private readonly HttpClient _http;

    public WebhookNotifier(IWebhookEndpointDal whDal, IHttpClientFactory factory)
    {
        _whDal = whDal;
        _http = factory.CreateClient("webhook");
    }

    public async Task NotifyPaymentAsync(Payment p, CancellationToken ct = default)
    {
        var endpoints = _whDal.GetList(w => w.MerchantId == p.MerchantId && w.IsActive);
        if (endpoints.Count == 0) return;

        var payload = new
        {
            type = "payment.updated",
            data = new { id = p.PaymentId, status = p.Status, amount = p.Amount, currency = p.Currency, completedAt = p.CompletedAt }
        };
        var json = JsonSerializer.Serialize(payload);

        foreach (var wh in endpoints)
        {
            var sig = Sign(json, wh.Secret);
            var req = new HttpRequestMessage(HttpMethod.Post, wh.Url)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            req.Headers.Add("X-Webhook-Signature", sig);
            req.Headers.Add("X-Event-Type", "payment.updated");

            try { await _http.SendAsync(req, ct); } catch { /* swallow in fake */ }
        }
    }

    private static string Sign(string body, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(body));
        return Convert.ToHexString(hash); // hex signature
    }
}