using System.Text;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Services;

public sealed class GpaSyncService(ApplicationDbContext db, TimeProvider timeProvider)
{
    public async Task<SyncLog> ImportAsync(Stream csv, string fileName, string runByUserId)
    {
        var startedAt = timeProvider.GetUtcNow().UtcDateTime;
        using var reader = new StreamReader(csv, Encoding.UTF8, true, 1024, leaveOpen: true);
        var headerLine = await reader.ReadLineAsync()
            ?? throw new InvalidDataException("Tệp CSV đang trống.");
        string[] headers;
        try
        {
            headers = GpaSyncRowRules.ParseCsvRecord(headerLine);
        }
        catch (FormatException exception)
        {
            throw new InvalidDataException("Header CSV không hợp lệ.", exception);
        }

        var codeColumn = Array.FindIndex(headers, h => string.Equals(h.Trim(), "MaSV", StringComparison.OrdinalIgnoreCase));
        var gpaColumn = Array.FindIndex(headers, h => string.Equals(h.Trim(), "GPA", StringComparison.OrdinalIgnoreCase));
        if (codeColumn < 0 || gpaColumn < 0)
            throw new InvalidDataException("Header CSV phải có cột MaSV và GPA.");

        var fileNameOnly = Path.GetFileName(fileName);
        var rows = new List<CsvRow>();
        var lineNumber = 1;
        while (await reader.ReadLineAsync() is { } line)
        {
            lineNumber++;
            try
            {
                rows.Add(new CsvRow(lineNumber, GpaSyncRowRules.ParseCsvRecord(line), null));
            }
            catch (FormatException exception)
            {
                rows.Add(new CsvRow(lineNumber, Array.Empty<string>(), exception.Message));
            }
        }

        var studentCodes = rows
            .Where(row => row.ParseError is null && row.Fields.Length > codeColumn)
            .Select(row => row.Fields[codeColumn].Trim())
            .Where(code => code.Length > 0)
            .GroupBy(code => code, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var students = await db.Users.Where(user => user.StudentCode != null &&
                db.UserRoles.Any(userRole => userRole.UserId == user.Id &&
                    db.Roles.Any(role => role.Id == userRole.RoleId && role.Name == AppRoles.Student)))
            .ToListAsync();

        var errors = new List<string>();
        var updatedRows = 0;
        foreach (var row in rows)
        {
            var code = row.Fields.Length > codeColumn ? row.Fields[codeColumn].Trim() : string.Empty;
            string? error = row.ParseError;
            if (error is null && (row.Fields.Length <= codeColumn || row.Fields.Length <= gpaColumn))
                error = "dòng thiếu cột";
            else if (error is null && row.Fields.Length > headers.Length)
                error = "dòng thừa cột";

            if (error is null)
            {
                var validation = GpaSyncRowRules.Validate(
                    code,
                    row.Fields[gpaColumn],
                    studentCodes.Contains(code),
                    students);
                if (!validation.IsValid)
                {
                    error = validation.Error!;
                }
                else
                {
                    validation.User!.Gpa = validation.Gpa;
                    validation.User.GpaSource = "TrainingImport";
                    validation.User.GpaSyncedAt = startedAt;
                    updatedRows++;
                }
            }

            if (error is not null)
                errors.Add($"{row.LineNumber}, {code}, {error}");
        }

        var log = new SyncLog
        {
            StartedAt = startedAt,
            FileName = fileNameOnly[..Math.Min(fileNameOnly.Length, 255)],
            RunByUserId = runByUserId,
            TotalRows = rows.Count,
            UpdatedRows = updatedRows,
            SkippedRows = errors.Count,
            ErrorDetails = errors.Count == 0 ? null : string.Join(Environment.NewLine, errors)
        };
        db.SyncLogs.Add(log);
        await db.SaveChangesAsync();
        return log;
    }

    private sealed record CsvRow(int LineNumber, string[] Fields, string? ParseError);
}
