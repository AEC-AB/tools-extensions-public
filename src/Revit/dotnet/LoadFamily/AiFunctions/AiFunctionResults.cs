namespace LoadFamily;

public sealed record FamilyFile(
    [property: Description("Absolute path of the .rfa file.")] string Path,
    [property: Description("The family name Revit gives the file when it is loaded: the file name without extension.")] string FamilyName);

public sealed record LoadedFamily(
    [property: Description("The family name.")] string Name,
    [property: Description("The Revit category, for example \"Doors\". Null when the family has none.")] string? Category,
    [property: Description("The names of the family's types, sorted.")] string[] TypeNames);

public sealed record LoadResult(
    [property: Description("The path that was passed in.")] string Path,
    [property: Description("The family name taken from the file name.")] string FamilyName,
    [property: Description("What happened to this file.")] FamilyLoadStatus Status,
    [property: Description("Why the file was skipped or failed, and what to check. Null when it loaded.")] string? Reason);
