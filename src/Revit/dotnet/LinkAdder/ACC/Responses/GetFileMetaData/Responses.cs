using System.Collections.Generic;

namespace LinkAdder.ACC.GetFileMetaData;

public class Data
{
    public string? ProjectGuid { get; set; }
    public string? ModelGuid { get; set; }
}

public class Extension
{
    public required Data Data { get; set; }
}

public class Attributes
{
    public required Extension Extension { get; set; }
}

public class Included
{
    public required Attributes Attributes { get; set; }
}

public class GetFileMetaDataResponse
{
    public required List<Included> Included { get; set; }
}

public class WebView
{
    public required string Href { get; set; }
}