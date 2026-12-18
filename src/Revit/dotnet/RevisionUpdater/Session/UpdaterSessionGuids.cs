
namespace RevisionUpdater.Session;

public record UpdaterSessionGuids
{
    public readonly static string DefaultUpdaterId = "DefaultRevisionUpdater";

    public required Guid ClearValuesUpdaterGuid { get; init; }

    public required Guid LockStatusUpdaterGuid { get; init; }

    public required Guid MonitorUpdaterGuid { get; init; }

    public required Guid ButtonGuid { get; set; }

    public static UpdaterSessionGuids Create()
    {
        return new UpdaterSessionGuids
        {
            ClearValuesUpdaterGuid = Guid.NewGuid(),
            LockStatusUpdaterGuid = Guid.NewGuid(),
            MonitorUpdaterGuid = Guid.NewGuid(),
            ButtonGuid = Guid.NewGuid()
        };
    }
}