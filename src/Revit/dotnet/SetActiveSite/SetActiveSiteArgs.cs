namespace SetActiveSite
{
    public class SetActiveSiteArgs
    {
        [Description("Site")]
        [RevitAutoFill(RevitAutoFillSource.ByCustomFilter, RevitType = typeof(ProjectLocation), WhereElementIsType = false)]
        public string ProjectSite { get; set; }
    }
}