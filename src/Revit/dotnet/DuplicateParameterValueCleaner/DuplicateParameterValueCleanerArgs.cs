namespace DuplicateParameterValueCleaner;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class DuplicateParameterValueCleanerArgs
{
    [Description("Elements")]
    [ControlData(ToolTip = """
    Select elements to check for duplicate values.
    Define a filter to select elements to check.
    You can configure the filter to select elements by a filter, by view or by selection.
    In addition, you can filter by category, parameter values.
    """)]
    public FilteredElementCollector? Elements { get; set; }

    [Description("Parameter name")]
    [ControlData(ToolTip = """
    Parameter name to check for duplicate values.
    The parameter must be a shared parameter or a project parameter.
    """)]
    [CustomRevitAutoFill(typeof(ParameterAutoFill))]
    public string? ParameterName { get; set; }

    [Description("Case sensitive")]
    [ControlData(ToolTip = "Check using case sensitive values")]
    public bool CaseSensitive { get; set; }

    [Description("Reset duplicates")]
    public bool ResetDuplicates { get; set; }

    [Description("Reset to value")]
    [ControlData(ToolTip = """
    Set the value to reset to.
    If the parameter is a text parameter the value must be a string.
    If the parameter is a number parameter the value must be a number.
    """)]
    public string ResetValue { get; set; } = string.Empty;

    [Description("Fail on warnings")]
    [ControlData(ToolTip = """
    If duplicate values was found and this is checked the result will be failed.
    Use this option for example on sending e-mail on warnings.
    """)]
    public bool FailOnWarnings { get; set; }

    [Description("Priority sorting")]
    [ControlData(ToolTip = """
    How to prioritize the reset:
    - By Element Id: The element with the lowest element id is kept
    - By Parameter Value: The element with the highest value in the selected parameter is kept
    """)]
    public PrioritySortingType PrioritySortingType { get; set; }

    [Description("Priority parameter")]
    [ControlData(ToolTip = """
    Selected parameter is used to prioritize reset.
    Set a parameter and define order in the priority sorting list.
    """)]
    [CustomRevitAutoFill(typeof(ParameterAutoFill))]
    public string? PriorityParameter { get; set; }

    [Description("Priority sorting")]
    [ControlData(ToolTip = """
    Use the list define the order of the priority sorting.
    The first element in the list is the highest priority and will be kept.
    For example this list can be used to keep the element with the highest level of maturity.
    """)]
    public List<string> PrioritySorting { get; set; } = [];

    [Description("Prevent reset parameter")]
    [ControlData(ToolTip = """
    Selected parameter is used to prevent reset.
    Set a parameter and define values in the prevent reset values list.
    """)]
    [CustomRevitAutoFill(typeof(ParameterAutoFill))]
    public string? PreventResetParameter { get; set; }

    [Description("Prevent reset values")]
    [ControlData(ToolTip = """
    Use this list to prevent reset for elements with these values.
    If a element has a value in this list it will not be reset.
    """)]
    public List<string> PreventResetValues { get; set; } = [];
}

public class ParameterAutoFill : IRevitAutoFillCollector<DuplicateParameterValueCleanerArgs>
{
    private static ParameterAutoFillCache _cache = new();

    public Dictionary<string, string> Get(UIApplication uiApplication, DuplicateParameterValueCleanerArgs args)
    {
        var document = uiApplication.ActiveUIDocument?.Document;

        if (document == null)
            return [];

        // Get parameters for the current document from cache or collect them
        var documentId = document.GetHashCode().ToString();
        if (!_cache.IsExpired(documentId))
            return _cache.GetParameters(documentId);

        using var collection = document.GetParameterDefinitionsCollector();
        using var iterator = collection.GetElementIterator();

        var parameters = new Dictionary<string, string>();
        while (iterator.MoveNext())
        {
            if (iterator.Current is not ParameterElement parameter)
                continue;

            parameters.Add(parameter.Id.GetValue().ToString(), parameter.Name);
        }

        // Store in cache with document ID
        _cache.StoreParameters(documentId, parameters);
        return parameters;
    }
}

internal class ParameterAutoFillCache
{
    // Dictionary to store parameters by document ID
    private readonly Dictionary<string, CacheEntry> _documentParameters = [];

    // Get parameters for a specific document
    public Dictionary<string, string> GetParameters(string documentId)
    {
        if (_documentParameters.TryGetValue(documentId, out var cacheEntry))
            return cacheEntry.Parameters;

        return [];
    }

    // Store parameters for a specific document
    public void StoreParameters(string documentId, Dictionary<string, string> parameters)
    {
        _documentParameters[documentId] = new CacheEntry(parameters);
    }

    // Check if cache for specific document is expired
    public bool IsExpired(string documentId)
    {
        if (!_documentParameters.TryGetValue(documentId, out var cacheEntry))
            return true;

        // Cache expires after 5 minutes
        return cacheEntry.DateTime.AddMinutes(5) < DateTime.Now || cacheEntry.Parameters.Count == 0;
    }

    // Clear all cached parameters
    public void Clear()
    {
        _documentParameters.Clear();
    }

    // Inner class to store cache entry with timestamp
    private class CacheEntry
    {
        public DateTime DateTime { get; } = DateTime.Now;
        public Dictionary<string, string> Parameters { get; }

        public CacheEntry(Dictionary<string, string> parameters)
        {
            Parameters = parameters;
        }
    }
}

public enum PrioritySortingType
{
    [Description("By element id")]
    ByElementId,
    [Description("By parameter value")]
    ByParameterValue
}