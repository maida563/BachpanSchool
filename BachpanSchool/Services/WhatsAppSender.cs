using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace BachpanSchool.Services;

/// <summary>
/// Sends WhatsApp text messages through the WhatsApp Business Cloud API (Meta) when it is configured
/// in appsettings.json → "WhatsApp": { "AccessToken": "...", "PhoneNumberId": "..." }.
/// When it is not configured, messages are prepared as click-to-chat links (wa.me) that the admin opens one by one.
/// </summary>
public class WhatsAppSender
{
    private readonly IHttpClientFactory _http;
    private readonly IConfiguration _config;

    public WhatsAppSender(IHttpClientFactory http, IConfiguration config)
    {
        _http = http;
        _config = config;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_config["WhatsApp:AccessToken"]) &&
        !string.IsNullOrWhiteSpace(_config["WhatsApp:PhoneNumberId"]);

    /// <summary>03XX-XXXXXXX / +92 3XX... → 923XXXXXXXXX (international format, digits only). Null if not a valid number.</summary>
    public static string? ToInternational(string? number)
    {
        if (string.IsNullOrWhiteSpace(number)) return null;
        var d = new string(number.Where(char.IsDigit).ToArray());
        if (d.StartsWith("0092")) d = d[2..];
        if (d.StartsWith("03") && d.Length == 11) d = "92" + d[1..];
        else if (d.StartsWith("3") && d.Length == 10) d = "92" + d;
        return d.Length >= 11 && d.Length <= 15 ? d : null;
    }

    public static string ClickToChatLink(string internationalNumber, string message) =>
        $"https://wa.me/{internationalNumber}?text={Uri.EscapeDataString(message)}";

    /// <summary>Returns null on success, otherwise the error text.</summary>
    public async Task<string?> SendTextAsync(string internationalNumber, string message)
    {
        if (!IsConfigured) return "WhatsApp API is not configured.";
        var version = _config["WhatsApp:ApiVersion"] ?? "v20.0";
        var url = $"https://graph.facebook.com/{version}/{_config["WhatsApp:PhoneNumberId"]}/messages";
        var body = JsonSerializer.Serialize(new
        {
            messaging_product = "whatsapp",
            to = internationalNumber,
            type = "text",
            text = new { preview_url = false, body = message }
        });
        try
        {
            var client = _http.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(20);
            using var req = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _config["WhatsApp:AccessToken"]);
            using var res = await client.SendAsync(req);
            if (res.IsSuccessStatusCode) return null;
            var err = await res.Content.ReadAsStringAsync();
            return $"HTTP {(int)res.StatusCode}: {(err.Length > 300 ? err[..300] : err)}";
        }
        catch (Exception ex)
        {
            return ex.Message.Length > 300 ? ex.Message[..300] : ex.Message;
        }
    }
}
