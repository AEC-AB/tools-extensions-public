namespace SetLinksOnWorksetsAndPin
{
    internal class SetWorksetOnLinkResult
    {
        public bool WorksetIsCorrect { get; set; }
        public required string ElementName { get; set; }
        public required string WorksetName { get; set; }
        public bool WorksetWasChanged { get; set; }
        public bool IsInstance { get; set; }
        public bool WasPinned { get; set; }
    }
}