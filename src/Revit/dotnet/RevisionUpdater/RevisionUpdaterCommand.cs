using RevisionUpdater.Headless;
using RevisionUpdater.Logging;
using RevisionUpdater.Services;

namespace RevisionUpdater;

public class RevitExtensionCommand : IRevitExtension<RevisionUpdaterArgs>
{
    public IExtensionResult Run(IRevitExtensionContext context, RevisionUpdaterArgs args, CancellationToken cancellationToken)
    {
        var document = context.UIApplication.ActiveUIDocument?.Document;

        if (document is null)
            return Result.Text.Failed("No Revit model is open");

        try
        {
            Trace($"RevitExtensionCommand.Run start. action={args.Action}, document='{document.Title}', path='{document.PathName}', {RevisionUpdaterServices.DescribeAssemblyContext(typeof(RevitExtensionCommand))}");

            switch (args.Action)
            {
                case ActionEnum.Register:
                    RevisionUpdaterServices.Register();

                    // Allow repeated register calls by rebuilding the document scope.
                    RevisionUpdaterServices.UnRegister(document);

                    RevisionUpdaterServices
                        .GetService<RevisionUpdaterContext>(document)
                        .Initialize(context);

                    RevisionUpdaterServices
                        .GetService<RevitExtensionCommandRunner>(document)
                        .Register(args);
                    Trace("RevitExtensionCommand.Run register completed");
                    break;
                case ActionEnum.UnRegister:
                    RevisionUpdaterServices.UnRegister(document);
                    Trace("RevitExtensionCommand.Run unregister completed");
                    break;
                case ActionEnum.Modeless:
                    RevisionUpdaterServices.Register();

                    RevisionUpdaterServices
                        .GetService<HeadlessDialogHandler>(document)
                        .SetModless();
                    Trace("RevitExtensionCommand.Run modeless completed");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(args.Action), args.Action, "Action is not supported");
            }

            Trace($"RevitExtensionCommand.Run success. action={args.Action}");
            return Result.Text.Succeeded($"Revision Updater was successfully {args.Action.ToString().ToLower()}ed");
        }
        catch (ConfigurationException configurationException)
        {
            Error(configurationException, "RevitExtensionCommand.Run configuration error");
            return Result.Text.Failed(configurationException.Message);
        }
    }

    private static void Trace(string message)
    {
        try
        {
            RevisionUpdaterServices.GetService<ILog>().Trace(message);
        }
        catch
        {
            // Ignore trace failures in command surface.
        }
    }

    private static void Error(Exception exception, string message)
    {
        try
        {
            RevisionUpdaterServices.GetService<ILog>().Error(exception, message);
        }
        catch
        {
            // Ignore logging failures in command surface.
        }
    }
}