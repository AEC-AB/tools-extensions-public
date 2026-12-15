using System.Collections.ObjectModel;
using System.Text;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;

namespace RevisionUpdater.ViewModels;

public class RevisionUpdaterShowElementDetailsViewModel : ViewModelBase
{
    private Action<ElementModelViewModel?>? _onSelectionChanged;

    private readonly ObservableCollection<ElementModelViewModel> _elements = [];
    public ICollectionView Elements { get; }


    private readonly ObservableCollection<string> _levels = ["All"];
    public ICollectionView Levels { get; }


    public RevisionUpdaterShowElementDetailsViewModel()
    {
        Elements = CollectionViewSource.GetDefaultView(_elements);
        Elements.Filter = FilterElements;
        Elements.SortDescriptions.Add(new SortDescription(nameof(ElementModelViewModel.LevelName), ListSortDirection.Ascending));
        Elements.SortDescriptions.Add(new SortDescription(nameof(ElementModelViewModel.Name), ListSortDirection.Ascending));
        Elements.SortDescriptions.Add(new SortDescription(nameof(ElementModelViewModel.Id), ListSortDirection.Ascending));

        Levels = CollectionViewSource.GetDefaultView(_levels);
        Levels.SortDescriptions.Add(new SortDescription(string.Empty, ListSortDirection.Ascending));

        Changes = ["All", "Parameter", "Location"];
    }

    public void Initialize(Action<ElementModelViewModel?> onSelectionChanged)
    {
        _onSelectionChanged = onSelectionChanged;
    }

    public void AddElements(List<ElementModelViewModel> elements)
    {
        foreach (var element in elements)
        {
            var existingElement = _elements.FirstOrDefault(x => x.Id == element.Id);

            if (existingElement is not null)
                ReplaceElement(existingElement, element);
            else
                _elements.Add(element);
        }

        UpdateLevels();
    }

    private void ReplaceElement(ElementModelViewModel existingElement, ElementModelViewModel element)
    {
        var index = _elements.IndexOf(existingElement);
        _elements[index] = element;
    }

    public void RemoveElements(List<long> elementIds)
    {
        foreach (var elementId in elementIds)
        {
            var element = _elements.FirstOrDefault(x => x.Id == elementId);

            if (element is null)
                continue;

            _elements.Remove(element);
        }

        UpdateLevels();
    }

    public void RemoveElements()
    {
        _elements.Clear();
        UpdateLevels();
    }

    public string? FilterText { get => Get<string?>(); set => When(value).Changed(Elements.Refresh).Set(); }

    public string? FilterLevel { get => Get("All"); set => When(value).Changed(Elements.Refresh).Set(); }

    public bool ShowRequired { get => Get(true); set => When(value).Changed(Elements.Refresh).Set(); }
    public bool ShowOptional { get => Get(true); set => When(value).Changed(Elements.Refresh).Set(); }

    public List<string> Changes { get; }
    public string? FilterChange { get => Get("All"); set => When(value).Changed(Elements.Refresh).Set(); }

    public ElementModelViewModel? SelectedElement { get => Get<ElementModelViewModel?>(); set => When(value).Changed(_onSelectionChanged).Set(); }

    private const string _copyToClipboardText = "Copy to clipboard";
    public string? CopyToClipboardText { get => Get(_copyToClipboardText); set => When(value).Notify(CopyToClipboardCommand).Set(); }
    public Command CopyToClipboardCommand => Do(CopyToClipboard).If(() => CopyToClipboardText == _copyToClipboardText);
    public Command OpenInExcelCommand => Do(OpenInExcel);

