using Autodesk.Revit.DB;
using GridCalculator.Models;

namespace GridCalculator.Grids
{
    public interface IGridManager
    {
        void WriteGridDistances(Element element, XYZ point, Configuration configuration);
        string GetGridXDistanceText(XYZ point);
        string GetGridYDistanceText(XYZ point);
    }
}