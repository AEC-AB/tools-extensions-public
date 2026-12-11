using System.Globalization;
using System.Text.Json;
using IdsValidator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xbim.IDS.Validator.Core.Interfaces;
using Xbim.Ifc;
using Xbim.InformationSpecifications;
using Xunit;

namespace IdsValidatorTests;

[Collection("xBim validation")]
public sealed class StandardsRegressionTests : IDisposable
{
    private readonly string directory = Path.Join(Path.GetTempPath(), "ids-standards-tests", Guid.NewGuid().ToString("N"));
    private const string GlobalId = "1hqIFTRjfV6AWq_bMtnZwI";
    private const string Range = "<xs:restriction base='xs:double'><xs:minInclusive value='1'/><xs:maxInclusive value='5'/></xs:restriction>";

    private async Task<ValidationReport> Validate(string data, string applicability, string requirement, string schema = "IFC4", string minimum = "1", string? expectedError = null, string projectUnits = "#22")
    {
        Directory.CreateDirectory(directory);
        var ifc = Path.Join(directory, "model.ifc");
        var ids = Path.Join(directory, "rules.ids");
        File.WriteAllText(ifc, $$"""
            ISO-10303-21;
            HEADER;
            FILE_DESCRIPTION(('ViewDefinition [CoordinationView]'),'2;1');
            FILE_NAME('model.ifc','2026-12-09T00:00:00',(),(),'Unit tests','Unit tests','');
            FILE_SCHEMA(('{{schema}}'));
            ENDSEC;
            DATA;
            {{data}}
            #20=IFCPROJECT('2hqIFTRjfV6AWq_bMtnZwI',$,'Test project',$,$,$,$,$,#21);
            #21=IFCUNITASSIGNMENT(({{projectUnits}}));
            #22=IFCSIUNIT(*,.LENGTHUNIT.,.MILLI.,.METRE.);
            ENDSEC;
            END-ISO-10303-21;
            """);
        File.WriteAllText(ids, $$"""
            <ids xmlns="http://standards.buildingsmart.org/IDS" xmlns:xs="http://www.w3.org/2001/XMLSchema"
                 xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                 xsi:schemaLocation="http://standards.buildingsmart.org/IDS http://standards.buildingsmart.org/IDS/1.0/ids.xsd">
              <info><title>Standards regression</title></info>
              <specifications><specification name="Regression" identifier="REGRESSION" ifcVersion="{{schema}}">
                <applicability minOccurs="{{minimum}}" maxOccurs="unbounded">{{applicability}}</applicability>
                <requirements>{{requirement}}</requirements>
              </specification></specifications>
            </ids>
            """);
        await using var engine = new EngineSession();
        var result = await ValidationService.ValidateAsync(ifc, ids, engine, CancellationToken.None);
        if (expectedError is null)
        {
            Assert.Empty(result.Errors);
            Assert.True(result.Complete);
        }
        else
        {
            Assert.Contains(result.Errors, e => e.Code == expectedError);
            Assert.False(result.Complete);
        }
        Assert.Equal(result.IfcSha256Before, result.IfcSha256After);
        Assert.Equal(result.IdsSha256Before, result.IdsSha256After);
        return result;
    }

    private static string Entity(string name) => $"<entity><name><simpleValue>{name}</simpleValue></name></entity>";
    private static string Property(string? value = null, string? dataType = null, string? cardinality = null) =>
        $"<property{(dataType is null ? "" : $" dataType='{dataType}'")}{(cardinality is null ? "" : $" cardinality='{cardinality}'")}><propertySet><simpleValue>TestProperties</simpleValue></propertySet><baseName><simpleValue>Code</simpleValue></baseName>{(value is null ? "" : $"<value>{value}</value>")}</property>";

    private static string Model(string owner, string property, string extra = "") => owner switch
    {
        "material" => $"#1=IFCMATERIAL('Test material',$,$);\n{property}\n#3=IFCMATERIALPROPERTIES('TestProperties',$,(#2),#1);\n{extra}",
        "profile" => $"#1=IFCRECTANGLEPROFILEDEF(.AREA.,'Test profile',$,1.,1.);\n{property}\n#3=IFCPROFILEPROPERTIES('TestProperties',$,(#2),#1);\n{extra}",
        "wall" => $"#1=IFCWALL('{GlobalId}',$,'Test wall',$,$,$,$,$,$);\n{property}\n#3=IFCPROPERTYSET('0hqIFTRjfV6AWq_bMtnZwI',$,'TestProperties',$,(#2));\n#4=IFCRELDEFINESBYPROPERTIES('3hqIFTRjfV6AWq_bMtnZwI',$,$,$,(#1),#3);\n{extra}",
        "type" => $"#1=IFCWALLTYPE('{GlobalId}',$,'Test type',$,$,(#3),$,$,$,.NOTDEFINED.);\n{property}\n#3=IFCPROPERTYSET('0hqIFTRjfV6AWq_bMtnZwI',$,'TestProperties',$,(#2));\n{extra}",
        _ => throw new ArgumentException("Unknown fixture owner", nameof(owner))
    };

