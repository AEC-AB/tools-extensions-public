namespace LinkAdder;

internal sealed class SharedLocationAutoFillCollector : IRevitAutoFillCollector<LinkAdderArgs>
{
    public Dictionary<string, string> Get(UIApplication uiApplication, LinkAdderArgs args)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var document = uiApplication.ActiveUIDocument?.Document;

        if (document is null)
            return result;

        foreach (var location in document.ProjectLocations
                     .Cast<ProjectLocation>()
                     .OrderBy(location => location.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(location.Name))
                result[location.Name] = location.Name;
        }

        return result;
    }
}
