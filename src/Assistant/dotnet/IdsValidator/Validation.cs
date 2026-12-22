
using System.IO;

using System.Security.Cryptography;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using IdsLib;
using IdsLib.IdsSchema.IdsNodes;
using IdsLib.SchemaProviders;
using Microsoft.Extensions.Logging;

namespace IdsValidator;

public sealed record Diagnostic(string Code, string Message);
public sealed class Finding
{
    public string Status { get; set; } = "";
    public string RuleId { get; set; } = "";
    public string Specification { get; set; } = "";
    public string Facet { get; set; } = "";
    public string? GlobalId { get; set; }
    public int? EntityLabel { get; set; }
    public string? IfcClass { get; set; }
    public object? Actual { get; set; }
    public object? Expected { get; set; }
    public string? ExpectedDescription { get; set; }
    public string Reason { get; set; } = "";
}
public sealed class ValidationReport
{
    public string FormatVersion { get; set; } = "1.0";
    public string Status { get; set; } = "technical_error";
    public bool Complete { get; set; }
    public DateTimeOffset StartedUtc { get; set; } = DateTimeOffset.UtcNow;
    public string IfcPath { get; set; } = "";
    public string IdsPath { get; set; } = "";
    public string? IdsVersion { get; set; }
    public string? IdsVersionSource { get; set; }
    public string? DeclaredSchemaLocation { get; set; }
    public string? DocumentRevision { get; set; }
    public string[] SupportedIdsVersions { get; set; } = ["1.0", "0.9.7", "0.9.6"];
    public string EvaluatedIdsVersion { get; set; } = "1.0";
    public string[] IdsConversions { get; set; } = [];
    public string[] IdsRequirementsNotEvaluated { get; set; } = [];
    public string[] IdsSpecificationsSkipped { get; set; } = [];
    public string[] IdsDataTypesNotEvaluated { get; set; } = [];
    public string? ConvertedIdsPath { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ConvertedIds { get; set; }
    public string? IfcSchema { get; set; }
    public object? Engine { get; set; }
    public string? IdsAuditStatus { get; set; }
    public string? IdsSha256Before { get; set; }
    public string? IdsSha256After { get; set; }
    public string? IfcSha256Before { get; set; }
    public string? IfcSha256After { get; set; }
    public string JsonPath { get; set; } = "";
    public string HtmlPath { get; set; } = "";
    public string MarkdownPath { get; set; } = "";
    public string? BcfPath { get; set; }
    public bool BcfSchemaValidated { get; set; }
    public int ElementsChecked { get; set; }
    public List<Finding> Findings { get; set; } = [];
    public List<JsonElement> Specifications { get; set; } = [];
    public List<Diagnostic> Errors { get; set; } = [];
    public List<Diagnostic> Warnings { get; set; } = [];
    public Finding[] Violations => Findings.Where(f => f.Status == "requirements_failed").ToArray();
    public int PassedChecks => Findings.Count(f => f.Status == "passed");
    public int FailedChecks => Violations.Length;
    public string[] Limitations { get; set; } = [
        "IDS 1.0 is the supported final standard. IDS 0.9.7 and 0.9.6 are converted to IDS 1.0 before evaluation. Other versions are rejected.",
        "Only requirements in the selected IDS are evaluated. No project filenames, classes, properties, tag patterns, MMI values, Reference View or extra delivery-quality rules are imposed.",
        "Source IDS text and model values are preserved. IFC schema metadata mismatches are reported without silently skipping specifications.",
        "Non-root resources may have no GlobalId; reports use their STEP ID. BCF topics never invent element identifiers. No geometric camera or snapshot is produced.",
        "Public conformance test results are evidence, not buildingSMART certification."
    ];
    public void Error(string code, string message) { Errors.Add(new(code, message)); Status = "technical_error"; Complete = false; }
}

public static class JsonConfig
{
    public static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, WriteIndented = true };
}

