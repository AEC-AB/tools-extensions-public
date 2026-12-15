namespace CopyParameterFromRoomOrSpaceToElement
{
    public class CopyParameterFromRoomOrSpaceToElementArgs
    {
        [Description("Elements to process")]
        [ControlSettings("UseActiveDocument", "True")]
        [ControlSettings("AllowMultipleDocuments", "False")]
        public FilteredElementCollector FilteredElementCollector { get; set; } = null!;

        [Description("Parameter mappings (Source Parameter | Target Parameter)")]
        [CustomRevitAutoFill(typeof(ParameterAutoFillCollector))]
        public Dictionary<string, string> ParameterMap { get; set; } = null!;
    }

    public class ParameterAutoFillCollector : IRevitAutoFillCollector<CopyParameterFromRoomOrSpaceToElementArgs>
    {
        public Dictionary<string, string> Get(UIApplication uiApplication, CopyParameterFromRoomOrSpaceToElementArgs args)
        {
            var result = new Dictionary<string, string>();

            try
            {
                var document = uiApplication.ActiveUIDocument?.Document;
                if (document == null)
                    return result;

                // Get all shared parameters from the document
                var parameterBindings = document.ParameterBindings;
                var parameterIterator = parameterBindings.ForwardIterator();

                while (parameterIterator.MoveNext())
                {
                    if (parameterIterator.Current is Definition definition)
                    {
                        var name = definition.Name;
                        if (!result.ContainsKey(name))
                            result.Add(name, name);
                    }
                }
            }
            catch (Exception e)
            {
                result.Clear();
                result.Add(string.Empty, $"Failed to get parameters: {e.Message}");
            }

            return result;
        }
    }
}