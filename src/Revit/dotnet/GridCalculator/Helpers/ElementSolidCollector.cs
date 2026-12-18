using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace GridCalculator.Helpers
{
    public static class ElementSolidCollector
    {
        public static Solid? GetElementSolid(Element element, double minSolidVolume = 1e-10, Options? options = null, View? view = null)
        {
            var geometryElement = GetGeometryElement(element, options, view);
            if (geometryElement is null)
                return null;
            return GetSolidFromGeometryElement(minSolidVolume, geometryElement);
        }

        private static Solid? GetSolidFromGeometryElement(double minSolidVolume, GeometryElement geometryElement)
        {
            var solid = GetGeometryElementSolid(geometryElement, minSolidVolume);
            return SolidIsValid(solid, minSolidVolume) ? solid : null;
        }

        private static bool CanGetGeometry(Element element)
        {
            return element?.IsValidObject == true && element.Category != null;
        }

        private static GeometryElement? GetGeometryElement(Element element, Options? options = null, View? view = null)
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

        private static Solid? GetGeometryElementSolid(GeometryElement geometryElement, double minSolidVolume = 1e-10)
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

        private static Solid? GetGeometrySolid(GeometryObject geometry, double tolerance)
        {
            return geometry switch
            {
                GeometryInstance geometryInstance => GetGeometryInstanceSolid(geometryInstance, tolerance),
                Solid solid when SolidIsValid(solid, tolerance) => solid,
                _ => null
            };
        }

        private static Solid? GetGeometryInstanceSolid(GeometryInstance geometryInstance, double tolerance)
        {
            try
            {
                var instanceGeometry = geometryInstance.GetInstanceGeometry();
                if (instanceGeometry is null)
                    return null;
                return GetGeometryElementSolid(instanceGeometry, tolerance);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool SolidIsValid(Solid? solid, double tolerance)
        {
            if (solid is null)
                return false;

            if (Math.Abs(solid.Volume) < tolerance)
                return false;

            return solid.Faces.Size > 0;
        }

        private static Solid? MergeSolids(Solid? solid1, Solid? solid2)
        {
            if (solid1 == null && solid2 is null)
                return null;
            if (solid1 == null)
                return solid2;
            if (solid2 is null)
                return solid1;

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