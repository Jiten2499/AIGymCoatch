using ClosedXML.Excel;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Gym.Members;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Infrastructure.Gym;

public sealed class ClosedXmlMemberImportSpreadsheet : IMemberImportSpreadsheet
{
    private static readonly string[] Headers =
    [
        "FirstName",
        "LastName",
        "Phone",
        "Email",
        "JoinDate",
        "DateOfBirth",
        "Gender",
        "FitnessGoal",
        "Address",
        "City",
        "State",
        "PostalCode",
        "EmergencyContactName",
        "EmergencyContactPhone",
        "EmergencyContactRelationship",
    ];

    public MemberImportFile CreateTemplate()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Members");
        for (var index = 0; index < Headers.Length; index++)
        {
            sheet.Cell(1, index + 1).Value = Headers[index];
            sheet.Cell(1, index + 1).Style.Font.Bold = true;
        }

        sheet.Cell(2, 1).Value = "Ada";
        sheet.Cell(2, 2).Value = "Lovelace";
        sheet.Cell(2, 3).Value = "+919876543210";
        sheet.Cell(2, 4).Value = "ada@example.com";
        sheet.Cell(2, 5).Value = DateTime.UtcNow.Date;
        sheet.Cell(2, 5).Style.DateFormat.Format = "yyyy-mm-dd";
        sheet.Cell(2, 7).Value = "Female";
        sheet.Cell(2, 8).Value = "GeneralFitness";
        sheet.Columns().AdjustToContents();

        var instructions = workbook.Worksheets.Add("Instructions");
        instructions.Cell(1, 1).Value = "Fill the Members sheet. Keep the header row.";
        instructions.Cell(2, 1).Value = "Required: FirstName, LastName, Phone, Email.";
        instructions.Cell(3, 1).Value = "Email is required so GrowFit can send a password-setting invitation.";
        instructions.Cell(4, 1).Value = "JoinDate and DateOfBirth use yyyy-mm-dd. Delete the sample row before uploading.";
        instructions.Cell(5, 1).Value = "Import creates members with basic app access and queues activation emails.";
        instructions.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return new MemberImportFile(stream.ToArray(), "member-import-template.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    }

    public Result<IReadOnlyList<MemberImportRow>> Parse(Stream workbook)
    {
        try
        {
            using var book = new XLWorkbook(workbook);
            var sheet = book.Worksheets.FirstOrDefault(item => string.Equals(item.Name, "Members", StringComparison.OrdinalIgnoreCase))
                ?? book.Worksheets.FirstOrDefault();
            if (sheet is null)
            {
                return Result.Failure<IReadOnlyList<MemberImportRow>>(GymErrors.ImportFileInvalid);
            }

            var map = HeaderMap(sheet);
            if (!Headers.Take(4).All(map.ContainsKey))
            {
                return Result.Failure<IReadOnlyList<MemberImportRow>>(GymErrors.ImportFileInvalid);
            }

            var rows = new List<MemberImportRow>();
            var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
            for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
            {
                var row = sheet.Row(rowNumber);
                if (row.IsEmpty())
                {
                    continue;
                }

                var firstName = Text(row, map, "FirstName");
                var lastName = Text(row, map, "LastName");
                var phone = Text(row, map, "Phone");
                var email = Text(row, map, "Email");
                if (string.IsNullOrWhiteSpace(firstName)
                    && string.IsNullOrWhiteSpace(lastName)
                    && string.IsNullOrWhiteSpace(phone)
                    && string.IsNullOrWhiteSpace(email))
                {
                    continue;
                }

                rows.Add(new MemberImportRow(
                    rowNumber,
                    firstName,
                    lastName,
                    phone,
                    email,
                    DateValue(row, map, "JoinDate"),
                    DateValue(row, map, "DateOfBirth"),
                    NullIfEmpty(Text(row, map, "Gender")),
                    NullIfEmpty(Text(row, map, "FitnessGoal")),
                    NullIfEmpty(Text(row, map, "Address")),
                    NullIfEmpty(Text(row, map, "City")),
                    NullIfEmpty(Text(row, map, "State")),
                    NullIfEmpty(Text(row, map, "PostalCode")),
                    NullIfEmpty(Text(row, map, "EmergencyContactName")),
                    NullIfEmpty(Text(row, map, "EmergencyContactPhone")),
                    NullIfEmpty(Text(row, map, "EmergencyContactRelationship"))));
            }

            return Result.Success<IReadOnlyList<MemberImportRow>>(rows);
        }
        catch (Exception)
        {
            return Result.Failure<IReadOnlyList<MemberImportRow>>(GymErrors.ImportFileInvalid);
        }
    }

    private static Dictionary<string, int> HeaderMap(IXLWorksheet sheet)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        for (var column = 1; column <= lastColumn; column++)
        {
            var header = sheet.Cell(1, column).GetString().Trim();
            if (!string.IsNullOrWhiteSpace(header) && !map.ContainsKey(header))
            {
                map[header] = column;
            }
        }

        return map;
    }

    private static string Text(IXLRow row, IReadOnlyDictionary<string, int> map, string header) =>
        map.TryGetValue(header, out var column) ? row.Cell(column).GetFormattedString().Trim() : string.Empty;

    private static DateOnly? DateValue(IXLRow row, IReadOnlyDictionary<string, int> map, string header)
    {
        if (!map.TryGetValue(header, out var column))
        {
            return null;
        }

        var cell = row.Cell(column);
        if (cell.IsEmpty())
        {
            return null;
        }

        if (cell.TryGetValue(out DateTime dateTime))
        {
            return DateOnly.FromDateTime(dateTime);
        }

        var raw = cell.GetFormattedString().Trim();
        return DateOnly.TryParse(raw, out var parsed) ? parsed : null;
    }

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
