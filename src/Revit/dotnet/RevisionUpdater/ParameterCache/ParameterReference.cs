namespace RevisionUpdater.ParameterCache;

public record ParameterReference
{
    private string? _dataType;

    public Guid? Guid { get; init; }
    public long? Id { get; init; }
    public int? BuiltInParameterId { get; init; }
    public required string Name { get; init; }
    public required List<string> CategoryNames { get; init; }
    public required ParameterReferenceBindingType BindingType { get; set; }

    public required bool IsBound { get; init; }
    public required InternalDefinition InternalDefinition { get; init; }

    public string DataType { get => _dataType ??= GetDataType(InternalDefinition); }
    private static string GetDataType(InternalDefinition internalDefinition)
    {
#if R2022_OR_GREATER
        if (internalDefinition.GetDataType() is not { } forgeType || SpecUtils.IsValidDataType(forgeType) == false)
            return "Invalid";

        var title = LabelUtils.GetLabelForSpec(internalDefinition.GetDataType());
        return title;
#else
        return LabelUtils.GetLabelFor(internalDefinition.ParameterType);
#endif
    }

    public static ParameterReference Create(Guid guid, InternalDefinition internalDefinition, List<string> categoryNames, bool isTypeBinding, bool isBound)
    {
        return new ParameterReference
        {
            Guid = guid,
            Id = internalDefinition.Id.ToLong(),
            Name = internalDefinition.Name,
            InternalDefinition = internalDefinition,
            CategoryNames = categoryNames,
            BindingType = isTypeBinding ? ParameterReferenceBindingType.Type : ParameterReferenceBindingType.Instance,
            IsBound = isBound
        };
    }

    public static ParameterReference Create(long id, InternalDefinition internalDefinition, List<string> categoryNames, bool isTypeBinding, bool isBound)
    {
        return new ParameterReference
        {
            Id = id,
            Name = internalDefinition.Name,
            InternalDefinition = internalDefinition,
            CategoryNames = categoryNames,
            BindingType = isTypeBinding ? ParameterReferenceBindingType.Type : ParameterReferenceBindingType.Instance,
            IsBound = isBound
        };
    }

    public static ParameterReference Create(BuiltInParameter builtInParameter, InternalDefinition internalDefinition, List<string> categoryNames, bool isTypeBinding)
    {
        return new ParameterReference
        {
            BuiltInParameterId = (int)builtInParameter,
            Id = internalDefinition.Id.ToLong(),
            Name = internalDefinition.Name,
            InternalDefinition = internalDefinition,
            CategoryNames = categoryNames,
            BindingType = isTypeBinding ? ParameterReferenceBindingType.Type : ParameterReferenceBindingType.Instance,
            IsBound = true
        };
    }

    public ParameterReferenceType GetParameterType()
    {
        if (Guid.HasValue)
            return ParameterReferenceType.SharedParameter;

        if (BuiltInParameterId.HasValue)
            return ParameterReferenceType.BuiltInParameter;

        if (!Id.HasValue)
            throw new InvalidOperationException("ParameterReference does not have a valid type");

        return ParameterReferenceType.ProjectParameter;
    }

    public string GetId()
    {
        return GetParameterType() switch
        {
            ParameterReferenceType.SharedParameter => Guid.ToString(),
            ParameterReferenceType.ProjectParameter => Id.ToString(),
            ParameterReferenceType.BuiltInParameter => BuiltInParameterId.ToString(),
            _ => throw new InvalidOperationException("ParameterReference does not have a valid type"),
        };
    }

    public string GetIdAndName()
    {
        var id = GetId();
        return $"{id};{Name}";
    }

    public void AddCategoryName(string name)
    {
        if (CategoryNames.Contains(name))
            return;

        CategoryNames.Add(name);
    }

    public string GetBindingTypeTitle()
    {
        return BindingType switch
        {
            ParameterReferenceBindingType.Type => "Type parameter",
            ParameterReferenceBindingType.Instance => "Instance parameter",
            ParameterReferenceBindingType.Both => "Type and Instance parameter",
            _ => throw new InvalidOperationException("ParameterReferenceBindingType is not valid"),
        };
    }

    public string GenereateTitle()
    {
        var categoryNames = GetCategoryNames(CategoryNames);
        return $"{Name}  |  ({DataType}) ({GetBindingTypeTitle()}) [{categoryNames}]";
    }

    private string GetCategoryNames(List<string> categoryNames)
    {
        if (categoryNames.Count == 0)
            return "No categories";

        var title = string.Join(", ", categoryNames);

        if (title.Length > 50)
            title = $"{categoryNames.Count} categories";

        return title;
    }
}