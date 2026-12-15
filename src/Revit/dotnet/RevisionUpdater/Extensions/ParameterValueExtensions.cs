namespace RevisionUpdater.Extensions;

public static class ParameterValueExtensions
{
    public static string? ToValueString(this Parameter parameter)
    {
        return parameter.StorageType switch
        {
            StorageType.String => parameter.AsString(),
            StorageType.Integer => parameter.AsInteger().ToString(),
            StorageType.Double => parameter.AsDouble().ToString(),
            StorageType.ElementId => parameter.AsElementId().ToLong().ToString(),
            StorageType.None => null,
            _ => throw new NotSupportedException($"Storage type {parameter.StorageType} is not supported.")
        };
    }
}
