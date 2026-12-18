namespace CreateCeilingProfiles;

[CW.Assistant.Extensions.Contracts.Upgrade.ArgsVersion(2)]
public partial class CreateCeilingProfilesArgs
{
    [OptionsField(Label = "Selection mode", ToolTip = "Pick local or linked ceilings/floors, choose by filter, or combine IFC ceilings with DWG grid linework.")]
    public SelectMode Mode { get; set; }

    [CW.Assistant.Extensions.Contracts.Fields.Revit.FilterField(Label = "Filter", Visibility = "Mode == 'ByFilter'",
        Categories = new[] { "Ceilings", "Floors" },
        ToolTip = "Choose ceilings and floors in the active model or loaded links. All instances of a selected linked model are included.")]
    public Dictionary<Document, FilteredElementCollector>? Filter { get; set; }

    [CW.Assistant.Extensions.Revit.Attributes.CustomRevitAutoFill(typeof(IfcLinkCollector))]
    [OptionsField(Label = "IFC ceiling link", Visibility = "Mode == 'IfcAndDwg'", ToolTip = "Select a loaded IFC link instance in the active document. Its placed position and rotation are used.")]
    public string IfcLink { get; set; } = string.Empty;

    [CW.Assistant.Extensions.Revit.Attributes.CustomRevitAutoFill(typeof(GridImportCollector))]
    [OptionsField(Label = "Ceiling grid imports", Visibility = "Mode == 'IfcAndDwg'", ToolTip = "Select DWG import/link instances from Imported Categories in the active document. Their placed geometry and units are used; height comes from the IFC ceiling.")]
    public List<string> GridImports { get; set; } = new();

    [CW.Assistant.Extensions.Revit.Attributes.CustomRevitAutoFill(typeof(GridLayerCollector))]
    [OptionsField(Label = "Grid layers", Visibility = "Mode == 'IfcAndDwg'", ToolTip = "Select ceiling grid layers from the selected DWG imports. Refresh this collector after changing imports. Matching names across drawings appear once. Empty uses all layers; use that only for grid-only drawings.")]
    public List<string> GridLayers { get; set; } = new();

    [BooleanField(Label = "Override level mapping", Visibility = "Mode == 'IfcAndDwg'", ToolTip = "By default, use each DWG's Revit reference level (or owner plan level), matching the IFC storey by name or placed elevation. Enable to override individual drawings manually.")]
    public bool OverrideGridLevels { get; set; }

    [CW.Assistant.Extensions.Revit.Attributes.CustomRevitAutoFill(typeof(IfcStoreyCollector))]
    [DictionaryField(Label = "DWG instance → IFC level", Visibility = "Mode == 'IfcAndDwg' && OverrideGridLevels", ToolTip = "Override a selected import's instance UniqueId or category name (as shown in Revit) by selecting an IFC storey from the chosen link. Refresh the collector after changing the IFC link. Use UniqueId for repeated drawings. Unmapped drawings still use automatic level matching.")]
    public Dictionary<string, string> GridLevels { get; set; } = new();

    [SectionField(Label = "IFC / DWG geometry", Visibility = "Mode == 'IfcAndDwg'")]
    public IfcDwgSettings IfcDwg { get; set; } = new();

    [BooleanField(Label = "Use profile family", ToolTip = "Off uses the built-in Ceiling Profile section without loading a family.")]
    public bool UseFamily { get; set; }

    // Temporary compatibility: Assistant currently collects only root fields.
    // Keep Revit collector types separate from typed field metadata for its desktop parser.
    [CW.Assistant.Extensions.Revit.Attributes.CustomRevitAutoFill(typeof(ProfileCollector))]
    [OptionsField(Label = "Profile", Visibility = nameof(UseFamily), ToolTip = "Choose a loaded profile family/type. An empty selection uses the built-in Ceiling Profile.")]
    public string Profile { get; set; } = string.Empty;

    internal string GetProfileName() => UseFamily && !DefaultProfile.IsSelected(Profile) ? Profile : DefaultProfile.Id;

