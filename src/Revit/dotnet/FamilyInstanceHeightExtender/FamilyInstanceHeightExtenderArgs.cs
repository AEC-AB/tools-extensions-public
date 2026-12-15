namespace FamilyInstanceHeightExtender
{
    public class FamilyInstanceHeightExtenderArgs
    {
        [Description("Family Name")]
        [RevitAutoFill(RevitAutoFillSource.Families)]
        public string? FamilyName { get; set; }

        [Description("Distance to above Parameter Name")]
        public string? HeighParameter { get; set; }

        [Description("Distance to below Parameter Name")]
        public string? HeightToFloor { get; set; }

        [Description("Max extension height")]
        [ControlData(ToolTip = "Distance in mm")]
        public double MaxHeight { get; set; } = 6000;

        public IEnumerable<string> Validate()
        {
            if (string.IsNullOrWhiteSpace(FamilyName))
                yield return "Family Name is required";

            if (string.IsNullOrWhiteSpace(HeighParameter))
                yield return "Distance to above Parameter Name is required";

            if (string.IsNullOrWhiteSpace(HeightToFloor))
                yield return "Distance to below Parameter Name is required";

            if (MaxHeight <= 0)
                yield return "Max extension height must be greater than 0";
        }
    }
}