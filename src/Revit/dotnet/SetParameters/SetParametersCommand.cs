//-----------------------------------------------------------------------------
// SetParametersCommand.cs
//
// This file contains the main implementation of the SetParameters,
// which executes within the Autodesk Revit environment to automate tasks.
//
// The command class implements the IRevitExtension interface, which defines
// the contract for all Revit extensions in the Assistant platform.
//
// DEVELOPER GUIDE:
// 1. Implement your core extension logic in the Run method
// 2. Always use transactions for any model modifications
// 3. Check for null or invalid inputs before operations
// 4. Return appropriate success/failure results with informative messages
//-----------------------------------------------------------------------------

namespace SetParameters;

/// <summary>
/// Main command class for the SetParameters.
/// This class contains the core logic of the extension that executes within Revit.
/// </summary>
/// <remarks>
/// The class implements IRevitExtension with SetParametersArgs as the input type,
/// which means it will receive input parameters as defined in SetParametersArgs.
/// </remarks>
public class SetParametersCommand : IRevitExtension<SetParametersArgs>
{
    public IExtensionResult Run(IRevitExtensionContext context, SetParametersArgs args, CancellationToken cancellationToken)
    {
        var uiDocument = context.UIApplication.ActiveUIDocument;
        var document = uiDocument?.Document;

        if (document is null)
            return Result.Text.Failed("Revit has no active model open");

        if (args.Parameter is null)
            return Result.Text.Failed("Parameter not set");

        using var transaction = new Transaction(document, "SetParameters Command");
        transaction.Start();

        var elementIds = args.UseCurrentSelection ?
        uiDocument!.Selection.GetElementIds() :
        args.Filter.WhereElementIsNotElementType().ToElementIds();

        var startIndex = args.Parameter.LastIndexOf('(');
        var endIndex = args.Parameter.LastIndexOf(')');
        var groupName = args.Parameter.Substring(startIndex + 1, endIndex - startIndex - 1);
        var paramName = args.Parameter[..(startIndex - 1)];

#if R2025_OR_GREATER
        var forgeTypeId = new ForgeTypeId(groupName);
#else
            var paramGroupName = "PG_" + args.Parameter.Substring(startIndex + 1, endIndex - startIndex - 1);
#endif

        foreach (var elementId in elementIds)
        {
            var element = document.GetElement(elementId);
            var eleParams = element.Parameters;

            foreach (Parameter param in eleParams)
            {
                if (param.Definition.Name != paramName)
                    continue;

#if R2025_OR_GREATER
                if (LabelUtils.GetLabelForGroup(param.Definition.GetGroupTypeId()) != groupName)
                    continue;
#else
                if (param.Definition.ParameterGroup.ToString() != paramGroupName)
                    continue;
#endif

                if (param is null)
                    continue;
                if (param.IsReadOnly)
                    continue;
                switch (param.StorageType)
                {
                    case StorageType.None:
                        break;
                    case StorageType.Integer:
                        if (int.TryParse(args.Value, out int paramInt))
                            param.Set(paramInt);
                        break;
                    case StorageType.Double:
                        if (double.TryParse(args.Value, out double paramDouble))
                        {
#if R2021_OR_GREATER
                            var updatedVal = UnitUtils.ConvertToInternalUnits(paramDouble, param.GetUnitTypeId());
#else
                            var updatedVal = UnitUtils.ConvertToInternalUnits(paramDouble, param.DisplayUnitType);
#endif
                            param.Set(updatedVal);
                        }
                        break;
                    case StorageType.String:
                        param.Set(args.Value);
                        break;
                    case StorageType.ElementId:
                        break;
                }
                break;
            }

        }

        transaction.Commit();

        return Result.Text.Succeeded("Success");

    }
}