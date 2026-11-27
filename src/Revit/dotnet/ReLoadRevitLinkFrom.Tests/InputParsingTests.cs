using ReLoadRevitLinkFrom.Parsing;
using Xunit;

namespace ReLoadRevitLinkFrom.Tests;

public class FolderPathParserTests
{
    [Theory]
    [InlineData("Project Files", new[] { "Project Files" })]
    [InlineData("Project Files/02_WIP/Mechanical", new[] { "Project Files", "02_WIP", "Mechanical" })]
    [InlineData(@"Project Files\02_WIP\Mechanical", new[] { "Project Files", "02_WIP", "Mechanical" })]
    [InlineData("/Project Files//02_WIP/ ", new[] { "Project Files", "02_WIP" })]
    [InlineData(" Project Files / 02_WIP ", new[] { "Project Files", "02_WIP" })]
    public void Split_returns_folder_names(string path, string[] expected)
    {
        Assert.Equal(expected, FolderPathParser.Split(path));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("/ \\ /")]
    public void Split_throws_for_empty_path(string? path)
    {
        var e = Assert.Throws<InvalidInputException>(() => FolderPathParser.Split(path));
        Assert.Contains("Folder Path is empty", e.Message);
    }

    [Theory]
    [InlineData("Project Files", "project files", true)]
    [InlineData("02_WIP ", "02_wip", true)]
    [InlineData("02_WIP", "02_wipp", false)]
    [InlineData(null, "02_wip", false)]
    public void NameEquals_ignores_case_and_surrounding_spaces(string? name, string segment, bool expected)
    {
        Assert.Equal(expected, FolderPathParser.NameEquals(name, segment));
    }
}

public class FilesVariableParserTests
{
    private const string Guid1 = "33ae5b8e-b8d2-4cda-8c11-d0a840f25487";
    private const string Guid2 = "6a0d3c2e-8f43-4b8e-9a51-2f0c4a7d1b90";
    private const string Urn1 = "urn:adsk.wipemea:dm.lineage:QFG-TgvNQUGHl790h2swjw";
    private const string Urn2 = "urn:adsk.wipemea:dm.lineage:AbC-123";

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void Parse_accepts_any_line_ending_and_trailing_newline(string newline)
    {
        var value = $"Project/Folder/A.rvt;{Guid1}{newline}Project/Folder/B.rvt;{Guid2}{newline}";

        var entries = FilesVariableParser.Parse(value, requireItemUrn: false);

        Assert.Equal(2, entries.Count);
        Assert.Equal(new FilesEntry("A.rvt", Guid.Parse(Guid1), null), entries[0]);
        Assert.Equal(new FilesEntry("B.rvt", Guid.Parse(Guid2), null), entries[1]);
    }

    [Fact]
    public void Parse_skips_blank_lines()
    {
        var value = $"\r\n  \r\nProject/Folder/A.rvt;{Guid1}\r\n\r\n";

        var entry = Assert.Single(FilesVariableParser.Parse(value, requireItemUrn: false));
        Assert.Equal("A.rvt", entry.FileName);
    }

    [Fact]
    public void Parse_with_crlf_keeps_no_carriage_return_in_item_urn()
    {
        // Revit 2021 and older: a '\r' left on the URN makes the link fail to load.
        var value = $"Project/Folder/A.rvt;{Guid1};{Urn1}\r\nProject/Folder/B.rvt;{Guid2};{Urn2}\r\n";

        var entries = FilesVariableParser.Parse(value, requireItemUrn: true);

        Assert.Equal([Urn1, Urn2], entries.Select(x => x.ItemUrn));
    }

    [Fact]
    public void Parse_trims_spaces_around_parts()
    {
        var entry = Assert.Single(FilesVariableParser.Parse($" Project/Folder/A.rvt ; {Guid1} ", requireItemUrn: false));

        Assert.Equal(new FilesEntry("A.rvt", Guid.Parse(Guid1), null), entry);
    }

    [Fact]
    public void Parse_without_urn_ignores_extra_parts()
    {
        // Revit 2022 and newer accept the Revit 2021 format too, so one 'Files' variable works for both.
        var entry = Assert.Single(FilesVariableParser.Parse($"Project/Folder/A.rvt;{Guid1};{Urn1}", requireItemUrn: false));

        Assert.Null(entry.ItemUrn);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\r\n\r\n")]
    public void Parse_throws_for_empty_value(string? value)
    {
        var e = Assert.Throws<InvalidInputException>(() => FilesVariableParser.Parse(value, requireItemUrn: false));
        Assert.Contains("is empty", e.Message);
    }

    [Theory]
    [InlineData("Project/Folder/A.rvt", false, "wrong format")]
    [InlineData("Project/Folder/A.rvt;" + Guid1, true, "wrong format")]
    [InlineData("Project/Folder/A.rvt;" + Guid1 + ";" + Urn1 + ";x", true, "wrong format")]
    [InlineData("Project/Folder/A.rvt;not-a-guid", false, "invalid model GUID")]
    [InlineData("Project/Folder/;" + Guid1, false, "no file name")]
    [InlineData("Project/Folder/A.rvt;" + Guid1 + "; ", true, "no model item URN")]
    public void Parse_names_the_bad_line(string line, bool requireItemUrn, string reason)
    {
        var value = $"Project/Folder/Ok.rvt;{Guid2};{Urn2}\n{line}\n";

        var e = Assert.Throws<InvalidInputException>(() => FilesVariableParser.Parse(value, requireItemUrn));

        Assert.Contains($"'{line.Trim()}'", e.Message);
        Assert.Contains(reason, e.Message);
    }

    [Theory]
    [InlineData("\"Project/Folder/A.rvt\";" + Guid1)]
    [InlineData("Project/Folder/<A>.rvt;" + Guid1)]
    [InlineData("Project/Fol|der/A.rvt;" + Guid1)]
    [InlineData("Project/Fol\tder/A.rvt;" + Guid1)]
    public void Parse_rejects_characters_that_are_invalid_in_a_path(string line)
    {
        // On .NET Framework (Revit 2019 to 2024) Path.GetFileName throws for these, so the parser must catch them first.
        var e = Assert.Throws<InvalidInputException>(() => FilesVariableParser.Parse(line, requireItemUrn: false));

        Assert.Contains("wrong format", e.Message);
        Assert.Contains("Remove quotes", e.Message);
    }
}
