using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Solutus.WhatsApp.Api.Providers.Meta.Services;

public interface IWhatsAppSender
{
    Task SendTextAsync(string toPhoneE164, string message, CancellationToken ct = default);
}

public sealed class MetaWhatsAppSender : IWhatsAppSender
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;

    public MetaWhatsAppSender(HttpClient http, IConfiguration config)
    {
        _http = http;
        _config = config;
    }

    public async Task SendTextAsync(string toPhoneE164, string message, CancellationToken ct = default)
    {
        var token = _config["WhatsApp:Meta:AccessToken"];
        var phoneNumberId = _config["WhatsApp:Meta:PhoneNumberId"];

        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(phoneNumberId))
            throw new InvalidOperationException("Meta AccessToken/PhoneNumberId not configured.");

        var url = $"https://graph.facebook.com/v22.0/{phoneNumberId}/messages";

        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new
        {
            messaging_product = "whatsapp",
            to = toPhoneE164,
            type = "text",
            text = new { body = message }
        };

        var json = JsonSerializer.Serialize(payload);
        req.Content = new StringContent(json, Encoding.UTF8, "application/json");

        using var resp = await _http.SendAsync(req, ct);
        var respBody = await resp.Content.ReadAsStringAsync(ct);

        if (!resp.IsSuccessStatusCode)
            throw new Exception($"Meta send failed: {(int)resp.StatusCode} {resp.ReasonPhrase}. Body: {respBody}");
    }
}
