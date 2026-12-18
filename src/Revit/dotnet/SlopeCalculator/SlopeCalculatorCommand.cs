using CW.Assistant.Extensions.Revit.Extensions;
using CW.Assistant.Extensions.Revit.Services;

namespace SlopeCalculator
{
    public class SlopeCalculatorCommand : IRevitExtension<SlopeCalculatorArgs>
    {
        private static readonly GetParameterService _getParameterService = new();

        public IExtensionResult Run(IRevitExtensionContext context, SlopeCalculatorArgs args, CancellationToken cancellationToken)
        {
            var document = context.UIApplication.ActiveUIDocument?.Document;

            if (document is null)
                return Result.Text.Failed("Revit has no active model open");

            if (string.IsNullOrEmpty(args.SlopeParameterName))
                return Result.Text.Failed("Slope parameter is not set");

            if (string.IsNullOrEmpty(args.SlopeFractionParameterName))
                return Result.Text.Failed("Fraction parameter is not set");

            try
            {
                using var transaction = new Transaction(document, "Slope Calculator");
                transaction.Start();

                FilteredElementCollector collector;
                if (args.UseSelectedElements)
                    collector = new FilteredElementCollector(document, context.UIApplication.ActiveUIDocument!.Selection.GetElementIds()).WhereElementIsNotElementType();
                else
                {
                    if (!args.Categories.Any())
                        return Result.Text.Failed("No categories selected");

                    var categoryFilters = new List<ElementFilter>();
                    foreach (var category in args.Categories)
                    {
                        categoryFilters.Add(new ElementCategoryFilter(category));
                    }

                    collector = new FilteredElementCollector(document).WhereElementIsNotElementType().WherePasses(new LogicalOrFilter(categoryFilters));
                }
                if (args.Digits > 15 || args.Digits < 0)
                {
                    return Result.Text.Failed("The value for \"Slope parameter fractional digits\" must lie within the range of 0 to 15");
                }

                SetIsVertical(collector, args);

                transaction.Commit();

                return Result.Text.Succeeded("Slope calculation completed successfully");
            }
            catch (Exception exception)
            {
                return Result.Text.Failed($"Error: {exception.Message}");
            }
        }

        private static void SetIsVertical(FilteredElementCollector collector, SlopeCalculatorArgs args)
        {

            var iterator = collector.GetElementIterator();
            while (iterator.MoveNext())
            {
                using var element = iterator.GetCurrent();
                var slopeParameter = _getParameterService.GetParameter(element, args.SlopeParameterName!);

                if (!(element.Location is LocationCurve locationCurve))
                    continue;

                var absLength = locationCurve.Curve.ApproximateLength;

                var startElevation = element.get_Parameter(BuiltInParameter.RBS_START_OFFSET_PARAM).AsDouble();
                var endElevation = element.get_Parameter(BuiltInParameter.RBS_END_OFFSET_PARAM).AsDouble();
                var height = Math.Abs(startElevation - endElevation);

                var slope = Math.Round(Math.Asin(height / absLength) * 180 / Math.PI, args.Digits);
                if (slope < args.MinSlope)
                    slope = 0;
                else if (slope > args.MaxSlope)
                    slope = 90;
                slopeParameter?.SetValue(slope.ToString());

                var length = Math.Sqrt(Math.Pow(absLength, 2) - Math.Pow(height, 2));

                var text = string.Empty;
                if (length >= height)
                {
                    var rise = Math.Round(length / height, 0);
                    text = "1:" + (rise > 1000 ? "∞" : rise.ToString());
                }
                else {
                     var rise = Math.Round(height / length, 0);
                    text = (rise > 1000 ? "∞" : rise.ToString()) + ":1";
                }

                _getParameterService.GetParameter(element, args.SlopeFractionParameterName!)?.SetValue(text);
            }
        }
    }
}
