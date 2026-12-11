using FluentValidation;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Sms;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
// IUnitOfWork lives in Application.Identity
using MediatR;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Application.Sms;

public sealed record SendPhoneVerificationOtpCommand(string Phone, string Purpose = PhoneVerificationPurposes.PhoneVerification)
    : IRequest<Result<PhoneOtpChallengeResponse>>;

public sealed record VerifyPhoneOtpCommand(string Phone, string Code, string Purpose = PhoneVerificationPurposes.PhoneVerification)
    : IRequest<Result<PhoneOtpVerifiedResponse>>;

public sealed record PhoneOtpChallengeResponse(Guid ChallengeId, string PhoneMasked, DateTime ExpiresAtUtc);

public sealed record PhoneOtpVerifiedResponse(bool Verified);

public sealed class SendPhoneVerificationOtpCommandValidator : AbstractValidator<SendPhoneVerificationOtpCommand>
{
    public SendPhoneVerificationOtpCommandValidator()
    {
        RuleFor(command => command.Phone).NotEmpty().MaximumLength(20);
        RuleFor(command => command.Purpose).Must(purpose =>
            purpose is PhoneVerificationPurposes.PhoneVerification or PhoneVerificationPurposes.PasswordReset);
    }
}

public sealed class VerifyPhoneOtpCommandValidator : AbstractValidator<VerifyPhoneOtpCommand>
{
    public VerifyPhoneOtpCommandValidator()
    {
        RuleFor(command => command.Phone).NotEmpty().MaximumLength(20);
        RuleFor(command => command.Code).NotEmpty().Length(4, 8);
    }
}

