using System.IO.Compression;
using System.Reflection;
using System.Text;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MySql.Data.MySqlClient;
using MySql.EntityFrameworkCore.Extensions;

var reportFiles = typeof(IFileStorageService).Assembly.GetType("InternshipManagement.Web.Services.ReportFiles", true)!;
var validate = reportFiles.GetMethod("Validate")!.CreateDelegate<Func<IFormFile, (string Name, string ContentType)>>();
var save = reportFiles.GetMethod("SaveAsync")!.CreateDelegate<Func<IFileStorageService, IFormFile, string, Task<string>>>();
var download = reportFiles.GetMethod("GetDownloadPath")!.CreateDelegate<Func<IFileStorageService, ReportAttachment, string?>>();
var archive = reportFiles.GetMethod("ArchiveAsync")!.CreateDelegate<Func<IFileStorageService, ProgressReport, Task>>();
var versions = reportFiles.GetMethod("ReadVersionsAsync")!
    .CreateDelegate<Func<IFileStorageService, ProgressReport, Task<List<ProgressReportVersion>>>>();

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    Console.WriteLine($"PASS {name}");
}

static FormFile Upload(string name, byte[] data) => new(new MemoryStream(data), 0, data.Length, "Attachment", name);

bool Rejects(string name, byte[] data, string reason)
{
    try { validate(Upload(name, data)); }
    catch (InvalidDataException ex) { return ex.Message.Contains(reason); }
    return false;
}

const string pdfPrefix = "%PDF-1.4\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n"
    + "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n"
    + "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] >>\nendobj\n";
var pdf = Encoding.ASCII.GetBytes(pdfPrefix + "xref\n0 4\n0000000000 65535 f \n"
    + $"0000000009 00000 n \n{pdfPrefix.IndexOf("2 0 obj", StringComparison.Ordinal):D10} 00000 n \n"
    + $"{pdfPrefix.IndexOf("3 0 obj", StringComparison.Ordinal):D10} 00000 n \n"
    + $"trailer\n<< /Size 4 /Root 1 0 R >>\nstartxref\n{pdfPrefix.Length}\n%%EOF\n");

Check(validate(Upload("báo cáo.PDF", pdf)) == ("báo cáo.PDF", ReportAttachmentContentTypes.Pdf), "Valid PDF");
Check(Rejects("empty.pdf", [], "rỗng"), "Empty file");
Check(Rejects("large.pdf", new byte[15 * 1024 * 1024 + 1], "15 MB"), "15 MiB upload limit");
Check(Rejects("invalid:name.pdf", pdf, "Tên tệp"), "Invalid filename");
Check(Rejects("text.pdf", "%PDF-1.4\nText\n%%EOF"u8.ToArray(), "đúng định dạng"), "PDF requires cross-reference");
Check(Rejects("renamed.docx", pdf, "đúng định dạng"), "Content must match extension");
Check(validate(Upload("word.docx", Docx("word/document.xml"))) ==
    ("word.docx", ReportAttachmentContentTypes.WordDocx), "Valid DOCX");
Check(Rejects("missing-main.docx", Docx("word/missing.xml"), "đúng định dạng"), "DOCX requires valid root relationship");
Check(Rejects("missing-body.docx", Docx("word/document.xml", includeBody: false), "đúng định dạng"), "DOCX requires document body");

var allowedStatuses = typeof(WorkTaskService).GetMethod("AllowedStatuses", BindingFlags.Static | BindingFlags.NonPublic)!
    .CreateDelegate<Func<string, bool, bool, List<string>>>();
Check(WorkTaskStatuses.All.All(status =>
        !allowedStatuses(status, true, false).Contains(WorkTaskStatuses.Completed) &&
        allowedStatuses(status, false, false).Count == 0 &&
        allowedStatuses(status, false, true).Contains(WorkTaskStatuses.Completed) ==
            (status == WorkTaskStatuses.PendingReview)),
    "Only the assigned lecturer can complete a pending-review task");

