using RevisionUpdater.ParameterCache;
using RevisionUpdater.Statuses;
using Newtonsoft.Json.Linq;

namespace RevisionUpdater;

public record RegisterRevisionUpdaterArgs()
{
    public required InternalDefinition CommentsParameterDefinition { get; init; }
    public required List<InternalDefinition> RequiredParametersToMonitor { get; init; }
    public required List<InternalDefinition> OptionalParametersToMonitor { get; init; }
    public required List<string> RequiredStatusValues { get; init; }
    public required List<string> OptionalStatusValues { get; init; }

    public required ElementFilter ElementFilter { get; init; }
    public required InternalDefinition StatusParameterDefinition { get; init; }
    public required InternalDefinition DateParameterDefinition { get; init; }
    public required InternalDefinition ChangedDateParameterDefinition { get; init; }
    public required InternalDefinition? ChangedWeekParameterDefinition { get; init; }

    public required string? DefaultStatusValue { get; init; }
    public required string CommentsValue { get; init; }
    public required string? HelpUrl { get; init; }
    public required bool Pin { get; init; }
    public required List<SetStatus> Statuses { get; init; }

    public static RegisterRevisionUpdaterArgs Create(RevisionUpdaterArgs args, RevisionUpdaterContext context)
    {
        var document = context.Document;

        if (args.StatusParameterId is null || string.IsNullOrEmpty(args.StatusParameterId))
            throw new ConfigurationException("Status parameter was not selected");

        if (args.CommentsParameter is null || string.IsNullOrEmpty(args.CommentsParameter))
            throw new ConfigurationException("Comment parameter was not selected");

        if (args.DateParameterId is null || string.IsNullOrEmpty(args.DateParameterId))
            throw new ConfigurationException("Date parameter was not selected");

        if (args.ChangedDateParameterId is null || string.IsNullOrEmpty(args.ChangedDateParameterId))
            throw new ConfigurationException("Changed date parameter was not selected");

        var statusParameterDefinition = document.GetInternalDefinitionByIdOrName(args.StatusParameterId) ?? throw new ConfigurationException("Could not find status parameter in model");

        return new RegisterRevisionUpdaterArgs
        {
            CommentsValue = args.CommentsValue,
            HelpUrl = args.HelpUrl,

            StatusParameterDefinition = statusParameterDefinition,
            RequiredStatusValues = args.StatusValues,
            RequiredParametersToMonitor = GetInternalDefinitions(document, args.ParameterToMonitor, statusParameterDefinition) ?? throw new ConfigurationException("Could not find any required parameters to monitor in model"),
            OptionalStatusValues = args.OptionalStatusValues,
            OptionalParametersToMonitor = GetInternalDefinitions(document, args.OptionalParameterToMonitor, statusParameterDefinition) ?? [],
            DefaultStatusValue = args.DefaultStatusValue,
            ElementFilter = statusParameterDefinition.Id.CreateElementFilters(args.StatusValues, args.OptionalStatusValues),

            CommentsParameterDefinition = document.GetInternalDefinitionByIdOrName(args.CommentsParameter) ?? throw new ConfigurationException("Could not find comments parameter in model"),
            DateParameterDefinition = document.GetInternalDefinitionByIdOrName(args.DateParameterId) ?? throw new ConfigurationException("Could not find date parameter in model"),
            ChangedDateParameterDefinition = document.GetInternalDefinitionByIdOrName(args.ChangedDateParameterId) ?? throw new ConfigurationException("Could not find changed date parameter in model"),
            ChangedWeekParameterDefinition = string.IsNullOrWhiteSpace(args.ChangedWeekParameterId) ? null : document.GetInternalDefinitionByIdOrName(args.ChangedWeekParameterId!),

            Pin = args.Pin,
            Statuses = SetStatus.ToList(args.StatusValuesMap)
        };
    }

    private static List<InternalDefinition>? GetInternalDefinitions(Document document, List<string> parametersIdOrName, InternalDefinition statusParameterDefinition)
    {
        var result = new List<InternalDefinition>();

        foreach (var parameterIdOrName in parametersIdOrName)
        {
            // Temporary workaround: Assistant can pass serialized Key/DisplayText entries instead of parameter keys.
            // Remove this normalization once the Assistant fix is released and installed:
            // https://github.com/AEC-AB/tools/pull/1049
            var parameterKey = parameterIdOrName.TrimStart().StartsWith("{", StringComparison.Ordinal)
                ? JObject.Parse(parameterIdOrName).Value<string>("Key") ?? parameterIdOrName
                : parameterIdOrName;
            var parameterParts = parameterKey.Split(';');
            var count = parameterParts.Length;

            var parameterId = parameterParts[0];
            var internalDefinition = document.GetInternalDefinitionById(parameterId);

            EnsureDefinitionAdded(internalDefinition, result);

            if (count < 2)
                continue;

            var parameterName = parameterParts[1];
            var internalDefinitions = document.GetInternalDefinitionsByName(parameterName);

            EnsureDefinitionsAdded(internalDefinitions, result);
        }

        if (result.Count == 0)
            return null;

        return result;
    }

    private static void EnsureDefinitionsAdded(List<InternalDefinition>? internalDefinitions, List<InternalDefinition> result)
    {
        if (internalDefinitions is null)
            return;

        foreach (var internalDefinition in internalDefinitions)
            EnsureDefinitionAdded(internalDefinition, result);
    }

    private static void EnsureDefinitionAdded(InternalDefinition? internalDefinition, List<InternalDefinition> result)
    {
        if (internalDefinition is null)
            return;

        if (!result.Contains(internalDefinition))
            result.Add(internalDefinition);
    }

    public string? GetStatusValue(Element element)
    {
        using var statusParameter = element.get_Parameter(StatusParameterDefinition);
        var statusValue = statusParameter?.AsString();
        return statusValue;
    }
}
