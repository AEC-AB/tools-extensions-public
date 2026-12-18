namespace RevisionUpdater.Headless;

public record ElementReference(long Id, string UniqueId);

public static class ElementReferenceExtensions
{
    public static ElementReference ToElementReference(this Element element)
    {
        return new ElementReference(element.Id.ToLong(), element.UniqueId);
    }

    public static ElementId ToElementId(this ElementReference elementReference)
    {
        return elementReference.Id.ToElementId();
    }
}