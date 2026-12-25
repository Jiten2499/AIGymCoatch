using LifeFitAI.Application.ContactEnquiries;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed class ContactEnquiryStore : IContactEnquiryStore
{
    private readonly ApplicationDbContext _db;

    public ContactEnquiryStore(ApplicationDbContext db) => _db = db;

    public async Task AddAsync(ContactEnquiry enquiry, CancellationToken cancellationToken) =>
        await _db.Set<ContactEnquiry>().AddAsync(enquiry, cancellationToken).ConfigureAwait(false);

    public Task<ContactEnquiry?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Set<ContactEnquiry>().FirstOrDefaultAsync(enquiry => enquiry.Id == id, cancellationToken);

    public Task<ContactEnquiry?> FindDuplicateAsync(string submissionHash, DateTime sinceUtc, CancellationToken cancellationToken) =>
        _db.Set<ContactEnquiry>()
            .Where(enquiry => enquiry.SubmissionHash == submissionHash && enquiry.CreatedAt >= sinceUtc)
            .OrderByDescending(enquiry => enquiry.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<(IReadOnlyList<ContactEnquiryListItem> Items, int Total)> SearchAsync(ContactEnquiryFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = _db.Set<ContactEnquiry>().AsNoTracking();
        if (filter.Status is not null)
        {
            query = query.Where(enquiry => enquiry.Status == filter.Status);
        }

        if (filter.EnquiryType is not null)
        {
            query = query.Where(enquiry => enquiry.EnquiryType == filter.EnquiryType);
        }

        if (filter.FromUtc is DateTime fromUtc)
        {
            query = query.Where(enquiry => enquiry.CreatedAt >= fromUtc);
        }

        if (filter.ToUtc is DateTime toUtc)
        {
            query = query.Where(enquiry => enquiry.CreatedAt < toUtc);
        }

        if (filter.Search is not null)
        {
            var needle = filter.Search.ToLowerInvariant();
            query = query.Where(enquiry =>
                enquiry.EnquiryNumber.ToLower().Contains(needle)
                || enquiry.FullName.ToLower().Contains(needle)
                || enquiry.Email.Contains(needle)
                || (enquiry.BusinessName != null && enquiry.BusinessName.ToLower().Contains(needle)));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var ordered = filter.OldestFirst
            ? query.OrderBy(enquiry => enquiry.CreatedAt).ThenBy(enquiry => enquiry.Id)
            : query.OrderByDescending(enquiry => enquiry.CreatedAt).ThenByDescending(enquiry => enquiry.Id);
        var items = await Project(ordered.Skip((page - 1) * pageSize).Take(pageSize)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return (items, total);
    }

    public async Task<ContactEnquirySummary> SummaryAsync(CancellationToken cancellationToken)
    {
        var counts = await _db.Set<ContactEnquiry>().AsNoTracking()
            .GroupBy(enquiry => enquiry.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        int Count(string status) => counts.FirstOrDefault(item => item.Status == status)?.Count ?? 0;
        return new ContactEnquirySummary(counts.Sum(item => item.Count), Count(ContactEnquiryStatuses.New), Count(ContactEnquiryStatuses.InProgress), Count(ContactEnquiryStatuses.Resolved), Count(ContactEnquiryStatuses.Closed));
    }

    public Task<ContactEnquiryListItem?> GetItemAsync(Guid id, CancellationToken cancellationToken) =>
        Project(_db.Set<ContactEnquiry>().AsNoTracking().Where(enquiry => enquiry.Id == id)).FirstOrDefaultAsync(cancellationToken);

    public async Task AddNoteAsync(ContactEnquiryNote note, CancellationToken cancellationToken) =>
        await _db.Set<ContactEnquiryNote>().AddAsync(note, cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<ContactEnquiryNoteView>> NotesAsync(Guid enquiryId, CancellationToken cancellationToken) =>
        await (from note in _db.Set<ContactEnquiryNote>().AsNoTracking()
               join user in _db.Users.AsNoTracking() on note.AuthorUserId equals user.Id into authors
               from author in authors.DefaultIfEmpty()
               where note.ContactEnquiryId == enquiryId
               orderby note.CreatedAt descending
               select new ContactEnquiryNoteView(note.Id, note.Body, note.AuthorUserId, author == null ? "Unknown" : (author.FirstName + " " + author.LastName).Trim(), note.CreatedAt))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<ContactEnquiryDeliveryView>> DeliveriesAsync(Guid enquiryId, CancellationToken cancellationToken)
    {
        var prefix = ContactEnquiryMailer.KeyPrefix(enquiryId);
        return await _db.EmailDeliveryLogs.AsNoTracking()
            .Where(log => log.IdempotencyKey.StartsWith(prefix))
            .OrderByDescending(log => log.QueuedAt)
            .Select(log => new ContactEnquiryDeliveryView(log.Id, log.Recipient, log.TemplateKey, log.Status, log.AttemptCount, log.FailureReason, log.QueuedAt, log.SentAt))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ContactEnquiryAssignee>> AssigneesAsync(CancellationToken cancellationToken) =>
        await (from userRole in _db.UserRoles.AsNoTracking()
               join role in _db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
               join user in _db.Users.AsNoTracking() on userRole.UserId equals user.Id
               where role.Name == RoleNames.SuperAdmin && userRole.TenantId == PlatformConstants.PlatformTenantId && user.Status == UserStatus.Active
               orderby user.FirstName, user.LastName
               select new ContactEnquiryAssignee(user.Id, (user.FirstName + " " + user.LastName).Trim(), user.Email))
            .Distinct()
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<ContactEnquirySetting?> GetSettingsAsync(CancellationToken cancellationToken) =>
        _db.Set<ContactEnquirySetting>().SingleOrDefaultAsync(setting => setting.Id == ContactEnquirySetting.SingletonId, cancellationToken);

    public async Task AddSettingsAsync(ContactEnquirySetting setting, CancellationToken cancellationToken) =>
        await _db.Set<ContactEnquirySetting>().AddAsync(setting, cancellationToken).ConfigureAwait(false);

    private IQueryable<ContactEnquiryListItem> Project(IQueryable<ContactEnquiry> source) =>
        from enquiry in source
        join user in _db.Users.AsNoTracking() on enquiry.AssignedAdminUserId equals (Guid?)user.Id into assigned
        from admin in assigned.DefaultIfEmpty()
        select new ContactEnquiryListItem(
            enquiry.Id,
            enquiry.EnquiryNumber,
            enquiry.FullName,
            enquiry.Email,
            enquiry.PhoneNumber,
            enquiry.BusinessName,
            enquiry.EnquiryType,
            enquiry.Status,
            enquiry.EmailNotificationStatus,
            enquiry.EmailSentAt,
            enquiry.AssignedAdminUserId,
            admin == null ? null : (admin.FirstName + " " + admin.LastName).Trim(),
            enquiry.CreatedAt);
}
