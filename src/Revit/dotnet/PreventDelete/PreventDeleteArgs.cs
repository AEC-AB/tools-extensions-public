namespace PreventDelete
{
    public class PreventDeleteArgs
    {
        [Description("Un-Register")]
        [ControlData(ToolTip = "Check this box to un-register the extension")]
        public bool Unregister { get; set; }

        [Description("Select Parameter")]
        [ControlData(ToolTip = "Select a parameter")]
        [RevitAutoFill(RevitAutoFillSource.SharedParameters)]
        public string? parameter { get; set; }

        [Description("Filter Rule")]
        [ControlData(ToolTip = "Select a filter rule")]
        public FilterRuleEnum filterRule1 { get; set; } = FilterRuleEnum.equals;

        [Description("Parameter value")]
        [ControlData(ToolTip = "Enter the parameter value to be checked for")]
        public string? value1 { get; set; }

        [Description("Logical Rule")]
        [ControlData(ToolTip = "Select logical rule")]
        public LogicalEnum logicalValue { get; set; } = LogicalEnum.And;

        [Description("Filter Rule")]
        [ControlData(ToolTip = "Select a filter rule")]
        public FilterRuleEnum filterRule2 { get; set; } = FilterRuleEnum.equals;

        [Description("Parameter value")]
        [ControlData(ToolTip = "Enter the parameter value to be checked for")]
        public string? value2 { get; set; }

        [Description("Dialogbox Message")]
        [ControlData(ToolTip = "Enter the message to be visible in the dialog box")]
        public string? message { get; set; }
    }
}