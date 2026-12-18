using System.Linq;
using Autodesk.Revit.DB;

namespace CreateCeilingProfiles;

public static class FaceHelper
{
    public static Reference GetFaceFromObject(HostObject hostObject)
    {
        if (ElementIsCeiling(hostObject))
            return HostObjectUtils.GetBottomFaces(hostObject).FirstOrDefault();
        return HostObjectUtils.GetTopFaces(hostObject).FirstOrDefault();
    }

    public static bool ElementIsCeiling(Element element)
    {
        return element.Category.Id == new ElementId(BuiltInCategory.OST_Ceilings);
    }
}