    private static string EntityName(string owner) => owner switch
    { "material" => "IFCMATERIAL", "profile" => "IFCRECTANGLEPROFILEDEF", "wall" => "IFCWALL", "type" => "IFCWALLTYPE", _ => throw new ArgumentException("Unknown fixture owner") };

    [Theory]
    [InlineData("material", "$")]
    [InlineData("profile", "$")]
    [InlineData("material", "IFCLABEL('')")]
    [InlineData("profile", "IFCLABEL('')")]
    public async Task Prohibited_resource_property_must_be_absent_even_when_empty(string owner, string value)
    {
        var report = await Validate(Model(owner, $"#2=IFCPROPERTYSINGLEVALUE('Code',$,{value},$);"), Entity(EntityName(owner)), Property(cardinality: "prohibited"));
        Assert.Equal("requirements_failed", report.Status);
        Assert.Equal(1, report.FailedChecks);
    }

    [Theory]
    [InlineData("material")]
    [InlineData("profile")]
    public async Task Prohibited_resource_property_passes_when_absent(string owner)
    {
        var report = await Validate(Model(owner, "#2=IFCPROPERTYSINGLEVALUE('Other',$,$,$);"), Entity(EntityName(owner)), Property(cardinality: "prohibited"));
        Assert.Equal("passed", report.Status);
    }

    [Theory]
    [InlineData("IFC4", "property", false)]
    [InlineData("IFC4", "property", true)]
    [InlineData("IFC4", "attribute", false)]
    [InlineData("IFC4", "attribute", true)]
    [InlineData("IFC2X3", "property", false)]
    [InlineData("IFC2X3", "property", true)]
    [InlineData("IFC2X3", "attribute", false)]
    [InlineData("IFC2X3", "attribute", true)]
    public async Task Material_applicability_keeps_candidates_after_property_or_attribute(string schema, string facet, bool withEntity)
    {
        var data = Model("wall", "#2=IFCPROPERTYSINGLEVALUE('Code',$,IFCLABEL('X'),$);",
            $"#5=IFCMATERIAL('Concrete'{(schema == "IFC4" ? ",$,$" : "")});\n#6=IFCRELASSOCIATESMATERIAL('0hqIFTRjfV6AWq_bMtnZwJ',$,$,$,(#1),#5);");
        if (schema == "IFC2X3") data = data.Replace(",$,$,$,$,$,$);", ",$,$,$,$,$);");
        var applicability = (withEntity ? Entity("IFCWALL") : "") +
            (facet == "property" ? Property("<simpleValue>X</simpleValue>", "IFCLABEL") : "<attribute><name><simpleValue>Name</simpleValue></name><value><simpleValue>Test wall</simpleValue></value></attribute>") +
            "<material><value><simpleValue>Concrete</simpleValue></value></material>";
        var report = await Validate(data, applicability,
            "<attribute><name><simpleValue>Name</simpleValue></name><value><simpleValue>Expected wall</simpleValue></value></attribute>", schema, minimum: "0");
        Assert.Equal(1, report.ElementsChecked);
        Assert.Equal("requirements_failed", report.Status);
        Assert.Equal(GlobalId, Assert.Single(report.Violations).GlobalId);
    }

    public static IEnumerable<object[]> CollectionCases()
    {
        foreach (var owner in new[] { "material", "profile", "wall", "type" })
        foreach (var kind in new[] { "list", "enumeration", "table", "bounded" })
        {
            yield return [owner, kind, "2.", "100.", true, "requirements_failed"];
            yield return [owner, kind, "100.", "2.", true, "requirements_failed"];
            yield return [owner, kind, "2.", "3.", true, "passed"];
            yield return [owner, kind, "2.", "100.", false, "passed"];
        }
    }

    private static string Collection(string kind, string first, string second) => kind switch
    {
        "list" => $"#2=IFCPROPERTYLISTVALUE('Code',$,(IFCREAL({first}),IFCREAL({second})),$);",
        "enumeration" => $"#2=IFCPROPERTYENUMERATEDVALUE('Code',$,(IFCREAL({first}),IFCREAL({second})),$);",
        "table" => $"#2=IFCPROPERTYTABLEVALUE('Code',$,(IFCREAL({first})),(IFCREAL({second})),$,$,$,$);",
        "bounded" => $"#2=IFCPROPERTYBOUNDEDVALUE('Code',$,IFCREAL({second}),IFCREAL({first}),$,$);",
        _ => throw new ArgumentException("Unknown collection kind")
    };

    [Theory]
    [MemberData(nameof(CollectionCases))]
    public async Task Ranges_check_every_collection_value_and_simple_values_check_any(string owner, string kind, string first, string second, bool range, string expected)
    {
        var report = await Validate(Model(owner, Collection(kind, first, second)), Entity(EntityName(owner)),
            Property(range ? Range : "<simpleValue>2</simpleValue>", "IFCREAL"));
        Assert.Equal(expected, report.Status);
        if (expected == "requirements_failed") Assert.Equal(1, report.FailedChecks);
    }

