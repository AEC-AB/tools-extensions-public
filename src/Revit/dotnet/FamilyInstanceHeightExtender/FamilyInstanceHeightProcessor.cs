namespace FamilyInstanceHeightExtender
{
    public class FamilyInstanceHeightProcessor
    {
        private readonly View3D _view3D;
        private readonly string _familyName;
        private readonly string _heightParameter;
        private readonly string _heightToFloor;
        private readonly double _maxHeight;
        private readonly Document _document;

        public FamilyInstanceHeightProcessor(
            Document document,
            View3D view3D,
            string familyName,
            string heightParameter,
            string heightToFloor,
            double maxHeight)
        {
            _document = document ?? throw new ArgumentNullException(nameof(document));
            _view3D = view3D ?? throw new ArgumentNullException(nameof(view3D));
            _familyName = familyName ?? throw new ArgumentNullException(nameof(familyName));
            _heightParameter = heightParameter ?? throw new ArgumentNullException(nameof(heightParameter));
            _heightToFloor = heightToFloor ?? throw new ArgumentNullException(nameof(heightToFloor));
            _maxHeight = maxHeight;
        }

        public void Process()
        {
            using var collector = new FilteredElementCollector(_document).WherePasses(GetTypeFilter(_familyName));

            using var elementIterator = collector.GetElementIterator();
            while (elementIterator.MoveNext())
            {
                using var element = elementIterator.Current;

                if (!(element is FamilyInstance familyInstance)) continue;

                ChangeHeight(familyInstance);
                ChangeDistanceToFloor(familyInstance);
            }
        }

        private void ChangeDistanceToFloor(FamilyInstance familyInstance)
        {
            if (!(familyInstance.LookupParameter(_heightToFloor) is Parameter heightParameter)) return;

            var height = GetHeightUpToFloor(familyInstance, new XYZ(0, 0, -1));

            if (height == -1) return;

            var exsistingHeight = heightParameter.AsDouble();

            if (Math.Abs(exsistingHeight - height) < 1e-10)
                return;

            heightParameter.Set(height);
        }

        private void ChangeHeight(FamilyInstance familyInstance)
        {
            if (!(familyInstance.LookupParameter(_heightParameter) is Parameter heightParameter)) return;

            var height = GetHeightUpToFloor(familyInstance);

            if (height == -1) return;

            var exsistingHeight = heightParameter.AsDouble();

            if (Math.Abs(exsistingHeight - height) < 1e-10)
                return;

            heightParameter.Set(height);
        }

        private double GetHeightUpToFloor(FamilyInstance familyInstance, XYZ? direction = null)
        {
            direction ??= new XYZ(0, 0, 1);

            double height = -1;

            if (familyInstance.Location is not LocationPoint locationPoint)
            return height;

            var point = locationPoint.Point;

            if (GetRay(point, _view3D, direction) is not Line ray)
                return height;

            return ray.ApproximateLength;
        }

        private Line? GetRay(XYZ center, View3D view3D, XYZ rayDirection)
        {
            var centerAndUp = new XYZ(center.X, center.Y, center.Z + 0.5);

            var filter = new ElementClassFilter(typeof(Floor));

            var refIntersector = new ReferenceIntersector(filter, FindReferenceTarget.Face, view3D)
            {
                FindReferencesInRevitLinks = true
            };

            var referenceWithContext = refIntersector.FindNearest(centerAndUp, rayDirection);

            if (referenceWithContext is null)
                return null;

            var reference = referenceWithContext.GetReference();
            var intersection = reference.GlobalPoint;

            if (Math.Abs(center.Z - intersection.Z) < 0.5)
                return null;

            if (Math.Abs(center.Z - intersection.Z) > _maxHeight / 304.8)
                return null;

            // Create line segment from the start point and intersection point.
            var result = Line.CreateBound(center, intersection);
            return result;
        }

        private ElementFilter GetTypeFilter(string familyName)
        {
#if R2023_OR_GREATER
            var rule = ParameterFilterRuleFactory.CreateEqualsRule(new ElementId(BuiltInParameter.SYMBOL_FAMILY_NAME_PARAM), familyName);
#else
            var rule = ParameterFilterRuleFactory.CreateEqualsRule(new ElementId(BuiltInParameter.SYMBOL_FAMILY_NAME_PARAM), familyName, false);
#endif
            return new ElementParameterFilter(rule);
        }
    }
}
