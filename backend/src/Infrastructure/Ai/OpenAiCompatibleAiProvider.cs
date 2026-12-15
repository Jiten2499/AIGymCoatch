using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LifeFitAI.Application.Ai;
using LifeFitAI.Application.Fitness;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LifeFitAI.Infrastructure.Ai;

public sealed class AiOptions
{
    public const string SectionName = "Ai";

    public string Provider { get; set; } = "Groq";

    public string Model { get; set; } = "openai/gpt-oss-120b";

    /// <summary>Vision-capable model used for multimodal requests such as food scan.</summary>
    public string VisionModel { get; set; } = "qwen/qwen3.8-27b";

    public string BaseUrl { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 20;

    public int MaxTokens { get; set; } = 800;

    public int MaxPromptCharacters { get; set; } = 4000;

    public int DailyRequestLimit { get; set; } = 20;

    public int MonthlyRequestLimit { get; set; } = 200;

    public int TenantDailyRequestLimit { get; set; } = 200;

    public int TenantMonthlyRequestLimit { get; set; } = 2000;

    public decimal CostPerThousandTokens { get; set; }
}

public sealed class AiLimits : IAiLimits
{
    public AiLimits(IOptions<AiOptions> options)
    {
        var value = options.Value;
        Provider = string.IsNullOrWhiteSpace(value.Provider) ? "Unconfigured" : value.Provider;
        Model = string.IsNullOrWhiteSpace(value.Model) ? "unconfigured" : value.Model;
        VisionModel = string.IsNullOrWhiteSpace(value.VisionModel) ? Model : value.VisionModel.Trim();
        MaxTokens = Math.Clamp(value.MaxTokens, 1, 12000);
        MaxPromptCharacters = Math.Clamp(value.MaxPromptCharacters, 200, 16000);
        DailyRequestLimit = Math.Max(0, value.DailyRequestLimit);
        MonthlyRequestLimit = Math.Max(0, value.MonthlyRequestLimit);
        TenantDailyRequestLimit = Math.Max(0, value.TenantDailyRequestLimit);
        TenantMonthlyRequestLimit = Math.Max(0, value.TenantMonthlyRequestLimit);
        CostPerThousandTokens = value.CostPerThousandTokens < 0 ? 0 : value.CostPerThousandTokens;
    }

    public string Provider { get; }

    public string Model { get; }

    public string VisionModel { get; }

    public int MaxTokens { get; }

    public int MaxPromptCharacters { get; }

    public int DailyRequestLimit { get; }

    public int MonthlyRequestLimit { get; }

    public int TenantDailyRequestLimit { get; }

    public int TenantMonthlyRequestLimit { get; }

    public decimal CostPerThousandTokens { get; }
}

public sealed class OpenAiCompatibleAiProvider : IAiProvider
{
    private readonly IHttpClientFactory _http;
    private readonly ILlmRuntime _runtime;
    private readonly AiOptions _options;
    private readonly ILogger<OpenAiCompatibleAiProvider> _logger;

    public OpenAiCompatibleAiProvider(
        IHttpClientFactory http,
        ILlmRuntime runtime,
        IOptions<AiOptions> options,
        ILogger<OpenAiCompatibleAiProvider> logger)
    {
        _http = http;
        _runtime = runtime;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<AiCompletionResult> CompleteAsync(AiCompletionRequest request, CancellationToken cancellationToken)
    {
        var settings = await _runtime.ResolveAsync(cancellationToken).ConfigureAwait(false);
        if (settings is null || string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            return new AiCompletionResult(false, null, 0, 0, "unavailable");
        }

        var hasImages = request.Messages.Any(item => item.HasImages);
        var model = ResolveModel(request.Model, settings.Model, hasImages);
        var reasoningModel = model.Contains("gpt-oss", StringComparison.OrdinalIgnoreCase);
        var maxTokens = reasoningModel ? Math.Clamp(Math.Max(request.MaxTokens, 2000) + 1500, 1, 12000) : Math.Clamp(request.MaxTokens, 1, 12000);
        var timeoutSeconds = reasoningModel || hasImages ? Math.Max(settings.TimeoutSeconds, 45) : settings.TimeoutSeconds;
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, settings.BaseUrl.TrimEnd('/') + "/chat/completions");
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
            var payload = new Dictionary<string, object?>
            {
                ["model"] = model,
                ["max_tokens"] = maxTokens,
                ["messages"] = request.Messages.Select(SerializeMessage).ToArray(),
            };
            if (reasoningModel && !hasImages)
            {
                payload["reasoning_effort"] = "low";
            }

            if (request.JsonObjectResponse)
            {
                payload["response_format"] = new { type = "json_object" };
            }

            message.Content = JsonContent.Create(payload);

            try
            {
                var result = await SendAsync(message, timeoutSeconds, cancellationToken).ConfigureAwait(false);
                return result with { Provider = settings.Provider, Model = model };
            }
            catch (HttpRequestException)
            {
                _logger.LogWarning("AI provider connection failed");
                if (attempt == 2)
                {
                    return new AiCompletionResult(false, null, 0, 0, "unavailable", settings.Provider, model);
                }
            }
        }

        return new AiCompletionResult(false, null, 0, 0, "unavailable", settings.Provider, model);
    }

