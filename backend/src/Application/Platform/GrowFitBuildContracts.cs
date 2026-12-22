using FluentValidation;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Platform;

public static class GrowFitBuildLimits
{
    public const long MaxUploadBytes = 150L * 1024 * 1024;
}

public sealed record GrowFitBuildView(
    Guid Id,
    string Platform,
    string VersionName,
    int VersionCode,
    string FileName,
    long FileSize,
    string? ReleaseNotes,
    bool IsPublished,
    DateTime CreatedAt);

public sealed record GrowFitPublicBuildView(
    string Platform,
    string VersionName,
    int VersionCode,
    string FileName,
    long FileSize,
    string? ReleaseNotes,
    DateTime PublishedAt,
    string DownloadPath);

public sealed record GrowFitReleaseView(GrowFitPublicBuildView? Android, GrowFitPublicBuildView? Ios, string? IosInstallUrl);

public sealed record GrowFitAdminReleaseView(IReadOnlyList<GrowFitBuildView> Builds, string? IosInstallUrl);

public sealed record GrowFitBuildFile(Stream Content, string ContentType, string FileName);

public sealed record GetPublicGrowFitReleaseQuery : IRequest<Result<GrowFitReleaseView>>;

public sealed record DownloadPublicGrowFitBuildQuery(string Platform) : IRequest<Result<GrowFitBuildFile>>;

public sealed record ListGrowFitBuildsQuery : IRequest<Result<GrowFitAdminReleaseView>>;

public sealed record UploadGrowFitBuildCommand(
    string Platform,
    string VersionName,
    int VersionCode,
    string FileName,
    string? ContentType,
    Stream Content,
    long ContentLength,
    string? ReleaseNotes) : IRequest<Result<GrowFitBuildView>>;

public sealed record SetGrowFitBuildPublishedCommand(Guid Id, bool IsPublished) : IRequest<Result<GrowFitBuildView>>;

public sealed record UpdateGrowFitReleaseSettingsCommand(string? IosInstallUrl) : IRequest<Result<GrowFitAdminReleaseView>>;

public interface IGrowFitBuildStore
{
    Task<IReadOnlyList<GrowFitBuild>> ListAsync(CancellationToken cancellationToken);

    Task<GrowFitBuild?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<GrowFitBuild?> GetPublishedAsync(string platform, CancellationToken cancellationToken);

    Task AddAsync(GrowFitBuild build, CancellationToken cancellationToken);

    Task<GrowFitReleaseSetting?> GetSettingsAsync(CancellationToken cancellationToken);

    Task AddSettingsAsync(GrowFitReleaseSetting setting, CancellationToken cancellationToken);
}

public interface IGrowFitBuildFileStore
{
    Task SaveAsync(string key, Stream content, CancellationToken cancellationToken);

    Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken);
}

public sealed class UploadGrowFitBuildValidator : AbstractValidator<UploadGrowFitBuildCommand>
{
    public UploadGrowFitBuildValidator()
    {
        RuleFor(command => command.Platform).Must(value => GrowFitPlatforms.TryNormalize(value, out _)).WithMessage("Choose Android or iOS.");
        RuleFor(command => command.VersionName).NotEmpty().MaximumLength(32);
        RuleFor(command => command.VersionCode).GreaterThan(0);
        RuleFor(command => command.FileName).NotEmpty().MaximumLength(200);
        RuleFor(command => command.ContentLength).InclusiveBetween(1, GrowFitBuildLimits.MaxUploadBytes);
        RuleFor(command => command.ReleaseNotes).MaximumLength(2000);
    }
}

public sealed class UpdateGrowFitReleaseSettingsValidator : AbstractValidator<UpdateGrowFitReleaseSettingsCommand>
{
    public UpdateGrowFitReleaseSettingsValidator() =>
        RuleFor(command => command.IosInstallUrl).Must(GrowFitReleaseUrls.IsValid).WithMessage("Enter an https install link, or leave the iOS link empty.");
}

public static class GrowFitReleaseUrls
{
    public static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        return Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.Host.Length > 0
            && value.Trim().Length <= 500;
    }

    public static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
