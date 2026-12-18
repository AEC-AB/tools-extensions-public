using System.Text;

namespace DuplicateParameterValueCleaner
{
    public record DuplicateParameterValueCleaner(string Text, Dictionary<string, ICollection<ElementReference>> ValueMap) : IExtensionResult
    {
        public ExecutionResult Result { get; set; } = ExecutionResult.Succeeded;
        public string AsText()
        {
            return Text;
        }
    }

    public record DuplicateValueResult(DuplicateValueOptions Options, bool FailOnWarnings)
    {


        public required Dictionary<string, ICollection<ElementReference>> ValueMap { get; set; }
        public ExecutionResult Result { get; set; } = ExecutionResult.Succeeded;

        public DuplicateParameterValueCleaner ToExtensionResult()
        {
            var values = ValueMap.Where(x => x.Value.Count > 1);

            return new DuplicateParameterValueCleaner(AsText(), values.ToDictionary(x => x.Key, x => x.Value))
            {
                Result = Result
            };

        }


        public string AsText()
        {
            var sb = new StringBuilder();
            var values = ValueMap.Where(x => x.Value.Count > 1);

            if (!values.Any())
            {
                sb.AppendLine($"✓ No duplicate values found for parameter '{Options.ParameterDefinition.Name}'");
                sb.AppendLine($"  Checked {Options.Elements.Count()} element(s)");
                return sb.ToString();
            }

            // Count statistics
            var duplicateGroups = values.Count();
            var totalDuplicates = values.Sum(x => x.Value.Count - 1);
            var totalElements = values.Sum(x => x.Value.Count);

            // Summary header
            sb.AppendLine($"⚠ Found {duplicateGroups} groups with duplicate values");
            sb.AppendLine($"  Total: {totalElements} elements ({totalDuplicates} duplicates)");

            if (Options.ResetDuplicates)
            {
                var resetCount = values.Sum(x => x.Value.Count(item => item.Resetted));
                var ignoredCount = values.Sum(x => x.Value.Count(item => item.Ignore));
                var failedCount = values.Sum(x => x.Value.Count(item => !item.Resetted && item.ToBeReset));
                var keptCount = values.Count(x => x.Value.Any(item => !item.ToBeReset));

                sb.AppendLine();
                sb.AppendLine("RESET SUMMARY:");
                sb.AppendLine($"✓ {resetCount} values reset successfully");
                sb.AppendLine($"✓ {keptCount} values kept (one per group)");

                if (ignoredCount > 0)
                    sb.AppendLine($"ℹ {ignoredCount} elements ignored due to protection settings");

                if (failedCount > 0)
                    sb.AppendLine($"❌ {failedCount} elements failed to reset (read-only or type mismatch)");
            }

            sb.AppendLine();
            sb.AppendLine("DETAILS BY VALUE:");

            // Detailed information per duplicate group
            foreach (var item in values)
            {
                sb.AppendLine();
                sb.AppendLine($"► Value: \"{item.Key}\" - {item.Value.Count} element(s)");

                if (Options.ResetDuplicates)
                {
                    // Group elements by status
                    var keptElements = item.Value.Where(x => !x.ToBeReset).ToList();
                    var resetElements = item.Value.Where(x => x.Resetted).ToList();
                    var ignoredElements = item.Value.Where(x => x.Ignore).ToList();
                    var failedElements = item.Value.Where(x => !x.Resetted && x.ToBeReset).ToList();

                    if (keptElements.Any())
                    {
                        sb.Append("  • Kept: ");
                        sb.AppendLine(FormatElementIds(keptElements));
                    }

                    if (resetElements.Any())
                    {
                        sb.Append("  • Reset: ");
                        sb.AppendLine(FormatElementIds(resetElements));
                    }

                    if (ignoredElements.Any())
                    {
                        sb.Append("  • Ignored: ");
                        sb.AppendLine(FormatElementIds(ignoredElements));
                    }

                    if (failedElements.Any())
                    {
                        sb.Append("  • Failed to reset: ");
                        sb.AppendLine(FormatElementIds(failedElements));
                    }
                }
                else
                {
                    sb.Append("  • Elements: ");
                    sb.AppendLine(FormatElementIds(item.Value.ToList()));
                }
            }

            // Set result status
            Result = FailOnWarnings || values.Any(x => x.Value.Any(item => !item.Resetted && item.ToBeReset))
                ? ExecutionResult.Failed
                : ExecutionResult.PartiallySucceeded;

            return sb.ToString();
        }

        private string FormatElementIds(List<ElementReference> elements)
        {
            if (elements.Count <= 5)
                return string.Join(", ", elements.Select(x => "Id:" + x.Id));

            // For long lists, show the first 3 and count
            return string.Join(", ", elements.Take(3).Select(x => "Id:" + x.Id)) +
                   $", ... ({elements.Count - 3} more)";
        }

        internal bool HasDuplicates()
        {
            return ValueMap.Any(x => x.Value.Count > 1);
        }
    }
}