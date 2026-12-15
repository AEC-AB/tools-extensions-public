using RevisionUpdater.Updates;
using RevisionUpdater.ViewModels;
using RevisionUpdater.Views;
using System.Windows;
using System.Windows.Interop;

namespace RevisionUpdater.ElementDetails;

public class ElementDetailsHandler(
    RevisionUpdaterContext context,
    RevisionUpdaterShowElementDetailsViewModel viewModel) : IDisposable
{
    private readonly RevisionUpdaterContext _context = context;
    private readonly RevisionUpdaterShowElementDetailsViewModel _viewModel = viewModel;

    private RevisionUpdaterShowElementDetailsView? _window = null;

    public void ShowElementDetails()
    {
        _window ??= CreateView();
        _window.ShowAndActivate();
    }

    public void Update(List<RevisionUpdaterUpdateComparerResults> comparePreviews)
    {
        var elements = LoadElements(comparePreviews, _context.Document, _context.Document.GetUnits());
        _viewModel.AddElements(elements);
    }

    public void RemoveElements()
    {
        _viewModel.RemoveElements();
    }

    private RevisionUpdaterShowElementDetailsView CreateView()
    {
        var revitMainVindow = HwndSource.FromHwnd(_context.UIApplication.MainWindowHandle)?.RootVisual as Window;
        _viewModel.Initialize(OnSelectionChanged);
        var mainWindow = new RevisionUpdaterShowElementDetailsView(_viewModel)
        {
            Owner = revitMainVindow
        };

        return mainWindow;
    }

    private void OnSelectionChanged(ElementModelViewModel? model)
    {
        var uiDocument = _context.UIApplication.ActiveUIDocument;

        if (uiDocument is null)
            return;

        if (model is null)
            return;

        var elementId = model.Id.ToElementId();

        uiDocument.Selection.SetElementIds([elementId]);
    }

    private List<ElementModelViewModel> LoadElements(ICollection<RevisionUpdaterUpdateComparerResults> compares, Document document, Units units)
    {
        var result = new List<ElementModelViewModel>();

        foreach (var compare in compares)
        {
            using var element = document.GetElement(compare.ElementId.ToElementId());

            if (element is null)
                continue;

            using var familyAndTypeParameter = element.get_Parameter(BuiltInParameter.ELEM_FAMILY_AND_TYPE_PARAM);
            var familyAndType = familyAndTypeParameter?.AsValueString() ?? element.Name;
            // Elements such as duct insulation have no level of their own.
            var levelName = document.GetElement(element.LevelId)?.Name ?? string.Empty;

            var elementModelViewModel = new ElementModelViewModel(element.Id.ToLong(), familyAndType, levelName, compare.ToViewModel(units));

            result.Add(elementModelViewModel);
        }

        return result;
    }

    public void Dispose()
    {
        _viewModel.Dispose();
        _window?.Dispose();
        _window = null;
    }
}