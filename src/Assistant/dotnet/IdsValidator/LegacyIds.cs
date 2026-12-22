using System.IO;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace IdsValidator;

/// <summary>Converts supported IDS drafts to IDS 1.0 in memory. Constructs without an exact IDS 1.0 equivalent are errors, and unusable parts are reported as not evaluated, never approximated.</summary>
internal static class LegacyIds
{
    internal const string CurrentLocation = "http://standards.buildingsmart.org/IDS http://standards.buildingsmart.org/IDS/1.0/ids.xsd";
    private const string XsdNamespace = "http://www.w3.org/2001/XMLSchema";
    private static readonly XNamespace Ids = "http://standards.buildingsmart.org/IDS";
    private static readonly XNamespace Xs = XsdNamespace;
    private static readonly XName SchemaLocation = XName.Get("schemaLocation", "http://www.w3.org/2001/XMLSchema-instance");

    internal sealed record Conversion(XDocument? Document, List<string> Changes, List<string> Informational, List<string> SkippedSpecifications, List<string> SkippedDataTypes, List<string> Errors);

    /// <summary>True when the document contains syntax that exists in IDS 0.9.6 but not in IDS 1.0.</summary>
    internal static bool HasDraftSyntax(XDocument document) =>
        document.Descendants(Ids + "property").Any(p => p.Attribute("datatype") is not null || p.Element(Ids + "name") is not null) ||
        document.Descendants(Ids + "specification").Any(HasOccurs) ||
        document.Descendants(Ids + "requirements").Elements().Any(HasOccurs);

