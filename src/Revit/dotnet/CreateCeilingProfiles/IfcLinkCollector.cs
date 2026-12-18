using System.IO;

namespace CreateCeilingProfiles;

public sealed class IfcLinkCollector : IRevitAutoFillCollector<CreateCeilingProfilesArgs>
{
    internal static string? SourcePath(RevitLinkInstance link)
    {
        var type = (RevitLinkType)link.Document.GetElement(link.GetTypeId());
        using var conversion = type.GetConversionData();
        var path = conversion?.Path;
        return string.Equals(Path.GetExtension(path), ".ifc", StringComparison.OrdinalIgnoreCase) ? path : null;
    }

    public Dictionary<string, string> Get(UIApplication uiApplication, CreateCeilingProfilesArgs args)
    {
        var result = new Dictionary<string, string>();
        var doc = uiApplication.ActiveUIDocument?.Document;
        if (doc == null) return result;
        foreach (var link in new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>().OrderBy(l => l.Name))
            if (link.GetLinkDocument() != null && SourcePath(link) != null)
                result[link.UniqueId] = $"{link.Name} [instance {link.Id}]";
        return result;
    }
}

public sealed class GridImportCollector : IRevitAutoFillCollector<CreateCeilingProfilesArgs>
{
    internal static string Name(ImportInstance instance) => instance.Category?.Name ?? instance.Name;

    public Dictionary<string, string> Get(UIApplication uiApplication, CreateCeilingProfilesArgs args)
    {
        var result = new Dictionary<string, string>();
        var doc = uiApplication.ActiveUIDocument?.Document;
        if (doc == null) return result;
        // Revit may strip the file extension from both category and type names.
        // Offer Imported Categories; extraction validates the selected linework.
        foreach (var import in new FilteredElementCollector(doc).OfClass(typeof(ImportInstance)).Cast<ImportInstance>().OrderBy(Name))
            result[import.UniqueId] = $"{Name(import)} [{(import.IsLinked ? "link" : "import")} {import.Id}]";
        return result;
    }
}

public sealed class IfcStoreyCollector : IRevitAutoFillCollector<CreateCeilingProfilesArgs>
{
    public Dictionary<string, string> Get(UIApplication uiApplication, CreateCeilingProfilesArgs args)
    {
        var doc = uiApplication.ActiveUIDocument?.Document;
        if (doc == null || string.IsNullOrWhiteSpace(args.IfcLink)
            || doc.GetElement(args.IfcLink) is not RevitLinkInstance link || link.GetLinkDocument() == null) return new();
        var path = IfcLinkCollector.SourcePath(link);
        if (path == null) return new();
        if (!Path.IsPathRooted(path)) path = Path.Combine(Path.GetDirectoryName(doc.PathName) ?? string.Empty, path);
        if (!File.Exists(path)) throw new InvalidOperationException($"Cannot collect IFC storeys: the link's metadata source is unavailable: {path}");
        // Use the same canonical storey names accepted by generation. Converted IFC
        // documents can also contain template levels that are not IFC storeys.
        return IfcCeilingIndex.Read(path, CancellationToken.None).StoreyByGuid.Values
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(n => n, n => n);
    }
}

public sealed class GridLayerCollector : IRevitAutoFillCollector<CreateCeilingProfilesArgs>
{
    public Dictionary<string, string> Get(UIApplication uiApplication, CreateCeilingProfilesArgs args)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var doc = uiApplication.ActiveUIDocument?.Document;
        if (doc == null) return new();
        foreach (var id in args.GridImports ?? new())
        {
            if (string.IsNullOrWhiteSpace(id) || doc.GetElement(id) is not ImportInstance import) continue;
            var category = import.Category;
            if (category == null) continue;
            foreach (Category layer in category.SubCategories) names.Add(layer.Name);
        }
        // Category metadata avoids extracting potentially large DWG geometry just to populate the form.
        return names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToDictionary(n => n, n => n);
    }
}
