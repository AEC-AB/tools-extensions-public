namespace GridCalculator.Models
{
    public struct Length
    {
        private readonly double _feet;

        private Length(double feet)
        {
            _feet = feet;
        }

        public double Feet => _feet;
        public double Millimeters => _feet * 304.8;

        public static Length FromFeet(double feet)
        {
            return new Length(feet);
        }
    }
}
