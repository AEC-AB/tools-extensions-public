using System.Security.Cryptography;
using System.Text.Json;
using IdsValidator;
using Xunit;

namespace IdsValidatorTests;

/// <summary>IDS drafts are audited against their own schema, converted to IDS 1.0 and evaluated.</summary>
[Collection("xBim validation")]
public sealed class LegacyIdsTests : IDisposable
{
    private const string Ns = "http://standards.buildingsmart.org/IDS";
    private const string Draft096 = Ns + " " + Ns + "/0.9.6/ids.xsd";
    private const string Code = "<propertySet><simpleValue>TestSet</simpleValue></propertySet><name><simpleValue>Code</simpleValue></name>";
    private readonly string directory = Path.Join(Path.GetTempPath(), "ids-unit-tests", Guid.NewGuid().ToString("N"));
    private readonly string ifc;
    private readonly string ids;

    public LegacyIdsTests()
    {
        Directory.CreateDirectory(directory);
        ifc = Path.Join(directory, "model.ifc");
        ids = Path.Join(directory, "rules.ids");
        File.WriteAllText(ifc, """
            ISO-10303-21;
            HEADER;
            FILE_DESCRIPTION(('ViewDefinition [CoordinationView]'),'2;1');
            FILE_NAME('model.ifc','2026-10-16T00:00:00',(),(),'Unit tests','Unit tests','');
            FILE_SCHEMA(('IFC4'));
            ENDSEC;
            DATA;
            #1=IFCWALL('1hqIFTRjfV6AWq_bMtnZwI',$,'Test wall',$,$,$,$,$,$);
            #2=IFCPROPERTYSINGLEVALUE('Code',$,IFCTEXT('ABC'),$);
            #3=IFCPROPERTYSET('2hqIFTRjfV6AWq_bMtnZwI',$,'TestSet',$,(#2));
            #4=IFCRELDEFINESBYPROPERTIES('3hqIFTRjfV6AWq_bMtnZwI',$,$,$,(#1),#3);
            ENDSEC;
            END-ISO-10303-21;
            """);
    }

    public void Dispose() => Directory.Delete(directory, true);

    private void WriteDraft(string requirement, string specification = "minOccurs=\"1\" maxOccurs=\"unbounded\"", string location = Draft096,
        string applicability = "<entity><name><simpleValue>IFCWALL</simpleValue></name></entity>", string ifcVersion = "IFC4") =>
        File.WriteAllText(ids, $"""
            <ids xmlns="{Ns}" xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:schemaLocation="{location}">
              <info><title>Draft</title></info>
              <specifications>
                <specification name="Draft rule" ifcVersion="{ifcVersion}" {specification}>
                  <applicability>{applicability}</applicability>
                  <requirements>{requirement}</requirements>
                </specification>
              </specifications>
            </ids>
            """);

    private static string Property(string value, string occurs = "", string dataType = "IfcText") =>
        $"<property datatype=\"{dataType}\" {occurs}>{Code}<value><simpleValue>{value}</simpleValue></value></property>";

    private async Task<ValidationReport> Validate()
    {
        await using var engine = new EngineSession();
        return await ValidationService.ValidateAsync(ifc, ids, engine, CancellationToken.None);
    }

