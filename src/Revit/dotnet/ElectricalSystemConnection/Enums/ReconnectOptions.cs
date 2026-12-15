namespace ElectricalSystemConnection.Enums;

public enum ReconnectOptions
{
    [Description("Ignore Elements With Systems")]
    IgnoreElementsWithSystems = 0,
    [Description("Create New System")]
    CreateNewSystem = 1,
    [Description("Include In Existing System")]
    IncludeInExsistingSystem = 2
}