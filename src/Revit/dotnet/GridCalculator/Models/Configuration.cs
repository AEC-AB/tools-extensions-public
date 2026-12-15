namespace GridCalculator.Models
{
    public class Configuration
    {
        public required string ParameterGridX { get; set; }
        public required string ParameterGridY { get; set; }
        public required string? GridFilter { get; set; }
        public required bool UseCentroid { get; set; }
        public required DirectionX GridXDirection { get; set; }
        public required DirectionY GridYDirection { get; set; }
    }
}