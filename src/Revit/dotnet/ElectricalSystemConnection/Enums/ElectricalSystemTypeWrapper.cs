namespace ElectricalSystemConnection.Enums;

public enum ElectricalSystemTypeWrapper
{
    [Description("Data")]
    Data = 5,
    [Description("Power")]
    PowerCircuit = 6,
    [Description("Telephone")]
    Telephone = 9,
    [Description("Security")]
    Security = 10,
    [Description("Fire Alarm")]
    FireAlarm = 11,
    [Description("Nurse Call")]
    NurseCall = 12,
    [Description("Controls")]
    Controls = 13,
    [Description("Communication")]
    Communication = 14
}

public static class ElectricalSystemTypeWrapperExtensions
{
    public static ElectricalSystemType ToElectricalSystemType(this ElectricalSystemTypeWrapper electricalSystemTypeWrapper)
    {
        return electricalSystemTypeWrapper switch
        {
            ElectricalSystemTypeWrapper.Data => ElectricalSystemType.Data,
            ElectricalSystemTypeWrapper.PowerCircuit => ElectricalSystemType.PowerCircuit,
            ElectricalSystemTypeWrapper.Telephone => ElectricalSystemType.Telephone,
            ElectricalSystemTypeWrapper.Security => ElectricalSystemType.Security,
            ElectricalSystemTypeWrapper.FireAlarm => ElectricalSystemType.FireAlarm,
            ElectricalSystemTypeWrapper.NurseCall => ElectricalSystemType.NurseCall,
            ElectricalSystemTypeWrapper.Controls => ElectricalSystemType.Controls,
            ElectricalSystemTypeWrapper.Communication => ElectricalSystemType.Communication,
            _ => throw new ArgumentOutOfRangeException(nameof(electricalSystemTypeWrapper), electricalSystemTypeWrapper, null)
        };
    }
}