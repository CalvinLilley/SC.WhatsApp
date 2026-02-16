using System.Security.Cryptography;
using System.Text;

namespace Solutus.WhatsApp.Api.Providers.Meta.Services;

public sealed class MetaSignatureVerificationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IConfiguration _config;
    private readonly ILogger<MetaSignatureVerificationMiddleware> _logger;

    public MetaSignatureVerificationMiddleware(
        RequestDelegate next,
        IConfiguration config,
        ILogger<MetaSignatureVerificationMiddleware> logger)
    {
        _next = next;
        _config = config;
        _logger = logger;
    }

    public async Task Invoke(HttpContext context)
    {
        // Only verify Meta WhatsApp POST webhooks
        if (!HttpMethods.IsPost(context.Request.Method) ||
            !context.Request.Path.StartsWithSegments("/webhooks/meta/whatsapp", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        var requireSig = _config.GetValue("WhatsApp:Meta:RequireSignature", true);
        var appSecret = _config["WhatsApp:Meta:AppSecret"];

        if (!requireSig)
        {
            await _next(context);
            return;
        }

        if (string.IsNullOrWhiteSpace(appSecret))
        {
            _logger.LogError("Meta signature verification is enabled but WhatsApp:Meta:AppSecret is not configured.");
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsync("Server misconfiguration.");
            return;
        }

        if (!context.Request.Headers.TryGetValue("X-Hub-Signature-256", out var sigHeader) ||
            string.IsNullOrWhiteSpace(sigHeader))
        {
            _logger.LogWarning("Missing X-Hub-Signature-256 header.");
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Missing signature.");
            return;
        }

        // Header format: "sha256=abcdef..."
        var provided = sigHeader.ToString();
        if (!provided.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Invalid signature header format: {Header}", provided);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Invalid signature format.");
            return;
        }

        var providedHex = provided.Substring("sha256=".Length);

        // Need to read the raw request body. Enable buffering so controller can read it again.
        context.Request.EnableBuffering();

        string body;
        using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true))
        {
            body = await reader.ReadToEndAsync();
            context.Request.Body.Position = 0;
        }

        var expectedHex = ComputeHmacSha256Hex(appSecret, body);

        if (!FixedTimeEqualsHex(expectedHex, providedHex))
        {
            _logger.LogWarning("Signature mismatch. Expected sha256={Expected} Provided sha256={Provided}", expectedHex, providedHex);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Invalid signature.");
            return;
        }

        await _next(context);
    }

    private static string ComputeHmacSha256Hex(string secret, string payload)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var payloadBytes = Encoding.UTF8.GetBytes(payload);

        using var hmac = new HMACSHA256(keyBytes);
        var hash = hmac.ComputeHash(payloadBytes);

        // lowercase hex
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static bool FixedTimeEqualsHex(string aHex, string bHex)
    {
        // normalize
        if (aHex is null || bHex is null) return false;
        aHex = aHex.Trim();
        bHex = bHex.Trim();

        // Convert to bytes for fixed time compare
        if (aHex.Length != bHex.Length) return false;

        // Hex -> bytes
        Span<byte> a = stackalloc byte[aHex.Length / 2];
        Span<byte> b = stackalloc byte[bHex.Length / 2];

        if (!TryHexToBytes(aHex, a) || !TryHexToBytes(bHex, b))
            return false;

        return CryptographicOperations.FixedTimeEquals(a, b);
    }

    private static bool TryHexToBytes(string hex, Span<byte> bytes)
    {
        if (hex.Length % 2 != 0) return false;
        if (bytes.Length != hex.Length / 2) return false;

        for (int i = 0; i < bytes.Length; i++)
        {
            var hi = ParseHexNibble(hex[i * 2]);
            var lo = ParseHexNibble(hex[i * 2 + 1]);
            if (hi < 0 || lo < 0) return false;

            bytes[i] = (byte)((hi << 4) | lo);
        }

        return true;
    }

    private static int ParseHexNibble(char c)
    {
        if (c >= '0' && c <= '9') return c - '0';
        if (c >= 'a' && c <= 'f') return (c - 'a') + 10;
        if (c >= 'A' && c <= 'F') return (c - 'A') + 10;
        return -1;
    }
}
