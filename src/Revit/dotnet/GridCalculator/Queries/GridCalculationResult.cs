using System.Collections.Generic;
using GridCalculator.Models;

namespace GridCalculator.Queries
{
    public class GridCalculationResult
    {
        public List<QueryResult> Results { get; set; } = new List<QueryResult>();
        public Telemetry Telemetry { get; set; } = new Telemetry();
    }
}
