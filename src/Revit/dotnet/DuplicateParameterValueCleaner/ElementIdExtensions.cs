namespace DuplicateParameterValueCleaner;

public static class ElementIdExtensions
{
        public static long GetValue(this ElementId elementId)
    {
#if R2024_OR_GREATER
         return elementId.Value;
#else
        return elementId.IntegerValue;
#endif
    }

    public static ElementId ToElementId(this long elementId)
    {
#if R2024_OR_GREATER
         return new ElementId(elementId);
#else
        return new ElementId((int)elementId);
#endif
    }

    public static ElementId ToElementId(this int elementId)
    {
#if R2024_OR_GREATER
         return new ElementId((long)elementId);
#else
        return new ElementId(elementId);
#endif
    }
}
