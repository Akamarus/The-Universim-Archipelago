using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Plugin.Adapters;

internal sealed class UniversimCapabilitySink : IGameCapabilitySink
{
    private CapabilitySet _current = CapabilitySet.Empty;

    internal CapabilitySet Current => _current;

    internal bool IsWorldBound { get; private set; }

    internal void BindWorld(CapabilitySet capabilities)
    {
        if (capabilities is null)
        {
            throw new ArgumentNullException(nameof(capabilities));
        }

        bool refresh = !IsWorldBound
            || RecreationCapabilityChanged(capabilities);
        IsWorldBound = true;
        _current = capabilities;
        if (refresh)
        {
            RefreshRecreationPerk();
        }
    }

    internal void ClearWorldBinding()
    {
        bool bindingChanged = IsWorldBound;
        IsWorldBound = false;
        _current = CapabilitySet.Empty;
        if (bindingChanged)
        {
            RefreshRecreationPerk();
        }
    }

    public void ReplaceCapabilities(CapabilitySet capabilities)
    {
        if (capabilities is null)
        {
            throw new ArgumentNullException(nameof(capabilities));
        }

        bool recreationChanged = RecreationCapabilityChanged(capabilities);
        if (_current.Equals(capabilities))
        {
            return;
        }

        _current = capabilities;
        if (recreationChanged)
        {
            RefreshRecreationPerk();
        }
    }

    private bool RecreationCapabilityChanged(CapabilitySet replacement) =>
        _current.Contains(ResearchCapabilityPolicy.RecreationCapability)
        != replacement.Contains(ResearchCapabilityPolicy.RecreationCapability);

    private static void RefreshRecreationPerk()
    {
        Game.Research.ResearchController? controller =
            Game.Research.ResearchController.Instance;
        Game.Research.Perk? recreation = controller?.Perks?.FirstOrDefault(perk =>
            perk is not null
            && perk.Config is not null
            && string.Equals(
                perk.Config.name,
                ResearchCapabilityPolicy.RecreationStableId,
                StringComparison.Ordinal));
        recreation?.perkUIItem?.UpdatePerkState();
    }
}
