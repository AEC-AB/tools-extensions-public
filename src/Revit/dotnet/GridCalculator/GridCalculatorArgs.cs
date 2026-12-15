using System.ComponentModel;
using CW.Assistant.Extensions.Revit.Attributes;
using GridCalculator.Collectors;

namespace GridCalculator
{
    public class GridCalculatorArgs
    {
        [Description("Selection type")]
        public SelectionType SelectionType { get; set; } = SelectionType.PromtForSelection;

        [Description("Selection")]
        public FilteredElementCollector? Selection { get; set; }

        [Description("Grid X(E/W) Parameter")]
        [CustomRevitAutoFill(typeof(SelectedElementParameterCollector))]
        public string ParameterGridX { get; set; } = "AkseavstandX";

        [Description("Grid Y(N/S) Parameter")]
        [CustomRevitAutoFill(typeof(SelectedElementParameterCollector))]
        public string ParameterGridY { get; set; } = "AkseavstandY";

        [Description("Grid filter")]
        public string? GridFilter { get; set; }

        [Description("Use centroid")]
        public bool UseCentroid { get; set; }

        [Description("Grid X(E/W) Direction")]
        public DirectionX DirectionX { get; set; } = DirectionX.East;

        [Description("Grid Y(N/S) Direction")]
        public DirectionY DirectionY { get; set; } = DirectionY.North;
    }

    public enum SelectionType
    {
        [Description("Prompt for selection")]
        PromtForSelection,
        [Description("By filter")]
        ByFilter
    }
}