    [StackField(Label = "Create plates", Orientation = StackOrientation.HorizontalLastFill)]
    public PlateSettings Plates { get; set; } = new();

    [CW.Assistant.Extensions.Revit.Attributes.CustomRevitAutoFill(typeof(ParametersToCopyAutoFillCollector))]
    [ListField(Label = "Parameters to copy", ToolTip = "On each run, copy selected host values to profiles and enabled plates where matching writable parameters exist. Only changed values are written; unchanged geometry is retained.")]
    public List<string> ParametersToCopy { get; set; } = new();

    [BooleanField(Label = "Delete orphaned profiles", ToolTip = "Delete profiles from missing ceilings or floors")]
    public bool Delete { get; set; }

    [StackField(Label = "Additional (mm)", Orientation = StackOrientation.HorizontalLastFill)]
    public ProfileAllowances Allowances { get; set; } = new();
}

public enum SelectMode
{
    [Description("Select Elements")]
    SelectElements,

    [Description("Preselected")]
    Preselected,
    [Description("By filter")]
    ByFilter,
    [Description("Select linked elements")]
    SelectLinkedElements,
    [Description("IFC ceilings and DWG grids")]
    IfcAndDwg
}

public sealed class IfcDwgSettings
{
    // File inputs are retained only for internal export/regression fixtures.
    // Production runs use the selected, already-loaded link and imports.
    internal string IfcFile { get; set; } = string.Empty;

    internal List<string> DwgFiles { get; set; } = new();

    internal Dictionary<string, string> Levels { get; set; } = new();

    internal string Layers { get; set; } = string.Empty;

    [DoubleField(Label = "IFC panel joint gap (mm)", ToolTip = "Join gaps up to this width between coplanar panels of the same IFC ceiling assembly before applying the DWG grid. Use 0 for continuous ceiling slabs; for panels with 2 mm joints use 2. Larger openings remain open.")]
    [Range(0.0, 50.0, ErrorMessage = "IFC panel joint gap must be between 0 and 50 mm.")]
    public double PanelJointGap { get; set; }
}

public sealed class PlateSettings
{
    [BooleanField(Label = "Create plates", ShowLabel = false, ToolTip = "Generate solid plate placeholders using shared types. Existing plates update in place. Off leaves existing plates unchanged.")]
    public bool CreatePlateGeometry { get; set; }

    [DoubleField(Label = "Plate thickness (mm)", Visibility = nameof(CreatePlateGeometry), ToolTip = "Thickness into the ceiling or floor, measured normal to its surface.")]
    [Range(0.1, 1000, ErrorMessage = "Plate thickness must be between 0.1 and 1000 mm.")]
    public double PlateThickness { get; set; } = 20;

    [DoubleField(Label = "Plate margin (mm)", Visibility = nameof(CreatePlateGeometry), ToolTip = "Extra clearance per plate edge from the profile within the plate thickness. 0 fits against its vertical face; positive values make plates smaller. Flanges below the plate are excluded. Applies at joints, perimeter and openings.")]
    [Range(0.0, 1000.0, ErrorMessage = "Plate margin must be between 0 and 1000 mm.")]
    public double PlateMargin { get; set; } = 1;
}

public sealed class ProfileAllowances
{
    [DoubleField(Label = "Top", ToolTip = "Allowance in mm, perpendicular to the host. Positive extends above the top face; negative trims below it. Does not move or stretch the profile. On floors this is opposite the profile local Y axis.")]
    [Range(double.MinValue, double.MaxValue, ErrorMessage = "Additional top must be finite.")]
    public double AdditionalTop { get; set; }

    [DoubleField(Label = "Bottom", ToolTip = "Allowance in mm, perpendicular to the host. Positive extends below the bottom face; negative trims above it. Does not move or stretch the profile. On ceilings this is opposite the profile local Y axis.")]
    [Range(double.MinValue, double.MaxValue, ErrorMessage = "Additional bottom must be finite.")]
    public double AdditionalBottom { get; set; } = 10;
}
