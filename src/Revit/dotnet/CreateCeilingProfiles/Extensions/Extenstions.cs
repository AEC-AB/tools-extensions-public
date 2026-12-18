using Autodesk.Revit.DB;

namespace CreateCeilingProfiles.Extenstions
{
    public static class BoundingBoxExtenstions
    {
        public static XYZ Get2DCenterPoint(this BoundingBoxXYZ boundingBox)
        {
            return boundingBox.Min.Flatten() + ((boundingBox.Max.Flatten() - boundingBox.Min.Flatten()) / 2);
        }
    }

    public static class XYZExtenstions
    {
        public static XYZ Flatten(this XYZ point)
        {
            return new XYZ(point.X, point.Y, 0);
        }
    }

    public static class LineExtensions
    {
        public static XYZ IntersectPoint(this Line line, Line otherLine)
        {
#if R2027_OR_GREATER
            using var intersection = line.Intersect(otherLine, CurveIntersectResultOption.Detailed);
            return intersection.GetOverlaps()[0].Point;
#else
            var intersection = line.Intersect(otherLine, out var intersectionResult);

            var result = intersectionResult.get_Item(0);

            return result.XYZPoint;
#endif
        }
    }
}