var storage = new TemporaryStorage();
try
{
    var key = await save(storage, Upload("báo cáo.PDF", pdf), ReportAttachmentContentTypes.Pdf);
    var attachment = new ReportAttachment { Id = 17, StorageKey = key, ContentType = ReportAttachmentContentTypes.Pdf };
    Check(key.StartsWith("Reports/") && Path.GetFileName(key).Length == 36 &&
        File.ReadAllBytes(download(storage, attachment)!).SequenceEqual(pdf), "Generated path and exact download bytes");
    attachment.StorageKey = "Reports/../outside.pdf";
    Check(download(storage, attachment) == null, "Reject storage traversal");
    attachment.StorageKey = key;
    attachment.ContentType = ReportAttachmentContentTypes.WordDocx;
    Check(download(storage, attachment) == null, "Reject mismatched stored media type");

    var report = new ProgressReport
    {
        Id = 5,
        Title = "First submission",
        WorkDone = "First work summary",
        UpdatedAt = new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc),
        Attachments = [attachment],
    };
    await Task.WhenAll(archive(storage, report), archive(storage, report));
    Check((await versions(storage, report)).Count == 0, "Uncommitted archive stays hidden");
    report.Title = "Second submission";
    report.UpdatedAt = report.UpdatedAt.AddTicks(10);
    var previous = (await versions(storage, report)).Single();
    Check(previous.Title == "First submission" && previous.WorkDone == "First work summary" &&
        previous.AttachmentIds.SequenceEqual(new ulong[] { 17 }), "Concurrent archive preserves original content and attachment IDs once");

    var task = new WorkTask { DueAt = DateTime.UtcNow.AddHours(7).AddMinutes(-1), Status = WorkTaskStatuses.PendingReview };
    Check(task.IsOverdue, "Pending-review task passes its Vietnam-time deadline");
    task.Status = WorkTaskStatuses.Completed;
    Check(!task.IsOverdue, "Completed task is not overdue");
    task.Status = WorkTaskStatuses.InProgress;
    task.DueAt = DateTime.UtcNow.AddHours(7).AddMinutes(1);
    Check(!task.IsOverdue, "Future Vietnam-time deadline");

    var connectionString = Environment.GetEnvironmentVariable("SPRINT3_CHECKS_MYSQL");
    if (!string.IsNullOrWhiteSpace(connectionString))
        await CheckLocalDatabaseAsync(connectionString, storage);
}
finally
{
    Directory.Delete(storage.Root, recursive: true);
}