public static class ValidationService
{
    public static async Task<ValidationReport> ValidateAsync(string ifcPath, string idsPath, EngineSession engine, CancellationToken token)
    {
        var report = new ValidationReport { IfcPath = ifcPath, IdsPath = idsPath };
        string? temporaryIds = null;
        try
        {
            token.ThrowIfCancellationRequested();
            report.IfcPath = Path.GetFullPath(ifcPath); report.IdsPath = Path.GetFullPath(idsPath);
            if (!File.Exists(report.IdsPath)) { report.Error("IDS_FILE_MISSING", "Selected IDS file does not exist: " + report.IdsPath); return report; }
            report.IdsSha256Before = Hash(report.IdsPath);
            var document = DetectVersion(report);
            if (report.Errors.Count > 0) return report;
            var evaluatedIds = report.IdsPath;
            if (report.IdsVersion != "1.0")
            {
                var conversion = LegacyIds.Convert(document, report.IdsVersion!);
                if (conversion.Document is null)
                { report.Error("IDS_CONVERSION_FAILED", $"The IDS {report.IdsVersion} document could not be converted to IDS 1.0. " + string.Join("; ", conversion.Errors)); return report; }
                report.IdsConversions = conversion.Changes.ToArray();
                report.Warnings.Add(new("IDS_CONVERTED", $"IDS {report.IdsVersion} is a draft version. The requirements were converted to IDS 1.0 before evaluation, and the selected file was not changed. Changes: " + (conversion.Changes.Count == 0 ? "schema declaration only" : string.Join("; ", conversion.Changes)) + "."));
                if (conversion.Informational.Count > 0)
                {
                    report.IdsRequirementsNotEvaluated = conversion.Informational.ToArray();
                    report.Warnings.Add(new("IDS_OPTIONAL_NOT_EVALUATED", $"{conversion.Informational.Count} optional requirements were not evaluated. IDS {report.IdsVersion} defines them as information only, so they can never fail. See idsRequirementsNotEvaluated in report.json."));
                }
                report.IdsSpecificationsSkipped = conversion.SkippedSpecifications.ToArray();
                report.IdsDataTypesNotEvaluated = conversion.SkippedDataTypes.ToArray();
                if (conversion.SkippedSpecifications.Count > 0)
                    report.Warnings.Add(new("IDS_SPECIFICATION_NOT_EVALUATED", $"The IDS file contains {conversion.SkippedSpecifications.Count} specifications that cannot be evaluated. Ask the IDS author to correct them: " + string.Join("; ", conversion.SkippedSpecifications) + "."));
                if (conversion.SkippedDataTypes.Count > 0)
                    report.Warnings.Add(new("IDS_DATATYPE_NOT_EVALUATED", $"The IDS file contains {conversion.SkippedDataTypes.Count} requirements with an invalid data type. Only the presence of required properties was evaluated for these. Ask the IDS author to correct them. See idsDataTypesNotEvaluated in report.json."));
                evaluatedIds = temporaryIds = Path.Join(Path.GetTempPath(), "ids-validator-" + Guid.NewGuid().ToString("N") + ".ids");
                conversion.Document.Save(temporaryIds);
                report.ConvertedIds = File.ReadAllText(temporaryIds);
            }
            using (var stream = File.OpenRead(evaluatedIds))
            {
                var logger = new AuditLogger();
                var options = new SingleAuditOptions { IdsVersion = IdsVersion.Ids1_0, SchemaProvider = new FixedVersionSchemaProvider(IdsVersion.Ids1_0),
                    OmitIdsSchemaAudit = false, OmitIdsContentAudit = false, XmlWarningAction = AuditProcessOptions.XmlWarningBehaviour.ReportAsWarning };
                var result = Audit.Run(stream, options, logger);
                report.IdsAuditStatus = result.ToString();
                if (((int)result & ~256) != 0)
                { report.Error("IDS_AUDIT_FAILED", (temporaryIds is null ? "The IDS" : "The IDS converted to version 1.0") + " failed schema or semantic auditing: " + result + ". " + string.Join("; ", logger.Messages)); return report; }
                foreach (var message in logger.Warnings) report.Warnings.Add(new("IDS_AUDIT_WARNING", message));
            }
            if (!File.Exists(report.IfcPath)) { report.Error("IFC_FILE_MISSING", "Selected IFC file does not exist: " + report.IfcPath); return report; }
            report.IfcSha256Before = Hash(report.IfcPath);
            var evaluated = await engine.ValidateAsync(report.IfcPath, evaluatedIds, token);
            report.Status = evaluated.Status; report.Complete = evaluated.Complete; report.Engine = evaluated.Engine; report.IfcSchema = evaluated.IfcSchema;
            report.Findings = evaluated.Findings; report.Specifications = evaluated.Specifications; report.ElementsChecked = evaluated.ElementsChecked;
            if (report.IdsSpecificationsSkipped.Length > 0 || report.IdsDataTypesNotEvaluated.Length > 0)
            {
                // An incomplete check must never be presented as passed.
                report.Complete = false;
                if (report.Status == "passed") report.Status = "incomplete";
            }
            report.Errors.AddRange(evaluated.Errors); report.Warnings.AddRange(evaluated.Warnings);
        }
        catch (XmlException ex) { report.Error("IDS_XML_INVALID", ex.Message); }
        catch (IOException ex) { report.Error("IO_ERROR", ex.Message); }
        catch (UnauthorizedAccessException ex) { report.Error("ACCESS_DENIED", ex.Message); }
        catch (ArgumentException ex) { report.Error("INPUT_ERROR", ex.Message); }
        catch (JsonException ex) { report.Error("ENGINE_PROTOCOL_ERROR", ex.Message); }
        catch (Xbim.Common.Exceptions.XbimException ex) { report.Error("ENGINE_ERROR", ex.Message); }
        catch (FormatException ex) { report.Error("ENGINE_ERROR", ex.Message); }
        catch (InvalidOperationException ex) { report.Error("ENGINE_ERROR", ex.Message); }
        catch (NotSupportedException ex) { report.Error("ENGINE_ERROR", ex.Message); }
        finally
        {
            if (temporaryIds is not null) DeleteTemporary(temporaryIds, report);
            if (report.IdsSha256Before is not null) report.IdsSha256After = FinalHash(report.IdsPath, report);
            if (report.IfcSha256Before is not null) report.IfcSha256After = FinalHash(report.IfcPath, report);
            if (report.IdsSha256Before != report.IdsSha256After || report.IfcSha256Before != report.IfcSha256After)
                report.Error("INPUT_CHANGED", "An input file changed while validation was running.");
        }
        return report;
    }

