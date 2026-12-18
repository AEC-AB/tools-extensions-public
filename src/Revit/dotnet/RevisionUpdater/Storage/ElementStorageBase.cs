using Autodesk.Revit.DB.ExtensibleStorage;
using Newtonsoft.Json;

namespace RevisionUpdater.Storage;

public static class SchemaBuilderExtensions
{
    public static void AddSimpleField(this SchemaBuilder schemaBuilder, string name, Type type, string? documentation = null)
    {
        using var simpleField = schemaBuilder.AddSimpleField(name, type);

        if (documentation != null)
            simpleField.SetDocumentation(documentation);
    }

    public static void SetValue(this Schema schema, Entity entity, string name, dynamic? value)
    {
        var field = schema.GetField(name);
        entity.Set(field, value);
    }
}

public record ElementStorageBase(string OwnerUniqueId);

public abstract class DataStorageBase<TStorageObject> where TStorageObject : class
{
    protected abstract Guid Id { get; }

    protected abstract void CreateFields(SchemaBuilder schemaBuilder);
    protected abstract TStorageObject? Get(Entity entity);
    protected abstract void Set(Entity entity, TStorageObject storageObject);

    private Schema? _schema;
    protected Schema Schema
    {
        get
        {
            _schema ??= Schema.Lookup(Id);
            _schema ??= CreateSchema();

            if (_schema is null)
                throw new NullReferenceException($"Storage schema for {nameof(TStorageObject)} was null, even after creating it");

            return _schema;
        }
    }

    private Schema CreateSchema()
    {
        var storageType = typeof(TStorageObject);
        var storageTypeName = storageType.Name;

        try
        {
            using var schemaBuilder = new SchemaBuilder(Id);
            schemaBuilder.SetReadAccessLevel(AccessLevel.Public);
            schemaBuilder.SetWriteAccessLevel(AccessLevel.Public);
            schemaBuilder.SetVendorId("COWI");
            schemaBuilder.SetSchemaName(storageTypeName);

            CreateFields(schemaBuilder);

            return schemaBuilder.Finish();
        }
        catch (Exception e)
        {
            throw new InvalidOperationException($"Failed to create storage schema for {storageTypeName}", e);
        }
    }

    public virtual TStorageObject? Get(Element element)
    {
        var entity = element.GetEntity(Schema);
        return entity.IsValid() ? Get(entity) : null;
    }

    public virtual void Set(Element element, TStorageObject storageObject)
    {
        var entity = new Entity(Schema);
        Set(entity, storageObject);
        element.SetEntity(entity);
    }

    protected void SetValue(Entity entity, string fieldName, dynamic value)
    {
        var field = Schema.GetField(fieldName);
        entity.Set(field, value);
    }

    public ElementFilter GetElementFilter()
    {
        return new ExtensibleStorageFilter(Id);
    }

    public FilteredElementCollector GetCollector(Document document)
    {
        return new FilteredElementCollector(document)
            .WherePasses(GetElementFilter());
    }
}

public abstract class ElementDataStorageBase<TStorageObject> :
    DataStorageBase<TStorageObject> where TStorageObject : ElementStorageBase
{
    private Element? _element;
    protected abstract void CreateInternalFields(SchemaBuilder schemaBuilder);
    protected abstract void SetInternal(Entity entity, TStorageObject storageObject);
    protected abstract TStorageObject? GetInternal(Entity entity, string uniqueId);

    protected override void CreateFields(SchemaBuilder schemaBuilder)
    {
        schemaBuilder.AddSimpleField(nameof(ElementStorageBase.OwnerUniqueId), typeof(string),
            "UniqueId of the element");

        CreateInternalFields(schemaBuilder);
    }

    protected override void Set(Entity entity, TStorageObject storageObject)
    {
        Schema.SetValue(entity, nameof(ElementStorageBase.OwnerUniqueId), storageObject.OwnerUniqueId);
        SetInternal(entity, storageObject);
    }

    public override TStorageObject? Get(Element element)
    {
        _element = element;
        return base.Get(element);
    }

    protected override TStorageObject? Get(Entity entity)
    {
        if (_element is null)
            throw new InvalidOperationException($"Element is null, please call {nameof(Get)} first");

        var uniqueId = GetOwnerUniqueId(entity);

        return uniqueId == _element.UniqueId ? GetInternal(entity, uniqueId) : null;
    }

    private string? GetOwnerUniqueId(Entity entity)
    {
        return entity.Get<string>(nameof(ElementStorageBase.OwnerUniqueId));
    }
}

