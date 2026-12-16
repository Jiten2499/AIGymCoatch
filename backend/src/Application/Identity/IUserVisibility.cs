namespace LifeFitAI.Application.Identity;

public interface IUserVisibility
{
    Task<bool> CanSeeAsync(Guid viewerId, Guid targetId, CancellationToken cancellationToken);
}
