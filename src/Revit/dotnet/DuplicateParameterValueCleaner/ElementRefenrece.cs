namespace DuplicateParameterValueCleaner
{
    public record ElementReference(long Id)
    {
        public bool Ignore { get; set; }
        public long SortOrder { get; set; }
        public bool Resetted { get; set; }
        public bool ToBeReset { get; set; }
    }
}