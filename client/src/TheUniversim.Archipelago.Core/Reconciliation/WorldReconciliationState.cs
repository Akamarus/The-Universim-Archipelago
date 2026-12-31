using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Core.Persistence;
using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Core.Reconciliation;

public sealed class ReconciliationUpdate
{
    internal ReconciliationUpdate(
        ReconciliationPlan? plan,
        bool journalChanged)
    {
        Plan = plan;
        JournalChanged = journalChanged;
    }

    public ReconciliationPlan? Plan { get; }

    public bool JournalChanged { get; }
}

public sealed class WorldReconciliationState
{
    private readonly CatalogDocument _catalog;
    private readonly ReconciliationEngine _engine;
    private readonly WorldIdentity _identity;
    private readonly SlotSettings _slotSettings;
    private readonly HashSet<long> _serverChecks;
    private InventorySnapshot _inventory;
    private ProgressSnapshot? _progress;

    public WorldReconciliationState(
        CatalogDocument catalog,
        WorldIdentity identity,
        CheckJournal journal,
        InventorySnapshot cachedInventory,
        IEnumerable<long> cachedAcknowledgedChecks,
        SlotSettings slotSettings)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _engine = new ReconciliationEngine(_catalog);
        _identity = identity ?? throw new ArgumentNullException(nameof(identity));
        Journal = journal ?? throw new ArgumentNullException(nameof(journal));
        Journal.RequireIdentity(_identity);
        _inventory = cachedInventory
            ?? throw new ArgumentNullException(nameof(cachedInventory));
        _serverChecks = new HashSet<long>(
            cachedAcknowledgedChecks
            ?? throw new ArgumentNullException(nameof(cachedAcknowledgedChecks)));
        _slotSettings = slotSettings
            ?? throw new ArgumentNullException(nameof(slotSettings));
        CurrentCapabilities = CapabilitySet.FromInventory(_catalog, _inventory);
    }

    public CheckJournal Journal { get; }

    public CapabilitySet CurrentCapabilities { get; private set; }

    public bool IsAuthenticated { get; private set; }

    public ReconciliationUpdate ObserveProgress(ProgressSnapshot progress)
    {
        _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        bool changed = false;
        foreach (long locationId in progress.CompletedLocationIds)
        {
            if (!_serverChecks.Contains(locationId))
            {
                changed |= Journal.Observe(locationId);
            }
        }

        return BuildUpdate(changed);
    }

    public ReconciliationUpdate ApplyLogin(LoginSnapshot login)
    {
        if (login is null)
        {
            throw new ArgumentNullException(nameof(login));
        }

        if (!_identity.Matches(login.ServerIdentity))
        {
            throw new InvalidOperationException(
                "The connected Archipelago slot does not match this Universim save.");
        }

        _inventory = InventorySnapshot.FromReceivedItems(login.Inventory);
        _serverChecks.Clear();
        _serverChecks.UnionWith(login.CheckedLocations);
        bool changed = Journal.Acknowledge(_serverChecks) > 0;
        CurrentCapabilities = CapabilitySet.FromInventory(
            _catalog,
            _inventory);
        IsAuthenticated = true;
        return BuildUpdate(changed);
    }

    public ReconciliationUpdate ApplyInventory(ReceivedItemsSnapshot inventory)
    {
        RequireAuthenticated();
        _inventory = InventorySnapshot.FromReceivedItems(
            inventory ?? throw new ArgumentNullException(nameof(inventory)));
        CurrentCapabilities = CapabilitySet.FromInventory(
            _catalog,
            _inventory);
        return BuildUpdate(journalChanged: false);
    }

    public ReconciliationUpdate ApplyServerChecks(
        IReadOnlyCollection<long> serverChecks)
    {
        RequireAuthenticated();
        if (serverChecks is null)
        {
            throw new ArgumentNullException(nameof(serverChecks));
        }

        _serverChecks.Clear();
        _serverChecks.UnionWith(serverChecks);
        bool changed = Journal.Acknowledge(_serverChecks) > 0;
        return BuildUpdate(changed);
    }

    public void Disconnect() => IsAuthenticated = false;

    private ReconciliationUpdate BuildUpdate(bool journalChanged)
    {
        if (!IsAuthenticated || _progress is null)
        {
            return new ReconciliationUpdate(null, journalChanged);
        }

        ReconciliationPlan calculated = _engine.BuildPlan(
            _progress,
            _inventory,
            _serverChecks,
            _slotSettings);
        long[] missing = calculated.MissingServerChecks
            .Concat(Journal.PendingCheckIds)
            .Where(locationId => !_serverChecks.Contains(locationId))
            .Distinct()
            .OrderBy(locationId => locationId)
            .ToArray();
        var plan = new ReconciliationPlan(
            missing,
            calculated.DesiredCapabilities,
            calculated.GoalCompleted);
        CurrentCapabilities = plan.DesiredCapabilities;
        return new ReconciliationUpdate(plan, journalChanged);
    }

    private void RequireAuthenticated()
    {
        if (!IsAuthenticated)
        {
            throw new InvalidOperationException(
                "Reconciliation updates require an authenticated session.");
        }
    }
}
