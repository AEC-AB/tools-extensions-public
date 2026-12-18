using LightInject;
using Microsoft.Extensions.Logging;
using RevisionUpdater.Buttons;
using RevisionUpdater.Commands;
using RevisionUpdater.ElementDetails;
using RevisionUpdater.Headless;
using RevisionUpdater.Session;
using RevisionUpdater.Snooze;
using RevisionUpdater.Updates;
using RevisionUpdater.ViewModels;

namespace RevisionUpdater;

public class CompositionRoot : ICompositionRoot
{
    public void Compose(IServiceRegistry serviceRegistry)
    {
        serviceRegistry.Register<RevisionUpdaterContext>(new PerScopeLifetime());
        serviceRegistry.Register<RevitExtensionCommandRunner>(new PerScopeLifetime());
        serviceRegistry.Register<RevisionUpdaterUpdateCreator>(new PerScopeLifetime());
        serviceRegistry.Register<RevisionUpdaterUpdateComparer>(new PerScopeLifetime());

        // Managers
        serviceRegistry.Register<RevisionUpdaterUpdatesManager>(new PerScopeLifetime());
        // Storage
        serviceRegistry.Register<HeadlessDataStorage>(new PerScopeLifetime());
        serviceRegistry.Register<RevisionUpdaterElementDataStorage>(new PerScopeLifetime());

        // Handlers
        serviceRegistry.Register<ElementDetailsHandler>(new PerScopeLifetime());
        serviceRegistry.Register<HeadlessDialogHandler>(new PerScopeLifetime());
        serviceRegistry.Register<RevisionButtonHandler>(new PerScopeLifetime());
        serviceRegistry.Register<RevisionButtonWindowsHandler>(new PerScopeLifetime());
        serviceRegistry.Register<PreviouseHeadlessElementsHandler>(new PerScopeLifetime());

        serviceRegistry.Register<HoldHandler>(new PerScopeLifetime());

        serviceRegistry.Register<RevisionUpdaterCommentsDialogHandler>(new PerScopeLifetime());
        serviceRegistry.Register<SyncHandler>(new PerScopeLifetime());
        serviceRegistry.Register<SyncState>(new PerScopeLifetime());

        serviceRegistry.Register<UpdaterSessionGuidHandler>(new PerScopeLifetime());

        serviceRegistry.Register<RevisionUpdaterSnoozeEventHandler>(new PerScopeLifetime());
        serviceRegistry.Register<RevisionUpdaterSnoozeHandler>(new PerScopeLifetime());

        // ViewModels
        serviceRegistry.Register<RevisionUpdaterShowElementDetailsViewModel>(new PerScopeLifetime());

        // Updaters
        serviceRegistry.Register<ClearValuesUpdater>(new PerScopeLifetime());
        serviceRegistry.Register<LockStatusUpdater>(new PerScopeLifetime());
        serviceRegistry.Register<MonitorUpdater>(new PerScopeLifetime());
        serviceRegistry.Register<ExistingLockedElementsHandler>(new PerScopeLifetime());
    }
}