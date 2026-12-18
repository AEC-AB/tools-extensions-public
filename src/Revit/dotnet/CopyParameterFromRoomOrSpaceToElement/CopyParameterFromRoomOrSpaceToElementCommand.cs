using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Mechanical;
using CW.Assistant.Extensions.Revit.Extensions;

namespace CopyParameterFromRoomOrSpaceToElement
{
    public class CopyParameterFromRoomOrSpaceToElementCommand : IRevitExtension<CopyParameterFromRoomOrSpaceToElementArgs>
    {
        private List<string> _issues = new List<string>();

        public IExtensionResult Run(IRevitExtensionContext context, CopyParameterFromRoomOrSpaceToElementArgs args, CancellationToken cancellationToken)
        {
            var document = context.UIApplication.ActiveUIDocument?.Document;

            if (document == null)
                return Result.Text.Failed("No active document found");

            if (args?.FilteredElementCollector == null)
                return Result.Text.Failed("No elements selected");

            if (args.ParameterMap == null || args.ParameterMap.Count == 0)
                return Result.Text.Failed("No parameter mappings defined");

            try
            {
                _issues.Clear();

                var useSpace = CountSpacesAndRooms(document);

                using var transaction = new Transaction(document, "CopyParameterFromRoomOrSpaceToElement Command");

                transaction.Start();

                using var elementIterator = args.FilteredElementCollector.WhereElementIsNotElementType().GetElementIterator();
                while (elementIterator.MoveNext())
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        transaction.RollBack();
                        return Result.Text.Failed("Operation was cancelled");
                    }

                    using var element = elementIterator.Current;

                    try
                    {
                        var spatialElement = GetSpatialElement(element, useSpace) ?? GetSpatialElementByGeometry(element, useSpace);

                        if (spatialElement == null)
                            continue;

                        CopyParameters(spatialElement, element, args.ParameterMap);
                    }
                    catch (Exception e)
                    {
                        _issues.Add($"{element.Id}\t{e.Message}");
                    }
                }

                var transactionResult = transaction.Commit();

                if (transactionResult != TransactionStatus.Committed)
                    return Result.Text.Failed("Transaction failed to commit");

                var successMessage = _issues.Count > 0
                    ? $"Operation completed with {_issues.Count} issues:\n{string.Join(Environment.NewLine, _issues)}"
                    : "Successfully copied parameters from rooms/spaces to elements";

