using System.ComponentModel;
using CW.Assistant.Extensions.Revit.Attributes;

namespace SetWorkset
{
    public class SetWorksetArgs
    {
        [Description("Workset name")]
        [RevitAutoFill(RevitAutoFillSource.Worksets)]
        public string? WorksetName { get; set; }
    }
}