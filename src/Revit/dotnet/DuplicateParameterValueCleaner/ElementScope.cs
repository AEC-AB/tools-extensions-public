using System.ComponentModel;

namespace DuplicateParameterValueCleaner
{
    public enum ElementScope
    {
        [Description("Selected elements")]
        SelectedElements,
        [Description("All elements with value")]
        AllElements
    }
}