namespace RevitExtensionDemo.Forma.Responses.GetFolderContent;
// Root myDeserializedClass = JsonConvert.DeserializeObject<Root>(myJsonResponse);
// Root myDeserializedClass = JsonConvert.DeserializeObject<Root>(myJsonResponse);
public class Attributes
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public DateTime CreateTime { get; set; }
    public string CreateUserId { get; set; } = "";
    public string CreateUserName { get; set; } = "";
    public DateTime LastModifiedTime { get; set; }
    public DateTime LastModifiedTimeRollup { get; set; }
    public string LastModifiedUserId { get; set; } = "";
    public string LastModifiedUserName { get; set; } = "";
    public string Path { get; set; } = "";
    public int ObjectCount { get; set; }
    public bool Hidden { get; set; }
    public Extension Extension { get; set; } = default!;
    public bool? Reserved { get; set; }
    public DateTime? ReservedTime { get; set; }
    public string ReservedUserId { get; set; } = "";
    public string ReservedUserName { get; set; } = "";
    public int VersionNumber { get; set; }
    public string MimeType { get; set; } = "";
}

public class Contents
{
    public Relations Links { get; set; } = default!;
}

public class Data
{
    public List<string> AllowedTypes { get; set; } = [];
    public List<string> VisibleTypes { get; set; } = [];
    public List<object> NamingStandardIds { get; set; } = [];
    public string Type { get; set; } = "";
    public string Id { get; set; } = "";
    public object? TempUrn { get; set; }
    public Properties Properties { get; set; } = default!;
    public string StorageUrn { get; set; } = "";
    public string StorageType { get; set; } = "";
    public string ConformingStatus { get; set; } = "";
    public Attributes Attributes { get; set; } = default!;
    public Relations Links { get; set; } = default!;
    public Relationships Relationships { get; set; } = default!;
}

public class Extension
{
    public string Type { get; set; } = "";
    public string Version { get; set; } = "";
    public Schema Schema { get; set; } = default!;
    public Data Data { get; set; } = default!;
}

public class First
{
    public string Href { get; set; } = "";
}

public class Included
{
    public string Type { get; set; } = "";
    public string Id { get; set; } = "";
    public Attributes Attributes { get; set; } = default!;
    public Relations Links { get; set; } = default!;
    public Relationships Relationships { get; set; } = default!;
}

public class Item
{
    public Relations Links { get; set; } = default!;
    public Data Data { get; set; } = default!;
}

public class Jsonapi
{
    public string Version { get; set; } = "";
}

public class Link
{
    public string Href { get; set; } = "";
}

public class Relations
{
    public Self Self { get; set; } = default!;
    public First First { get; set; } = default!;
    public Prev Prev { get; set; } = default!;
    public Next Next { get; set; } = default!;
    public WebView WebView { get; set; } = default!;
    public Related Related { get; set; } = default!;
    public Relations Links { get; set; } = default!;
}

public class Meta
{
    public Link Link { get; set; } = default!;
}

public class Next
{
    public string Href { get; set; } = "";
}

public class Parent
{
    public Relations Links { get; set; } = default!;
    public Data Data { get; set; } = default!;
}

public class Prev
{
    public string Href { get; set; } = "";
}

public class Properties
{
}

public class Refs
{
    public Relations Links { get; set; } = default!;
}

public class Related
{
    public string Href { get; set; } = "";
}

public class Relationships
{
    public Parent Parent { get; set; } = default!;
    public Refs Refs { get; set; } = default!;
    public Relations Links { get; set; } = default!;
    public Contents Contents { get; set; } = default!;
    public Tip Tip { get; set; } = default!;
    public Versions Versions { get; set; } = default!;
    public Item Item { get; set; } = default!;
    public Storage Storage { get; set; } = default!;
}

public class GetFolderContentResponse
{
    public Jsonapi Jsonapi { get; set; } = default!;
    public Relations Links { get; set; } = default!;
    public List<Data> Data { get; set; } = [];
    public List<Included> Included { get; set; } = [];
}

public class Schema
{
    public string Href { get; set; } = "";
}

public class Self
{
    public string Href { get; set; } = "";
}

public class Storage
{
    public Meta Meta { get; set; } = default!;
    public Data Data { get; set; } = default!;
}

public class Tip
{
    public Relations Links { get; set; } = default!;
    public Data Data { get; set; } = default!;
}

public class Versions
{
    public Relations Links { get; set; } = default!;
}

public class WebView
{
    public string Href { get; set; } = "";
}