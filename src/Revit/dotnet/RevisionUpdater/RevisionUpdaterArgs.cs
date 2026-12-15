using RevisionUpdater.Collectors;

namespace RevisionUpdater;

public class RevisionUpdaterArgs
{
    [Description("Action")]
    [ControlData(ToolTip = """
        Turn on or off the revision updater.
        If this is turned on the revision updater will monitor the elements and show a popup to the user if the element is changed.
        If this is turned off the revision updater will not monitor the elements anymore.

        This is useful if you want to turn off the revision updater for a while.
        """)]
    public ActionEnum Action { get; set; }

    [Description("""
        Popup information
        message
        """)]
    [ControlData(ToolTip = """
        Message shown to user on revision popup
        This message must inform the user what to do and why the popup is shown.
        """)]
    public string CommentsValue { get; set; } = "Some of the changed elemens is getting a revision, write what was changed!";

    [Description("Help URL (optional)")]
    [ControlData(ToolTip = """
        Optional. This URL will be shown in the dialog to the user.
        It can be a link to a document or a web page with more information.
        """)]
    public string? HelpUrl { get; set; }

    [Description("""
        Status parameter
        (required)
        """)]
    [ControlData(ToolTip = "Required. The parameter that holds the element status.")]
    [ControlType(ControlType.ComboBox)]
    [CustomRevitAutoFill(typeof(ParameterCollector))]
    public string? StatusParameterId { get; set; }

    [Description("""
        Required status
        values
        """)]
    [ControlData(ToolTip = """
        Status values that locked the element and should be monitored for changes.
        At least one required or optional status value must be set.
        """)]
    [CustomRevitAutoFill(typeof(StatusParameterValueCollector))]
    public List<string> StatusValues { get; set; } = [];

    [Description("""
        Required parameters to
        monitor (required)
        """)]
    [ControlData(ToolTip = "Required. Select at least one. Changes to any of these parameters triggers a revision")]
    [ControlType(ControlType.ListBox), ControlSettings("CompactMode", "true")]
    [CustomRevitAutoFill(typeof(ParameterCollector))]
    public List<string> ParameterToMonitor { get; set; } = [];

    [Description("""
        Optional status
        values
        """)]
    [ControlData(ToolTip = "Optional, can be left empty. Status values that locked the element and should be monitored for changes")]
    [CustomRevitAutoFill(typeof(StatusParameterValueCollector))]
    public List<string> OptionalStatusValues { get; set; } = [];

    [Description("""
        Optional parameters to
        monitor for changes
        """)]
    [ControlData(ToolTip = "Optional, can be left empty. Changes to any of these parameters triggers a revision")]
    [ControlType(ControlType.ListBox), ControlSettings("CompactMode", "true")]
    [CustomRevitAutoFill(typeof(ParameterCollector))]
    public List<string> OptionalParameterToMonitor { get; set; } = [];

    [Description("""
        Default status on
        copied elements (optional)
        """)]
    [ControlData(ToolTip = "Optional. Status set on copied elements. Leave empty to clear the status.")]
    public string? DefaultStatusValue { get; set; }

    [Description("""
        Pin required
        elements
        """)]
    [ControlData(ToolTip = """
        Pin the elements set to the required status.

        This is useful if you want to make sure that the elements are not easily changed.
        """)]
    public bool Pin { get; set; } = true;


    [Description("""
        Comment
        parameter (required)
        """)]
    [ControlData(ToolTip = "Required. Multiline parameter to write revision history to")]
    [CustomRevitAutoFill(typeof(MultilineParameterCollector))]
    [ControlType(ControlType.ComboBox)]
    public string? CommentsParameter { get; set; }

    [Description("""
        Locked date
        parameter (required)
        """)]
    [ControlData(ToolTip = "Required. Parameter that stores the date the element was locked")]
    [CustomRevitAutoFill(typeof(ParameterCollector))]
    [ControlType(ControlType.ComboBox)]
    public string? DateParameterId { get; set; }

    [Description("""
        Changed date
        parameter (required)
        """)]
    [ControlData(ToolTip = "Required. Parameter that stores the date of the last change")]
    [CustomRevitAutoFill(typeof(ParameterCollector))]
    [ControlType(ControlType.ComboBox)]
    public string? ChangedDateParameterId { get; set; }

    [Description("""
        Changed week
        parameter (optional)
        """)]
    [ControlData(ToolTip = "Optional. If set, the week number of the last change is written to this parameter. Leave empty to skip.")]
    [CustomRevitAutoFill(typeof(ParameterCollector))]
    [ControlType(ControlType.ComboBox)]
    public string? ChangedWeekParameterId { get; set; }

    [Description("""
        Status values
        and their description
        """)]
    [ControlData(ToolTip = """
        These status values will be shown in the set status button on the ribbon.
        """)]
    public Dictionary<string, string> StatusValuesMap { get; set; } = GenerateDefaultStatusValuesMap();

    private static Dictionary<string, string> GenerateDefaultStatusValuesMap()
    {
        return new()
        {
            { "000", "Tidligfase" },
            { "100", "Grunnlagsinformasjon" },
            { "125", "Etablert konsept" },
            { "150", "Tverrfaglig kontrollert konsept" },
            { "175", "Valgt konsept" },
            { "200", "Ferdig konsept" },
            { "225", "Etablert prinsipielle løsninger" },
            { "250", "Tverrfaglig kontrollert prinsipielle løsninger" },
            { "275", "Valgt prinsipielle løsninger" },
            { "300", "Underlag for detaljering" },
            { "325", "Etablert detaljerte løsninger" },
            { "350", "Tverrfaglig kontrollert detaljerte løsninger" },
            { "375", "Detaljerte løsninger som grunnlag for anbud / bestilling / prefabrikasjon" },
            { "400", "Arbeidsgrunnlag" },
            { "425", "Etablert / utført" },
            { "450", "Kontrollert utførelse" },
            { "475", "Godkjent utførelse" },
            { "500", "Som bygget" },
            { "600", "I drift" },
        };
    }
}

public enum ActionEnum
{
    [Description("Turn on")]
    Register,
    [Description("Turn off")]
    UnRegister,
    [Description("Headless")]
    Modeless
}
