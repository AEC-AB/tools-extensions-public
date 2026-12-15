namespace DuplicateParameterValueCleaner;

public class DuplicateParameterValueCleanerCommand : IRevitExtension<DuplicateParameterValueCleanerArgs>
{
    private readonly ModelHealthHelper _modelHealthController = new();

    public IExtensionResult Run(IRevitExtensionContext context, DuplicateParameterValueCleanerArgs Args, CancellationToken cancellationToken)
    {
        var document = context.UIApplication.ActiveUIDocument?.Document;

        if (document is null)
            return Result.Text.Failed("Revit has no active model open");

        if (string.IsNullOrWhiteSpace(Args.ParameterName))
            return Result.Text.Failed("Parameter name to check is required");

        if (Args.Elements is null)
            return Result.Text.Failed("No elements selected");

        var parameterDefinition = document.GetParameterDefinition(Args.ParameterName);


#if R2023_OR_GREATER
        Args.Elements.WherePasses(CreateFilter(parameterDefinition.Id, Args.ResetValue));
#endif

        var elements = Args.Elements.ToElementIds();

        var options = new DuplicateValueOptions(document, Args.CaseSensitive, Args.ResetDuplicates)
        {
            ParameterDefinition = parameterDefinition.GetDefinition(),
            Elements = elements
        };

        var result = _modelHealthController.CheckForDuplicateValues(options, Args.FailOnWarnings);

        using var transaction = new Transaction(document, "Reset duplicates");
        transaction.Start();

        try
        {
            if (Args.ResetDuplicates)
                _modelHealthController.ResetDuplicates(result, CreateResetDuplicatesOptions(document, Args, options.ParameterDefinition));

            transaction.Commit();
        }
        catch (InvalidOperationException e)
        {
            return Result.Text.Failed(e.Message);
        }

        if (!result.HasDuplicates())
            return result.ToExtensionResult();

        return result.ToExtensionResult();
    }

    private ResetDuplicatesOptions CreateResetDuplicatesOptions(Document document, DuplicateParameterValueCleanerArgs args, InternalDefinition parameterDefinition)
    {
        switch (args.PrioritySortingType)
        {
            case PrioritySortingType.ByParameterValue:
                if (string.IsNullOrWhiteSpace(args.PriorityParameter))
                    throw new InvalidOperationException("Priority parameter is required when resetting duplicates");
                if (args.PrioritySorting.Count == 0)
                    throw new InvalidOperationException("Priority sorting is required when resetting duplicates");
                break;
        }

        if (!string.IsNullOrWhiteSpace(args.PreventResetParameter) && args.PreventResetValues.Count == 0)
            throw new InvalidOperationException("Prevent reset values is required when prevent reset parameter is set");

        return new ResetDuplicatesOptions
        {
            PriorityParameter = args.PriorityParameter,
            PrioritySorting = args.PrioritySorting,
            PreventResetParameter = args.PreventResetParameter,
            PreventResetValues = args.PreventResetValues,
            ResetToValue = args.ResetValue,
            ParameterDefinition = parameterDefinition,
            Document = document,
            PrioritySortingType = args.PrioritySortingType
        };
    }

#if R2023_OR_GREATER
    private static LogicalAndFilter CreateFilter(ElementId parameterId, string resetValue)
    {
        var filters = new List<ElementFilter>();
        var hasValueParameterRule = ParameterFilterRuleFactory.CreateHasValueParameterRule(parameterId);
        filters.Add(new ElementParameterFilter(hasValueParameterRule));

        if (!string.IsNullOrWhiteSpace(resetValue))
        {
            var stringRule = ParameterFilterRuleFactory.CreateEqualsRule(parameterId, resetValue);
            filters.Add(new ElementParameterFilter(stringRule, true));
        }

        if (long.TryParse(resetValue, out var intResetValue))
        {
            var intRule = ParameterFilterRuleFactory.CreateEqualsRule(parameterId, (int)intResetValue);
            filters.Add(new ElementParameterFilter(intRule, true));
            var elementIdRule = ParameterFilterRuleFactory.CreateEqualsRule(parameterId, intResetValue.ToElementId());
            filters.Add(new ElementParameterFilter(elementIdRule, true));
        }

        if (double.TryParse(resetValue, out var doubleResetValue))
        {
            var doubleRule = ParameterFilterRuleFactory.CreateEqualsRule(parameterId, doubleResetValue, 1E-4);
            filters.Add(new ElementParameterFilter(doubleRule, true));
        }

        var filter = new LogicalAndFilter(filters);
        return filter;
    }
#endif

}
