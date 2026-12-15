using CW.Assistant.Extensions.Contracts.Upgrade;

namespace CreateCeilingProfiles;

/// <summary>Stored args before versioning, including unpublished nested settings.</summary>
[ArgsVersion(1)]
public sealed class CreateCeilingProfilesArgsV1
{
    public SelectMode Mode { get; set; }
    public string Profile { get; set; } = string.Empty;
    public List<string> ParametersToCopy { get; set; } = new();
    public bool Delete { get; set; }
    private double additionalTop;
    private double additionalBottom;
    public double AdditionalTop
    {
        get => additionalTop;
        set { additionalTop = value; HasLegacyAllowances = true; }
    }
    public double AdditionalBottom
    {
        get => additionalBottom;
        set { additionalBottom = value; HasLegacyAllowances = true; }
    }
    internal bool HasLegacyAllowances { get; private set; }

    private bool useFamily;
    public bool UseFamily
    {
        get => useFamily;
        set { useFamily = value; HasUseFamily = true; }
    }
    internal bool HasUseFamily { get; private set; }
    public ProfileAllowances? Allowances { get; set; }
    public PlateSettings? Plates { get; set; }
    public Dictionary<Document, FilteredElementCollector>? Filter { get; set; }
    public IfcDwgSettings? IfcDwg { get; set; }
}

public sealed class ArgsUpgrade : IArgsUpgrade<CreateCeilingProfilesArgsV1, CreateCeilingProfilesArgs>
{
    public CreateCeilingProfilesArgs Upgrade(CreateCeilingProfilesArgsV1 previousVersion) => new()
    {
        Mode = previousVersion.Mode,
        Profile = previousVersion.Profile,
        UseFamily = previousVersion.HasUseFamily ? previousVersion.UseFamily : !DefaultProfile.IsSelected(previousVersion.Profile),
        ParametersToCopy = previousVersion.ParametersToCopy,
        Delete = previousVersion.Delete,
        Allowances = previousVersion.Allowances ?? (previousVersion.HasLegacyAllowances ? new ProfileAllowances
        {
            AdditionalTop = previousVersion.AdditionalTop,
            AdditionalBottom = previousVersion.AdditionalBottom
        } : new ProfileAllowances()),
        Plates = previousVersion.Plates ?? new PlateSettings(),
        Filter = previousVersion.Filter,
        IfcDwg = previousVersion.IfcDwg ?? new IfcDwgSettings()
    };
}
