using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Google.Apis.Auth.OAuth2;
using LifeFitAI.Application.Billing;
using LifeFitAI.Domain.Billing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LifeFitAI.Infrastructure.Billing;

public sealed class GooglePlayBillingClient : IGooglePlayBillingClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly GooglePlayOptions _options;
    private readonly ILogger<GooglePlayBillingClient> _logger;

    public GooglePlayBillingClient(IHttpClientFactory httpClientFactory, IOptions<GooglePlayOptions> options, ILogger<GooglePlayBillingClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<GooglePlayProductPurchaseResult> GetProductPurchaseAsync(string productId, string purchaseToken, CancellationToken cancellationToken)
    {
        var path = $"applications/{Uri.EscapeDataString(_options.PackageName)}/purchases/productsv2/tokens/{Uri.EscapeDataString(purchaseToken)}";
        using var document = await GetJsonAsync(path, cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        var line = MatchLineItem(root, productId, expectedBasePlanId: null);
        var resolvedProductId = line.ValueKind == JsonValueKind.Undefined
            ? productId
            : ReadString(line, "productId") ?? productId;
        var purchaseState = ReadPurchaseState(root) ?? "UNKNOWN";
        var acknowledgement = ReadString(root, "acknowledgementState") ?? "ACKNOWLEDGEMENT_STATE_UNSPECIFIED";
        var consumption = ReadString(root, "consumptionState");
        var orderId = ReadString(root, "orderId") ?? ReadString(line, "latestOrderId");
        var purchasedAt = ReadTime(root, "purchaseCompletionTime") ?? ReadTime(root, "purchaseTime");
        var test = root.TryGetProperty("testPurchaseContext", out _) || root.TryGetProperty("purchaseType", out var type) && type.GetString()?.Contains("TEST", StringComparison.OrdinalIgnoreCase) == true;
        var obfuscatedAccountId = ReadObfuscatedAccountId(root);
        return new GooglePlayProductPurchaseResult(NormalizePurchaseState(purchaseState), resolvedProductId, orderId, acknowledgement, consumption, purchasedAt, test, obfuscatedAccountId);
    }

    public async Task<GooglePlaySubscriptionPurchaseResult> GetSubscriptionPurchaseAsync(string expectedProductId, string? expectedBasePlanId, string purchaseToken, CancellationToken cancellationToken)
    {
        var path = $"applications/{Uri.EscapeDataString(_options.PackageName)}/purchases/subscriptionsv2/tokens/{Uri.EscapeDataString(purchaseToken)}";
        using var document = await GetJsonAsync(path, cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        var line = MatchLineItem(root, expectedProductId, expectedBasePlanId);
        var matched = line.ValueKind != JsonValueKind.Undefined;
        var productId = matched ? ReadString(line, "productId") ?? string.Empty : string.Empty;
        var basePlanId = matched ? ReadNestedString(line, "offerDetails", "basePlanId") : null;
        var expiry = matched ? ReadTime(line, "expiryTime") : null;
        var start = ReadTime(root, "startTime");
        var orderId = ReadString(root, "latestOrderId") ?? (matched ? ReadString(line, "latestSuccessfulOrderId") : null);
        var state = ReadString(root, "subscriptionState") ?? "SUBSCRIPTION_STATE_UNSPECIFIED";
        var acknowledgement = ReadString(root, "acknowledgementState") ?? "ACKNOWLEDGEMENT_STATE_UNSPECIFIED";
        bool? autoRenew = null;
        if (matched && line.TryGetProperty("autoRenewingPlan", out var plan) && plan.TryGetProperty("autoRenewEnabled", out var enabled))
        {
            autoRenew = enabled.ValueKind == JsonValueKind.True;
        }

        var test = root.TryGetProperty("testPurchase", out _) || root.TryGetProperty("testPurchaseContext", out _);
        var obfuscatedAccountId = ReadObfuscatedAccountId(root);
        return new GooglePlaySubscriptionPurchaseResult(state, productId, basePlanId, orderId, acknowledgement, start, expiry, autoRenew, test, matched, obfuscatedAccountId);
    }

    public async Task<GooglePlayPurchaseProbeResult?> ProbePurchaseTokenAsync(string? productHint, string purchaseToken, CancellationToken cancellationToken)
    {
        try
        {
            var oneTime = await GetProductPurchaseAsync(productHint ?? string.Empty, purchaseToken, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(oneTime.ProductId) && !string.Equals(oneTime.PurchaseState, "UNKNOWN", StringComparison.OrdinalIgnoreCase))
            {
                var pending = string.Equals(oneTime.PurchaseState, "PENDING", StringComparison.OrdinalIgnoreCase);
                var purchased = string.Equals(oneTime.PurchaseState, "PURCHASED", StringComparison.OrdinalIgnoreCase);
                return new GooglePlayPurchaseProbeResult(
                    GooglePlayPurchaseType.OneTime,
                    oneTime.ProductId,
                    null,
                    oneTime.PurchaseState,
                    oneTime.AcknowledgementState,
                    oneTime.OrderId,
                    oneTime.PurchasedAtUtc,
                    null,
                    oneTime.ObfuscatedExternalAccountId,
                    oneTime.IsTestPurchase,
                    pending,
                    purchased);
            }
        }
        catch (GooglePlayBillingException exception) when (!exception.Unavailable)
        {
            // Token may belong to a subscription — fall through.
        }

        try
        {
            var subscription = await GetSubscriptionPurchaseAsync(productHint ?? string.Empty, null, purchaseToken, cancellationToken).ConfigureAwait(false);
            if (!subscription.MatchedLineItem || string.IsNullOrWhiteSpace(subscription.ProductId))
            {
                return null;
            }

            // Use the same entitlement rules as verify — do not treat CANCELED as immediate denial,
            // and do not treat IN_GRACE as pending payment.
            var decision = GooglePlaySubscriptionAccess.Evaluate(
                subscription.SubscriptionState,
                subscription.ExpiryTimeUtc,
                DateTime.UtcNow);
            return new GooglePlayPurchaseProbeResult(
                GooglePlayPurchaseType.Subscription,
                subscription.ProductId,
                subscription.BasePlanId,
                subscription.SubscriptionState,
                subscription.AcknowledgementState,
                subscription.OrderId,
                subscription.StartTimeUtc,
                subscription.ExpiryTimeUtc,
                subscription.ObfuscatedExternalAccountId,
                subscription.IsTestPurchase,
                decision == GooglePlaySubscriptionAccessDecision.DenyPending,
                decision == GooglePlaySubscriptionAccessDecision.Grant);
        }
        catch (GooglePlayBillingException)
        {
            return null;
        }
    }

    public Task AcknowledgeProductAsync(string productId, string purchaseToken, CancellationToken cancellationToken)
    {
        var path = $"applications/{Uri.EscapeDataString(_options.PackageName)}/purchases/products/{Uri.EscapeDataString(productId)}/tokens/{Uri.EscapeDataString(purchaseToken)}:acknowledge";
        return PostEmptyAsync(path, cancellationToken);
    }

    public Task ConsumeProductAsync(string productId, string purchaseToken, CancellationToken cancellationToken)
    {
        var path = $"applications/{Uri.EscapeDataString(_options.PackageName)}/purchases/products/{Uri.EscapeDataString(productId)}/tokens/{Uri.EscapeDataString(purchaseToken)}:consume";
        return PostEmptyAsync(path, cancellationToken);
    }

    public Task AcknowledgeSubscriptionAsync(string productId, string purchaseToken, CancellationToken cancellationToken)
    {
        var path = $"applications/{Uri.EscapeDataString(_options.PackageName)}/purchases/subscriptions/{Uri.EscapeDataString(productId)}/tokens/{Uri.EscapeDataString(purchaseToken)}:acknowledge";
        return PostEmptyAsync(path, cancellationToken);
    }

    private async Task<JsonDocument> GetJsonAsync(string relativePath, CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient("google-play");
        using var request = new HttpRequestMessage(HttpMethod.Get, relativePath);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await AccessTokenAsync(cancellationToken).ConfigureAwait(false));
        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Google Play GET {Path} failed with {Status}", relativePath.Contains("tokens/", StringComparison.Ordinal) ? MaskTokenPath(relativePath) : relativePath, (int)response.StatusCode);
            throw new GooglePlayBillingException(
                response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                    ? "Google Play authentication failed."
                    : "Google Play verification request failed.",
                unavailable: response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout);
        }

        return JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
    }

    private async Task PostEmptyAsync(string relativePath, CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient("google-play");
        using var request = new HttpRequestMessage(HttpMethod.Post, relativePath)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await AccessTokenAsync(cancellationToken).ConfigureAwait(false));
        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NoContent)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        // Google may return 400 when the purchase was already acknowledged/consumed.
        if (response.StatusCode == HttpStatusCode.BadRequest
            && body.Contains("already", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation("Google Play POST {Path} reported already finalized", MaskTokenPath(relativePath));
            return;
        }

        _logger.LogWarning("Google Play POST {Path} failed with {Status}", MaskTokenPath(relativePath), (int)response.StatusCode);
        throw new GooglePlayBillingException("Google Play acknowledgement failed.", unavailable: response.StatusCode >= HttpStatusCode.InternalServerError);
    }

    private async Task<string> AccessTokenAsync(CancellationToken cancellationToken)
    {
        GoogleCredential credential;
        if (!string.IsNullOrWhiteSpace(_options.ServiceAccountJson))
        {
            credential = GoogleCredential.FromJson(_options.ServiceAccountJson);
        }
        else if (!string.IsNullOrWhiteSpace(_options.ServiceAccountCredentialPath) && File.Exists(_options.ServiceAccountCredentialPath))
        {
            await using var stream = File.OpenRead(_options.ServiceAccountCredentialPath);
            credential = GoogleCredential.FromStream(stream);
        }
        else
        {
            throw new GooglePlayBillingException("Google Play service account credentials are not configured.", unavailable: true);
        }

        credential = credential.CreateScoped("https://www.googleapis.com/auth/androidpublisher");
        var token = await credential.UnderlyingCredential.GetAccessTokenForRequestAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new GooglePlayBillingException("Google Play access token could not be issued.", unavailable: true);
        }

        return token;
    }

    private static JsonElement MatchLineItem(JsonElement root, string expectedProductId, string? expectedBasePlanId)
    {
        foreach (var arrayName in new[] { "lineItems", "productLineItem" })
        {
            if (!root.TryGetProperty(arrayName, out var items) || items.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            JsonElement? productOnlyMatch = null;
            JsonElement? firstItem = null;
            foreach (var item in items.EnumerateArray())
            {
                firstItem ??= item;
                if (string.IsNullOrWhiteSpace(expectedProductId))
                {
                    continue;
                }

                if (!string.Equals(ReadString(item, "productId"), expectedProductId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(expectedBasePlanId))
                {
                    return item;
                }

                var basePlanId = ReadNestedString(item, "offerDetails", "basePlanId");
                if (string.Equals(basePlanId, expectedBasePlanId, StringComparison.Ordinal))
                {
                    return item;
                }

                productOnlyMatch ??= item;
            }

            if (productOnlyMatch is JsonElement matched)
            {
                return matched;
            }

            // Restore/probe path: no trusted client product id — use Google's first line item.
            if (string.IsNullOrWhiteSpace(expectedProductId) && firstItem is JsonElement first)
            {
                return first;
            }
        }

        return default;
    }

    private static string? ReadObfuscatedAccountId(JsonElement root)
    {
        var direct = ReadString(root, "obfuscatedExternalAccountId");
        if (!string.IsNullOrWhiteSpace(direct))
        {
            return direct;
        }

        if (root.TryGetProperty("externalAccountIdentifiers", out var identifiers))
        {
            return ReadString(identifiers, "obfuscatedExternalAccountId");
        }

        return null;
    }

    private static string? ReadPurchaseState(JsonElement root)
    {
        if (root.TryGetProperty("purchaseStateContext", out var context) && context.TryGetProperty("purchaseState", out var nested))
        {
            return nested.GetString();
        }

        return ReadString(root, "purchaseState");
    }

    private static string NormalizePurchaseState(string state) =>
        state.ToUpperInvariant() switch
        {
            "PURCHASE_STATE_PURCHASED" => "PURCHASED",
            "PURCHASE_STATE_PENDING" => "PENDING",
            "PURCHASE_STATE_CANCELED" or "PURCHASE_STATE_CANCELLED" => "CANCELLED",
            _ => state.ToUpperInvariant(),
        };

    private static string? ReadString(JsonElement element, string name) =>
        element.ValueKind != JsonValueKind.Undefined && element.TryGetProperty(name, out var value) ? value.GetString() : null;

    private static string? ReadNestedString(JsonElement element, string parent, string child) =>
        element.ValueKind != JsonValueKind.Undefined
        && element.TryGetProperty(parent, out var nested)
        && nested.TryGetProperty(child, out var value)
            ? value.GetString()
            : null;

    private static DateTime? ReadTime(JsonElement element, string name)
    {
        var raw = ReadString(element, name);
        return DateTime.TryParse(raw, null, System.Globalization.DateTimeStyles.RoundtripKind, out var parsed)
            ? parsed.ToUniversalTime()
            : null;
    }

    private static string MaskTokenPath(string path)
    {
        const string marker = "/tokens/";
        var index = path.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
        {
            return path;
        }

        return path[..(index + marker.Length)] + "***";
    }
}
