namespace CreateCeilingProfiles;

internal sealed class HostProfileReference
{
    public ElementId ElementId { get; set; } = ElementId.InvalidElementId;
    public ElementId ReferenceElementId { get; set; } = ElementId.InvalidElementId;
    public string Signature { get; set; } = string.Empty;
}
