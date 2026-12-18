namespace GridCalculator.Models
{
    public class Telemetry
    {
        public int ElementsFoundCount { get; set; }
        public int ElementsUpdatedCount { get; set; }
        public int GridsFoundCount { get; set; }

        public override string ToString()
        {
            return $"Elements found: {ElementsFoundCount}, Updated: {ElementsUpdatedCount}, Grids found: {GridsFoundCount}";
        }
    }
}
