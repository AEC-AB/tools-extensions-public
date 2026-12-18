namespace ElectricalSystemConnection.Helpers;

internal static class PhaseExtensions
{
    public static Phase GetPhaseByNameOrLatest(this Document document, string? phaseName)
    {
        var phases = document.Phases;

        if (string.IsNullOrWhiteSpace(phaseName))
            return LatestPhase(phases);

        foreach (Phase phase in phases)
        {
            if (phase.Name.Equals(phaseName)) return phase;
        }

        return LatestPhase(phases);
    }

    static Phase LatestPhase(PhaseArray phases)
    {
        return phases.get_Item(phases.Size - 1);
    }
}