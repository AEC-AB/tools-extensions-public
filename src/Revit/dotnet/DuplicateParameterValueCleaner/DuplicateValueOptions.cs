namespace DuplicateParameterValueCleaner;

public record DuplicateValueOptions(Document Document, bool CaseSensitive, bool ResetDuplicates)
{
    public required IEnumerable<ElementId> Elements { get; set; }
    public required InternalDefinition ParameterDefinition { get; set; }
}