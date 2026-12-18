using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using GridCalculator.Enums;
using GridCalculator.Grids;
using GridCalculator.Models;
using GridCalculator.Queries;
using CW.Assistant.Extensions.Revit;
using CW.Assistant.Extensions.Contracts;

namespace GridCalculator
{
    public class GridCalculatorCommand : IRevitExtension<GridCalculatorArgs>
    {
        private readonly IGridHelper gridHelper = new GridHelper();

        public IExtensionResult Run(IRevitExtensionContext context, GridCalculatorArgs args, CancellationToken cancellationToken)
        {
            var document = context.UIApplication.ActiveUIDocument?.Document;

            if (document == null)
                return Result.Text.Failed("No active document found.");

            GridCalculationResult results;


            var selection = args.SelectionType switch
            {
                SelectionType.PromtForSelection => PromptForSelection(context.UIApplication),
                SelectionType.ByFilter => args.Selection?.ToElementIds(),
                _ => null
            };

            TransactionStatus status;
            using (var trans = new Transaction(document, "GridCalculator Command"))
            {
                trans.Start();

                results = gridHelper.Calculate(document, selection, GetConfiguration(args));

                status = trans.Commit();
            }

            var telemetryHeader = results.Telemetry.ToString() + Environment.NewLine + Environment.NewLine;

            if (status == TransactionStatus.Committed && results.Results.All(x => x.ResultStatus == ResultStatus.Succeeded))
                return Result.Text.Succeeded(telemetryHeader + "Grid calculation completed successfully.");

            var errorMessage = telemetryHeader + string.Join(Environment.NewLine, results.Results.Where(x => x.ResultStatus != ResultStatus.Succeeded).Select(x => x.Message));

            return Result.Text.Failed(errorMessage);
        }

        /// <summary>
        /// Prompts the user to select elements in the Revit UI and returns their ElementIds. Use Revit element selection to ask the user to select elements in the Revit UI. The method should return a collection of ElementIds corresponding to the selected elements. If the user cancels the selection or if an error occurs during selection, the method should return null.
        /// </summary>
        /// <param name="uIApplication"></param>
        /// <returns></returns>
        private ICollection<ElementId>? PromptForSelection(UIApplication uIApplication)
        {
            try
            {
                var selection = uIApplication.ActiveUIDocument.Selection.PickObjects(Autodesk.Revit.UI.Selection.ObjectType.Element, "Select elements for grid calculation");
                return selection.Select(x => x.ElementId).ToList();
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                // User cancelled the selection
                return null;
            }
        }

        private Configuration GetConfiguration(GridCalculatorArgs args)
        {
            return new Configuration
            {
                ParameterGridX = args.ParameterGridX,
                ParameterGridY = args.ParameterGridY,
                GridFilter = args.GridFilter,
                UseCentroid = args.UseCentroid,
                GridXDirection = args.DirectionX,
                GridYDirection = args.DirectionY
            };
        }
    }
}
