using LifeFitAI.Application.Platform;
using LifeFitAI.Infrastructure.Platform;
using Microsoft.Extensions.Options;

namespace LifeFitAI.Api.Middleware;

public sealed class RequestSizeMiddleware
{
    private readonly RequestDelegate _next;

    public RequestSizeMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, IOptions<SecurityOptions> security)
    {
        var feature = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
        {
            feature.MaxRequestBodySize = IsGrowFitChunk(context.Request)
                ? GrowFitBuildLimits.ChunkBytes + 1024
                : IsGrowFitUpload(context.Request)
                    ? GrowFitBuildLimits.MaxUploadBytes + 1024
                    : security.Value.MaxRequestBytes;
        }

        await _next(context).ConfigureAwait(false);
    }

    private static bool IsGrowFitUpload(HttpRequest request) =>
        HttpMethods.IsPost(request.Method)
        && request.Path.Value?.Contains("/platform/growfit/builds", StringComparison.OrdinalIgnoreCase) == true
        && request.Path.Value?.Contains("/publish", StringComparison.OrdinalIgnoreCase) != true
        && request.Path.Value?.Contains("/unpublish", StringComparison.OrdinalIgnoreCase) != true;

    private static bool IsGrowFitChunk(HttpRequest request) =>
        HttpMethods.IsPut(request.Method)
        && request.Path.Value?.Contains("/platform/growfit/uploads/", StringComparison.OrdinalIgnoreCase) == true
        && request.Path.Value?.Contains("/chunks/", StringComparison.OrdinalIgnoreCase) == true;
}
