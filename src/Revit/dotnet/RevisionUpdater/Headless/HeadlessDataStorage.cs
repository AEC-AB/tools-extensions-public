using Autodesk.Revit.DB.ExtensibleStorage;
using RevisionUpdater.Storage;

namespace RevisionUpdater.Headless;

public class HeadlessDataStorage(
    RevisionUpdaterContext context
    ) : JsonDataStorageBase<HeadlessStorage>
{
    private readonly RevisionUpdaterContext _context = context;

    protected override Guid Id { get; } = Guid.Parse("a2a05885-18c9-4c70-b5c2-fafbbb6626e5");

    public void Store(IEnumerable<ElementReference> enumerable)
    {
        DataStorage? storageElement = GetFirstAvailableElemenOrDefault();

        var headlessStorage = GetOrCreate(storageElement);
        headlessStorage.ElementReferences.AddRange(enumerable);

        storageElement ??= DataStorage.Create(_context.Document);

        Set(storageElement, headlessStorage);
    }

    public void Store(IReadOnlyCollection<string> items)
    {
        var elementReferences = new List<ElementReference>();

        foreach (var item in items)
        {
            using var element = _context.Document.GetElement(item);

            if (element is null)
                continue;

            elementReferences.Add(element.ToElementReference());
        }

        Store(elementReferences);
    }

    public Dictionary<ElementId, IReadOnlyCollection<ElementReference>> GetAllAvailable()
    {
        var result = new Dictionary<ElementId, IReadOnlyCollection<ElementReference>>();

        using var collector = GetCollector(_context.Document);

        foreach (var item in collector)
        {
            using var element = item as DataStorage;

            if (element is null)
                continue;

            if (!IsAvailable(element))
                continue;

            var headlessStorage = Get(element);

            if (headlessStorage is null)
                continue;

            result.Add(element.Id, headlessStorage.ElementReferences);
        }

        return result;
    }

    public void DeleteAll(IEnumerable<ElementId> elementIds)
    {
        foreach (var elementId in elementIds)
            _context.Document.Delete(elementId);
    }

    private HeadlessStorage GetOrCreate(DataStorage? storageElement)
    {
        if (storageElement is null)
            return new();

        return Get(storageElement) ?? new();
    }

    private DataStorage? GetFirstAvailableElemenOrDefault()
    {
        using var collector = GetCollector(_context.Document);

        foreach (var item in collector)
        {
            using var element = item as DataStorage;

            if (element is null)
                continue;

            if (IsAvailable(element))
                return element;
        }

        return null;
    }

    public bool IsAvailable(Element element)
    {
        var workshared = _context.Document.IsWorkshared;

        if (workshared)
        {
            var status = WorksharingUtils.GetCheckoutStatus(_context.Document, element.Id);
            if (status == CheckoutStatus.OwnedByOtherUser)
                return false;
        }
        return true;
    }
}