using System.Globalization;
using Xbim.Ifc4.Interfaces;

namespace IdsValidator;

internal static class PropertyUnits
{
    public static IIfcUnit? ProjectUnit(IIfcValue value, IIfcUnitAssignment? assignment)
    {
        var name = value.GetType().Name.ToUpperInvariant();
        if (!name.StartsWith("IFC", StringComparison.Ordinal) || !name.EndsWith("MEASURE", StringComparison.Ordinal)) return null;
        var unitType = name switch
        {
            "IFCNONNEGATIVELENGTHMEASURE" or "IFCPOSITIVELENGTHMEASURE" => "LENGTHUNIT",
            "IFCPOSITIVEPLANEANGLEMEASURE" => "PLANEANGLEUNIT",
            "IFCTHERMALCONDUCTIVITYMEASURE" => "THERMALCONDUCTANCEUNIT",
            _ => name[3..^7] + "UNIT"
        };
        return assignment?.Units.FirstOrDefault(unit => unit switch
        {
            IIfcNamedUnit named => named.UnitType.ToString() == unitType,
            IIfcDerivedUnit derived => derived.UnitType.ToString() == unitType,
            _ => false
        });
    }

    public static double ToSi(IIfcValue value, IIfcUnit unit) =>
        ConvertToSi(Convert.ToDouble(value.Value, CultureInfo.InvariantCulture), unit, 0);

    private static double ConvertToSi(double value, IIfcUnit unit, int depth)
    {
        if (depth > 32) throw new NotSupportedException("Cyclic or excessively nested property unit definition.");
        switch (unit)
        {
            case IIfcSIUnit si:
                var result = value * si.Power;
                return si.Name.ToString() switch { "GRAM" => result / 1000, "DEGREE_CELSIUS" => result + 273.15, _ => result };
            case IIfcConversionBasedUnitWithOffset offset:
                return ConvertToSi((value + offset.ConversionOffset) * Convert.ToDouble(offset.ConversionFactor.ValueComponent.Value, CultureInfo.InvariantCulture),
                    offset.ConversionFactor.UnitComponent, depth + 1);
            case IIfcConversionBasedUnit converted:
                return ConvertToSi(value * Convert.ToDouble(converted.ConversionFactor.ValueComponent.Value, CultureInfo.InvariantCulture),
                    converted.ConversionFactor.UnitComponent, depth + 1);
            case IIfcDerivedUnit derived:
                var factor = 1.0;
                foreach (var element in derived.Elements)
                {
                    // Exact zero detects an additive offset, not approximate numeric equality.
                    // Pure scale conversions map zero to zero; even a tiny offset is disallowed.
                    if (ConvertToSi(0, element.Unit, depth + 1) != 0)
                        throw new NotSupportedException("Offset units cannot be combined in a derived property unit.");
                    factor *= Math.Pow(ConvertToSi(1, element.Unit, depth + 1), element.Exponent);
                }
                return value * factor;
            default:
                throw new NotSupportedException("Cannot normalize explicit property unit: " + unit.GetType().Name);
        }
    }
}
