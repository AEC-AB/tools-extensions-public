namespace CopyParameterFromRoomOrSpaceToElement
{
    public class ElementSolidCollector
    {

        public Action<string>? Log { get; }

        public Solid? GetElementSolid(Element element, double minSolidVolume = 1e-10, Options? options = null, View? view = null)
        {
            try
            {
                var geometryElement = GetGeometryElement(element, options, view);
                if (geometryElement is null)
                    return null;
                return GetSolidFromGeometryElement(minSolidVolume, geometryElement);
            }
            catch (Exception e)
            {
                throw new Exception("Failed to get element solid " + e.Message);
            }

        }

        public Solid? GetSolidFromGeometryElement(double minSolidVolume, GeometryElement geometryElement)
        {
            var solid = GetGeometryElementSolid(geometryElement, minSolidVolume);
            if (solid == null)
                return null;
            return SolidIsValid(solid, minSolidVolume) ? solid : null;
        }

        public List<Solid>? GetElementSolids(Element element, double minSolidVolume = 1e-10, Options? options = null, View? view = null)
        {
            var geometryElement = GetGeometryElement(element, options, view);
            if (geometryElement is null)
                return null;

            return GetGeometrySolids(minSolidVolume, geometryElement);
        }

        private List<Solid> GetGeometrySolids(double minSolidVolume, GeometryElement geometryElement)
        {
            var solids = new List<Solid>();
            foreach (var geometry in geometryElement)
            {
                var solid = GetGeometrySolid(geometry, minSolidVolume);
                if (solid != null)
                    solids.Add(solid);
            }

            return solids;
        }

        private static bool CanGetGeometry(Element element)
        {
            return element?.IsValidObject == true && element.Category != null;
        }

        public GeometryElement? GetGeometryElement(Element element, Options? options = null, View? view = null)
        {
            if (!CanGetGeometry(element))
                return null;

            if (options is null)
                options = new Options
                {
                    ComputeReferences = true,
                    IncludeNonVisibleObjects = true
                };

            if (view is null)
                options.DetailLevel = ViewDetailLevel.Fine;
            else
                options.View = view;

            return element.get_Geometry(options);
        }

        public Solid? GetGeometryElementSolid(GeometryElement geometryElement, double minSolidVolume = 1e-10)
        {
            Solid? solid = null;

            foreach (var geometry in geometryElement)
            {
                var geometrySolid = GetGeometrySolid(geometry, minSolidVolume);
                if (geometrySolid is null)
                    continue;

                var mergedSolid = MergeSolids(solid, geometrySolid);
                if (mergedSolid != null)
                    solid = mergedSolid;
            }
            return solid;
        }

        private Solid? GetGeometrySolid(GeometryObject geometry, double tolerance)
        {
            return geometry switch
            {
                GeometryInstance geometryInstance => GetGeometryInstanceSolid(geometryInstance, tolerance),
                Solid solid when SolidIsValid(solid, tolerance) => solid,
                _ => null
            };
        }

        private Solid? GetGeometryInstanceSolid(GeometryInstance geometryInstance, double tolerance)
        {
            try
            {
                var instanceGeometry = geometryInstance.GetInstanceGeometry();
                if (instanceGeometry is null)
                    return null;
                return GetGeometryElementSolid(instanceGeometry, tolerance);
            }
            catch (Exception e)
            {
                Log?.Invoke("Failed to get geometry from instance " + e.Message);
                return null;
            }
        }

        private static bool SolidIsValid(Solid solid, double tolerance)
        {
            if (solid is null)
                return false;

            if (Math.Abs(solid.Volume) < tolerance)
                return false;

            return solid.Faces.Size > 0;
        }

        private static Solid? MergeSolids(Solid? solid1, Solid solid2)
        {
            if (solid1 == null && solid2 is null)
                return null;
            if (solid1 == null)
                return solid2;
            if (solid2 is null)
                return null;

            try
            {
                return BooleanOperationsUtils.ExecuteBooleanOperation(solid1, solid2, BooleanOperationsType.Union);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
