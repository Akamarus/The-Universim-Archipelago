using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Plugin.Adapters;

internal sealed class UniversimProgressSource : IGameProgressSource
{
    private readonly CatalogDocument _catalog;
    private readonly Action<string> _diagnostic;
    private readonly HashSet<string> _reportedUnknown =
        new HashSet<string>(StringComparer.Ordinal);

    internal UniversimProgressSource(
        CatalogDocument catalog,
        Action<string>? diagnostic = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _diagnostic = diagnostic ?? (_ => { });
    }

    public ProgressSnapshot Capture()
    {
        Game.Research.ResearchController? controller =
            Game.Research.ResearchController.Instance;
        IEnumerable<string> completed = controller?.Perks is null
            ? Array.Empty<string>()
            : controller.Perks
                .Where(perk =>
                    perk is not null
                    && perk.Completed
                    && perk.Config is not null
                    && !string.IsNullOrWhiteSpace(perk.Config.name))
                .Select(perk => perk.Config.name);
        ProgressSnapshot snapshot = ProgressSnapshot.FromCompletedResearch(
            _catalog,
            completed);
        foreach (string stableId in snapshot.UnknownResearchIds)
        {
            if (_reportedUnknown.Add(stableId))
            {
                _diagnostic(
                    $"Completed research '{stableId}' has no enabled Archipelago location.");
            }
        }

        return snapshot;
    }
}
