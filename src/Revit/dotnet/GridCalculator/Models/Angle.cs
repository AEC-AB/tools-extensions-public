using GridCalculator.Enums;

namespace GridCalculator.Models
{
    public readonly struct Angle
    {
        private readonly double _value;
        private readonly AngleUnit _unit;

        private Angle(double value, AngleUnit unit)
        {
            _value = value;
            _unit = unit;
        }

        public double Value => _value;

        public static Angle FromDegrees(double degrees)
        {
            return new Angle(degrees, AngleUnit.Degree);
        }

        public Angle ToUnit(AngleUnit unit)
        {
            if (_unit == unit) return this;

            double newValue = _unit switch
            {
                AngleUnit.Degree => unit == AngleUnit.Radian ? _value * Math.PI / 180.0 : _value,
                AngleUnit.Radian => unit == AngleUnit.Degree ? _value * 180.0 / Math.PI : _value,
                _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, null)
            };

            return new Angle(newValue, unit);
        }
    }
}
