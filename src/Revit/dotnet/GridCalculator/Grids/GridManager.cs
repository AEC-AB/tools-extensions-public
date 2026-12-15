using GridCalculator.Enums;
using System.Text.RegularExpressions;
using GridCalculator.Queries.Grids;
using GridCalculator.Models;
using GridCalculator.Queries;
using CW.Assistant.Extensions.Revit.Extensions;
using CW.Assistant.Extensions.Revit.Enums;

namespace GridCalculator.Grids
{
    public class GridManager
    {
        private readonly List<Grid> _grids;

        public int GridsFoundCount => _grids.Count;

        public GridManager(Document document)
        {
            _grids = new FilteredElementCollector(document)
                .WherePasses(new ElementCategoryFilter(BuiltInCategory.OST_Grids)).OfType<Grid>().ToList();
        }

        public GridManager(Document document, string? gridFilter)
        {
            var grids = new FilteredElementCollector(document).WherePasses(new ElementCategoryFilter(BuiltInCategory.OST_Grids)).OfType<Grid>();

            if (!string.IsNullOrWhiteSpace(gridFilter))
                grids = grids.Where(x => Regex.IsMatch(x.Name, gridFilter));

            _grids = grids.ToList();
        }

        public CalculateGridDistanceResult WriteGridDistances(Element element, XYZ point, Configuration configuration)
        {
            var gridDistances = GetGridDistances(point, configuration);

            return SetParameters(gridDistances, element, configuration);
        }

        private CalculateGridDistanceResult SetParameters(GridDistances gridDistances, Element element, Configuration configuration)
        {
            var result = new CalculateGridDistanceResult();

            var sb = new System.Text.StringBuilder();
            var gridXDistanceParameter = element.GetParameterByNameOrId(configuration.ParameterGridX);
            if (gridXDistanceParameter is null)
            {
                result.ResultStatus = ResultStatus.Failed;
                result.Message = $"Element: { element.Id }, parameter '{configuration.ParameterGridX}' not found.";
            }
            else
            {
                gridXDistanceParameter.SetValue(gridDistances.X, out var setXDistanceResult);
                sb.AppendLine($"Element: { element.Id }, grid x parameter result: {setXDistanceResult.ToString()}");

                if (!ResultIsOk(setXDistanceResult))
                {
                    result.ResultStatus = ResultStatus.Failed;
                }
            }

            var gridYDistanceParameter = element.GetParameterByNameOrId(configuration.ParameterGridY);
            if (gridYDistanceParameter is null)
            {
                result.ResultStatus = ResultStatus.Failed;
                result.Message += $" Element: { element.Id }, parameter '{configuration.ParameterGridY}' not found.";
            }
            else
            {
                gridYDistanceParameter.SetValue(gridDistances.Y, out var setYDistanceResult);
                sb.AppendLine($"Element: { element.Id }, grid y parameter result: {setYDistanceResult.ToString()}");

                if (!ResultIsOk(setYDistanceResult))
                {
                    result.ResultStatus = ResultStatus.Failed;
                }
            }

            return result;
        }

        private GridDistances GetGridDistances(XYZ point, Configuration configuration)
        {
            var result = new GridDistances
            {
                X = GetGridDistanceText(point, Direction.Vertical, configuration) ?? string.Empty,
                Y = GetGridDistanceText(point, Direction.Horizontal, configuration) ?? string.Empty
            };

            return result;
        }

        internal QueryResult WriteGridDistances(Element element, IEnumerable<XYZ> points, Configuration configuration)
        {
            var gridDistances = GetGridDistances(points, configuration);

            return SetParameters(gridDistances, element, configuration);
        }

        private GridDistances GetGridDistances(IEnumerable<XYZ> points, Configuration configuration)
        {
            var result = new List<GridDistances>();

            foreach (var point in points)
            {
                result.Add(GetGridDistances(point, configuration));
            }

            return new GridDistances
            {
                X = string.Join(" - ", result.Select(item => item.X)),
                Y = string.Join(" - ", result.Select(item => item.Y))
            };
        }

        private static bool ResultIsOk(SetParameterResult setParameterResult)
        {
            return setParameterResult == SetParameterResult.OK || setParameterResult == SetParameterResult.Unchanged;
        }

