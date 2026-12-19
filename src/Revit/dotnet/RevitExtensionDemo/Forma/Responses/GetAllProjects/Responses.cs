namespace RevitExtensionDemo.Forma.Responses.GetAllProjects;
// Root myDeserializedClass = JsonConvert.DeserializeObject<Root>(myJsonResponse);
    public class Attributes
    {
        public string Name { get; set; } = "";
        public List<string> Scopes { get; set; } = [];
        public Extension Extension { get; set; } = default!;
    }

    public class Checklists
    {
        public Data Data { get; set; } = default!;
        public Meta Meta { get; set; } = default!;
    }

    public class Cost
    {
        public Data Data { get; set; } = default!;
        public Meta Meta { get; set; } = default!;
    }

    public class Data
    {
        public string ProjectType { get; set; } = "";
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

    public class Hub
    {
        public Data Data { get; set; } = default!;
        public Links Links { get; set; } = default!;
    }

    public class Issues
    {
        public Data Data { get; set; } = default!;
        public Meta Meta { get; set; } = default!;
    }

    public class Jsonapi
    {
        public string Version { get; set; } = "";
    }

    public class Link
    {
        public string Href { get; set; } = "";
    }

    public class Links
    {
        public Self Self { get; set; } = default!;
        public WebView WebView { get; set; } = default!;
        public Related Related { get; set; } = default!;
    }

    public class Locations
    {
        public Data Data { get; set; } = default!;
        public Meta Meta { get; set; } = default!;
    }

    public class Markups
    {
        public Data Data { get; set; } = default!;
        public Meta Meta { get; set; } = default!;
    }

    public class Meta
    {
        public Link Link { get; set; } = default!;
    }

    public class Related
    {
        public string Href { get; set; } = "";
    }

    public class Relationships
    {
        public Hub Hub { get; set; } = default!;
        public RootFolder RootFolder { get; set; } = default!;
        public TopFolders TopFolders { get; set; } = default!;
        public Issues Issues { get; set; } = default!;
        public Submittals Submittals { get; set; } = default!;
        public Rfis Rfis { get; set; } = default!;
        public Markups Markups { get; set; } = default!;
        public Checklists Checklists { get; set; } = default!;
        public Cost Cost { get; set; } = default!;
        public Locations Locations { get; set; } = default!;
    }

    public class Rfis
    {
        public Data Data { get; set; } = default!;
        public Meta Meta { get; set; } = default!;
    }

    public class GetAllProjectsResponse
    {
        public Jsonapi Jsonapi { get; set; } = default!;
        public Links Links { get; set; } = default!;
        public List<Data> Data { get; set; } = [];
    }

    public class RootFolder
    {
        public Data Data { get; set; } = default!;
        public Meta Meta { get; set; } = default!;
    }

    public class Schema
    {
        public string Href { get; set; } = "";
    }

    public class Self
    {
        public string Href { get; set; } = "";
    }

    public class Submittals
    {
        public Data Data { get; set; } = default!;
        public Meta Meta { get; set; } = default!;
    }

    public class TopFolders
    {
        public Links Links { get; set; } = default!;
    }

    public class WebView
    {
        public string Href { get; set; } = "";
    }

