using Autodesk.Revit.DB;

namespace CreateCeilingProfiles.Models
{
    public class HatchPart
    {
        public HatchPart(int hatchindex, Reference r1, XYZ origin, XYZ hatchDirection, double distance)
        {
            Hatchindex = hatchindex;
            R1 = r1;
            Origin = origin;
            HatchDirection = hatchDirection;
            Distance = distance;
        }

        public int Hatchindex { get; }
        public Reference R1 { get; }
        public XYZ Origin { get; }
        public XYZ HatchDirection { get; }
        public double Distance { get; }
    }
}
