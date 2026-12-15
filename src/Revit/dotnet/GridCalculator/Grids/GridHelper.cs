using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;
using GridCalculator.Enums;
using GridCalculator.Helpers;
using GridCalculator.Models;
using GridCalculator.Queries;

namespace GridCalculator.Grids
{
    public class GridHelper : IGridHelper
    {
        public GridCalculationResult Calculate(Document document, IEnumerable<ElementId>? elementIds, Configuration configuration)
        {
            var result = new GridCalculationResult();
            var gridManager = new GridManager(document, configuration.GridFilter);

            result.Telemetry.ElementsFoundCount = elementIds?.Count() ?? 0;
            result.Telemetry.GridsFoundCount = gridManager.GridsFoundCount;

            if (elementIds == null)
                return result;

            foreach (var elementId in elementIds)
            {
                var element = document.GetElement(elementId);
                if (element == null)
                    continue;

                if (OverriddenElement(gridManager, result.Results, element, configuration))
                    continue;

                var location = element.Location;

                if (configuration.UseCentroid)
                {
                    var solid = ElementSolidCollector.GetElementSolid(element);
                    if (solid is null)
                        continue;
                    var point = solid.ComputeCentroid();
                    result.Results.Add(gridManager.WriteGridDistances(element, new XYZ(point.X, point.Y, 0), configuration));
                }
                else
                {
                    switch (location)
                    {
                        case LocationPoint locationPoint:
                            result.Results.Add(gridManager.WriteGridDistances(element, new XYZ(locationPoint.Point.X, locationPoint.Point.Y, 0), configuration));
                            break;
                        case LocationCurve locationCurve:
                            var points = locationCurve.Curve.Tessellate().Select(x => new XYZ(x.X, x.Y, 0)).ToList();
                            result.Results.Add(gridManager.WriteGridDistances(element, points, configuration));
                            break;
                    }
                }
            }

            result.Telemetry.ElementsUpdatedCount = result.Results.Count(x => x.ResultStatus == ResultStatus.Succeeded);

            return result;
        }

        private bool OverriddenElement(GridManager gridManager, List<QueryResult> result, Element element, Configuration configuration)
        {
            if (ElementIsHiltiAnchorChannel(gridManager, result, element, configuration))
                return true;

            return false;


        }

        private bool ElementIsHiltiAnchorChannel(GridManager gridManager, List<QueryResult> result, Element element, Configuration configuration)
        {
            if (!element.Name.Contains("Hilti Anchor channel HAC-30")) return false;

            if (!double.TryParse(Regex.Match(element.Name, "[0-9]+ F$").Value.Replace(" F", ""), out var lenght)) return false;

            var points = new List<XYZ>();
            if (element.Location is not LocationPoint location)
                return false;

            points.Add(new XYZ(location.Point.X, location.Point.Y, 0));

            points.Add(GetPointFromOrgin(location.Point, location.Rotation, lenght / 304.8));

            result.Add(gridManager.WriteGridDistances(element, points, configuration));

            return true;
        }

        private XYZ GetPointFromOrgin(XYZ point, double rotation, double lenght)
        {
            var rotationTransform = Transform.CreateRotationAtPoint(XYZ.BasisZ, rotation, point);
            var endPoint = new XYZ(point.X - lenght, point.Y, point.Z);

            var newPoint = rotationTransform.OfPoint(endPoint);

            return new XYZ(newPoint.X, newPoint.Y, 0);
        }
    }
}
