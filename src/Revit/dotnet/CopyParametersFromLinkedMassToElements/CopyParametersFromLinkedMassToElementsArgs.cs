namespace CopyParametersFromLinkedMassToElements;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class CopyParametersFromLinkedMassToElementsArgs
{
    [Description("Link")]
    [CustomRevitAutoFill(typeof(LinkAutoFillCollector))]
    [ControlType(ControlType.ComboBox)]
    public string Link { get; set; }

    internal class LinkAutoFillCollector : IRevitAutoFillCollector<CopyParametersFromLinkedMassToElementsArgs>
    {
        public Dictionary<string, string> Get(UIApplication uiApplication, CopyParametersFromLinkedMassToElementsArgs args)
        {
            var result = new Dictionary<string, string>();
            try
            {
                var document = uiApplication.ActiveUIDocument?.Document;
                if (document is null) return result;

                var allLinks = new FilteredElementCollector(document).OfClass(typeof(RevitLinkInstance)).OfType<RevitLinkInstance>().ToList();

                foreach (var link in allLinks)
                {
                    try
                    {
                        var linkDoc = link.GetLinkDocument();
                        result.Add(link.UniqueId, linkDoc.Title);
                    }
                    catch { }

                }

            }
            catch { }
            return result;
        }


    }
    [RevitAutoFill(RevitAutoFillSource.ParametersForCategory, RevitBuiltInCategory = "OST_Mass")]
    [Description("Parameter")]
    [ControlType(ControlType.ComboBox)]
    public string Parameter { get; set; }
}