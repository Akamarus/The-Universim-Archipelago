using BepInEx.Logging;
using HarmonyLib;
using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Core.Progression;
using TheUniversim.Archipelago.Core.Threading;
using TheUniversim.Archipelago.Plugin.Adapters;
using TheUniversim.Archipelago.Plugin.Hooks;
using PluginDispatcher = TheUniversim.Archipelago.Plugin.Threading.UnityMainThreadDispatcher;

namespace TheUniversim.Archipelago.Plugin.Bootstrap;

internal sealed partial class ClientCompositionRoot : IDisposable
{
    private readonly ManualLogSource _log;
    private readonly Harmony _harmony;
    private readonly CatalogDocument _catalog = SyncRules.Load();
    private readonly WorldEpoch _worldEpoch = new WorldEpoch();
    private readonly PluginDispatcher _dispatcher = new PluginDispatcher();
    private readonly TimeSpan _progressPollInterval = TimeSpan.FromSeconds(2);
    private UniversimProgressSource? _progressSource;
    private ProgressSnapshot? _lastProgress;
    private DateTime _nextProgressPollUtc;
    private bool _started;

    internal ClientCompositionRoot(ManualLogSource log, BepInEx.Configuration.ConfigFile config)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
        ConfigureSession(config);
        _harmony = new Harmony(UniversimPlugin.PluginGuid);
    }

    internal void Start()
    {
        if (_started)
        {
            return;
        }

        GameLifecycleHooks.WorldReady += OnWorldReady;
        GameLifecycleHooks.WorldTeardown += OnWorldTeardown;
        ResearchHooks.CompletionCommitted += OnResearchCompletionCommitted;
        try
        {
            GameLifecycleHooks.Install(_harmony);
            ResearchHooks.Install(_harmony);
            _started = true;
        }
        catch
        {
            GameLifecycleHooks.WorldReady -= OnWorldReady;
            GameLifecycleHooks.WorldTeardown -= OnWorldTeardown;
            ResearchHooks.CompletionCommitted -= OnResearchCompletionCommitted;
            GameLifecycleHooks.Uninstall(_harmony);
            throw;
        }
    }

    internal void Update()
    {
        _dispatcher.Drain(_worldEpoch);
        TickSession();
        if (_worldEpoch.IsActive && DateTime.UtcNow >= _nextProgressPollUtc)
        {
            _nextProgressPollUtc = DateTime.UtcNow + _progressPollInterval;
            CaptureProgress("poll");
        }
    }

    public void Dispose()
    {
        if (!_started)
        {
            return;
        }

        GameLifecycleHooks.WorldReady -= OnWorldReady;
        GameLifecycleHooks.WorldTeardown -= OnWorldTeardown;
        ResearchHooks.CompletionCommitted -= OnResearchCompletionCommitted;
        StopSession();
        _settingsOpen=false;
        _worldEpoch.CancelWorld();
        _progressSource = null;
        _lastProgress = null;
        _dispatcher.Drain(_worldEpoch);
        GameLifecycleHooks.Uninstall(_harmony);
        _started = false;
    }

    private void OnWorldReady(Game.Services.GameInfo gameInfo)
    {
        if (gameInfo.Status != Game.Services.GameInfo.StatusType.RUNNING
            || Game.Research.ResearchController.Instance is null)
        {
            _log.LogWarning("World-ready hook fired before required game services were available.");
            return;
        }

        if (_worldEpoch.IsActive) StopSession();
        long epoch = _worldEpoch.BeginWorld();
        _progressSource = new UniversimProgressSource(
            _play?.ActiveCatalog ?? _catalog,
            message => _log.LogDebug(message));
        _lastProgress = null;
        _nextProgressPollUtc = DateTime.UtcNow + _progressPollInterval;
        _log.LogDebug($"Universim world epoch {epoch} started.");
        CaptureProgress("world ready");
        _settingsOpen=false;
        _show=_openTracker.Value && _play?.Online==true;
        _loginOpen=false;
        if (_play?.Online==true) _play.Bind();
        else if (_play!=null)
        {
            StopSession();
            Notice($"World loaded before AP login. Press {Key(2)} to connect.");
        }
        else Notice($"{Key(2)} opens Archipelago. Use your AP save only.");
    }

    private void OnWorldTeardown()
    {
        if (_worldEpoch.IsActive) StopSession();
        _settingsOpen=false;
        _worldEpoch.CancelWorld();
        _progressSource = null;
        _lastProgress = null;
        _log.LogDebug("Universim world epoch cancelled.");
    }

    private void OnResearchCompletionCommitted(string stableId)
    {
        if (!_worldEpoch.IsActive)
        {
            return;
        }

        _log.LogDebug($"Research completion committed for '{stableId}'.");
        _dispatcher.Enqueue(_worldEpoch, () => CaptureProgress("completion hook"));
    }

    private void CaptureProgress(string reason)
    {
        ProgressSnapshot? snapshot = _progressSource?.Capture();
        if (snapshot is null || snapshot.Equals(_lastProgress))
        {
            return;
        }

        _lastProgress = snapshot;
        _log.LogDebug(
            $"Research snapshot changed via {reason}: "
            + $"{snapshot.CompletedLocationIds.Count} Archipelago location(s) complete.");
    }

}
