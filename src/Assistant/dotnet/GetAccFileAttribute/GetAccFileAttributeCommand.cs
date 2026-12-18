using System.Net.Http.Json;
using System.Text.Json;

namespace GetAccFileAttribute;

public class GetAccFileAttributeCommand : IAssistantExtension<GetAccFileAttributeArgs>
{
    public async Task<IExtensionResult> RunAsync(IAssistantExtensionContext context, GetAccFileAttributeArgs args, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(args.ItemId))
        {
            return Result.Text.Failed("Item ID is required.");
        }
        if (string.IsNullOrWhiteSpace(args.ProjectId))
        {
            return Result.Text.Failed("Project ID is required.");
        }
        if (string.IsNullOrWhiteSpace(args.AttributeName))
        {
            return Result.Text.Failed("Attribute name is required.");
        }
        if (string.IsNullOrWhiteSpace(args.VariableName))
        {
            return Result.Text.Failed("Variable name is required.");
        }

        context.SetVariableValue(args.VariableName!, null);
        var attributesService = new AccFileAttributeService(args.HttpClient);
        JsonDocument? jsonDocument;
        try
        {
            jsonDocument = await attributesService.FetchAttributesAsync(args.ProjectId, args.ItemId, cancellationToken);
        }
        catch (Exception ex)
        {
            return Result.Text.Failed($"Exception occurred while fetching attributes: {ex.Message}");
        }
        if (jsonDocument == null)
        {
            return Result.Text.Succeeded("Item with the specified ID not found or is a folder.");
        }
        var attributeName = args.AttributeName!;
        var value = GetAttributeValue(jsonDocument, attributeName);
        if (value == null)
        {
            return Result.Text.Failed($"Attribute '{attributeName}' not found in response.");
        }
        context.SetVariableValue(args.VariableName!, value);
        return Result.Text.Succeeded($"Attribute '{attributeName}' value: {value}");
    }

    private static string? GetAttributeValue(JsonDocument jsonDocument, string attributeName)
    {
        if (jsonDocument == null || string.IsNullOrWhiteSpace(attributeName))
        {
            return null;
        }
        var root = jsonDocument.RootElement;
        if (root.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array && results.GetArrayLength() > 0)
        {
            var result = results[0];
            if (result.TryGetProperty(attributeName, out var namedProp))
            {
                return namedProp.ToString();
            }
            if (result.TryGetProperty("customAttributes", out var customAttrs) && customAttrs.ValueKind == JsonValueKind.Array)
            {
                foreach (var attr in customAttrs.EnumerateArray())
                {
                    if (attr.TryGetProperty("name", out var nameProp) && nameProp.GetString() == attributeName)
                    {
                        if (attr.TryGetProperty("value", out var valueProp))
                        {
                            return valueProp.ToString();
                        }
                    }
                }
            }
        }
        return null;
    }

}