/// <summary>
/// Backend-owned OTP: codes are generated and hashed here, then delivered via MSG91 Flow templates.
/// MSG91 VerifyOTP is not used so verification stays under application control.
/// </summary>
public sealed class PhoneOtpHandler :
    IRequestHandler<SendPhoneVerificationOtpCommand, Result<PhoneOtpChallengeResponse>>,
    IRequestHandler<VerifyPhoneOtpCommand, Result<PhoneOtpVerifiedResponse>>
{
    private readonly ICurrentActor _actor;
    private readonly IPhoneVerificationStore _store;
    private readonly ISmsProvider _provider;
    private readonly ISmsDeliveryStore _logs;
    private readonly IPhoneNumberNormalizer _phones;
    private readonly ISecretTokenFactory _tokens;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ISmsRuntimeSettingsAccessor _settings;
    private readonly ILogger<PhoneOtpHandler> _logger;

    public PhoneOtpHandler(
        ICurrentActor actor,
        IPhoneVerificationStore store,
        ISmsProvider provider,
        ISmsDeliveryStore logs,
        IPhoneNumberNormalizer phones,
        ISecretTokenFactory tokens,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ISmsRuntimeSettingsAccessor settings,
        ILogger<PhoneOtpHandler> logger)
    {
        _actor = actor;
        _store = store;
        _provider = provider;
        _logs = logs;
        _phones = phones;
        _tokens = tokens;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _settings = settings;
        _logger = logger;
    }

    public async Task<Result<PhoneOtpChallengeResponse>> Handle(SendPhoneVerificationOtpCommand request, CancellationToken cancellationToken)
    {
        if (_actor.UserId is not Guid userId)
        {
            return Result.Failure<PhoneOtpChallengeResponse>(new Error("auth.unauthorized", "Sign in is required."));
        }

        var sms = await _settings.GetAsync(cancellationToken).ConfigureAwait(false);
        if (!sms.Enabled)
        {
            return Result.Failure<PhoneOtpChallengeResponse>(SmsErrors.Disabled);
        }

        if (!_phones.TryNormalize(request.Phone, sms.DefaultCountryCode, out var e164))
        {
            return Result.Failure<PhoneOtpChallengeResponse>(SmsErrors.InvalidRecipient);
        }

        var recent = await _store.CountCreatedSinceAsync(userId, _clock.UtcNow.AddMinutes(-15), cancellationToken).ConfigureAwait(false);
        if (recent >= 5)
        {
            return Result.Failure<PhoneOtpChallengeResponse>(SmsErrors.RateLimited);
        }

        await _store.InvalidateActiveAsync(userId, request.Purpose, _clock.UtcNow, cancellationToken).ConfigureAwait(false);

        var rawCode = Random.Shared.Next(100000, 999999).ToString();
        var codeHash = _tokens.Hash(rawCode);
        var challenge = PhoneVerificationChallenge.Create(
            Guid.NewGuid(),
            userId,
            _actor.TenantId,
            _phones.Hash(e164),
            _phones.Mask(e164),
            codeHash,
            request.Purpose,
            5,
            _clock.UtcNow.AddMinutes(10),
            _clock.UtcNow);

        await _store.AddAsync(challenge, cancellationToken).ConfigureAwait(false);

        var templateCode = request.Purpose == PhoneVerificationPurposes.PasswordReset
            ? SmsTemplateCodes.PasswordReset
            : SmsTemplateCodes.Otp;

        var providerResult = await _provider.SendTemplateAsync(
            templateCode,
            e164,
            new Dictionary<string, string>
            {
                ["OTP"] = rawCode,
                ["VAR1"] = rawCode,
            },
            cancellationToken).ConfigureAwait(false);

        var log = SmsDeliveryLog.Create(
            Guid.NewGuid(),
            _actor.TenantId ?? PlatformConstants.PlatformTenantId,
            null,
            userId,
            challenge.PhoneMasked,
            challenge.PhoneE164Hash,
            templateCode,
            Domain.Sms.SmsProviders.Msg91,
            SmsClassifications.Security,
            1,
            $"sms:otp:{challenge.Id:D}",
            null,
            _clock.UtcNow);

        if (providerResult.Succeeded)
        {
            log.MarkSubmitted(providerResult.ProviderMessageId, _clock.UtcNow);
        }
        else if (providerResult.Ambiguous)
        {
            log.MarkUnknown(providerResult.FailureCode, providerResult.FailureReason, _clock.UtcNow);
        }
        else
        {
            log.MarkFailed(providerResult.FailureCode, providerResult.FailureReason, _clock.UtcNow);
            await _logs.AddAsync(log, cancellationToken).ConfigureAwait(false);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogWarning("OTP SMS failed for challenge {ChallengeId} code {FailureCode}", challenge.Id, providerResult.FailureCode);
            return Result.Failure<PhoneOtpChallengeResponse>(
                new Error(providerResult.FailureCode ?? SmsErrors.SubmissionFailed.Code, "Unable to send verification code."));
        }

        await _logs.AddAsync(log, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new PhoneOtpChallengeResponse(challenge.Id, challenge.PhoneMasked, challenge.ExpiresAt));
    }

    public async Task<Result<PhoneOtpVerifiedResponse>> Handle(VerifyPhoneOtpCommand request, CancellationToken cancellationToken)
    {
        if (_actor.UserId is not Guid userId)
        {
            return Result.Failure<PhoneOtpVerifiedResponse>(new Error("auth.unauthorized", "Sign in is required."));
        }

        var sms = await _settings.GetAsync(cancellationToken).ConfigureAwait(false);
        if (!_phones.TryNormalize(request.Phone, sms.DefaultCountryCode, out var e164))
        {
            return Result.Failure<PhoneOtpVerifiedResponse>(SmsErrors.InvalidRecipient);
        }

        var challenge = await _store.FindActiveAsync(userId, request.Purpose, cancellationToken).ConfigureAwait(false);
        if (challenge is null || challenge.PhoneE164Hash != _phones.Hash(e164))
        {
            return Result.Failure<PhoneOtpVerifiedResponse>(new Error("sms.otp_invalid", "The verification code is invalid or expired."));
        }

        if (!challenge.CanAttempt(_clock.UtcNow))
        {
            return Result.Failure<PhoneOtpVerifiedResponse>(new Error("sms.otp_invalid", "The verification code is invalid or expired."));
        }

        var providedHash = _tokens.Hash(request.Code.Trim());
        if (!FixedTimeEquals(providedHash, challenge.CodeHash))
        {
            challenge.RegisterFailedAttempt(_clock.UtcNow);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Failure<PhoneOtpVerifiedResponse>(new Error("sms.otp_invalid", "The verification code is invalid or expired."));
        }

        challenge.Consume(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new PhoneOtpVerifiedResponse(true));
    }

    private static bool FixedTimeEquals(string left, string right)
    {
        var a = System.Text.Encoding.UTF8.GetBytes(left);
        var b = System.Text.Encoding.UTF8.GetBytes(right);
        return a.Length == b.Length && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(a, b);
    }
}

public interface IPhoneVerificationStore
{
    Task AddAsync(PhoneVerificationChallenge challenge, CancellationToken cancellationToken);

    Task InvalidateActiveAsync(Guid userId, string purpose, DateTime utcNow, CancellationToken cancellationToken);

    Task<PhoneVerificationChallenge?> FindActiveAsync(Guid userId, string purpose, CancellationToken cancellationToken);

    Task<int> CountCreatedSinceAsync(Guid userId, DateTime sinceUtc, CancellationToken cancellationToken);
}
