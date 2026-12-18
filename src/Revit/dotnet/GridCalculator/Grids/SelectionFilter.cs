using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace GridCalculator.Grids
{
    public class SelectionFilter : ISelectionFilter
    {
        public bool AllowElement(Element elem)
        {
            return elem?.Location is LocationPoint lp && lp.Point?.IsZeroLength() == false;
        }

        public bool AllowReference(Reference reference, XYZ position)
        {
            return false;
        }
    }
}
