namespace ElectricalSystemConnection.Enums;

public enum AddIndexType
{
    [Description("Do not add index")]
    DoNotAddIndex,
    [Description("Add index to members of a circuit")]
    AddIndexToElement,
    [Description("Combine all circuit numbers as index")]
    CombineCircuitNumbers
}