    [Theory]
    [InlineData("material", "#23", "2", "passed", "2")]
    [InlineData("profile", "#23", "2", "passed", "2")]
    [InlineData("material", "#23", "0.002", "requirements_failed", "2")]
    [InlineData("profile", "#23", "0.002", "requirements_failed", "2")]
    [InlineData("material", "$", "0.002", "passed", "0.002")]
    [InlineData("profile", "$", "0.002", "passed", "0.002")]
    public async Task Explicit_property_units_override_project_units_in_checks_and_evidence(string owner, string unit, string expectedValue, string status, string evidence)
    {
        var report = await Validate(Model(owner, $"#2=IFCPROPERTYSINGLEVALUE('Code',$,IFCLENGTHMEASURE(2.),{unit});", "#23=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);"), Entity(EntityName(owner)),
            Property($"<simpleValue>{expectedValue}</simpleValue>", "IFCLENGTHMEASURE"));
        Assert.Equal(status, report.Status);
        var actual = JsonSerializer.SerializeToElement(Assert.Single(report.Findings).Actual, JsonConfig.Options);
        var value = actual.GetProperty("engineEvidence").GetProperty("actual").EnumerateArray().Single(v => v.GetProperty("field").GetString() == "PropertyValue").GetProperty("value");
        Assert.Equal(double.Parse(evidence, CultureInfo.InvariantCulture), double.Parse(value.ToString(), CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("material")]
    [InlineData("profile")]
    [InlineData("wall")]
    [InlineData("type")]
    public async Task Enumeration_restrictions_retain_any_match_semantics(string owner)
    {
        const string enumeration = "<xs:restriction base='xs:double'><xs:enumeration value='2'/><xs:enumeration value='3'/></xs:restriction>";
        var report = await Validate(Model(owner, Collection("list", "2.", "100.")), Entity(EntityName(owner)), Property(enumeration, "IFCREAL"));
        Assert.Equal("passed", report.Status);
    }

    [Theory]
    [InlineData("material", "list")]
    [InlineData("profile", "list")]
    [InlineData("material", "enumeration")]
    [InlineData("profile", "enumeration")]
    [InlineData("material", "bounded")]
    [InlineData("profile", "bounded")]
    public async Task Collection_values_use_their_explicit_units(string owner, string kind)
    {
        var property = kind switch
        {
            "list" => "#2=IFCPROPERTYLISTVALUE('Code',$,(IFCLENGTHMEASURE(2.),IFCLENGTHMEASURE(3.)),#23);",
            "enumeration" => "#2=IFCPROPERTYENUMERATEDVALUE('Code',$,(IFCLENGTHMEASURE(2.),IFCLENGTHMEASURE(3.)),#24);\n#24=IFCPROPERTYENUMERATION('Codes',(IFCLENGTHMEASURE(2.),IFCLENGTHMEASURE(3.)),#23);",
            "bounded" => "#2=IFCPROPERTYBOUNDEDVALUE('Code',$,IFCLENGTHMEASURE(3.),IFCLENGTHMEASURE(2.),#23,$);",
            _ => throw new ArgumentException("Unknown fixture kind")
        };
        var report = await Validate(Model(owner, property, "#23=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);"), Entity(EntityName(owner)), Property(Range, "IFCLENGTHMEASURE"));
        Assert.Equal("passed", report.Status);
    }

    [Theory]
    [InlineData("material")]
    [InlineData("profile")]
    public async Task Equal_table_values_keep_their_distinct_axis_units(string owner)
    {
        var report = await Validate(Model(owner, "#2=IFCPROPERTYTABLEVALUE('Code',$,(IFCLENGTHMEASURE(2.)),(IFCLENGTHMEASURE(2.)),$,#23,#22,$);",
            "#23=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);"), Entity(EntityName(owner)), Property(Range, "IFCLENGTHMEASURE"));
        Assert.Equal("requirements_failed", report.Status);
        Assert.Contains("0.002,2", JsonSerializer.Serialize(Assert.Single(report.Violations).Actual));
    }

    public static IEnumerable<object[]> UnitCases()
    {
        const string dimensions = "#26=IFCDIMENSIONALEXPONENTS(1,0,0,0,0,0,0);";
        foreach (var owner in new[] { "material", "profile" })
        {
            yield return [owner, "IFCLENGTHMEASURE", "2.", "0.6096", "#23=IFCCONVERSIONBASEDUNIT(#26,.LENGTHUNIT.,'Foot',#24);\n#24=IFCMEASUREWITHUNIT(IFCREAL(0.3048),#25);\n#25=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);\n" + dimensions];
            yield return [owner, "IFCAREAMEASURE", "2.", "0.000002", "#23=IFCSIUNIT(*,.AREAUNIT.,.MILLI.,.SQUARE_METRE.);"];
            yield return [owner, "IFCVOLUMEMEASURE", "2.", "0.000000002", "#23=IFCSIUNIT(*,.VOLUMEUNIT.,.MILLI.,.CUBIC_METRE.);"];
            yield return [owner, "IFCMASSMEASURE", "2.", "2", "#23=IFCSIUNIT(*,.MASSUNIT.,.KILO.,.GRAM.);"];
            yield return [owner, "IFCTHERMODYNAMICTEMPERATUREMEASURE", "20.", "293.15", "#23=IFCSIUNIT(*,.THERMODYNAMICTEMPERATUREUNIT.,$,.DEGREE_CELSIUS.);"];
            yield return [owner, "IFCTHERMODYNAMICTEMPERATUREMEASURE", "68.", "293.15", "#23=IFCCONVERSIONBASEDUNITWITHOFFSET(#26,.THERMODYNAMICTEMPERATUREUNIT.,'Fahrenheit',#24,459.67);\n#24=IFCMEASUREWITHUNIT(IFCREAL(0.5555555555555556),#25);\n#25=IFCSIUNIT(*,.THERMODYNAMICTEMPERATUREUNIT.,$,.KELVIN.);\n#26=IFCDIMENSIONALEXPONENTS(0,0,0,0,1,0,0);"];
            yield return [owner, "IFCMASSDENSITYMEASURE", "2.", "2000000000", "#23=IFCDERIVEDUNIT((#24,#25),.MASSDENSITYUNIT.,$);\n#24=IFCDERIVEDUNITELEMENT(#26,1);\n#25=IFCDERIVEDUNITELEMENT(#22,-3);\n#26=IFCSIUNIT(*,.MASSUNIT.,.KILO.,.GRAM.);"];
        }
    }

    [Theory]
    [MemberData(nameof(UnitCases))]
    public async Task Explicit_units_convert_to_standard_si_values(string owner, string type, string raw, string expected, string unitDefinition)
    {
        var report = await Validate(Model(owner, $"#2=IFCPROPERTYSINGLEVALUE('Code',$,{type}({raw}),#23);", unitDefinition),
            Entity(EntityName(owner)), Property($"<simpleValue>{expected}</simpleValue>", type));
        Assert.True(report.Status == "passed", JsonSerializer.Serialize(report.Findings, JsonConfig.Options));
        var actual = JsonSerializer.SerializeToElement(Assert.Single(report.Findings).Actual, JsonConfig.Options);
        var value = actual.GetProperty("engineEvidence").GetProperty("actual").EnumerateArray()
            .Single(v => v.GetProperty("field").GetString() == "PropertyValue").GetProperty("value");
        var expectedNumber = double.Parse(expected, CultureInfo.InvariantCulture);
        Assert.InRange(double.Parse(value.ToString(), CultureInfo.InvariantCulture), expectedNumber * (1 - 1e-12), expectedNumber * (1 + 1e-12));
    }

    [Theory]
    [InlineData("0.", "passed")]
    [InlineData("-0.", "passed")]
    [InlineData("0.000000000000001", "technical_error")]
    [InlineData("-0.000000000000001", "technical_error")]
    public async Task Derived_units_allow_exact_zero_and_reject_even_tiny_additive_offsets(string offset, string expected)
    {
        var report = await Validate(Model("material", "#2=IFCPROPERTYSINGLEVALUE('Code',$,IFCTEMPERATUREGRADIENTMEASURE(2.),#23);", $$"""
            #23=IFCDERIVEDUNIT((#24,#25),.TEMPERATUREGRADIENTUNIT.,$);
            #24=IFCDERIVEDUNITELEMENT(#26,1);
            #25=IFCDERIVEDUNITELEMENT(#27,-1);
            #26=IFCCONVERSIONBASEDUNITWITHOFFSET(#28,.THERMODYNAMICTEMPERATUREUNIT.,'Test scale',#29,{{offset}});
            #27=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);
            #28=IFCDIMENSIONALEXPONENTS(0,0,0,0,1,0,0);
            #29=IFCMEASUREWITHUNIT(IFCREAL(1.),#30);
            #30=IFCSIUNIT(*,.THERMODYNAMICTEMPERATUREUNIT.,$,.KELVIN.);
            """), Entity("IFCMATERIAL"), Property("<simpleValue>2</simpleValue>", "IFCTEMPERATUREGRADIENTMEASURE"),
            expectedError: expected == "technical_error" ? "ENGINE_CHECK_ERROR" : null);
        Assert.Equal(expected, report.Status);
        if (expected == "technical_error")
            Assert.Contains(report.Errors, e => e.Message.Contains("Offset units cannot be combined", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("material")]
    [InlineData("profile")]
    [InlineData("wall")]
    public async Task Bounded_properties_cannot_hide_a_missing_range_endpoint_with_a_setpoint(string owner)
    {
        var report = await Validate(Model(owner, "#2=IFCPROPERTYBOUNDEDVALUE('Code',$,$,$,$,IFCREAL(2.));"),
            Entity(EntityName(owner)), Property(Range, "IFCREAL"));
        Assert.Equal("requirements_failed", report.Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Range_applicability_rejects_a_collection_with_one_out_of_range_value(bool withEntity)
    {
        var report = await Validate(Model("wall", Collection("list", "2.", "100.")),
            (withEntity ? Entity("IFCWALL") : "") + Property(Range, "IFCREAL"),
            "<attribute><name><simpleValue>Name</simpleValue></name><value><simpleValue>Expected wall</simpleValue></value></attribute>", minimum: "0");
        Assert.Equal("passed", report.Status);
        Assert.Equal(0, report.ElementsChecked);
    }

    [Theory]
    [InlineData("3.", "100.", "passed")]
    [InlineData("100.", "3.", "requirements_failed")]
    public async Task Ordinary_ranges_keep_occurrence_properties_ahead_of_type_properties(string ownValue, string typeValue, string expected)
    {
        var report = await Validate(Model("wall", Collection("list", "2.", ownValue), $$"""
            #5=IFCWALLTYPE('0hqIFTRjfV6AWq_bMtnZwJ',$,'Test type',$,$,(#6),$,$,$,.NOTDEFINED.);
            #6=IFCPROPERTYSET('2hqIFTRjfV6AWq_bMtnZwJ',$,'TestProperties',$,(#7));
            #7=IFCPROPERTYLISTVALUE('Code',$,(IFCREAL(2.),IFCREAL({{typeValue}})),$);
            #8=IFCRELDEFINESBYTYPE('3hqIFTRjfV6AWq_bMtnZwJ',$,$,$,(#1),#5);
            """), Entity("IFCWALL"), Property(Range, "IFCREAL"));
        Assert.Equal(expected, report.Status);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Property_first_applicability_normalizes_before_selecting(bool withEntity, bool range)
    {
        var report = await Validate(Model("wall", "#2=IFCPROPERTYLISTVALUE('Code',$,(IFCLENGTHMEASURE(2000.),IFCLENGTHMEASURE(3000.)),$);"),
            (withEntity ? Entity("IFCWALL") : "") + Property(range ? Range : "<simpleValue>2</simpleValue>", "IFCLENGTHMEASURE"),
            "<attribute><name><simpleValue>Name</simpleValue></name><value><simpleValue>Expected wall</simpleValue></value></attribute>", minimum: "0");
        Assert.Equal(1, report.ElementsChecked);
        Assert.Equal("requirements_failed", report.Status);
    }

    [Theory]
    [InlineData("wall", "2", "passed")]
    [InlineData("type", "2", "passed")]
    [InlineData("wall", "0.002", "requirements_failed")]
    [InlineData("type", "0.002", "requirements_failed")]
    public async Task Ordinary_explicit_units_are_authoritative_for_validation_and_evidence(string owner, string expected, string status)
    {
        var report = await Validate(Model(owner, "#2=IFCPROPERTYSINGLEVALUE('Code',$,IFCLENGTHMEASURE(2.),#23);", "#23=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);"),
            Entity(EntityName(owner)), Property($"<simpleValue>{expected}</simpleValue>", "IFCLENGTHMEASURE"));
        Assert.Equal(status, report.Status);
        var actual = JsonSerializer.SerializeToElement(Assert.Single(report.Findings).Actual, JsonConfig.Options);
        var value = actual.GetProperty("engineEvidence").GetProperty("actual").EnumerateArray()
            .Single(v => v.GetProperty("field").GetString() == "PropertyValue").GetProperty("value");
        Assert.Equal("2", value.GetString());
    }

    [Theory]
    [InlineData("wall", "$")]
    [InlineData("type", "$")]
    [InlineData("wall", "IFCLABEL('')")]
    [InlineData("type", "IFCLABEL('')")]
    public async Task Ordinary_prohibited_properties_must_be_absent_even_when_empty(string owner, string value)
    {
        var report = await Validate(Model(owner, $"#2=IFCPROPERTYSINGLEVALUE('Code',$,{value},$);"), Entity(EntityName(owner)), Property(cardinality: "prohibited"));
        Assert.Equal("requirements_failed", report.Status);
    }

    public static IEnumerable<object[]> BoundedScalarCases()
    {
        foreach (var owner in new[] { "material", "profile", "wall", "type" })
        {
            yield return [owner, "2.", "4.", "$", "3", "passed"];
            yield return [owner, "2.", "4.", "$", "2", "passed"];
            yield return [owner, "2.", "4.", "$", "4", "passed"];
            yield return [owner, "2.", "4.", "$", "5", "requirements_failed"];
            yield return [owner, "2.", "$", "$", "3", "passed"];
            yield return [owner, "$", "4.", "$", "3", "passed"];
            yield return [owner, "2.", "$", "$", "1", "requirements_failed"];
            yield return [owner, "$", "4.", "$", "5", "requirements_failed"];
            yield return [owner, "$", "$", "IFCREAL(3.)", "3", "requirements_failed"];
            yield return [owner, "2.", "4.", "IFCREAL(5.)", "5", "requirements_failed"];
            yield return [owner, "1.", "5.", "IFCREAL(3.)", "2", "passed"];
        }
    }

    [Theory]
    [MemberData(nameof(BoundedScalarCases))]
    public async Task Bounded_scalar_constraints_use_interval_containment(string owner, string lower, string upper, string setpoint, string expected, string status)
    {
        var low = lower == "$" ? "$" : $"IFCREAL({lower})";
        var high = upper == "$" ? "$" : $"IFCREAL({upper})";
        var report = await Validate(Model(owner, $"#2=IFCPROPERTYBOUNDEDVALUE('Code',$,{high},{low},$,{setpoint});"),
            Entity(EntityName(owner)), Property($"<simpleValue>{expected}</simpleValue>", "IFCREAL"));
        Assert.Equal(status, report.Status);
    }

    [Theory]
    [InlineData("wall", true, false, "requirements_failed")]
    [InlineData("type", true, false, "requirements_failed")]
    [InlineData("wall", true, true, "passed")]
    [InlineData("type", true, true, "passed")]
    [InlineData("wall", false, false, "passed")]
    [InlineData("type", false, false, "passed")]
    public async Task Every_wildcard_matching_property_set_must_contain_the_required_property(string owner, bool wildcard, bool secondHasCode, string expected)
    {
        var data = Model(owner, "#2=IFCPROPERTYSINGLEVALUE('Reference',$,IFCLABEL('X'),$);", $$"""
            #5=IFCPROPERTYSINGLEVALUE('{{(secondHasCode ? "Reference" : "Other")}}',$,IFCLABEL('X'),$);
            #6=IFCPROPERTYSET('0hqIFTRjfV6AWq_bMtnZwJ',$,'OtherProperties',$,(#5));
            """);
        if (owner == "wall") data += "\n#7=IFCRELDEFINESBYPROPERTIES('3hqIFTRjfV6AWq_bMtnZwJ',$,$,$,(#1),#6);";
        else data = data.Replace("(#3)", "(#3,#6)");
        var requirement = Property("<simpleValue>X</simpleValue>", "IFCLABEL").Replace("<simpleValue>Code</simpleValue>", "<simpleValue>Reference</simpleValue>");
        if (wildcard) requirement = requirement.Replace("<simpleValue>TestProperties</simpleValue>", "<xs:restriction base='xs:string'><xs:pattern value='.*'/></xs:restriction>");
        var report = await Validate(data, Entity(EntityName(owner)), requirement);
        Assert.Equal(expected, report.Status);
    }

    [Theory]
    [InlineData("material", "2000000000", "passed")]
    [InlineData("profile", "2000000000", "passed")]
    [InlineData("wall", "2000000000", "passed")]
    [InlineData("type", "2000000000", "passed")]
    [InlineData("material", "2", "requirements_failed")]
    [InlineData("profile", "2", "requirements_failed")]
    public async Task Project_derived_units_normalize_without_a_property_override(string owner, string expected, string status)
    {
        var report = await Validate(Model(owner, "#2=IFCPROPERTYSINGLEVALUE('Code',$,IFCMASSDENSITYMEASURE(2.),$);", """
            #23=IFCDERIVEDUNIT((#24,#25),.MASSDENSITYUNIT.,$);
            #24=IFCDERIVEDUNITELEMENT(#26,1);
            #25=IFCDERIVEDUNITELEMENT(#22,-3);
            #26=IFCSIUNIT(*,.MASSUNIT.,.KILO.,.GRAM.);
            """), Entity(EntityName(owner)), Property($"<simpleValue>{expected}</simpleValue>", "IFCMASSDENSITYMEASURE"), projectUnits: "#22,#23");
        Assert.Equal(status, report.Status);
        var actual = JsonSerializer.SerializeToElement(Assert.Single(report.Findings).Actual, JsonConfig.Options);
        var value = actual.GetProperty("engineEvidence").GetProperty("actual").EnumerateArray()
            .Single(v => v.GetProperty("field").GetString() == "PropertyValue").GetProperty("value");
        Assert.InRange(double.Parse(value.ToString(), CultureInfo.InvariantCulture), 1999999999.99, 2000000000.01);
    }

    [Theory]
    [InlineData("wall", false)]
    [InlineData("type", false)]
    [InlineData("wall", true)]
    [InlineData("type", true)]
    public async Task Explicit_unit_applicability_keeps_matching_objects_through_material_filter(string owner, bool withEntity)
    {
        var report = await Validate(Model(owner, "#2=IFCPROPERTYSINGLEVALUE('Code',$,IFCLENGTHMEASURE(2.),#23);", """
            #23=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);
            #5=IFCMATERIAL('Concrete',$,$);
            #6=IFCRELASSOCIATESMATERIAL('3hqIFTRjfV6AWq_bMtnZwJ',$,$,$,(#1),#5);
            """), (withEntity ? Entity(EntityName(owner)) : "") + Property("<simpleValue>2</simpleValue>", "IFCLENGTHMEASURE") +
            "<material><value><simpleValue>Concrete</simpleValue></value></material>", Property("<simpleValue>3</simpleValue>", "IFCLENGTHMEASURE"), minimum: "0");
        Assert.Equal(1, report.ElementsChecked);
        Assert.Equal("requirements_failed", report.Status);
    }

    [Theory]
    [InlineData("material", false)]
    [InlineData("profile", false)]
    [InlineData("wall", false)]
    [InlineData("type", false)]
    [InlineData("material", true)]
    [InlineData("profile", true)]
    [InlineData("wall", true)]
    [InlineData("type", true)]
    public async Task Bounded_scalar_applicability_uses_the_interval(string owner, bool withEntity)
    {
        var report = await Validate(Model(owner, "#2=IFCPROPERTYBOUNDEDVALUE('Code',$,IFCREAL(4.),IFCREAL(2.),$,$);"),
            (withEntity ? Entity(EntityName(owner)) : "") + Property("<simpleValue>3</simpleValue>", "IFCREAL"),
            Property("<simpleValue>5</simpleValue>", "IFCREAL"), minimum: "0");
        Assert.Equal(1, report.ElementsChecked);
        Assert.Equal("requirements_failed", report.Status);
    }

    public static IEnumerable<object[]> NormalizedBoundedCases()
    {
        foreach (var owner in new[] { "material", "profile", "wall", "type" })
        foreach (var explicitUnit in new[] { true, false })
        foreach (var range in new[] { true, false })
            yield return [owner, explicitUnit, range];
    }

    [Theory]
    [MemberData(nameof(NormalizedBoundedCases))]
    public async Task Bounded_checks_use_normalized_interval_endpoints(string owner, bool explicitUnit, bool range)
    {
        var lower = explicitUnit ? "2." : "2000.";
        var upper = explicitUnit ? "4." : "4000.";
        var report = await Validate(Model(owner, $"#2=IFCPROPERTYBOUNDEDVALUE('Code',$,IFCLENGTHMEASURE({upper}),IFCLENGTHMEASURE({lower}),{(explicitUnit ? "#23" : "$")},$);",
            "#23=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);"), Entity(EntityName(owner)), Property(range ? Range : "<simpleValue>3</simpleValue>", "IFCLENGTHMEASURE"));
        Assert.Equal("passed", report.Status);
    }

    [Theory]
    [InlineData("wall", false, "2000.", "passed")]
    [InlineData("type", false, "2000.", "passed")]
    [InlineData("wall", true, "2000.", "passed")]
    [InlineData("type", true, "2000.", "passed")]
    [InlineData("wall", true, "6000.", "requirements_failed")]
    [InlineData("type", true, "6000.", "requirements_failed")]
    public async Task Native_quantity_fallback_keeps_original_rules_and_authoritative_simple_values(string owner, bool sameName, string quantity, string expected)
    {
        var data = Model(owner, "#2=IFCPROPERTYSINGLEVALUE('Code',$,IFCLENGTHMEASURE(2.),#23);", $$"""
            #23=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);
            #5=IFCQUANTITYLENGTH('Code',$,$,{{quantity}},$);
            #6=IFCELEMENTQUANTITY('0hqIFTRjfV6AWq_bMtnZwJ',$,'{{(sameName ? "TestProperties" : "TestQuantities")}}',$,$,(#5));
            """);
        if (owner == "wall") data += "\n#7=IFCRELDEFINESBYPROPERTIES('3hqIFTRjfV6AWq_bMtnZwJ',$,$,$,(#1),#6);";
        else data = data.Replace("(#3)", "(#3,#6)");
        var requirement = Property("<simpleValue>2</simpleValue>", "IFCLENGTHMEASURE")
            .Replace("<simpleValue>TestProperties</simpleValue>", "<xs:restriction base='xs:string'><xs:pattern value='Test.*'/></xs:restriction>");
        var report = await Validate(data, Entity(EntityName(owner)), requirement);
        Assert.Equal(expected, report.Status);
        Assert.All(report.Findings, f => Assert.Equal("S0001:REGRESSION/R001", f.RuleId));
        var evidence = JsonSerializer.Serialize(report.Findings);
        Assert.DoesNotContain("0.002", evidence);
    }

    private const string RelatedModel = """
        #5=IFCCLASSIFICATION($,$,$,'Test system',$,$,$);
        #6=IFCCLASSIFICATIONREFERENCE($,'A',$,#5,$,$);
        #7=IFCRELASSOCIATESCLASSIFICATION('0hqIFTRjfV6AWq_bMtnZwJ',$,$,$,(#1),#6);
        #8=IFCBUILDINGSTOREY('2hqIFTRjfV6AWq_bMtnZwJ',$,'Test floor',$,$,$,$,$,.ELEMENT.,0.);
        #9=IFCRELAGGREGATES('3hqIFTRjfV6AWq_bMtnZwJ',$,$,$,#8,(#1));
        """;

    public static IEnumerable<object[]> SelectorOrders()
    {
        foreach (var selector in new[] { "property", "attribute" })
        foreach (var downstream in new[] { "classification", "partOf" })
        foreach (var entityFirst in new[] { false, true })
        foreach (var reversed in new[] { false, true })
        foreach (var matching in new[] { false, true })
            yield return [selector, downstream, entityFirst, reversed, matching];
    }

    [Theory]
    [MemberData(nameof(SelectorOrders))]
    public async Task Registered_filters_keep_candidates_in_both_selector_orders(string selector, string downstream, bool entityFirst, bool reversed, bool matching)
    {
        var system = matching ? "Test system" : "Unknown system";
        var parent = matching ? "IFCBUILDINGSTOREY" : "IFCBUILDING";
        var relation = downstream == "classification"
            ? $"<classification><value><simpleValue>A</simpleValue></value><system><simpleValue>{system}</simpleValue></system></classification>"
            : $"<partOf relation='IFCRELAGGREGATES'>{Entity(parent)}</partOf>";
        var source = selector == "property" ? Property("<simpleValue>X</simpleValue>", "IFCLABEL")
            : "<attribute><name><simpleValue>Name</simpleValue></name><value><simpleValue>Test wall</simpleValue></value></attribute>";
        // Valid XML keeps IDS schema order. The binder API additionally exercises reversed execution order.
        var report = await Validate(Model("wall", "#2=IFCPROPERTYSINGLEVALUE('Code',$,IFCLABEL('X'),$);", RelatedModel),
            (entityFirst ? Entity("IFCWALL") : "") + relation + source, Property("<simpleValue>Y</simpleValue>", "IFCLABEL"), minimum: "0");
        Assert.Equal(matching ? 1 : 0, report.ElementsChecked);
        Assert.Equal(matching ? "requirements_failed" : "passed", report.Status);

        using var model = IfcStore.Open(report.IfcPath, ifcDatabaseSizeThreshHold: -1);
        using var services = EngineSession.CreateServices();
        var binder = services.GetRequiredService<IIdsModelBinder>();
        IFacet selected = selector == "property"
            ? new IfcPropertyFacet { PropertySetName = "TestProperties", PropertyName = "Code", PropertyValue = "X", DataType = "IFCLABEL" }
            : new AttributeFacet { AttributeName = "Name", AttributeValue = "Test wall" };
        var partOf = new PartOfFacet { EntityType = new IfcTypeFacet { IfcType = parent } };
        partOf.SetRelation(PartOfFacet.PartOfRelation.IfcRelAggregates);
        IFacet filtered = downstream == "classification"
            ? new IfcClassificationFacet { ClassificationSystem = system, Identification = "A" } : partOf;
#pragma warning disable CS0618 // Deliberately ordered in-memory binder fixtures use persistence constructors.
        var applicability = new FacetGroup();
        if (entityFirst) applicability.Facets.Add(new IfcTypeFacet { IfcType = "IFCWALL" });
        applicability.Facets.Add(reversed ? filtered : selected);
        applicability.Facets.Add(reversed ? selected : filtered);
        var spec = new Specification { Applicability = applicability };
#pragma warning restore CS0618
        Assert.Equal(matching ? [1] : Array.Empty<int>(), binder.SelectApplicableEntities(model, spec, NullLogger.Instance).Select(e => e.EntityLabel).ToArray());
    }

    [Theory]
    [InlineData(false, false, "passed")]
    [InlineData(true, false, "passed")]
    [InlineData(false, true, "requirements_failed")]
    [InlineData(true, true, "requirements_failed")]
    public async Task Quantity_datatype_rechecks_use_occurrence_overrides(bool reverseDeclarations, bool wrongOccurrenceType, string expected)
    {
        var own = wrongOccurrenceType ? "IFCQUANTITYAREA('Code',$,$,2000.,$)" : "IFCQUANTITYLENGTH('Code',$,$,2000.,$)";
        var inherited = wrongOccurrenceType ? "IFCQUANTITYLENGTH('Code',$,$,2000.,$)" : "IFCQUANTITYAREA('Code',$,$,2000.,$)";
        var data = Model("wall", "#2=IFCPROPERTYSINGLEVALUE('Other',$,IFCLABEL('X'),$);", $$"""
            #5=IFCWALLTYPE('0hqIFTRjfV6AWq_bMtnZwJ',$,'Test type',$,$,(#11),$,$,$,.NOTDEFINED.);
            #6=IFCRELDEFINESBYTYPE('2hqIFTRjfV6AWq_bMtnZwJ',$,$,$,(#1),#5);
            #9=IFCELEMENTQUANTITY('3hqIFTRjfV6AWq_bMtnZwJ',$,'TestQuantities',$,$,(#10));
            #10={{own}};
            #11=IFCELEMENTQUANTITY('0hqIFTRjfV6AWq_bMtnZwK',$,'TestQuantities',$,$,(#12));
            #12={{inherited}};
            #13=IFCRELDEFINESBYPROPERTIES('3hqIFTRjfV6AWq_bMtnZwK',$,$,$,(#1),#9);
            """);
        if (reverseDeclarations) data = string.Join('\n', data.Split('\n').Reverse());
        var report = await Validate(data, Entity("IFCWALL"), Property(dataType: "IFCLENGTHMEASURE")
            .Replace("TestProperties", "TestQuantities"));
        Assert.Equal(expected, report.Status);
    }

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }
}
