using System.Windows.Forms;

namespace ElectricalSystemConnection.Updaters;

internal class PlacePanelUpdater(AddInId activeAddInId) : IUpdater
{
    UpdaterId id = new UpdaterId(activeAddInId, System.Guid.NewGuid());

    public IList<FamilyInstance> Panels { get; private set; } = new List<FamilyInstance>();

    public void Execute(UpdaterData data)
    {
        var document = data.GetDocument();

        var id = data.GetAddedElementIds();

        foreach (var item in id)
        {
            if (!(document.GetElement(item) is FamilyInstance panel)) continue;

            Panels.Add(panel);

            Press.Keys("" + (char)(int)Keys.Escape + (char)(int)Keys.Escape);
        }
    }

    public string GetAdditionalInformation()
    {
        return "Updater to get placed element";
    }

    public ChangePriority GetChangePriority()
    {
        return ChangePriority.MEPFixtures;
    }

    public UpdaterId GetUpdaterId()
    {
        return id;
    }

    public string GetUpdaterName()
    {
        return nameof(PlacePanelUpdater);
    }
}