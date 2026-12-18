namespace DuplicateParameterValueCleaner;

internal class ResetDuplicatesOptions
{
    public required string? PriorityParameter { get; internal set; }
    public required List<string> PrioritySorting { get; internal set; }
    public required string? PreventResetParameter { get; internal set; }
    public required List<string> PreventResetValues { get; internal set; }
    public required Document Document { get; internal set; }
    public required InternalDefinition ParameterDefinition { get; internal set; }
    public required string ResetToValue { get; internal set; }
    public PrioritySortingType PrioritySortingType { get; internal set; }

}