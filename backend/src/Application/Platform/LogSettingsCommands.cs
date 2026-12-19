using FluentValidation;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Platform;

public sealed record LogSettingsView(string Level, IReadOnlyList<string> Levels, DateTime? UpdatedAt);

public sealed record GetLogSettingsQuery : IRequest<Result<LogSettingsView>>;

public sealed record UpdateLogSettingsCommand(string Level) : IRequest<Result<LogSettingsView>>;

public interface ILogLevelController
{
    string Current { get; }

    void Apply(string level);
}

public interface ILogSettingsStore
{
    Task<PlatformLogSetting?> GetAsync(CancellationToken cancellationToken);

    Task AddAsync(PlatformLogSetting setting, CancellationToken cancellationToken);
}

public static class LogLevels
{
    public static readonly string[] All = ["Verbose", "Debug", "Information", "Warning", "Error", "Fatal"];

    public static bool TryNormalize(string? value, out string level)
    {
        var requested = (value ?? string.Empty).Trim();
        if (requested.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            level = "Verbose";
            return true;
        }

        var match = All.FirstOrDefault(item => item.Equals(requested, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            level = string.Empty;
            return false;
        }

        level = match;
        return true;
    }
}

public sealed class UpdateLogSettingsValidator : AbstractValidator<UpdateLogSettingsCommand>
{
    public UpdateLogSettingsValidator() =>
        RuleFor(command => command.Level).Must(level => LogLevels.TryNormalize(level, out _)).WithMessage("Choose All, Debug, Information, Warning, Error, or Fatal.");
}

public sealed class LogSettingsHandler :
    IRequestHandler<GetLogSettingsQuery, Result<LogSettingsView>>,
    IRequestHandler<UpdateLogSettingsCommand, Result<LogSettingsView>>
{
    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly ILogSettingsStore _store;
    private readonly ILogLevelController _levels;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;

    public LogSettingsHandler(ICurrentActor actor, IRoleRepository roles, IPermissionService permissions, ILogSettingsStore store, ILogLevelController levels, IAuditLogRepository audit, IUnitOfWork unitOfWork, IDateTimeProvider clock, IClientContext client)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _store = store;
        _levels = levels;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _client = client;
    }

    public async Task<Result<LogSettingsView>> Handle(GetLogSettingsQuery request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<LogSettingsView>(denied.Error);
        }

        var setting = await _store.GetAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(setting is null
            ? new LogSettingsView(_levels.Current, LogLevels.All, null)
            : View(setting));
    }

    public async Task<Result<LogSettingsView>> Handle(UpdateLogSettingsCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<LogSettingsView>(denied.Error);
        }

        if (!LogLevels.TryNormalize(request.Level, out var level))
        {
            return Result.Failure<LogSettingsView>(new Error("logs.level_invalid", "Choose All, Debug, Information, Warning, Error, or Fatal."));
        }

        var setting = await EnsureAsync(cancellationToken).ConfigureAwait(false);
        setting.SetLevel(level, _clock.UtcNow);
        _levels.Apply(level);
        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), _actor.TenantId, _actor.UserId, "LogLevelChanged", "Logging", null, null, level, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(View(setting));
    }

    private async Task<PlatformLogSetting> EnsureAsync(CancellationToken cancellationToken)
    {
        var setting = await _store.GetAsync(cancellationToken).ConfigureAwait(false);
        if (setting is not null)
        {
            return setting;
        }

        setting = PlatformLogSetting.Create("Information", _clock.UtcNow);
        await _store.AddAsync(setting, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return setting;
    }

    private async Task<Result> GateAsync(CancellationToken cancellationToken)
    {
        if (_actor.UserId is not Guid userId || _actor.TenantId is not Guid tenantId)
        {
            return Result.Failure(IdentityErrors.InvalidCredentials);
        }

        var roles = await _roles.GetRoleNamesAsync(userId, tenantId, cancellationToken).ConfigureAwait(false);
        return roles.Contains(RoleNames.SuperAdmin, StringComparer.Ordinal) && await _permissions.HasPermissionAsync(userId, tenantId, PermissionCodes.PlatformAdmin, cancellationToken).ConfigureAwait(false)
            ? Result.Success()
            : Result.Failure(IdentityErrors.Forbidden);
    }

    private static LogSettingsView View(PlatformLogSetting setting) => new(setting.Level, LogLevels.All, setting.UpdatedAt);
}
