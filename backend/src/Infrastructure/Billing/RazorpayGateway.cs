using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Results;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;

namespace LifeFitAI.Infrastructure.Billing;

public sealed class DataProtectionRazorpaySecretProtector : IRazorpaySecretProtector
{
    private readonly IDataProtector _protector;

    public DataProtectionRazorpaySecretProtector(IDataProtectionProvider provider) =>
        _protector = provider.CreateProtector("LifeFitAI.Razorpay.Secrets");

    public string Protect(string plaintext) => _protector.Protect(plaintext);

    public string? Unprotect(string protectedValue)
    {
        try
        {
            return _protector.Unprotect(protectedValue);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }
}

public sealed class RazorpayLinks : IRazorpayLinks
{
    private readonly string _base;

    public RazorpayLinks(IConfiguration configuration) =>
        _base = (configuration["Razorpay:PublicApiBaseUrl"] ?? "https://api.growventur.com").TrimEnd('/');

    public string WebhookUrl(string environment) =>
        $"{_base}/api/v1/webhooks/razorpay/{(environment == RazorpayEnvironmentSetting.Live ? "live" : "test")}";
}

public sealed class RazorpayGateway : IRazorpayGateway
{
    private readonly IHttpClientFactory _clients;

    public RazorpayGateway(IHttpClientFactory clients) => _clients = clients;

    public async Task<Result<string>> TestAsync(string keyId, string keySecret, CancellationToken cancellationToken)
    {
        var response = await SendAsync(keyId, keySecret, HttpMethod.Get, "/v1/plans?count=1", null, cancellationToken).ConfigureAwait(false);
        return response.IsSuccess ? Result.Success("ok") : Result.Failure<string>(response.Error);
    }

    public async Task<Result<string>> CreatePlanAsync(string keyId, string keySecret, string period, int interval, int amountMinor, string currency, string name, string syncKey, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.Serialize(new
        {
            period,
            interval,
            item = new { name, amount = amountMinor, currency, description = name },
            notes = new { sync_key = syncKey },
        });
        var response = await SendAsync(keyId, keySecret, HttpMethod.Post, "/v1/plans", body, cancellationToken).ConfigureAwait(false);
        return response.IsSuccess ? Id(response.Value) : Result.Failure<string>(response.Error);
    }

    public async Task<Result<string?>> FindPlanIdAsync(string keyId, string keySecret, string syncKey, CancellationToken cancellationToken)
    {
        var response = await SendAsync(keyId, keySecret, HttpMethod.Get, "/v1/plans?count=100", null, cancellationToken).ConfigureAwait(false);
        if (response.IsFailure)
        {
            return Result.Failure<string?>(response.Error);
        }

        using var document = JsonDocument.Parse(response.Value);
        if (!document.RootElement.TryGetProperty("items", out var items))
        {
            return Result.Success<string?>(null);
        }

        foreach (var item in items.EnumerateArray())
        {
            if (item.TryGetProperty("notes", out var notes) && notes.TryGetProperty("sync_key", out var key) && key.GetString() == syncKey && item.TryGetProperty("id", out var id))
            {
                return Result.Success<string?>(id.GetString());
            }
        }

        return Result.Success<string?>(null);
    }

    public Task<Result<RazorpayRemoteSubscription>> CreateSubscriptionAsync(string keyId, string keySecret, string planId, int totalCount, string signupId, string reference, CancellationToken cancellationToken) =>
        SubscriptionAsync(keyId, keySecret, HttpMethod.Post, "/v1/subscriptions", JsonSerializer.Serialize(new
        {
            plan_id = planId,
            total_count = totalCount,
            quantity = 1,
            customer_notify = 1,
            notes = new { signup_id = signupId, signup_reference = reference },
        }), cancellationToken);

    public Task<Result<RazorpayRemoteSubscription>> GetSubscriptionAsync(string keyId, string keySecret, string subscriptionId, CancellationToken cancellationToken) =>
        SubscriptionAsync(keyId, keySecret, HttpMethod.Get, $"/v1/subscriptions/{subscriptionId}", null, cancellationToken);

    public async Task<Result<RazorpayRemoteOrder>> CreateOrderAsync(string keyId, string keySecret, int amountMinor, string currency, string receipt, string signupId, string reference, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.Serialize(new
        {
            amount = amountMinor,
            currency,
            receipt = receipt.Length <= 40 ? receipt : receipt[..40],
            notes = new { signup_id = signupId, signup_reference = reference },
        });
        var response = await SendAsync(keyId, keySecret, HttpMethod.Post, "/v1/orders", body, cancellationToken).ConfigureAwait(false);
        return response.IsSuccess ? Order(response.Value) : Result.Failure<RazorpayRemoteOrder>(response.Error);
    }

