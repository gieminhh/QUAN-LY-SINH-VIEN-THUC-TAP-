using System.IO.Compression;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.Services;

internal static class ReportFiles
{
    public static (string Name, string ContentType) Validate(IFormFile file)
    {
        if (file.Length == 0) throw new InvalidDataException("Tệp đính kèm rỗng.");
        if (file.Length > 15 * 1024 * 1024)
            throw new InvalidDataException("Dung lượng tệp đính kèm tối đa 15 MB.");

        var name = Path.GetFileName(file.FileName.Replace('\\', '/')).Trim();
        if (name.Length is 0 or > 255 || name.Any(char.IsControl) ||
            name.IndexOfAny(['<', '>', ':', '"', '|', '?', '*']) >= 0 ||
            string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(name)))
            throw new InvalidDataException("Tên tệp đính kèm không hợp lệ.");

        var extension = Path.GetExtension(name).ToLowerInvariant();
        using var stream = file.OpenReadStream();
        if (extension == ".pdf" && IsPdf(stream, file.Length)) return (name, ReportAttachmentContentTypes.Pdf);
        if (extension == ".docx" && IsDocx(stream)) return (name, ReportAttachmentContentTypes.WordDocx);

        throw new InvalidDataException("Chỉ chấp nhận tệp PDF hoặc DOCX có nội dung đúng định dạng.");
    }

    private static bool IsPdf(Stream stream, long length)
    {
        if (length < 14) return false;
        Span<byte> header = stackalloc byte[8];
        stream.ReadExactly(header);
        if (!header[..5].SequenceEqual("%PDF-"u8) || header[5] is not ((byte)'1' or (byte)'2') ||
            header[6] != '.' || header[7] is < (byte)'0' or > (byte)'9') return false;

        var tailLength = (int)Math.Min(length, 1024);
        Span<byte> tail = stackalloc byte[tailLength];
        stream.Seek(-tailLength, SeekOrigin.End);
        stream.ReadExactly(tail);
        var end = tailLength;
        while (end > 0 && tail[end - 1] is 0 or 9 or 10 or 12 or 13 or 32) end--;
        if (!tail[..end].EndsWith("%%EOF"u8)) return false;
        var marker = tail[..(end - 5)].LastIndexOf("startxref"u8);
        if (marker < 0 ||
            !long.TryParse(Encoding.ASCII.GetString(tail[(marker + 9)..(end - 5)]),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var offset) ||
            offset < header.Length || offset >= length - tailLength + marker)
            return false;

        stream.Position = offset;
        var crossReference = new byte[(int)Math.Min(length - offset, 8192)];
        stream.ReadExactly(crossReference);
        var section = Encoding.ASCII.GetString(crossReference);
        return Regex.IsMatch(section, @"\Axref\s+\d+\s+\d+\s+\d{10} \d{5} [fn]\s") ||
            Regex.IsMatch(section, @"\A\d+\s+\d+\s+obj\s*<<[^\x00]*?/Type\s*/XRef\b");
    }

    private static bool IsDocx(Stream stream)
    {
        try
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            if (archive.Entries.Count > 10_000 ||
                archive.Entries.Sum(e => (decimal)e.Length) > 100 * 1024 * 1024 ||
                archive.Entries.Any(e => e.FullName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)))
                return false;

            var types = archive.GetEntry("[Content_Types].xml");
            var document = archive.GetEntry("word/document.xml");
            var relationships = archive.GetEntry("_rels/.rels");
            if (types == null || document == null || relationships == null ||
                archive.Entries.Count(e => e.FullName is "word/document.xml" or "[Content_Types].xml" or "_rels/.rels") != 3 ||
                !LinksToDocument(relationships))
                return false;

            using var typeReader = OpenXml(types);
            var typeNamespace = "http://schemas.openxmlformats.org/package/2006/content-types";
            if (typeReader.MoveToContent() != XmlNodeType.Element ||
                typeReader.LocalName != "Types" || typeReader.NamespaceURI != typeNamespace)
                return false;
            var declaresWordDocument = false;
            while (typeReader.Read())
            {
                if (typeReader.NodeType == XmlNodeType.Element && typeReader.LocalName == "Override" &&
                    typeReader.NamespaceURI == typeNamespace &&
                    typeReader.GetAttribute("PartName") == "/word/document.xml" &&
                    typeReader.GetAttribute("ContentType") ==
                        "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml")
                    declaresWordDocument = true;
            }

            using var documentReader = OpenXml(document);
            if (!declaresWordDocument || documentReader.MoveToContent() != XmlNodeType.Element ||
                documentReader.LocalName != "document" ||
                documentReader.NamespaceURI is not ("http://schemas.openxmlformats.org/wordprocessingml/2006/main"
                    or "http://purl.oclc.org/ooxml/wordprocessingml/main")) return false;
            var wordNamespace = documentReader.NamespaceURI;
            var bodies = 0;
            while (documentReader.Read())
            {
                if (documentReader.NodeType == XmlNodeType.Element && documentReader.Depth == 1 &&
                    documentReader.LocalName == "body" && documentReader.NamespaceURI == wordNamespace)
                    bodies++;
            }
            return bodies == 1;
        }
        catch (Exception ex) when (ex is InvalidDataException or XmlException or NotSupportedException)
        {
            return false;
        }
    }

    private static bool LinksToDocument(ZipArchiveEntry entry)
    {
        const string packageNamespace = "http://schemas.openxmlformats.org/package/2006/relationships";
        using var reader = OpenXml(entry);
        if (reader.MoveToContent() != XmlNodeType.Element ||
            reader.LocalName != "Relationships" || reader.NamespaceURI != packageNamespace)
            return false;

        var documentLinks = 0;
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element || reader.Depth != 1 ||
                reader.LocalName != "Relationship" || reader.NamespaceURI != packageNamespace ||
                reader.GetAttribute("Type") is not
                    ("http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" or
                     "http://purl.oclc.org/ooxml/officeDocument/relationships/officeDocument"))
                continue;

            if (reader.GetAttribute("TargetMode") is not (null or "Internal") ||
                reader.GetAttribute("Target") is not ("word/document.xml" or "/word/document.xml"))
                return false;
            documentLinks++;
        }
        return documentLinks == 1;
    }

    private static XmlReader OpenXml(ZipArchiveEntry entry) => XmlReader.Create(entry.Open(),
        new XmlReaderSettings { CloseInput = true, DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 32 * 1024 * 1024 });

    public static async Task<string> SaveAsync(IFileStorageService storage, IFormFile file, string contentType)
    {
        var extension = contentType == ReportAttachmentContentTypes.Pdf ? ".pdf" : ".docx";
        var key = $"Reports/{Guid.NewGuid():N}{extension}";
        var path = storage.GetFullPath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var created = false;
        try
        {
            await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            created = true;
            await file.CopyToAsync(stream);
            if (stream.Length != file.Length) throw new IOException("Incomplete report attachment.");
            return key;
        }
        catch
        {
            if (created) storage.DeleteFile(key);
            throw;
        }
    }

    public static string? GetDownloadPath(IFileStorageService storage, ReportAttachment attachment)
    {
        var key = attachment.StorageKey.Replace('\\', '/');
        if (!key.StartsWith("Reports/", StringComparison.Ordinal)) return null;
        var name = key["Reports/".Length..];
        if (name.Contains('/') || name.Contains(':') || name.Length < 36 ||
            !Guid.TryParseExact(name[..32], "N", out _) || name[32] is not ('.' or '_'))
            return null;
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if ((extension, attachment.ContentType) is not ((".pdf", ReportAttachmentContentTypes.Pdf)
            or (".docx", ReportAttachmentContentTypes.WordDocx))) return null;
        var path = storage.GetFullPath(key);
        return File.Exists(path) ? path : null;
    }

    // Archive the current persisted content before replacing it. The committed row's version
    // is the visibility cutoff, so a rejected edit cannot appear as a new report version.
    public static async Task ArchiveAsync(IFileStorageService storage, ProgressReport report)
    {
        var directory = GetArchiveDirectory(storage, report.Id);
        var target = Path.Combine(directory, $"{report.UpdatedAt.Ticks}.json");
        Directory.CreateDirectory(directory);
        if (File.Exists(target)) return;

        var snapshot = new ProgressReportVersion(report.UpdatedAt, report.Status, report.MilestoneId,
            report.Title, report.PeriodStart, report.PeriodEnd, report.WorkDone, report.ResultSummary,
            report.Difficulties, report.NextPlan, report.Attachments.Select(a => a.Id).Order().ToArray(), report.MentorStatus);
        var pending = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(pending, FileMode.CreateNew))
            {
                await JsonSerializer.SerializeAsync(stream, snapshot);
                stream.Flush(flushToDisk: true);
            }
            try { File.Move(pending, target); }
            catch (IOException) when (File.Exists(target)) { }
        }
        finally
        {
            File.Delete(pending);
        }
    }

    public static async Task<List<ProgressReportVersion>> ReadVersionsAsync(IFileStorageService storage, ProgressReport report)
    {
        var directory = GetArchiveDirectory(storage, report.Id);
        var versions = new List<ProgressReportVersion>();
        if (!Directory.Exists(directory)) return versions;

        foreach (var path in Directory.EnumerateFiles(directory, "*.json"))
        {
            if (!long.TryParse(Path.GetFileNameWithoutExtension(path), out var ticks) || ticks >= report.UpdatedAt.Ticks)
                continue;

            await using var stream = File.OpenRead(path);
            var version = await JsonSerializer.DeserializeAsync<ProgressReportVersion>(stream);
            if (version != null) versions.Add(version);
        }

        return versions.OrderByDescending(v => v.UpdatedAt).ToList();
    }

    private static string GetArchiveDirectory(IFileStorageService storage, ulong reportId) =>
        Path.GetDirectoryName(storage.GetFullPath($"ReportVersions/{reportId}/archive.json"))!;
}
