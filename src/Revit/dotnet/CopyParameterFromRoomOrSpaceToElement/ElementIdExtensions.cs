namespace CopyParameterFromRoomOrSpaceToElement;

/// <summary>
/// Extension methods for ElementId to handle version differences.
/// In Revit 2024 and later, ElementId.Value returns a different type than earlier versions.
/// </summary>
public static class ElementIdExtensions
{
    /// <summary>
    /// Gets the numeric value of the ElementId as a float.
    /// Handles version differences between Revit versions.
    /// </summary>
    /// <param name="elementId">The ElementId</param>
    /// <returns>The numeric value as a float</returns>
    public static long GetValue(this ElementId elementId)
    {
#if R2024_OR_GREATER
        return elementId.Value;
#else
            return (long)elementId.IntegerValue;
#endif
    }

    public static ElementId ToElementId(this long value)
    {
#if R2024_OR_GREATER
        return new ElementId(value);
#else
        return new ElementId((int)value);
#endif
    }
}