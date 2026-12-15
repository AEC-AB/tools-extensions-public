using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace CreateCeilingProfiles
{
    internal class HostObjectSelectionFilter : ISelectionFilter
    {
        public bool AllowElement(Element elem)
        {
            return elem is Ceiling || elem is Floor;
        }

        public bool AllowReference(Reference reference, XYZ position)
        {
            return false;
        }
    }
}
