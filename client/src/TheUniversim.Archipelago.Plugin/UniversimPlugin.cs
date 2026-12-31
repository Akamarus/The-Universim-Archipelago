using BepInEx;
using TheUniversim.Archipelago.Core.Compatibility;
using TheUniversim.Archipelago.Plugin.Bootstrap;
using TheUniversim.Archipelago.Plugin.Compatibility;

namespace TheUniversim.Archipelago.Plugin;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInProcess("The Universim.exe")]
public sealed class UniversimPlugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.akamarus.theuniversim.archipelago";
    public const string PluginName = "The Universim Archipelago";
    public const string PluginVersion = TheUniversim.Archipelago.Core.Connection.SlotDataCompatibility.ClientVersion;

    private ClientCompositionRoot? _compositionRoot;

    private void Awake()
    {
        try
        {
            GameContractVerificationResult verification =
                Compatibility.GameContractVerifier.Verify(
                    Paths.ManagedPath,
                    out GameBuildFingerprintResult fingerprint);
            bool activated = GameIntegrationActivator.TryActivate(
                verification,
                () =>
                {
                    _compositionRoot = new ClientCompositionRoot(Logger, Config);
                    _compositionRoot.Start();
                });
            string gate = activated
                ? "contract compatible"
                : $"contract rejected ({string.Join("; ", verification.Failures)})";
            Logger.LogInfo(
                $"{PluginName} v{PluginVersion} | {fingerprint.Description} | {gate} | connect from the Archipelago main menu panel");
        }
        catch (Exception exception)
        {
            Logger.LogError(
                $"{PluginName} v{PluginVersion} | fingerprint unavailable | contract rejected | prototype inactive | {exception.Message}");
        }
    }

    private void OnGUI() => _compositionRoot?.Draw();
    private void Update() => _compositionRoot?.Update();

    private void OnDestroy()
    {
        _compositionRoot?.Dispose();
        _compositionRoot = null;
    }
}