                return Result.Text.Succeeded(successMessage);
            }
            catch (Exception exception)
            {
                return Result.Text.Failed($"Error: {exception.Message}");
            }
        }

        private void CopyParameters(SpatialElement spatialElement, Element element, Dictionary<string, string> parameterMap)
        {
            if (spatialElement is null)
                throw new Exception("Failed to find any rooms/spaces");

            foreach (var parameterPair in parameterMap)
            {
                try
                {
                    var sourceParameter = spatialElement.LookupParameter(parameterPair.Key);
                    if (sourceParameter == null)
                        continue;

                    var sourceValue = GetParameterValue(sourceParameter);
                    if (sourceValue == null)
                        continue;

                    var destinationParameter = element.LookupParameter(parameterPair.Value);
                    if (destinationParameter == null || destinationParameter.IsReadOnly)
                        continue;

                    SetParameterValue(destinationParameter, sourceValue, sourceParameter.StorageType);
                }
                catch (Exception ex)
                {
                    throw new Exception($"Failed to copy parameter '{parameterPair.Key}' to '{parameterPair.Value}': {ex.Message}");
                }
            }
        }

        private string? GetParameterValue(Parameter parameter)
        {
            if (parameter == null)
                return null;

            try
            {
                return parameter.StorageType switch
                {
                    StorageType.String => parameter.AsString(),
                    StorageType.Double => parameter.AsDouble().ToString("F2"),
                    StorageType.Integer => parameter.AsInteger().ToString(),
                    StorageType.ElementId => parameter.AsElementId().GetValue().ToString(),
                    _ => null
                };
            }
            catch
            {
                return null;
            }
        }

        private void SetParameterValue(Parameter parameter, string value, StorageType storageType)
        {
            if (parameter == null || string.IsNullOrEmpty(value))
                return;

            try
            {
                switch (storageType)
                {
                    case StorageType.String:
                        parameter.Set(value);
                        break;
                    case StorageType.Double:
                        if (double.TryParse(value, out var doubleValue))
                            parameter.Set(doubleValue);
                        break;
                    case StorageType.Integer:
                        if (int.TryParse(value, out var intValue))
                            parameter.Set(intValue);
                        break;
                    case StorageType.ElementId:
                        if (long.TryParse(value, out var idValue))
                            parameter.Set(idValue.ToElementId());
                        break;
                }
            }
            catch
            {
                // Silently ignore conversion failures
            }
        }

        private SpatialElement? GetSpatialElementByGeometry(Element element, bool useSpace)
        {
            var document = element.Document;

            var solid = GetSolid(element);

            var boundingBoxXYZ = element.get_BoundingBox(null);

            var roomsMap = new List<KeyValuePair<double, ElementId>>();

            var builtInCategory = useSpace ? BuiltInCategory.OST_MEPSpaces : BuiltInCategory.OST_Rooms;

            using var collector = new FilteredElementCollector(document).OfCategory(builtInCategory).WherePasses(new BoundingBoxIntersectsFilter(new Outline(boundingBoxXYZ.Min, boundingBoxXYZ.Max), 0, false));

            using var elementIterator = collector.GetElementIterator();
            while (elementIterator.MoveNext())
            {
                using var spatialElement = GetSpatialElementFromCollector(elementIterator.Current, useSpace);

                if (spatialElement == null)
                    continue;

                var spatialElementSolid = GetSolid(spatialElement);

                if (spatialElementSolid is null)
                    continue;

                roomsMap.Add(
                    new KeyValuePair<double, ElementId>(BooleanOperationsUtils
                    .ExecuteBooleanOperation(solid, spatialElementSolid, BooleanOperationsType.Intersect).Volume,
                    spatialElement.Id));
            }

            if (!roomsMap.Any(x => x.Key > 0))
                return null;

            var elementId = roomsMap.Where(x => x.Key > 0).OrderByDescending(x => x.Key).FirstOrDefault().Value;

            return document.GetElement(elementId) as SpatialElement;
        }

        private Solid? GetSolid(Element element)
        {
            var solidCollector = new ElementSolidCollector();
            return solidCollector.GetElementSolid(element);
        }

        private SpatialElement? GetSpatialElementFromCollector(object obj, bool useSpace)
        {
            if (useSpace)
                return obj as Space;

            return obj as Room;
        }

        private bool CountSpacesAndRooms(Document document)
        {
            var spaces = new FilteredElementCollector(document).WhereElementIsNotElementType().OfCategory(BuiltInCategory.OST_MEPSpaces).GetElementCount();
            var rooms = new FilteredElementCollector(document).WhereElementIsNotElementType().OfCategory(BuiltInCategory.OST_Rooms).GetElementCount();

            return spaces > rooms;
        }

        private SpatialElement? GetSpatialElement(Element element, bool useSpace)
        {
            var document = element.Document;

            using var phase = document.GetElement(element.CreatedPhaseId) as Phase;

            if (useSpace)
                return GetSpace(element, phase);

            return GetRoom(element, phase);
        }

        private Space? GetSpace(Element element, Phase? phase)
        {
            var point = GetPoint(element);

            if (point == null || phase == null)
                return null;

            return element.Document.GetSpaceAtPoint(point, phase);
        }

        private Room? GetRoom(Element element, Phase? phase)
        {
            var point = GetPoint(element);

            if (point == null || phase == null)
                return null;

            return element.Document.GetRoomAtPoint(point, phase);
        }

        private XYZ? GetPoint(Element element)
        {
            if (element.Location is null)
                return null;

            if (element is FamilyInstance instance)
                if (instance.HasSpatialElementCalculationPoint)
                    return instance.GetSpatialElementCalculationPoint();

            if (element.Location is LocationCurve lc)
                return lc.Curve.GetEndPoint(0);

            if (element.Location is LocationPoint lp)
                return lp.Point;

            if (GetSolid(element) is Solid solid)
                return solid.ComputeCentroid();

            throw new Exception("Failed to get a point for the family");
        }
    }
}
