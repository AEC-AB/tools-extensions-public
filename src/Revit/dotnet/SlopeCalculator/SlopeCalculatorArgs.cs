using System.Collections.Generic;
using System.ComponentModel;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace SlopeCalculator
{
    public class SlopeCalculatorArgs
    {
        [Description("Slope parameter")]
        [ControlData(ToolTip = "Parameter to write the slope to")]
        [RevitAutoFill(RevitAutoFillSource.ParametersForCategory, RevitBuiltInCategory = "OST_PipeCurves")]
        [RevitAutoFill(RevitAutoFillSource.ParametersForCategory, RevitBuiltInCategory = "OST_DuctCurves")]
        [RevitAutoFill(RevitAutoFillSource.ParametersForCategory, RevitBuiltInCategory = "OST_CableTray")]
        public string? SlopeParameterName { get; set; }

        [Description("Slope parameter fractional digits")]
        [ControlData(ToolTip = "Number of fractional digits used for slope parameter. Default is 0, max is 15")]
        public int Digits { get; set; } = 0;

        [Description("Fraction parameter")]
        [ControlData(ToolTip = "Parameter to write the slope in fraction (eg. 1:3) to")]
        [RevitAutoFill(RevitAutoFillSource.ParametersForCategory, RevitBuiltInCategory = "OST_PipeCurves")]
        [RevitAutoFill(RevitAutoFillSource.ParametersForCategory, RevitBuiltInCategory = "OST_DuctCurves")]
        [RevitAutoFill(RevitAutoFillSource.ParametersForCategory, RevitBuiltInCategory = "OST_CableTray")]
        public string? SlopeFractionParameterName { get; set; }

        [Description("Categories")]
        [ControlData(ToolTip = "Categories of elements to calculate slope on")]
        public List<BuiltInCategory> Categories { get; set; } = new List<BuiltInCategory> { BuiltInCategory.OST_PipeCurves, BuiltInCategory.OST_DuctCurves };

        [Description("Use selected elements")]
        [ControlData(ToolTip = "Elements to calculate slope on. If checked, ignores categories selected above.")]
        public bool UseSelectedElements { get; set; }


        [Description("Minimum slope (only for slope parameter)")]
        [ControlData(ToolTip = "The minimum value of degrees before setting slope to 0")]
        public int MinSlope { get; set; } = 1;

        [Description("Maximum slope (only for slope parameter)")]
        [ControlData(ToolTip = "The maximum value of degrees before setting slope to 90")]
        public int MaxSlope { get; set; } = 89;
    }
}