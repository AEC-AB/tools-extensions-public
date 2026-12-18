namespace RevisionUpdater.Extensions;

public static class UpdaterExtensions
{
    public static void AddParameterTrigger(this IUpdater updater, InternalDefinition internalDefinition, ElementFilter elementFilter, Document document)
    {
        var parameterChangeType = Element.GetChangeTypeParameter(internalDefinition.Id);
        UpdaterRegistry.AddTrigger(updater.GetUpdaterId(), document, elementFilter, parameterChangeType);
    }
}