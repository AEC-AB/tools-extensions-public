using dRofusClient;
using dRofusClient.Exceptions;
using dRofusClient.Windows;
using dRofusDeleteUnusedOccurrences.Exceptions;
using dRofusDeleteUnusedOccurrences.Extensions;
using dRofusDeleteUnusedOccurrences.Helpers;

namespace dRofusDeleteUnusedOccurrences;

public class dRofusDeleteUnusedOccurrencesCommand : IAssistantExtension<dRofusDeleteUnusedOccurrencesArgs>
{
    public async Task<IExtensionResult> RunAsync(IAssistantExtensionContext context, dRofusDeleteUnusedOccurrencesArgs args, CancellationToken cancellationToken)
    {
        try
        {
            var modelName = context.GetModelName();
            var elementIds = context.GetElementIds();

            if (elementIds.Count == 0)
                return Result.Text.Failed("No elements selected!");

            if (elementIds.Count < 4)
                return Result.Text.Failed("Expected at least 4 elements to be selected!");

            if (args.DRofusServer is null)
                return Result.Text.Failed("dRofus server is not supplied!");

            if (args.Database is null)
                return Result.Text.Failed("dRofus database is not supplied!");

            if (args.ProjectId is null)
                return Result.Text.Failed("dRofus project is not supplied, default is 01!");

            if (args.StatusField is not { } statusField)
                return Result.Text.Failed("Status field is not set!");

            if (args.ModelNameField is not { } modelNameField)
                return Result.Text.Failed("Model name field is not set!");

            if (args.ArchiveStatus is not { } archiveStatus)
                return Result.Text.Failed("Deleted status is not set!");

            if (args.WaitStatus is not { } waitStatus)
                return Result.Text.Failed("Wait status is not set!");

            if (args.LockedStatuses is null || args.LockedStatuses.Count == 0)
                return Result.Text.Failed("Locked statuses are not set!");

            // Run the login and deletion logic on an STA thread
            var result = await ThreadHelper.RunOnStaThreadAsync(async () =>
            {
                var client = new dRofusClientFactory()
                    .ConfigureLoginPromptHandler(factory => new DialogPromptHandler(factory))
                    .Create(args.DRofusServer, args.Database, args.ProjectId);

                await client.Login(cancellationToken);
                var runner = new dRofusDeleteUnusedOccurrences(client, args.StatusField!);
                return await runner.DeleteUnusedOccurrences(
                    context.GetModelName(),
                    context.GetElementIds(),
                    args.StatusField!,
                    args.ModelNameField!,
                    args.ArchiveStatus!,
                    args.WaitStatus!,
                    args.LockedStatuses!,
                    args.ActionType,
                    cancellationToken,
                    args.FailedDeleteStatus);
            });

            if (string.IsNullOrWhiteSpace(args.ReportPath) == false)
            {
                // Save the report if a path is provided
                result.SaveToCsv(args.ReportPath);
            }

            return result.Complete(args.ActionType);
        }
        catch (dRofusClientLoginException loginException)
        {
            return Result.Text.Failed(loginException.Message);
        }
        catch (FailedException failed)
        {
            return Result.Text.Failed(failed.Message);
        }
        catch (PartiallySucceededException partiallySucceeded)
        {
            return Result.Text.PartiallySucceeded(partiallySucceeded.Message);
        }
    }


}
