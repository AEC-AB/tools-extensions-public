namespace RevisionUpdater.ParameterCache;

public static class ParameterReferenceCache
{
    public static TimeSpan InvalidateCacheTime = TimeSpan.FromMinutes(2);
    private static Dictionary<string, HashSet<ParameterReference>>? _builtInParameters;

    private static Dictionary<int, DocumentParameterReferenceCache> _cache = [];
    private static List<string>? _modelCategories;

    public static DocumentParameterReferenceCache Get(Document document, bool collectNotBound)
    {
        var documentHash = document.GetHashCode();

        if (_cache.TryGetValue(documentHash, out var cache))
            if (ValidateCache(cache))
                return cache;

        var parameterReferences = Collect(document, collectNotBound);

        _cache[documentHash] = new DocumentParameterReferenceCache
        {
            DocumentHash = documentHash,
            ParameterMap = parameterReferences
        };

        return _cache[documentHash];
    }

    private static Dictionary<string, HashSet<ParameterReference>> Collect(Document document, bool collectNotBound)
    {
        _builtInParameters ??= CollectBuiltInParameters(document);

        var result = _builtInParameters.ToDictionary(x => x.Key, x => new HashSet<ParameterReference>(x.Value));

        using var parameterElementCollector = new FilteredElementCollector(document).OfClass(typeof(ParameterElement));
        using var elementIterator = parameterElementCollector.GetElementIterator();

        while (elementIterator.MoveNext())
        {
            using var parameterElement = elementIterator.Current as ParameterElement;

            if (parameterElement is null)
                continue;

            if (parameterElement.GetDefinition() is not InternalDefinition internalDefinition)
                continue;

            var binding = document.ParameterBindings.get_Item(internalDefinition);

            if (collectNotBound == false && binding is null)
                continue;

            bool isBound = binding is not null;

            bool isTypeBinding = binding is InstanceBinding;
            List<string> categoryNames = binding is ElementBinding elementBinding ? elementBinding.Categories.OfType<Category>().Select(x => x.Name).ToList() : [];

            ParameterReference? parameterReference = null;

            if (parameterElement is SharedParameterElement sharedParameterElement)
            {
                var sharedParameterGuid = sharedParameterElement.GuidValue;
                parameterReference = ParameterReference.Create(sharedParameterGuid, internalDefinition, categoryNames, isTypeBinding, isBound);
            }
            else
            {
                parameterReference = ParameterReference.Create(parameterElement.Id.ToLong(), internalDefinition, categoryNames, isTypeBinding, isBound);
            }

            if (!result.TryGetValue(internalDefinition.Name, out var parameterReferences))
            {
                parameterReferences = [];
                result[internalDefinition.Name] = parameterReferences;
            }

            parameterReferences.Add(parameterReference);
        }

        return result;
    }

    private static Dictionary<string, HashSet<ParameterReference>> CollectBuiltInParameters(Document document)
    {
        Dictionary<string, HashSet<ParameterReference>>? result = null;

        if (document.IsModifiable)
        {
            using var subTransaction = new SubTransaction(document);
            subTransaction.Start();
            result = LoadBuiltInParameters(document);
            subTransaction.RollBack();
        }
        else
        {
            using var transaction = new Transaction(document, "Collecting built-in parameters");
            transaction.Start();
            result = LoadBuiltInParameters(document);
            transaction.RollBack();
        }

        return result;
    }

    private static Dictionary<string, HashSet<ParameterReference>> LoadBuiltInParameters(Document document)
    {
        var result = new Dictionary<string, HashSet<ParameterReference>>();

        var categories = document.Settings.Categories;
        var directShapeLibrary = DirectShapeLibrary.GetDirectShapeLibrary(document);
        var fillModelCategories = _modelCategories is null;

        if (fillModelCategories)
            _modelCategories = [];

        foreach (Category category in categories)
        {
            if (!DirectShape.IsValidCategoryId(category.Id, document))
                continue;

            if (fillModelCategories && category.CategoryType == CategoryType.Model && _modelCategories is not null)
                _modelCategories.Add(category.Name);

            using var directShapeType = DirectShapeType.Create(document, category.Name, category.Id);
            directShapeLibrary.AddDefinitionType(category.Name, directShapeType.Id);
            using var directShape = DirectShape.CreateElementInstance(document, directShapeType.Id, category.Id, category.Name, Transform.Identity);

            AddParameters(result, directShapeType.GetOrderedParameters(), true);
            AddParameters(result, directShape.GetOrderedParameters(), false);
        }

        return result;
    }

    private static void AddParameters(Dictionary<string, HashSet<ParameterReference>> result, IList<Parameter> parameters, bool isTypeBinding)
    {
        foreach (var parameter in parameters)
        {
            if (parameter.Definition is not InternalDefinition internalDefinition)
            {
                parameter.Dispose();
                continue;
            }

            if (internalDefinition.BuiltInParameter == BuiltInParameter.INVALID)
            {
                parameter.Dispose();
                continue;
            }

            if (!result.TryGetValue(parameter.Definition.Name, out var parameterReferences))
            {
                parameterReferences = [];
                result[parameter.Definition.Name] = parameterReferences;
            }

            if (FindParameterReference(parameterReferences, internalDefinition) is { } parameterReference)
            {
                parameterReference.AddCategoryName(parameter.Element.Category.Name);

                var bindingType = parameterReference.BindingType;

                if (bindingType != ParameterReferenceBindingType.Both)
                {
                    if (bindingType == ParameterReferenceBindingType.Type)
                    {
                        if (!isTypeBinding)
                            parameterReference.BindingType = ParameterReferenceBindingType.Both;
                    }
                    else
                    {
                        if (isTypeBinding)
                            parameterReference.BindingType = ParameterReferenceBindingType.Both;
                    }
                }
            }
            else
            {
                parameterReferences.Add(ParameterReference.Create(internalDefinition.BuiltInParameter, internalDefinition, [parameter.Element.Category.Name], isTypeBinding));
            }

            parameter.Dispose();
        }
    }

    private static ParameterReference? FindParameterReference(HashSet<ParameterReference> parameterReferences, InternalDefinition internalDefinition)
    {
        return parameterReferences.FirstOrDefault(x => x.InternalDefinition.Id == internalDefinition.Id);
    }

    private static bool ValidateCache(DocumentParameterReferenceCache cache)
    {
        if (DateTime.Now - cache.Created > InvalidateCacheTime)
            return false;

        return true;
    }

    public static IReadOnlyCollection<string> GetModelCategories()
    {
        return _modelCategories ?? throw new InvalidOperationException("Model categories are not loaded");
    }
}