    [Theory]
    [InlineData("ABC", "IfcText", "passed")]
    [InlineData("XYZ", "IfcText", "requirements_failed")]
    [InlineData("ABC", "IFCLABEL", "requirements_failed")]
    public async Task Draft_096_property_is_evaluated(string value, string dataType, string expected)
    {
        WriteDraft(Property(value, dataType: dataType));
        var before = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ids)));
        var result = await Validate();
        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Status);
        Assert.Equal("0.9.6", result.IdsVersion);
        Assert.Equal("1.0", result.EvaluatedIdsVersion);
        Assert.Equal("xsi:schemaLocation", result.IdsVersionSource);
        Assert.Contains(result.Warnings, w => w.Code == "IDS_CONVERTED");
        Assert.Equal(before, result.IdsSha256After);
        Assert.Equal(ids, result.IdsPath);
    }

    // Omitted limits are 1 in xs:occurs, so the default is a required facet.
    [Theory]
    [InlineData("", "Missing", "requirements_failed")]
    [InlineData("minOccurs=\"1\"", "Missing", "requirements_failed")]
    [InlineData("minOccurs=\"1\" maxOccurs=\"unbounded\"", "Missing", "requirements_failed")]
    [InlineData("minOccurs=\"0\"", "Missing", "passed")]
    [InlineData("minOccurs=\"0\" maxOccurs=\"1\"", "Missing", "passed")]
    [InlineData("minOccurs=\"0\" maxOccurs=\"0\"", "Missing", "passed")]
    [InlineData("minOccurs=\"0\" maxOccurs=\"0\"", "Code", "requirements_failed")]
    public async Task Facet_occurrence_becomes_cardinality(string occurs, string name, string expected)
    {
        WriteDraft($"<property datatype=\"\" {occurs}>{Code.Replace(">Code<", ">" + name + "<")}</property>");
        var result = await Validate();
        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Status);
    }

    [Theory]
    [InlineData("", "IFCDOOR", "requirements_failed")]
    [InlineData("minOccurs=\"0\" maxOccurs=\"unbounded\"", "IFCDOOR", "passed")]
    [InlineData("minOccurs=\"0\" maxOccurs=\"0\"", "IFCDOOR", "passed")]
    [InlineData("minOccurs=\"0\" maxOccurs=\"0\"", "IFCWALL", "requirements_failed")]
    public async Task Specification_occurrence_moves_to_applicability(string occurs, string entity, string expected)
    {
        WriteDraft("<attribute><name><simpleValue>Name</simpleValue></name></attribute>", occurs,
            applicability: $"<entity><name><simpleValue>{entity}</simpleValue></name></entity>");
        var result = await Validate();
        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Status);
    }

    // The draft defines optional requirements as information only: "passes regardless of outcome".
    [Theory]
    [InlineData("minOccurs=\"0\"")]
    [InlineData("minOccurs=\"0\" maxOccurs=\"unbounded\"")]
    public async Task Optional_requirement_is_reported_but_never_fails(string occurs)
    {
        WriteDraft(Property("WRONG", occurs) + Property("ABC"));
        var result = await Validate();
        Assert.Empty(result.Errors);
        Assert.Equal("passed", result.Status);
        Assert.Equal(1, result.PassedChecks);
        Assert.Equal("Draft rule: property TestSet.Code", Assert.Single(result.IdsRequirementsNotEvaluated));
        Assert.Contains(result.Warnings, w => w.Code == "IDS_OPTIONAL_NOT_EVALUATED");
    }

    [Theory]
    [InlineData("ABC", "requirements_failed")]
    [InlineData("XYZ", "passed")]
    public async Task Prohibited_specification_fails_only_when_all_requirements_are_met(string value, string expected)
    {
        WriteDraft("<attribute><name><simpleValue>Name</simpleValue></name></attribute>" + Property(value), "minOccurs=\"0\" maxOccurs=\"0\"");
        var result = await Validate();
        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public async Task Prohibited_requirement_in_prohibited_specification_is_an_error()
    {
        WriteDraft(Property("ABC", "minOccurs=\"0\" maxOccurs=\"0\""), "minOccurs=\"0\" maxOccurs=\"0\"");
        Assert.Contains((await Validate()).Errors, e => e.Code == "IDS_CONVERSION_FAILED");
    }

    [Fact]
    public async Task Mixed_case_relation_is_accepted()
    {
        WriteDraft("<partOf relation=\"IfcRelAggregates\"><entity><name><simpleValue>IFCBUILDING</simpleValue></name></entity></partOf>");
        var result = await Validate();
        Assert.Empty(result.Errors);
        Assert.Equal("requirements_failed", result.Status);
    }

    // buildingSMART's own 0.9.6 examples use occurrence limits on attributes although the draft schema omits them.
    [Fact]
    public async Task Attribute_occurrence_is_accepted()
    {
        WriteDraft("<attribute minOccurs=\"0\" maxOccurs=\"0\"><name><simpleValue>Name</simpleValue></name></attribute>");
        var result = await Validate();
        Assert.Empty(result.Errors);
        Assert.Equal("requirements_failed", result.Status);
    }

    [Theory]
    [InlineData(Ns + "/ids_05.xsd")]
    [InlineData(Ns + " ids.xsd")]
    [InlineData(Ns + " " + Ns + "/ids_09.xsd")]
    public async Task Outdated_schema_names_are_resolved_from_draft_syntax(string location)
    {
        WriteDraft(Property("ABC"), location: location);
        var result = await Validate();
        Assert.Equal("passed", result.Status);
        Assert.Equal("0.9.6", result.IdsVersion);
        Assert.Contains(result.Warnings, w => w.Code == "IDS_VERSION_INFERRED");
    }

    [Theory]
    [InlineData("0.9.5", "IDS_VERSION_UNSUPPORTED")]
    [InlineData("2.0", "IDS_VERSION_UNSUPPORTED")]
    [InlineData("1.0", "IDS_AUDIT_FAILED")]
    public async Task Draft_syntax_never_overrides_an_explicit_version(string version, string error)
    {
        WriteDraft(Property("ABC"), location: $"{Ns} {Ns}/{version}/ids.xsd");
        var result = await Validate();
        Assert.Equal("technical_error", result.Status);
        Assert.Contains(result.Errors, e => e.Code == error);
    }

    [Theory]
    [InlineData("<property datatype=\"IFCTEXT\" minOccurs=\"2\" maxOccurs=\"3\">" + Code + "</property>", "2..3")]
    [InlineData("<partOf relation=\"IFCRELVOIDSELEMENT\"><entity><name><simpleValue>IFCWALL</simpleValue></name></entity></partOf>", "IFCRELVOIDSELEMENT")]
    [InlineData("<property>" + Code + "</property>", "datatype")]
    public async Task Constructs_without_an_exact_equivalent_are_errors(string requirement, string message)
    {
        WriteDraft(requirement);
        var result = await Validate();
        Assert.Equal("technical_error", result.Status);
        Assert.False(result.Complete);
        Assert.Contains(message, Assert.Single(result.Errors, e => e.Code == "IDS_CONVERSION_FAILED").Message);
        Assert.Empty(result.Findings);
    }

    [Theory]
    [InlineData("Code", "", "incomplete")]
    [InlineData("Missing", "", "requirements_failed")]
    [InlineData("Code", "<value><simpleValue>XYZ</simpleValue></value>", "incomplete")]
    [InlineData("Missing", "<value><simpleValue>XYZ</simpleValue></value>", "requirements_failed")]
    public async Task Invalid_data_type_is_reported_and_presence_is_still_checked(string name, string value, string expected)
    {
        WriteDraft($"<property datatype=\"[unit error]\">{Code.Replace(">Code<", ">" + name + "<")}{value}</property>");
        var result = await Validate();
        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Status);
        Assert.False(result.Complete);
        var skipped = Assert.Single(result.IdsDataTypesNotEvaluated);
        Assert.Contains($"TestSet.{name} has invalid data type '[unit error]'", skipped);
        Assert.Equal(value.Length > 0, skipped.Contains("not the required value"));
        Assert.Contains(result.Warnings, w => w.Code == "IDS_DATATYPE_NOT_EVALUATED");
        Assert.Contains(expected == "incomplete" ? "Incomplete: parts" : "Failed: requirement", Reports.Markdown(result));
    }

    [Fact]
    public async Task Prohibited_requirement_with_invalid_data_type_is_not_evaluated()
    {
        WriteDraft(Property("ABC", "minOccurs=\"0\" maxOccurs=\"0\"", "[unit error]") + Property("ABC"));
        var result = await Validate();
        Assert.Empty(result.Errors);
        Assert.Equal("incomplete", result.Status);
        Assert.Equal(1, result.PassedChecks);
        Assert.Equal(0, result.FailedChecks);
        Assert.Contains("requirement not evaluated", Assert.Single(result.IdsDataTypesNotEvaluated));
    }

    // The second specification proves that the rest of the file is still evaluated.
    [Theory]
    [InlineData("", "", "IfcText", "applicability is empty")]
    [InlineData("<property datatype=\"[unit error]\">" + Code + "</property>", "", "IfcText", "selects elements by invalid data type")]
    [InlineData("<entity><name><simpleValue>IFCWALL</simpleValue></name></entity>", "minOccurs=\"0\" maxOccurs=\"0\"", "[unit error]", "selects elements by invalid data type")]
    public async Task Unusable_specification_is_skipped_and_reported(string applicability, string occurs, string dataType, string reason)
    {
        WriteDraft(Property("ABC", dataType: dataType), occurs, applicability: applicability);
        Assert.Contains("No specification can be evaluated", Assert.Single((await Validate()).Errors, e => e.Code == "IDS_CONVERSION_FAILED").Message);
        var usable = $"<specification name=\"Usable\" ifcVersion=\"IFC4\"><applicability><entity><name><simpleValue>IFCWALL</simpleValue></name></entity></applicability><requirements>{Property("ABC")}</requirements></specification>";
        File.WriteAllText(ids, File.ReadAllText(ids).Replace("</specifications>", usable + "</specifications>"));
        var result = await Validate();
        Assert.Empty(result.Errors);
        Assert.Equal("incomplete", result.Status);
        Assert.False(result.Complete);
        Assert.Equal(1, result.PassedChecks);
        Assert.Contains(reason, Assert.Single(result.IdsSpecificationsSkipped));
        Assert.Contains(result.Warnings, w => w.Code == "IDS_SPECIFICATION_NOT_EVALUATED" && w.Message.Contains("Draft rule"));
    }

    [Fact]
    public async Task Misspelled_data_type_is_still_an_audit_error()
    {
        WriteDraft(Property("ABC", dataType: "IfcLable"));
        Assert.Contains((await Validate()).Errors, e => e.Code == "IDS_AUDIT_FAILED");
    }

    [Fact]
    public async Task Classification_without_system_accepts_any_system()
    {
        var text = File.ReadAllText(ifc).Replace("#4=", "#5=IFCCLASSIFICATION($,$,$,'Any system',$,$,$);\n#6=IFCCLASSIFICATIONREFERENCE($,'A1',$,#5,$,$);\n#7=IFCRELASSOCIATESCLASSIFICATION('4hqIFTRjfV6AWq_bMtnZwI',$,$,$,(#1),#6);\n#4=");
        File.WriteAllText(ifc, text);
        WriteDraft("<classification><value><simpleValue>A1</simpleValue></value></classification>");
        Assert.Equal("passed", (await Validate()).Status);
        WriteDraft("<classification><value><simpleValue>B2</simpleValue></value></classification>");
        Assert.Equal("requirements_failed", (await Validate()).Status);
    }

    [Theory]
    [InlineData("0.9.6")]
    [InlineData("0.9.7")]
    public async Task Ifc4x3_draft_name_is_mapped(string version)
    {
        WriteDraft(Property("ABC"), ifcVersion: "IFC4 IFC4X3");
        if (version == "0.9.7")
            File.WriteAllText(ids, File.ReadAllText(ids).Replace("/0.9.6/", "/0.9.7/").Replace("datatype=\"IfcText\"", "dataType=\"IFCTEXT\"").Replace("<name><simpleValue>Code", "<baseName><simpleValue>Code")
                .Replace("Code</simpleValue></name>", "Code</simpleValue></baseName>").Replace(" minOccurs=\"1\" maxOccurs=\"unbounded\"", "").Replace("<applicability>", "<applicability minOccurs=\"1\" maxOccurs=\"unbounded\">"));
        var result = await Validate();
        Assert.Empty(result.Errors);
        Assert.Equal("passed", result.Status);
        Assert.Equal(version, result.IdsVersion);
        Assert.Contains(result.IdsConversions, c => c.Contains("IFC4X3_ADD2"));
        Assert.Contains("IFC4X3_ADD2", JsonSerializer.Serialize(result.Specifications));
    }

    [Fact]
    public async Task Reports_include_the_converted_document()
    {
        WriteDraft(Property("XYZ"));
        var result = await Validate();
        var output = Path.Join(directory, "report");
        Reports.Write(result, output);
        Assert.Contains("0.9.6, evaluated as 1.0", File.ReadAllText(result.MarkdownPath));
        Assert.Contains("IDS_CONVERTED", File.ReadAllText(result.JsonPath));
        Assert.EndsWith("converted-1.0.ids", result.ConvertedIdsPath);
        await using var engine = new EngineSession();
        var again = await ValidationService.ValidateAsync(ifc, result.ConvertedIdsPath!, engine, CancellationToken.None);
        Assert.Equal("1.0", again.IdsVersion);
        Assert.Equal(result.Status, again.Status);
        Assert.Equal(result.FailedChecks, again.FailedChecks);
    }
}