    public async Task<Result<RazorpayRemoteOrder>> GetOrderAsync(string keyId, string keySecret, string orderId, CancellationToken cancellationToken)
    {
        var response = await SendAsync(keyId, keySecret, HttpMethod.Get, $"/v1/orders/{Uri.EscapeDataString(orderId)}", null, cancellationToken).ConfigureAwait(false);
        return response.IsSuccess ? Order(response.Value) : Result.Failure<RazorpayRemoteOrder>(response.Error);
    }

    public async Task<Result<RazorpayRemotePayment?>> FindCapturedPaymentAsync(string keyId, string keySecret, string orderId, CancellationToken cancellationToken)
    {
        var response = await SendAsync(keyId, keySecret, HttpMethod.Get, $"/v1/orders/{Uri.EscapeDataString(orderId)}/payments", null, cancellationToken).ConfigureAwait(false);
        if (response.IsFailure)
        {
            return Result.Failure<RazorpayRemotePayment?>(response.Error);
        }

        using var document = JsonDocument.Parse(response.Value);
        if (document.RootElement.TryGetProperty("items", out var items))
        {
            foreach (var item in items.EnumerateArray())
            {
                if (Text(item, "status") == "captured" && Text(item, "id") is string id)
                {
                    return Result.Success<RazorpayRemotePayment?>(new RazorpayRemotePayment(id, "captured", item.TryGetProperty("amount", out var amount) && amount.TryGetInt32(out var minor) ? minor : 0, Text(item, "currency") ?? string.Empty));
                }
            }
        }

        return Result.Success<RazorpayRemotePayment?>(null);
    }

    private static Result<RazorpayRemoteOrder> Order(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var id = Text(root, "id");
        if (string.IsNullOrWhiteSpace(id))
        {
            return Result.Failure<RazorpayRemoteOrder>(new Error("razorpay.invalid", "Razorpay returned an unexpected response."));
        }

        return Result.Success(new RazorpayRemoteOrder(id, Text(root, "status") ?? "created", root.TryGetProperty("amount", out var amount) && amount.TryGetInt32(out var minor) ? minor : 0, Text(root, "currency") ?? string.Empty));
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private async Task<Result<RazorpayRemoteSubscription>> SubscriptionAsync(string keyId, string keySecret, HttpMethod method, string path, string? body, CancellationToken cancellationToken)
    {
        var response = await SendAsync(keyId, keySecret, method, path, body, cancellationToken).ConfigureAwait(false);
        if (response.IsFailure)
        {
            return Result.Failure<RazorpayRemoteSubscription>(response.Error);
        }

        using var document = JsonDocument.Parse(response.Value);
        var root = document.RootElement;
        var id = root.TryGetProperty("id", out var idValue) ? idValue.GetString() : null;
        var plan = root.TryGetProperty("plan_id", out var planValue) ? planValue.GetString() : null;
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(plan))
        {
            return Result.Failure<RazorpayRemoteSubscription>(new Error("razorpay.invalid", "Razorpay returned an unexpected response."));
        }

        return Result.Success(new RazorpayRemoteSubscription(id, root.TryGetProperty("status", out var status) ? status.GetString() ?? "created" : "created", plan, Unix(root, "charge_at"), Unix(root, "current_start"), Unix(root, "current_end"), root.TryGetProperty("paid_count", out var paid) && paid.TryGetInt32(out var paidCount) ? paidCount : 0));
    }

    private async Task<Result<string>> SendAsync(string keyId, string keySecret, HttpMethod method, string path, string? body, CancellationToken cancellationToken)
    {
        var client = _clients.CreateClient("razorpay");
        using var message = new HttpRequestMessage(method, path);
        message.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{keyId}:{keySecret}")));
        if (body is not null)
        {
            message.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        try
        {
            using var response = await client.SendAsync(message, cancellationToken).ConfigureAwait(false);
            var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return Result.Success(text);
            }

            var code = (int)response.StatusCode;
            var error = code is 401 or 403 ? new Error("razorpay.auth_failed", "Authentication failed.")
                : code is 400 or 422 ? new Error("razorpay.invalid", "Invalid configuration.")
                : new Error("razorpay.unavailable", "Razorpay API unavailable.");
            return Result.Failure<string>(error);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<string>(new Error("razorpay.unavailable", "Razorpay API unavailable."));
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<string>(new Error("razorpay.unavailable", "Razorpay API unavailable."));
        }
    }

    private static Result<string> Id(string json)
    {
        using var document = JsonDocument.Parse(json);
        var id = document.RootElement.TryGetProperty("id", out var value) ? value.GetString() : null;
        return string.IsNullOrWhiteSpace(id) ? Result.Failure<string>(new Error("razorpay.invalid", "Razorpay returned an unexpected response.")) : Result.Success(id);
    }

    private static DateTime? Unix(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var seconds) || seconds <= 0)
        {
            return null;
        }

        return DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;
    }
}