    public static string Hash(string path) { using var stream = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(stream)); }

    private static string? FinalHash(string path, ValidationReport report)
    {
        try { return Hash(path); }
        catch (IOException ex) { report.Error("INPUT_INTEGRITY_ERROR", ex.Message); return null; }
        catch (UnauthorizedAccessException ex) { report.Error("INPUT_INTEGRITY_ERROR", ex.Message); return null; }
    }

    private static void DeleteTemporary(string path, ValidationReport report)
    {
        try { File.Delete(path); }
        catch (IOException ex) { report.Warnings.Add(new("TEMPORARY_FILE", ex.Message)); }
        catch (UnauthorizedAccessException ex) { report.Warnings.Add(new("TEMPORARY_FILE", ex.Message)); }
    }

    private static XDocument DetectVersion(ValidationReport report)
    {
        const string ns = "http://standards.buildingsmart.org/IDS";
        using var reader = XmlReader.Create(report.IdsPath, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 64 * 1024 * 1024 });
        var doc = XDocument.Load(reader);
        if (doc.Root?.Name != XName.Get("ids", ns)) { report.Error("IDS_DOCUMENT_EXPECTED", "Select an IDS requirements document with an ids root element, not an XSD schema."); return doc; }
        report.DocumentRevision = doc.Root.Element(XName.Get("info", ns))?.Element(XName.Get("version", ns))?.Value;
        var hint = (string?)doc.Root.Attribute(XName.Get("schemaLocation", "http://www.w3.org/2001/XMLSchema-instance"));
        report.DeclaredSchemaLocation = hint;
        var tokens = hint?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? [];
        var locations = tokens.Length % 2 != 0 ? [] : Enumerable.Range(0, tokens.Length / 2).Where(i => tokens[2 * i] == ns).Select(i => tokens[2 * i + 1]).ToArray();
        var declared = locations.Length == 1 ? DeclaredVersion(locations[0]) : null;
        if (declared is not null && report.SupportedIdsVersions.Contains(declared))
        { report.IdsVersion = declared; report.IdsVersionSource = "xsi:schemaLocation"; return doc; }
        // Draft files often carry missing or outdated schema names. Their syntax identifies them, but never overrides an explicit version.
        if (declared is null && LegacyIds.HasDraftSyntax(doc))
        {
            report.IdsVersion = "0.9.6"; report.IdsVersionSource = "inferred from document syntax";
            report.Warnings.Add(new("IDS_VERSION_INFERRED", "The schema declaration does not identify a version (" + (hint ?? "none") + "). The document uses IDS 0.9.6 syntax and is audited against the IDS 0.9.6 schema."));
        }
        else if (hint is null)
        { report.IdsVersion = "1.0"; report.IdsVersionSource = "inferred by schema validation"; report.Warnings.Add(new("IDS_VERSION_INFERRED", "No schemaLocation was declared. The document is validated against supported IDS 1.0. info/version is document metadata.")); }
        else if (tokens.Length % 2 != 0) report.Error("IDS_VERSION_AMBIGUOUS", "schemaLocation must contain namespace/location pairs.");
        else if (locations.Length != 1) report.Error("IDS_VERSION_AMBIGUOUS", "schemaLocation must declare exactly one IDS schema location.");
        else report.Error("IDS_VERSION_UNSUPPORTED", "Unsupported or unrecognised IDS schema declaration: " + locations[0] + ". Supported versions: " + string.Join(", ", report.SupportedIdsVersions) + ". No conversion or remote schema download was performed.");
        return doc;
    }

    /// <summary>Returns the version in a canonical buildingSMART schema location, or null when the location names no version.</summary>
    private static string? DeclaredVersion(string location)
    {
        if (!Uri.TryCreate(location, UriKind.Absolute, out var uri) || uri.Host != "standards.buildingsmart.org" || (uri.Scheme != "http" && uri.Scheme != "https") ||
            uri.Query.Length > 0 || uri.Fragment.Length > 0) return null;
        var match = System.Text.RegularExpressions.Regex.Match(uri.AbsolutePath, @"^/IDS/(\d+(?:\.\d+)+)/ids\.xsd$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        return !match.Success ? null : match.Groups[1].Value == "1.0.0" ? "1.0" : match.Groups[1].Value;
    }

    private sealed class AuditLogger : ILogger
    {
        public List<string> Messages { get; } = [];
        public List<string> Warnings { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => level >= LogLevel.Warning;
        public void Log<TState>(LogLevel level, EventId eventId, TState state, System.Exception? exception, Func<TState, System.Exception?, string> formatter)
        {
            if (!IsEnabled(level)) return;
            var message = formatter(state, exception);
            if (state is IEnumerable<KeyValuePair<string, object>> fields)
                message += " " + string.Join("; ", fields.Where(f => f.Key != "{OriginalFormat}").Select(f => f.Key + "=" + f.Value));
            Messages.Add(message); if (level == LogLevel.Warning) Warnings.Add(message);
        }
    }
}
