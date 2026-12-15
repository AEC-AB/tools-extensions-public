using System.Collections.Generic;
using Autodesk.Revit.DB;
using GridCalculator.Models;
using GridCalculator.Queries;

namespace GridCalculator.Grids
{
    public interface IGridHelper
    {
        GridCalculationResult Calculate(Document document, IEnumerable<ElementId>? elementIds,
            Configuration configuration);
    }
}