public abstract class JsonDataStorageBase<TStorageObject> :
    DataStorageBase<TStorageObject> where TStorageObject : class
{
    private const string _jsonFieldName = "json";
    protected override void CreateFields(SchemaBuilder schemaBuilder)
    {
        schemaBuilder.AddSimpleField(_jsonFieldName, typeof(string),
            $"A json serialized object store for {nameof(TStorageObject)}");
    }
    protected override TStorageObject? Get(Entity entity)
    {
        var json = entity.Get<string>(_jsonFieldName);
        return JsonConvert.DeserializeObject<TStorageObject>(json) ?? throw new Exception($"Failed to deserialize {nameof(TStorageObject)} while getting it.");
    }
    protected override void Set(Entity entity, TStorageObject storageObject)
    {
        var value = JsonConvert.SerializeObject(storageObject) ?? throw new Exception($"Failed to serialize {nameof(TStorageObject)} while storing it.");
        SetValue(entity, _jsonFieldName, value);
    }
}

public abstract class JsonElementDataStorageBase<TStorageObject> :
    ElementDataStorageBase<TStorageObject> where TStorageObject : ElementStorageBase
{
    private const string _jsonFieldName = "json";

    protected override void CreateInternalFields(SchemaBuilder schemaBuilder)
    {
        schemaBuilder.AddSimpleField(_jsonFieldName, typeof(string),
            $"A json serialized object store for {nameof(TStorageObject)}");
    }

    protected override void SetInternal(Entity entity, TStorageObject storageObject)
    {
        var value = JsonConvert.SerializeObject(storageObject) ??
                    throw new Exception($"Failed to serialize {nameof(TStorageObject)} while storing it.");

        SetValue(entity, _jsonFieldName, value);
    }

    protected override TStorageObject GetInternal(Entity entity, string uniqueId)
    {
        var json = entity.Get<string>(_jsonFieldName);

        return JsonConvert.DeserializeObject<TStorageObject>(json) ??
               throw new Exception($"Failed to deserialize {nameof(TStorageObject)} while getting it.");
    }
}

public abstract class SingletonDataStorageBase<TStorageObject> :
    DataStorageBase<TStorageObject> where TStorageObject : class
{
    private static DataStorage CreateDataStorage(Document document)
    {
        try
        {
            return DataStorage.Create(document);
        }
        catch (Exception e)
        {
            throw new InvalidOperationException($"Failed to create data storage for {typeof(TStorageObject).Name}", e);
        }
    }

    public TStorageObject? Get(Document document)
    {
        var storageElement = GetStorageElement(document);
        return storageElement is null ? null : Get(storageElement);
    }

    public bool Exists(Document document)
    {
        return GetStorageElement(document) is not null;
    }

    public void Set(TStorageObject storageObject, Document document)
    {
        var storageElement = GetStorageElement(document);
        storageElement ??= CreateDataStorage(document);

        Set(storageElement, storageObject);
    }

    protected DataStorage? GetStorageElement(Document document)
    {
        return GetCollector(document).FirstOrDefault() as DataStorage;
    }
}

public abstract class JsonSingletonDataStorageBase<TStorageObject> :
    SingletonDataStorageBase<TStorageObject> where TStorageObject : class, new()
{
    private const string _jsonFieldName = "json";

    protected override void CreateFields(SchemaBuilder schemaBuilder)
    {
        schemaBuilder.AddSimpleField(_jsonFieldName, typeof(string),
            $"A json serialized object store for {nameof(TStorageObject)}");
    }

    protected override TStorageObject Get(Entity entity)
    {
        var json = entity.Get<string>(_jsonFieldName);

        return JsonConvert.DeserializeObject<TStorageObject>(json) ??
               throw new Exception($"Failed to deserialize {nameof(TStorageObject)} while getting it.");
    }

    protected override void Set(Entity entity, TStorageObject storageObject)
    {
        var value = JsonConvert.SerializeObject(storageObject) ??
                    throw new Exception($"Failed to serialize {nameof(TStorageObject)} while storing it.");

        SetValue(entity, _jsonFieldName, value);
    }

    public TStorageObject GetOrDefault(Document document)
    {
        var options = Get(document);
        return options ?? new TStorageObject();
    }
}