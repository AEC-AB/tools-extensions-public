namespace ElectricalSystemConnection.Models;

public class IndexAddedResult(ElementId elementId, string index, SetParameterResult setParameterResult)
{
    public ElementId ElementId { get; } = elementId;
    public string Index { get; } = index;
    public SetParameterResult SetParameterResult { get; } = setParameterResult;
}