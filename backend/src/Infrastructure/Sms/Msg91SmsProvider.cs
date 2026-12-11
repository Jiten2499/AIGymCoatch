using System.Net.Http.Headers;
using System.Text;
using LifeFitAI.Application.Sms;
using LifeFitAI.Domain.Sms;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Infrastructure.Sms;

public sealed class Msg91SmsProvider : ISmsProvider
{
    private readonly HttpClient _http;
    private readonly ISmsRuntimeSettingsAccessor _settings;
    private readonly ILogger<Msg91SmsProvider> _logger;

    public Msg91SmsProvider(HttpClient http, ISmsRuntimeSettingsAccessor settings, ILogger<Msg91SmsProvider> logger)
    {
        _http = http;
        _settings = settings;
        _logger = logger;
    }

    public string Name => SmsProviders.Msg91;

    public async Task<SmsProviderResult> SendTemplateAsync(
        string templateCode,
        string recipientE164,
        IReadOnlyDictionary<string, string> variables,
        CancellationToken cancellationToken = default)
    {
        var sms = await _settings.GetAsync(cancellationToken).ConfigureAwait(false);
        if (!sms.Enabled)
        {
            return new SmsProviderResult(false, false, false, null, SmsErrors.Disabled.Code, SmsErrors.Disabled.Description);
        }

        if (string.IsNullOrWhiteSpace(sms.AuthKey))
        {
            return new SmsProviderResult(false, false, false, null, SmsErrors.AuthenticationFailed.Code, "MSG91 AuthKey is not configured.");
        }

        if (string.IsNullOrWhiteSpace(sms.DltEntityId) || string.IsNullOrWhiteSpace(sms.SenderId))
        {
            return new SmsProviderResult(false, false, false, null, SmsErrors.DltConfigurationMissing.Code, SmsErrors.DltConfigurationMissing.Description);
        }

        if (!sms.Templates.TryGetValue(templateCode, out var templateId) || string.IsNullOrWhiteSpace(templateId))
        {
            return new SmsProviderResult(false, false, false, null, SmsErrors.TemplateNotConfigured.Code, SmsErrors.TemplateNotConfigured.Description);
        }

        var baseUrl = string.IsNullOrWhiteSpace(sms.BaseUrl) ? "https://control.msg91.com" : sms.BaseUrl.TrimEnd('/');
        var body = Msg91RequestBuilder.BuildFlowBody(templateId, recipientE164, variables);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/v5/flow");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.TryAddWithoutValidation("authkey", sms.AuthKey);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        try
        {
            using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var result = Msg91ResponseParser.Parse((int)response.StatusCode, responseBody);
            if (!result.Succeeded)
            {
                _logger.LogWarning(
                    "MSG91 SMS submission failed for template {TemplateCode} status {StatusCode} code {FailureCode}",
                    templateCode,
                    (int)response.StatusCode,
                    result.FailureCode);
            }
            else
            {
                _logger.LogInformation(
                    "MSG91 SMS submitted for template {TemplateCode} providerMessageId {ProviderMessageId}",
                    templateCode,
                    result.ProviderMessageId);
            }

            return result;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("MSG91 SMS request timed out for template {TemplateCode}", templateCode);
            return new SmsProviderResult(false, false, true, null, SmsErrors.SubmissionUnknown.Code, "Provider request timed out.");
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(exception, "MSG91 SMS network failure for template {TemplateCode}", templateCode);
            return new SmsProviderResult(false, true, false, null, SmsErrors.ProviderUnavailable.Code, "Network failure contacting SMS provider.");
        }
    }
}