    private string ResolveModel(string requestModel, string? connectionModel, bool hasImages)
    {
        if (hasImages)
        {
            if (!string.IsNullOrWhiteSpace(_options.VisionModel))
            {
                return _options.VisionModel.Trim();
            }

            if (!string.IsNullOrWhiteSpace(requestModel))
            {
                return requestModel.Trim();
            }
        }

        return string.IsNullOrWhiteSpace(connectionModel) ? requestModel : connectionModel;
    }

    private async Task<AiCompletionResult> SendAsync(HttpRequestMessage message, int timeoutSeconds, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 1, 90)));
        try
        {
            var client = _http.CreateClient("llm");
            using var response = await client.SendAsync(message, timeout.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                _logger.LogWarning("AI provider returned a rate limit");
                return new AiCompletionResult(false, null, 0, 0, "quota");
            }

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
                var snippet = string.IsNullOrWhiteSpace(body)
                    ? "(empty)"
                    : body.Length <= 400 ? body : body[..400];
                _logger.LogWarning("AI provider returned status {StatusCode}: {Body}", (int)response.StatusCode, snippet);
                if (LooksLikeVisionUnsupported(body))
                {
                    return new AiCompletionResult(false, null, 0, 0, "vision_unsupported");
                }

                return new AiCompletionResult(false, null, 0, 0, "unavailable");
            }

            var payload = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            using var document = JsonDocument.Parse(payload);
            if (!document.RootElement.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
            {
                _logger.LogWarning("AI provider response had no choices: {Body}", Snippet(payload));
                return new AiCompletionResult(false, null, 0, 0, "invalid");
            }

            var choice = choices[0];
            var content = ReadContent(choice);
            var input = 0;
            var output = 0;
            if (document.RootElement.TryGetProperty("usage", out var usage))
            {
                input = ReadCount(usage, "prompt_tokens");
                output = ReadCount(usage, "completion_tokens");
            }

            if (string.IsNullOrWhiteSpace(content))
            {
                var finish = choice.TryGetProperty("finish_reason", out var reason) ? reason.GetString() : null;
                _logger.LogWarning("AI provider returned no content. Finish reason {FinishReason}. Body {Body}", finish, Snippet(payload));
                return new AiCompletionResult(false, null, input, output, "invalid");
            }

            return new AiCompletionResult(true, content, input, output, string.Empty);
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("AI provider timed out");
            return new AiCompletionResult(false, null, 0, 0, "timeout");
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            _logger.LogWarning(exception, "AI provider response could not be read");
            return new AiCompletionResult(false, null, 0, 0, "invalid");
        }
    }

    private static string Snippet(string? body) =>
        string.IsNullOrWhiteSpace(body) ? "(empty)" : body.Length <= 400 ? body : body[..400];

    private static int ReadCount(JsonElement usage, string name)
    {
        if (!usage.TryGetProperty(name, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return 0;
        }

        if (value.ValueKind != JsonValueKind.Number)
        {
            return value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out var parsed) ? parsed : 0;
        }

        if (value.TryGetInt32(out var number))
        {
            return number;
        }

        return value.TryGetDouble(out var fractional) ? (int)fractional : 0;
    }

    private static object SerializeMessage(AiPromptMessage message)
    {
        if (message.Parts is { Count: > 0 })
        {
            return new
            {
                role = message.Role,
                content = message.Parts.Select(part =>
                    string.Equals(part.Type, "image_url", StringComparison.OrdinalIgnoreCase)
                        ? (object)new { type = "image_url", image_url = new { url = part.ImageUrl } }
                        : new { type = "text", text = part.Text ?? string.Empty }).ToArray(),
            };
        }

        return new { role = message.Role, content = message.Content };
    }

    private static bool LooksLikeVisionUnsupported(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return false;
        }

        return body.Contains("image_url", StringComparison.OrdinalIgnoreCase)
            || body.Contains("vision", StringComparison.OrdinalIgnoreCase)
            || body.Contains("multimodal", StringComparison.OrdinalIgnoreCase)
            || body.Contains("does not support", StringComparison.OrdinalIgnoreCase);
    }

    private static string? ReadContent(JsonElement choice)
    {
        if (!choice.TryGetProperty("message", out var message))
        {
            return null;
        }

        var content = UsableAnswer(ReadText(message, "content"));
        return content ?? UsableAnswer(ReadText(message, "reasoning") ?? ReadText(message, "reasoning_content"), requireFinal: true);
    }

    private static string? ReadText(JsonElement message, string name)
    {
        if (!message.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }

        if (value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
        {
            return value.GetRawText();
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var parts = new List<string>();
        foreach (var part in value.EnumerateArray())
        {
            if (part.ValueKind == JsonValueKind.String)
            {
                parts.Add(part.GetString() ?? string.Empty);
            }
            else if (part.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
            {
                parts.Add(text.GetString() ?? string.Empty);
            }
        }

        return string.Concat(parts);
    }

    private static string? UsableAnswer(string? text, bool requireFinal = false)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        const string marker = "<|channel|>final<|message|>";
        var channel = text.LastIndexOf(marker, StringComparison.Ordinal);
        if (channel >= 0)
        {
            var answer = text[(channel + marker.Length)..].Trim();
            return string.IsNullOrWhiteSpace(answer) ? null : answer;
        }

        if (requireFinal || text.Contains("<|channel|>", StringComparison.Ordinal))
        {
            return null;
        }

        return text.Trim();
    }
}
