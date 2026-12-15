using System.Globalization;
using System.Text;

namespace CreateCeilingProfiles;

internal static class RunReport
{
    internal static IExtensionResult Create(CreateCeilingProfilesArgs args, int ceilings, int floors, TimeSpan elapsed,
        (int Created, int Regenerated, int Unchanged, int ParametersUpdated, int Deleted, int Skipped) profiles,
        (int Created, int Updated, int Deleted) shapes, IReadOnlyList<string> errors, IReadOnlyList<string>? drawings = null)
    {
        var report = new StringBuilder("## Ceiling and floor profiles\n\n");
        report.AppendLine(errors.Count == 0 ? "**Completed successfully.**" : "**Completed with errors.** Successful hosts were committed; failed hosts were left unchanged.");
        report.AppendLine($"\nSelected **{ceilings} ceilings** and **{floors} floors** · Elapsed **{elapsed.TotalSeconds.ToString("F2", CultureInfo.InvariantCulture)} s**.\n");
        report.AppendLine("### Profiles\n\n| Result | Count |\n| :--- | ---: |");
        report.AppendLine($"| Created | {profiles.Created} |\n| Regenerated in place | {profiles.Regenerated} |\n| Geometry unchanged | {profiles.Unchanged} |\n| Parameters updated | {profiles.ParametersUpdated} |\n| Deleted | {profiles.Deleted} |\n| Skipped (no model pattern) | {profiles.Skipped} |\n| Failed hosts | {errors.Count} |");
        report.AppendLine("\nProfile counts refer to generated host elements, each containing its profile geometry. Parameter updates can overlap other rows; deletions include obsolete, duplicate and requested orphan cleanup.");
        if (profiles.Regenerated > 0) report.AppendLine("\nRegenerated profiles retained their existing element IDs.");
        if (args.Plates.CreatePlateGeometry || shapes.Deleted > 0)
        {
            report.AppendLine("\n### DirectShape plates\n\n| Result | Count |\n| :--- | ---: |");
            report.AppendLine($"| DirectShape plates created | {shapes.Created} |\n| DirectShape plates updated | {shapes.Updated} |\n| DirectShape plates deleted | {shapes.Deleted} |");
            report.AppendLine("\nMatching outlines and thicknesses share a type. Matched existing plates retain their element IDs. Updated plates include geometry or copied-parameter changes; unchanged parameter values are not written.");
        }
        report.AppendLine("\n### Settings used\n\n| Setting | Value |\n| :--- | :--- |");
        report.AppendLine($"| Profile | {Escape(DefaultProfile.IsSelected(args.GetProfileName()) ? DefaultProfile.Label : args.GetProfileName())} |");
        report.AppendLine($"| DirectShape plates | {(args.Plates.CreatePlateGeometry ? "Enabled" : "Disabled")} |");
        if (args.Plates.CreatePlateGeometry) report.AppendLine($"| Plate thickness | {args.Plates.PlateThickness.ToString("0.###", CultureInfo.InvariantCulture)} mm |");
        if (args.Plates.CreatePlateGeometry) report.AppendLine($"| Plate margin | {args.Plates.PlateMargin.ToString("0.###", CultureInfo.InvariantCulture)} mm per edge |");
        report.AppendLine($"| Additional top / bottom | {args.Allowances.AdditionalTop.ToString("0.###", CultureInfo.InvariantCulture)} / {args.Allowances.AdditionalBottom.ToString("0.###", CultureInfo.InvariantCulture)} mm |");
        report.AppendLine($"| Parameters to copy | {Escape(args.ParametersToCopy?.Count > 0 ? string.Join(", ", args.ParametersToCopy) : "None")} |");
        report.AppendLine($"| Delete orphaned output | {(args.Delete ? "Yes" : "No")} |");
        if (drawings != null)
        {
            report.AppendLine("\n### IFC / DWG sources\n");
            report.AppendLine("Ceiling heights and boundaries come from IFC geometry; DWG grids are projected onto each assigned ceiling underside.\n");
            foreach (var drawing in drawings) report.AppendLine("- " + Escape(drawing));
        }
        if (errors.Count > 0)
        {
            report.AppendLine("\n### Errors by host\n");
            foreach (var error in errors) report.AppendLine("- " + Escape(error));
        }
        return errors.Count == 0 ? Result.Markdown.Succeeded(report.ToString()) : Result.Markdown.Failed(report.ToString());
    }

    internal static IExtensionResult Failed(string message) => Result.Markdown.Failed("## Ceiling and floor profiles\n\n**Run not completed.**\n\n" + Escape(message));

    private static string Escape(string value)
    {
        value = value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\r", " ").Replace("\n", " ");
        foreach (var character in new[] { "\\", "|", "*", "_", "`", "[", "]", "#" }) value = value.Replace(character, "\\" + character);
        return value;
    }
}
