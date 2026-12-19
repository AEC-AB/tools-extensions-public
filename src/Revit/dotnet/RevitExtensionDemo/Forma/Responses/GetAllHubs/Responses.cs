namespace RevitExtensionDemo.Forma.Responses.GetAllHubs;
// Root myDeserializedClass = JsonConvert.DeserializeObject<Root>(myJsonResponse);
public class Attributes
{
    public string Name { get; set; } = "";
    public Extension Extension { get; set; } = default!;
    public string Region { get; set; } = "";
}

public class Data
{
    public string Type { get; set; } = "";
    public string Id { get; set; } = "";
    public Attributes Attributes { get; set; } = default!;
    public Links Links { get; set; } = default!;
    public Relationships Relationships { get; set; } = default!;
}

public class Extension
{
    public string Type { get; set; } = "";
    public string Version { get; set; } = "";
    public Schema Schema { get; set; } = default!;
    public Data Data { get; set; } = default!;
}

public class Jsonapi
{
    public string Version { get; set; } = "";
}

public class Links
{
    public Self Self { get; set; } = default!;
    public Related Related { get; set; } = default!;
}

public class PimCollection
{
    public Data Data { get; set; } = default!;
}

public class Projects
{
    public Links Links { get; set; } = default!;
}

public class Related
{
    public string Href { get; set; } = "";
}

public class Relationships
{
    public Projects Projects { get; set; } = default!;
    public PimCollection PimCollection { get; set; } = default!;
}

public class GetAllHubsResponse
{
    public Jsonapi Jsonapi { get; set; } = default!;
    public Links Links { get; set; } = default!;
    public List<Data> Data { get; set; } = [];
}

public class Schema
{
    public string Href { get; set; } = "";
}

public class Self
{
    public string Href { get; set; } = "";
}