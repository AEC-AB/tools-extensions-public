using Autodesk.Revit.DB;

namespace GridCalculator.Grids
{
    internal class GridResult
    {
        public required Grid Grid { get; set; }
        public required double Distance { get; set; }
    }
}