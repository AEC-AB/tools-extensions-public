using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Autodesk.Revit.DB;
using CW.Assistant.Extensions.Contracts;
using CW.Assistant.Extensions.Revit;
using CW.Assistant.Extensions.Revit.Services;
using dRofusClient;
using dRofusClient.Occurrences;
using dRofusClient.Options;
using dRofusClient.Systems;

namespace dRofusSystemsOnComponent;

public class dRofusSystemsOnComponentCommand : IRevitExtension<dRofusSystemsOnComponentArgs>
{
    private readonly GetParameterService _getParameterService = new();
    private List<string> _warnings = [];

    public IExtensionResult Run(IRevitExtensionContext context, dRofusSystemsOnComponentArgs args, CancellationToken cancellationToken)
    {
        var document = context.UIApplication.ActiveUIDocument?.Document;

        if (document == null)
        {
            return Result.Text.Failed("No active document found");
        }

        if (args.Elements == null)
        {
            return Result.Text.Failed("No elements selected");
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var client = new dRofusClientFactory().Create(document);

            using var trans = new Transaction(document, "Update dRofus Systems");
            trans.Start();

            // Process everything in a single pass through the collector
            var processedCount = ProcessElements(document, client, args.Elements, args, cancellationToken);

            trans.Commit();

            if (_warnings.Count > 0)
            {
                var warningsMessage = string.Join(Environment.NewLine, _warnings);
                return Result.Text.PartiallySucceeded($"Systems updated on {processedCount} elements with warnings:{Environment.NewLine}{warningsMessage}");
            }
            return Result.Text.Succeeded($"Systems updated successfully on {processedCount} elements");
        }
        catch (OperationCanceledException)
        {
            return Result.Text.Failed("Operation was cancelled");
        }
    }

    private int ProcessElements(Document document, IdRofusClient client, FilteredElementCollector collector, dRofusSystemsOnComponentArgs args, CancellationToken cancellationToken)
    {
        // Pre-create query objects for reuse
        var systemQuery = new IsMemberOfSystemsQuery { IncludeSubs = args.IncludeSubs };
        systemQuery.Select(SystemInstance.NumberField, SystemInstance.NameField);

        // Pre-compile regexes for system mappings
        var compiledRegexes = args.SystemToPropertyMappings?
            .ToDictionary(
                kvp => kvp.Key,
                kvp => (Pattern: new Regex(kvp.Key, RegexOptions.Compiled), ParameterName: kvp.Value))
            ?? [];

        int processedCount = 0;
        int elementIndex = 0;

        // Stream process each element
        foreach (var element in collector)
        {
            if (element == null) continue;

            // Check cancellation every 10 elements
            if (++elementIndex % 10 == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            // Get occurrence ID
            int occurrenceId;
            using (var parameter = _getParameterService.GetParameter(element, args.OccurrenceParameter))
            {
                if (parameter == null) continue;

                occurrenceId = parameter.StorageType switch
                {
                    StorageType.Integer => parameter.AsInteger(),
                    StorageType.String => int.TryParse(parameter.AsString(), out var integer) ? integer : 0,
                    _ => 0
                };
            }

            if (occurrenceId == 0) continue;

            // Get systems from dRofus
            List<SystemInstance> systems;
            try
            {
                systems = client.GetOccurrenceSystems(occurrenceId, systemQuery, cancellationToken)
                    ?? [];
            }
            catch (Exception ex)
            {
                _warnings.Add($"Failed to get systems for occurrence {occurrenceId} on element {element.Id}: {ex.Message}");
                continue;
            }

            // Set system parameters
            if (compiledRegexes.Count > 0)
            {
                var systemNumbers = systems
                    .Where(s => !string.IsNullOrWhiteSpace(s.Number))
                    .Select(s => s.Number);
                var systemMemberships = string.Join(" ", systemNumbers);

                foreach (var (pattern, parameterName) in compiledRegexes.Values)
                {
                    var matches = pattern.Matches(systemMemberships);

                    if (matches.Count < 1)
                    {
                        ResetParameterValue(parameterName, element);
                        continue;
                    }

                    // Use HashSet for efficient distinct
                    var systemsSet = new HashSet<string>(matches.Count);
                    foreach (Match match in matches)
                    {
                        systemsSet.Add(match.Value);
                    }

                    using var parameter = _getParameterService.GetParameter(element, parameterName);
                    if (parameter == null)
                    {
                        _warnings.Add($"Could not find parameter {parameterName} on element {element.Id}");
                        continue;
                    }

                    var systemsValue = string.Join(args.ListSeperation, systemsSet);
                    if (!parameter.Set(systemsValue))
                    {
                        _warnings.Add($"Could not set parameter {parameterName} on element {element.Id}");
                    }
                }
            }

            processedCount++;
        }

        return processedCount;
    }

    private void ResetParameterValue(string parameterName, Element element)
    {
        using var parameter = _getParameterService.GetParameter(element, parameterName);
        parameter?.Set(string.Empty);
    }
}