static async Task CheckLocalDatabaseAsync(string connectionString, IFileStorageService storage)
{
    var settings = new MySqlConnectionStringBuilder(connectionString);
    if (settings.Server is not ("localhost" or "127.0.0.1" or "::1"))
        throw new InvalidOperationException("The read-only checks require local MySQL.");
    settings.Pooling = false;
    await using var connection = new MySqlConnection(settings.ConnectionString);
    await connection.OpenAsync();
    await using (var command = connection.CreateCommand())
    {
        command.CommandText = "SET SESSION TRANSACTION READ ONLY";
        await command.ExecuteNonQueryAsync();
    }

    var services = new ServiceCollection();
    services.AddLogging();
    services.AddDbContext<ApplicationDbContext>(options => options.UseMySQL(connection));
    services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
    services.AddSingleton(storage);
    services.AddScoped<IUserScopeService, UserScopeService>();
    services.AddScoped<IWorkTaskService, WorkTaskService>();
    services.AddScoped<CampaignRulesService>();
    services.AddScoped<IProgressReportService, ProgressReportService>();
    await using var provider = services.BuildServiceProvider();
    await using var scope = provider.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var tasks = scope.ServiceProvider.GetRequiredService<IWorkTaskService>();
    var reports = scope.ServiceProvider.GetRequiredService<IProgressReportService>();

    Check(await db.Users.AnyAsync() && await db.Roles.AnyAsync() && await db.Campaigns.AnyAsync() &&
        await db.Faculties.AnyAsync() && await db.Majors.AnyAsync(), "Sprint 1 read-only EF smoke");
    var assignment = await db.StudentAssignments.AsNoTracking()
        .Include(a => a.StudentProfile).Include(a => a.LecturerProfile).OrderBy(a => a.Id).FirstAsync();
    var student = assignment.StudentProfile!.UserId;
    var lecturer = assignment.LecturerProfile!.UserId;
    var studentProfiles = new StudentProfileService(db, storage);
    var lecturerProfiles = new LecturerProfileService(db, scope.ServiceProvider.GetRequiredService<IUserScopeService>());
    Check(await studentProfiles.GetProfileViewModelByUserIdAsync(student) != null &&
        await lecturerProfiles.GetProfileViewModelByUserIdAsync(lecturer) != null,
        "Sprint 2 student and lecturer profile services");

    var studentList = await tasks.GetTaskListViewModelAsync(student, assignment.Id);
    var lecturerList = await reports.GetReportListViewModelAsync(lecturer, assignment.Id);
    var taskRows = await db.WorkTasks.AsNoTracking().Where(t => t.AssignmentId == assignment.Id).ToListAsync();
    var completedCount = taskRows.Count(t => t.Status == WorkTaskStatuses.Completed);
    var expected = taskRows.Count == 0 ? 0m :
        Math.Round(100m * completedCount / taskRows.Count, 2, MidpointRounding.AwayFromZero);
    Check(studentList?.Progress?.TotalTasks == taskRows.Count &&
        studentList.Progress.CompletedTasks == completedCount &&
        studentList.Progress.ProgressPercent == expected &&
        lecturerList?.Progress?.ProgressPercent == expected, "Sprint 3 services and live progress view agree");

    foreach (var task in taskRows)
    {
        var studentTask = await tasks.GetTaskDetailsAsync(student, task.Id);
        var lecturerTask = await tasks.GetTaskDetailsAsync(lecturer, task.Id);
        if (studentTask == null || studentTask.AllowedStatuses.Contains(WorkTaskStatuses.Completed) ||
            lecturerTask == null ||
            lecturerTask.AllowedStatuses.Contains(WorkTaskStatuses.Completed) != (task.Status == WorkTaskStatuses.PendingReview))
            throw new InvalidOperationException("Unexpected task permissions.");
    }
    Check(taskRows.Count > 0, "Student and assigned lecturer task permissions");

    foreach (var report in lecturerList!.Reports)
    {
        var lecturerReport = await reports.GetReportDetailsAsync(lecturer, report.Id);
        var studentReport = await reports.GetReportDetailsAsync(student, report.Id);
        if (lecturerReport?.CanReview != true || studentReport == null || studentReport.CanReview ||
            studentReport.CanEdit != (report.Status != ProgressReportStatuses.Approved))
            throw new InvalidOperationException("Unexpected report permissions.");
    }
    Check(lecturerList.Reports.Count > 0, "Student and assigned lecturer report permissions");
}

static byte[] Docx(string target, bool includeBody = true)
{
    using var data = new MemoryStream();
    using (var zip = new ZipArchive(data, ZipArchiveMode.Create, leaveOpen: true))
    {
        void Add(string name, string content)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(content);
        }
        Add("[Content_Types].xml", """
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
              <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
            </Types>
            """);
        Add("_rels/.rels", $"""
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="{target}"/>
            </Relationships>
            """);
        var body = includeBody ? "<w:body><w:p/></w:body>" : "";
        Add("word/document.xml", $"""
            <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">{body}</w:document>
            """);
    }
    return data.ToArray();
}

sealed class TemporaryStorage : IFileStorageService
{
    public string Root { get; } = Directory.CreateTempSubdirectory("sprint3-checks-").FullName;
    public string GetFullPath(string storageKey) => Path.Combine(Root, storageKey);
    public bool FileExists(string storageKey) => File.Exists(GetFullPath(storageKey));
    public bool DeleteFile(string storageKey)
    {
        File.Delete(GetFullPath(storageKey));
        return true;
    }
    public Task<(bool Success, string? StorageKey, string? ErrorMessage)> SaveFileAsync(IFormFile file, string subFolder) =>
        throw new NotSupportedException();
}
