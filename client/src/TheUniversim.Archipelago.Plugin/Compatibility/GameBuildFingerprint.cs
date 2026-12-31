using CoreFingerprint = TheUniversim.Archipelago.Core.Compatibility.GameBuildFingerprint;

namespace TheUniversim.Archipelago.Plugin.Compatibility;

internal static class GameBuildFingerprint
{
    internal static readonly IReadOnlyDictionary<string, string> SupportedAssemblySha256 =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Assembly-CSharp.dll"] = "8C41FBF9D0ACFE5B2650B9A1D3791FA341CF6DA8809BF523EEC327BAEBC2B9AE",
            ["Assembly-CSharp-firstpass.dll"] = "E46A3F7C6FBABB84B83030E7786EAB60FE911A7B0A4168218DD7AB7B3DB5C8AC",
            ["UnityEngine.dll"] = "65CB1D444187ABAC0CF65721311093F85AFB94BE34EF8B8A4AA41B26A8CEAB8A",
            ["UnityEngine.CoreModule.dll"] = "2567DB328AC9E0C31DB18596BE50927262408D725D7696DFBF9AF857376B77F0",
            ["UnityEngine.UI.dll"] = "BC30C1B7449AB058042405D313859AAF2E9F5E1400C9B97CC3B83DBEB811D43F",
            ["mscorlib.dll"] = "6B226D4B6BC520438F81A45CB478B0D13D2187ED679936BF9A2B82978198511C",
            ["netstandard.dll"] = "FADA723DE68ECA78DC6E4279EBF1C886810DCD7B4A970290CB7AC068EF04B766",
        };

    internal static CoreFingerprint Capture(string managedDirectory) =>
        CoreFingerprint.CaptureFromDirectory(
            managedDirectory,
            SupportedAssemblySha256.Keys);

    internal static string Describe(CoreFingerprint fingerprint)
    {
        string gameHash = fingerprint.AssemblySha256["Assembly-CSharp.dll"];
        return $"The Universim 1.1.16.49201 / Assembly-CSharp {gameHash.Substring(0, 12)}";
    }
}