    internal static Conversion Convert(XDocument source, string version)
    {
        var errors = new List<string>();
        var informational = new List<string>();
        var skippedSpecifications = new List<string>();
        var skippedDataTypes = new List<string>();
        var changes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        void Changed(string description) => changes[description] = changes.GetValueOrDefault(description) + 1;
        var document = new XDocument(source);
        var draft = version == "0.9.6";

        // buildingSMART's own 0.9.6 examples use mixed-case relations, and occurrence limits on attributes, which the draft schema omits.
        if (draft)
            foreach (var relation in document.Descendants(Ids + "partOf").Select(p => p.Attribute("relation")).OfType<XAttribute>())
                relation.Value = relation.Value.Trim().ToUpperInvariant();
        var auditCopy = new XDocument(document);
        if (draft)
            foreach (var attribute in auditCopy.Descendants(Ids + "requirements").Elements(Ids + "attribute"))
            { attribute.Attribute("minOccurs")?.Remove(); attribute.Attribute("maxOccurs")?.Remove(); }
        auditCopy.Validate(Schemas(version), (_, e) => { if (e.Severity == XmlSeverityType.Error) errors.Add(e.Message); });
        if (errors.Count > 0) return new(null, [], [], [], [], errors);

        foreach (var specification in document.Descendants(Ids + "specification").ToArray())
        {
            var name = (string?)specification.Attribute("name") ?? "(unnamed)";
            var versions = ((string?)specification.Attribute("ifcVersion") ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (versions.Contains("IFC4X3"))
            {
                specification.SetAttributeValue("ifcVersion", string.Join(' ', versions.Select(v => v == "IFC4X3" ? "IFC4X3_ADD2" : v).Distinct()));
                Changed("ifcVersion IFC4X3 renamed to IFC4X3_ADD2");
            }
            if (!draft) continue;

            var applicability = specification.Element(Ids + "applicability")!;
            if (UnusableReason(specification, applicability) is { } reason)
            { skippedSpecifications.Add($"{name}: {reason}"); specification.Remove(); continue; }
            var cardinality = Cardinality(specification);
            if (cardinality is null) errors.Add($"Specification '{name}': occurrence limits {Occurs(specification)} have no IDS 1.0 equivalent.");
            RemoveOccurs(specification);
            applicability.SetAttributeValue("minOccurs", cardinality == "required" ? "1" : "0");
            applicability.SetAttributeValue("maxOccurs", cardinality == "prohibited" ? "0" : "unbounded");
            Changed("specification occurrence moved to applicability");

            foreach (var facet in specification.Element(Ids + "requirements")?.Elements().ToArray() ?? [])
            {
                if (facet.Name == Ids + "entity") continue;
                var required = Cardinality(facet);
                if (required is null) errors.Add($"Specification '{name}': {facet.Name.LocalName} occurrence limits {Occurs(facet)} have no IDS 1.0 equivalent.");
                RemoveOccurs(facet);
                if (required == "optional")
                {
                    // In the draft an optional requirement is information only and passes regardless of outcome. IDS 1.0 "optional" can fail.
                    informational.Add($"{name}: {Describe(facet)}");
                    facet.Remove();
                    continue;
                }
                if (HasInvalidDataType(facet))
                {
                    // Without its data type a required property can still be checked for presence, but IDS 1.0 allows no value constraint without one. A prohibited one would forbid too much.
                    var checkedAs = required == "prohibited" ? "requirement not evaluated" : facet.Element(Ids + "value") is null ? "only presence evaluated" : "only presence evaluated, not the required value";
                    skippedDataTypes.Add($"{name}: {Describe(facet)} has invalid data type '{(string?)facet.Attribute("datatype")}', {checkedAs}");
                    if (required == "prohibited") { facet.Remove(); continue; }
                    facet.Element(Ids + "value")?.Remove();
                    facet.SetAttributeValue("datatype", "");
                }
                facet.SetAttributeValue("cardinality", required);
                Changed("requirement occurrence replaced by cardinality");
            }
            var requirements = specification.Element(Ids + "requirements");
            if (cardinality == "prohibited" && requirements is not null) MergeProhibited(name, applicability, requirements, errors, Changed);
            if (requirements is not null && !requirements.HasElements) requirements.Remove();
            foreach (var property in specification.Descendants(Ids + "property"))
            {
                property.Element(Ids + "name")!.Name = Ids + "baseName";
                var dataType = property.Attribute("datatype")!;
                var value = dataType.Value.Trim().ToUpperInvariant();
                dataType.Remove();
                if (value.Length > 0) property.SetAttributeValue("dataType", value);
                Changed("property name and datatype renamed to baseName and dataType");
            }
            foreach (var classification in specification.Descendants(Ids + "classification").Where(c => c.Element(Ids + "system") is null))
            {
                classification.Add(new XElement(Ids + "system", new XElement(Xs + "restriction", new XAttribute("base", "xs:string"),
                    new XAttribute(XNamespace.Xmlns + "xs", XsdNamespace), new XElement(Xs + "pattern", new XAttribute("value", ".+")))));
                Changed("classification without system set to accept any system");
            }
            foreach (var partOf in specification.Descendants(Ids + "partOf"))
                if ((string?)partOf.Attribute("relation") is "IFCRELVOIDSELEMENT" or "IFCRELFILLSELEMENT")
                    errors.Add($"Specification '{name}': partOf relation {(string?)partOf.Attribute("relation")} is only available as a combined void and fill relation in IDS 1.0.");
        }
        if (errors.Count == 0 && !document.Descendants(Ids + "specification").Any())
            errors.Add("No specification can be evaluated. " + string.Join("; ", skippedSpecifications));
        document.Root!.SetAttributeValue(SchemaLocation, CurrentLocation);
        return errors.Count > 0 ? new(null, [], [], [], [], errors)
            : new(document, changes.Select(c => $"{c.Key} ({c.Value})").ToList(), informational, skippedSpecifications, skippedDataTypes, errors);
    }

    // Exporters write placeholders such as "[unit error]", which the draft schema accepts. Misspelled but well-formed names are left to the audit.
    private static bool HasInvalidDataType(XElement facet) =>
        ((string?)facet.Attribute("datatype"))?.Trim() is { Length: > 0 } value && !value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    // Dropping a data type here would select or forbid more elements than the author intended.
    private static string? UnusableReason(XElement specification, XElement applicability)
    {
        if (!applicability.HasElements) return "the applicability is empty, so it does not say which elements it applies to";
        var selecting = applicability.Elements();
        if (Cardinality(specification) == "prohibited") selecting = selecting.Concat(specification.Element(Ids + "requirements")?.Elements().Where(f => Cardinality(f) != "optional") ?? []);
        return selecting.FirstOrDefault(HasInvalidDataType) is { } facet
            ? $"{Describe(facet)} selects elements by invalid data type '{(string?)facet.Attribute("datatype")}'" : null;
    }

    // A prohibited draft specification fails when an element meets the applicability and every requirement.
    // IDS 1.0 allows no requirements there, so the required facets become part of the prohibited applicability.
    private static void MergeProhibited(string name, XElement applicability, XElement requirements, List<string> errors, Action<string> changed)
    {
        foreach (var facet in requirements.Elements().ToArray())
        {
            if ((string?)facet.Attribute("cardinality") == "prohibited")
            { errors.Add($"Specification '{name}': a prohibited requirement in a prohibited specification has no IDS 1.0 equivalent."); continue; }
            if (facet.Name == Ids + "entity" && applicability.Element(Ids + "entity") is not null)
            { errors.Add($"Specification '{name}': an entity requirement in a prohibited specification that already selects an entity has no IDS 1.0 equivalent."); continue; }
            facet.Remove();
            foreach (var attribute in new[] { "cardinality", "uri", "instructions" }) facet.Attribute(attribute)?.Remove();
            applicability.Add(facet);
            changed("requirement in prohibited specification moved to applicability");
        }
        string[] order = ["entity", "partOf", "classification", "attribute", "property", "material"];
        applicability.ReplaceNodes(applicability.Elements().OrderBy(e => Array.IndexOf(order, e.Name.LocalName)).ToArray());
    }

    private static string Describe(XElement facet)
    {
        var parts = new[] { "propertySet", "name", "system", "entity" }.Select(n => facet.Element(Ids + n)?.Value.Trim()).Where(v => !string.IsNullOrEmpty(v));
        return (facet.Name.LocalName + " " + string.Join('.', parts)).Trim();
    }

    // The draft uses xs:occurs, where an omitted limit is 1. Requirements are met per element, so 1 and unbounded are equivalent upper limits.
    private static string? Cardinality(XElement element) => ((string?)element.Attribute("minOccurs") ?? "1", (string?)element.Attribute("maxOccurs") ?? "1") switch
    {
        ("0", "0") => "prohibited",
        ("0", "1" or "unbounded") => "optional",
        ("1", "1" or "unbounded") => "required",
        _ => null
    };
    private static bool HasOccurs(XElement e) => e.Attribute("minOccurs") is not null || e.Attribute("maxOccurs") is not null;
    private static string Occurs(XElement e) => $"{(string?)e.Attribute("minOccurs") ?? "1"}..{(string?)e.Attribute("maxOccurs") ?? "1"}";
    private static void RemoveOccurs(XElement e) { e.Attribute("minOccurs")?.Remove(); e.Attribute("maxOccurs")?.Remove(); }

    private static XmlSchemaSet Schemas(string version)
    {
        // No resolver: schemas come only from embedded resources, never from the network.
        var schemas = new XmlSchemaSet { XmlResolver = null };
        var library = typeof(IdsLib.Audit).Assembly;
        const string prefix = "IdsLib.Resources.XsdSchemas.";
        Add(schemas, library, prefix + "xml.xsd");
        Add(schemas, library, prefix + "xsdschema.xsd");
        if (version == "0.9.6") Add(schemas, typeof(LegacyIds).Assembly, typeof(LegacyIds).Assembly.GetManifestResourceNames().Single(n => n.EndsWith("ids-0.9.6.xsd", StringComparison.Ordinal)));
        else Add(schemas, library, prefix + "ids097.xsd");
        schemas.Compile();
        return schemas;
    }

    private static void Add(XmlSchemaSet schemas, System.Reflection.Assembly assembly, string resource)
    {
        using var stream = assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException("Embedded schema is missing: " + resource);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null });
        schemas.Add(null, reader);
    }
}
