using BusinessLayer.Models;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using static BusinessLayer.Models.PaymentDtos;
using static BusinessLayer.Providers.Options;

namespace BusinessLayer.Providers;

public class PayTRAdapter : IPaymentProvider
{
    private readonly PayTROptions _opt;
    private readonly HttpClient _http;
    public PayTRAdapter(PayTROptions opt, HttpClient http)
    {
        _opt = opt;
        _http = http;
    }
    public PaymentProviderType Type => PaymentProviderType.PayTR;

    // STEP-1: get iframe token
    public async Task<PaymentResult> CreatePaymentAsync(PaymentRequest req, CancellationToken ct = default)
    {
        // merchant_oid: alfasayısal, max 64
        var merchantOid = BuildMerchantOid(req.PaymentId);

        // payment_amount: kurus (34.56 => 3456)
        var amountKurus = ((int)Math.Round(req.Amount * 100m)).ToString();

        // user_basket: base64(JSON array of arrays)
        var userBasketB64 = BuildUserBasket(req.Basket);

        // sabitler
        var noInstallment = "0";        // 1 => taksit gizle
        var maxInstallment = "0";       // 0 => sağlayıcının max’ı
        var currency = "TL";            // PayTR 'TL' kullanır
        var testMode = _opt.TestMode ? "1" : "0";

        // hash_str + token
        var hashStr =
            _opt.MerchantId + req.CustomerIp + merchantOid + req.CustomerEmail +
            amountKurus + userBasketB64 + noInstallment + maxInstallment + currency + testMode;

        var paytrToken = ToBase64HmacSha256(hashStr + _opt.MerchantSalt, _opt.MerchantKey);

        // POST form
        var form = new Dictionary<string, string>
        {
            ["merchant_id"] = _opt.MerchantId,
            ["user_ip"] = req.CustomerIp,
            ["merchant_oid"] = merchantOid,
            ["email"] = req.CustomerEmail,
            ["payment_amount"] = amountKurus,
            ["paytr_token"] = paytrToken,
            ["user_basket"] = userBasketB64,
            ["no_installment"] = noInstallment,
            ["max_installment"] = maxInstallment,
            ["currency"] = currency,
            ["test_mode"] = testMode,
            ["debug_on"] = "1",
            ["timeout_limit"] = "30",
            ["merchant_ok_url"] = req.ReturnUrl ?? "",
            ["merchant_fail_url"] = req.ReturnUrl ?? "",
            // user_name/user_address/user_phone istersen ekle
        };

        using var res = await _http.PostAsync($"{_opt.BaseUrl}/odeme/api/get-token",
                                              new FormUrlEncodedContent(form), ct);
        var json = await res.Content.ReadAsStringAsync(ct);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var status = root.TryGetProperty("status", out var s) ? s.GetString() : null;

        if (!string.Equals(status, "success", StringComparison.OrdinalIgnoreCase))
        {
            var reason = root.TryGetProperty("reason", out var r) ? r.GetString() : "unknown";
            return new PaymentResult
            {
                Success = false,
                Status = "Failed",
                ErrorMessage = reason,
                RawResponse = json
            };
        }

        var token = root.GetProperty("token").GetString();

        // iFrame URL
        var iframeUrl = $"{_opt.BaseUrl}/odeme/guvenli/{token}";

        return new PaymentResult
        {
            Success = true,
            Status = "Pending",
            ProviderTransactionId = null,
            HtmlFormOrRedirectUrl = iframeUrl, // UI bu URL’yi iFrame src olarak kullanır
            RawResponse = json
        };
    }

    // (preauth->capture akışı yoksa no-op)
    public Task<PaymentResult> CaptureAsync(string providerTransactionId, decimal amount, CancellationToken ct = default)
        => Task.FromResult(new PaymentResult { Success = true, Status = "Success", ProviderTransactionId = providerTransactionId });

    public Task<PaymentResult> CancelAsync(string providerTransactionId, CancellationToken ct = default)
        => Task.FromResult(new PaymentResult { Success = true, Status = "Canceled", ProviderTransactionId = providerTransactionId });

    public Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken ct = default)
        => Task.FromResult(new RefundResult { Success = true });

    // STEP-2: callback verify
    public Task<VerifyCallbackResult> VerifyCallbackAsync(IDictionary<string, string> form, string? rawBody, CancellationToken ct = default)
    {
        // PayTR POST alanları: merchant_oid, status, total_amount, hash, ...
        form.TryGetValue("merchant_oid", out var merchantOid);
        form.TryGetValue("status", out var status);
        form.TryGetValue("total_amount", out var totalAmount);
        form.TryGetValue("hash", out var receivedHash);

        var toSign = merchantOid + _opt.MerchantSalt + status + totalAmount;
        var expected = ToBase64HmacSha256(toSign, _opt.MerchantKey);

        var ok = string.Equals(expected, receivedHash, StringComparison.Ordinal);
        return Task.FromResult(new VerifyCallbackResult
        {
            Verified = ok,
            Status = ok ? (status?.Equals("success", StringComparison.OrdinalIgnoreCase) == true ? "Success" : "Failed") : "Failed",
            ProviderTransactionId = merchantOid,
            ErrorMessage = ok ? null : "bad hash"
        });
    }

    // helpers
    private static string ToBase64HmacSha256(string data, string key)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Convert.ToBase64String(hash);
    }

    private static string BuildUserBasket(List<BasketItem> items)
    {
        // [["Name","12.34",1], ...]
        var arr = items.Select(i => new object[] { i.Name, i.Price.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), i.Quantity }).ToList();
        var json = JsonSerializer.Serialize(arr);
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
    }

    private static string BuildMerchantOid(int paymentId)
    {
        // Alfasayısal & 64 char sınırına uygun
        var seed = $"{paymentId}{DateTime.UtcNow:yyyyMMddHHmmssfff}";
        // remove non-alnum (zaten alnum)
        return seed.Length > 64 ? seed.Substring(0, 64) : seed;
    }
}