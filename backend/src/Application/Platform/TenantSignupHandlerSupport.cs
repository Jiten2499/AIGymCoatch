using LifeFitAI.Application.Email;
using LifeFitAI.Application.Gym;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Platform;

public sealed partial class TenantSignupHandler
{
    private async Task<string> IssueTokenAsync(TenantSignup signup, DateTime utcNow, CancellationToken cancellationToken)
    {
        var raw = _tokens.Create();
        await _signups.RevokeActiveTokensAsync(signup.Id, utcNow, cancellationToken).ConfigureAwait(false);
        await _signups.AddTokenAsync(SignupVerificationToken.Create(Guid.NewGuid(), signup.Id, _tokens.Hash(raw), utcNow, utcNow.AddMinutes(TenantSignup.VerificationMinutes)), cancellationToken).ConfigureAwait(false);
        signup.MarkVerificationSent(utcNow);
        return raw;
    }

    private async Task QueueSetupAsync(TenantSignup signup, TenantProvisioningResult provisioned, CancellationToken cancellationToken)
    {
        var names = SignupDisplay.SplitName(signup.OwnerName);
        await _activation.SendAsync(new AccountActivationNotice(provisioned.AdministratorId, provisioned.OwnerEmail, names.First, names.Last, RoleNames.GymOwner, provisioned.TenantId, provisioned.TenantName, provisioned.ExistingAccount, signup.PlanNameSnapshot), cancellationToken).ConfigureAwait(false);
    }

    private Task AuditAsync(TenantSignup signup, string action, string? value, CancellationToken cancellationToken) =>
        _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), signup.CreatedTenantId, null, action, "TenantSignup", signup.Id, null, value, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken);

    internal sealed class SignupRejectedException : Exception
    {
        public SignupRejectedException(Error error) => Error = error;

        public Error Error { get; }
    }
}
