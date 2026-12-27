using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Gym;

public interface IAccountLinker
{
    Task<Result<UserAccount>> ResolveAsync(
        string email,
        string? password,
        string firstName,
        string lastName,
        string? phone,
        CancellationToken cancellationToken);
}

public sealed class AccountLinker : IAccountLinker
{
    private readonly IUserAccountRepository _users;
    private readonly IPasswordHasher _passwords;
    private readonly IPasswordPolicy _policy;
    private readonly IUnitOfWork _unitOfWork;

    public AccountLinker(
        IUserAccountRepository users,
        IPasswordHasher passwords,
        IPasswordPolicy policy,
        IUnitOfWork unitOfWork)
    {
        _users = users;
        _passwords = passwords;
        _policy = policy;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<UserAccount>> ResolveAsync(
        string email,
        string? password,
        string firstName,
        string lastName,
        string? phone,
        CancellationToken cancellationToken)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var existing = await _users.GetByEmailAsync(normalized, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return Result.Success(existing);
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            return Result.Failure<UserAccount>(GymErrors.PasswordRequired);
        }

        if (!_policy.IsValid(password))
        {
            return Result.Failure<UserAccount>(new Error(GymErrors.PasswordRequired.Code, _policy.ErrorFor(password)));
        }

        if (phone is not null && await _users.PhoneExistsAsync(phone, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<UserAccount>(IdentityErrors.PhoneConflict);
        }

        // Create only the identity. The calling handler adds the business membership.
        // Platform membership is created when the person registers on GrowFit.
        var (hash, salt) = _passwords.HashPassword(password);
        var user = UserAccount.Create(Guid.NewGuid(), PlatformConstants.PlatformTenantId, normalized, phone, hash, salt, firstName.Trim(), lastName.Trim());
        await _users.AddAsync(user, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(user);
    }
}
