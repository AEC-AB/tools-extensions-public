using System.ComponentModel;

namespace SetLinksOnWorksetsAndPin
{
    public class SetLinksOnWorksetsAndPinArgs
    {
        [Description("Remove IFC extension")]
        public bool RemoveIFCSuffix { get; set; } = true;

        [Description("Remove RVT extension")]
        public bool RemoveRVTSuffix { get; set; } = true;

        [Description("Prefix")]
        public string Prefix { get; set; } = "LINK-";

        [Description("Suffix")]
        public string Suffix { get; set; } ="";

        [Description("Allow alternative prefix and suffix")]
        public bool AlowAlternativePreAndSuff { get; set; } = true;

        [Description("Alternative prefix")]
        public string AltPrefix { get; set; } = "xLINK-";

        [Description("Alternative suffix")]
        public string AltSuffix { get; set; } ="";
    }
}