        public string? GetGridDistanceText(XYZ point, Direction direction, Configuration configuration)
        {
            var closestGrid = FindClosestGrid(point, direction, configuration);
            if (closestGrid is null)
                return null;

            return GetGridDistanceText(closestGrid);
        }

        private string? GetGridDistanceText(GridResult closestGrid)
        {
            if (closestGrid.Grid is null)
            return null;

            var millimeters = (int)Math.Round(Length.FromFeet(closestGrid.Distance).Millimeters, 0);
            return $"Ak.{closestGrid.Grid.Name}{(millimeters >= 0 ? "+" : "")}{millimeters} mm";
        }

        private GridResult? FindClosestGrid(XYZ point, Direction direction, Configuration configuration)
        {
            var distance = double.MaxValue;
            Grid? closestGrid = null;

            var grids = _grids.Where(x => GridOutlineContainsPointAndOrientationCheck(x, point, direction, configuration));

            foreach (var grid in grids)
            {
                var intersection = FindIntersection(point, grid);
                if (intersection is null) continue;

                var gridDistance = intersection.Distance;
                if (Math.Abs(distance) < gridDistance)
                    continue;

                distance = gridDistance;
                var normal = point - intersection.XYZPoint;

                var normalDirection = direction == Direction.Horizontal ? normal.Y : normal.X;

                normalDirection = GetNormalDirectionAdjustedByDirection(normalDirection, direction, configuration);

                var shortestDistance = CalculateShortestDistance(point, grid);
                if (!shortestDistance.HasValue)
                    continue;

                if (normalDirection > 0)
                    distance = shortestDistance.Value;
                else
                    distance = -shortestDistance.Value;

                closestGrid = grid;
            }

            if (closestGrid is null)
                return null;

            return new GridResult
            {
                Grid = closestGrid,
                Distance = distance
            };
        }

        private double GetNormalDirectionAdjustedByDirection(double normalDirection, Direction direction, Configuration configuration)
        {
            return direction switch
            {
                Direction.Horizontal => configuration.GridYDirection == DirectionY.North ? normalDirection : -normalDirection,
                Direction.Vertical => configuration.GridXDirection == DirectionX.East ? normalDirection : -normalDirection,
                _ => throw new ArgumentOutOfRangeException(),
            };
        }

        private static bool GridOutlineContainsPointAndOrientationCheck(Grid grid, XYZ point, Direction direction, Configuration configuration)
        {
            var outline = grid.GetExtents();
            if (grid.Curve is not Line line)
                return false;

            var angleToBasisX = Math.Abs(line.Direction.AngleTo(XYZ.BasisX));

            switch (direction)
            {
                case Direction.Vertical:
                    if (!(point.Y >= outline.MinimumPoint.Y && point.Y <= outline.MaximumPoint.Y) && configuration.UseCentroid)
                        return false;

                    if (angleToBasisX > ToRadian(45) && angleToBasisX <= ToRadian(135)) return true;
                    if (angleToBasisX > ToRadian(225) && angleToBasisX <= ToRadian(315)) return true;

                    return false;
                case Direction.Horizontal:
                    if (!(point.X >= outline.MinimumPoint.X && point.X <= outline.MaximumPoint.X) && configuration.UseCentroid)
                        return false;

                    if (angleToBasisX <= ToRadian(45)) return true;
                    if (angleToBasisX > ToRadian(135) && angleToBasisX <= ToRadian(225)) return true;
                    if (angleToBasisX > ToRadian(315) && angleToBasisX <= ToRadian(360)) return true;

                    return false;
                default:
                    throw new ArgumentOutOfRangeException(nameof(direction), direction, null);
            }
        }

        private static double ToRadian(int angle)
        {
            return Angle.FromDegrees(angle).ToUnit(AngleUnit.Radian).Value;
        }

        private static IntersectionResult? FindIntersection(XYZ point, Grid grid)
        {
            if (grid.Curve is not Line line)
                return null;

            var intersection = line.Project(new XYZ(point.X, point.Y, 0));
            return intersection;
        }


        private static double? CalculateShortestDistance(XYZ point, Grid grid)
        {
            if (grid.Curve is not Line line)
                return null;

            line = Line.CreateUnbound(new XYZ(line.Origin.X, line.Origin.Y, 0), new XYZ(line.Direction.X, line.Direction.Y, 0));
            var intersection = line.Project(new XYZ(point.X, point.Y, 0));
            return intersection.Distance;
        }
    }
}
