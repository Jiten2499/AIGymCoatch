using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Gym.Members;

public sealed record MemberImportRow(
    int RowNumber,
    string FirstName,
    string LastName,
    string Phone,
    string Email,
    DateOnly? JoinDate,
    DateOnly? DateOfBirth,
    string? Gender,
    string? FitnessGoal,
    string? Address,
    string? City,
    string? State,
    string? PostalCode,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? EmergencyContactRelationship);

public sealed record MemberImportFile(byte[] Content, string FileName, string ContentType);

public sealed record MemberImportRowResult(
    int RowNumber,
    bool Succeeded,
    string? Email,
    string? MemberCode,
    Guid? MemberId,
    string? ErrorCode,
    string? ErrorMessage);

public sealed record MemberImportReport(
    int TotalRows,
    int Succeeded,
    int Failed,
    int InvitationsQueued,
    IReadOnlyList<MemberImportRowResult> Rows);

public interface IMemberImportSpreadsheet
{
    MemberImportFile CreateTemplate();

    Result<IReadOnlyList<MemberImportRow>> Parse(Stream workbook);
}

public sealed record GetMemberImportTemplateQuery : IRequest<Result<MemberImportFile>>;

public sealed record ImportMembersCommand(Stream Workbook) : IRequest<Result<MemberImportReport>>;
