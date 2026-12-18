
using RevisionUpdater.Storage;

namespace RevisionUpdater.Session;

public class UpdaterSessionGuidHandler : RevitSessionStorageBase<UpdaterSessionGuids>
{
    public UpdaterSessionGuidHandler(Document document) : base(document) { }

    protected override UpdaterSessionGuids CreateDefaultInstance() => UpdaterSessionGuids.Create();
}
