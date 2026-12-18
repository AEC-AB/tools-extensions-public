using System.ComponentModel;

namespace GridCalculator
{
    public enum DirectionX
    {
        [Description("Possitive in east(Left to Right) direction")]
        East,
        [Description("Possitive in west(Right to Left) direction")]
        West
    }

    public enum DirectionY
    {
        [Description("Possitive in north(Down to Up) direction")]
        North,
        [Description("Possitive in south(Up to Down) direction")]
        South
    }
}