    private void OpenInExcel()
    {
        var stringBuilder = CreateStringBuilder();
        var tempFile = System.IO.Path.GetTempFileName();
        System.IO.File.WriteAllText(tempFile, stringBuilder.ToString());
        var processStartInfo = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "excel.exe", // or the path to Excel if not in PATH
            Arguments = tempFile,
            UseShellExecute = true
        };
        System.Diagnostics.Process.Start(processStartInfo);
    }

    /// <summary>
    /// Copies the _elements to the clipboard. This should be able to be pasted into Excel.
    /// Uses a tab as a delimiter.
    /// </summary>
    private void CopyToClipboard()
    {
        var stringBuilder = CreateStringBuilder();
        Clipboard.SetText(stringBuilder.ToString());
        CopyToClipboardText = "Copied!";

        var dispatcher = Dispatcher.CurrentDispatcher;
        var timer = new Timer(_ => dispatcher.Invoke(() => CopyToClipboardText = _copyToClipboardText), null, 2000, Timeout.Infinite);
    }

    private StringBuilder CreateStringBuilder()
    {
        List<string> headers = ["Element Id", "Name", "Level"];
        List<string> locationHeaders = ["Moved", "Volume", "Rotaion"];

        headers.AddRange(locationHeaders);

        var parameterHeaders = Elements.OfType<ElementModelViewModel>().SelectMany(x => x.Compare.ParameterDifferences).Select(x => x.Key).Distinct().OrderBy(x => x);

        foreach (var header in parameterHeaders)
        {
            headers.Add(header + " old");
            headers.Add(header + " new");
        }

        var stringBuilder = new StringBuilder();
        stringBuilder.AppendLine(string.Join("\t", headers));
        foreach (var elementModel in Elements.OfType<ElementModelViewModel>())
        {
            stringBuilder.Append(elementModel.Id);
            stringBuilder.Append('\t');
            stringBuilder.Append(elementModel.Name);
            stringBuilder.Append('\t');
            stringBuilder.Append(elementModel.LevelName);
            stringBuilder.Append('\t');

            stringBuilder.Append(elementModel.Compare.Distance);
            stringBuilder.Append('\t');

            stringBuilder.Append(elementModel.Compare.Volume);
            stringBuilder.Append('\t');

            stringBuilder.Append(elementModel.Compare.Rotation);
            stringBuilder.Append('\t');


            foreach (var header in headers.Skip(6))
            {
                var parameterDifferences = elementModel.Compare.ParameterDifferences;

                var parameterName = header.Replace(" old", string.Empty).Replace(" new", string.Empty);

                var value = parameterDifferences.FirstOrDefault(x => x.Key == parameterName).Value;
                if (value is null)
                {
                    stringBuilder.Append('\t');
                    continue;
                }

                if (header.EndsWith("old"))
                    stringBuilder.Append(value.OldValue);

                if (header.EndsWith("new"))
                    stringBuilder.Append(value.NewValue);

                stringBuilder.Append('\t');
            }
            stringBuilder.AppendLine();
        }

        return stringBuilder;
    }

    private void UpdateLevels()
    {
        var allLevels = _elements.Select(x => x.LevelName).Distinct().ToList();

        var levelsToRemove = _levels.Except(allLevels).Except(["All"]).ToList();
        var levelsToAdd = allLevels.Except(_levels).ToList();

        foreach (var level in levelsToRemove)
            _levels.Remove(level);

        foreach (var level in levelsToAdd)
            _levels.Add(level);

        if (FilterLevel is null)
            FilterLevel = "All";
    }

    private bool FilterElements(object obj)
    {
        if (obj is not ElementModelViewModel element)
            return false;


        if (ShowRequired == false && element.Compare.IsRequired == true)
            return false;

        if (ShowOptional == false && element.Compare.IsRequired == false)
            return false;

        var textParts = new List<string> { element.Name };

        var parameterDifferences = element.Compare.ParameterDifferences;

        var oldValues = parameterDifferences.Select(x => x.Value.OldValue).OfType<string>();
        var newValues = parameterDifferences.Select(x => x.Value.NewValue).OfType<string>();

        textParts.AddRange(oldValues);
        textParts.AddRange(newValues);

        var textToFilterBy = string.Join(";", textParts).ToUpper();

        if (FilterText is { } filterText && !string.IsNullOrWhiteSpace(filterText))
        {
            if (!textToFilterBy.Contains(filterText.ToUpper()))
                return false;
        }

        if (FilterLevel != "All" && element.LevelName != FilterLevel)
            return false;

        if (FilterChange == "All")
            return true;

        if (FilterChange == "Parameter" && element.Compare.HasParameterChanges == false)
            return false;

        if (FilterChange == "Location" && element.Compare.HasLocationChanges == false)
            return false;

        return true;
    }
}
