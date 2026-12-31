using System.Reflection;
using TheUniversim.Archipelago.Core.Compatibility;
using CoreVerifier = TheUniversim.Archipelago.Core.Compatibility.GameContractVerifier;

namespace TheUniversim.Archipelago.Plugin.Compatibility;

internal static class GameContractVerifier
{
    internal static GameContractVerificationResult Verify(
        string managedDirectory,
        out GameBuildFingerprintResult fingerprintResult)
    {
        var fingerprint = GameBuildFingerprint.Capture(managedDirectory);
        fingerprintResult = new GameBuildFingerprintResult(
            fingerprint,
            GameBuildFingerprint.Describe(fingerprint));

        Assembly? gameAssembly = AppDomain.CurrentDomain
            .GetAssemblies()
            .SingleOrDefault(assembly => assembly.GetName().Name == "Assembly-CSharp");
        IReadOnlyList<ContractCheckResult> checks = gameAssembly is null
            ? new[] { new ContractCheckResult("game assembly", false, "Assembly-CSharp is not loaded") }
            : InspectRequiredSymbols(gameAssembly);

        return CoreVerifier.Verify(
            fingerprint,
            GameBuildFingerprint.SupportedAssemblySha256,
            checks);
    }

    private static IReadOnlyList<ContractCheckResult> InspectRequiredSymbols(Assembly assembly)
    {
        return new[]
        {
            Method(assembly, "research completion", "Game.Research.ResearchController", "CompletePerk", "System.Void", false, "Game.Research.Perk", "System.Boolean"),
            Method(assembly, "research eligibility", "Game.Research.Perk", "get_Enabled", "System.Boolean", false),
            Method(assembly, "research queue safeguard", "Game.Research.ResearchController", "AddPerkToQueue", "System.Void", false, "Game.Research.Perk", "System.Boolean"),
            Method(assembly, "research screen queue", "Game.UI.ResearchScreen", "AddToQueue", "System.Void", false, "Game.UI.ResearchScreenPerkItem"),
            Method(assembly, "research queue removal", "Game.Research.ResearchController", "RemovePerkFromQueue", "System.Void", false, "Game.Research.Perk"),
            Field(assembly, "research screen perk", "Game.UI.ResearchScreenPerkItem", "perk", "Game.Research.Perk", false),
            Field(assembly, "research stable config", "Game.Research.Perk", "Config", "Game.Configs.PerkConfig", false),
            Field(assembly, "research completion state", "Game.Research.Perk", "Completed", "System.Boolean", false),
            Field(assembly, "research UI item", "Game.Research.Perk", "perkUIItem", "Game.UI.ResearchScreenPerkItem", false),
            Method(assembly, "research UI refresh", "Game.UI.ResearchScreenPerkItem", "UpdatePerkState", "System.Void", false),
            Method(assembly, "world ready", "Game.Services.GameInfo", "InitAndRun", "System.Void", false),
            Field(assembly, "world running status", "Game.Services.GameInfo", "Status", "Game.Services.GameInfo/StatusType", false),
            Method(assembly, "world teardown", "Game.Planet.PlanetInfo", "ClearStatics", "System.Void", false),
            Method(assembly, "menu teardown", "Game.Planet.PlanetInfo", "OnDisable", "System.Void", false),
            Method(
                assembly,
                "save identity load seam",
                "Game.Services.Saves.SaveSystem",
                "LoadGame",
                "System.Void",
                true,
                "System.String",
                "System.String",
                "Game.Services.Saves.SavedGameTuBinaryEntry`1<Game.Services.GameStateGlobal>&",
                "Game.Services.Saves.SavedGameTuBinaryEntry`1<Game.Services.GameStatePlanet>&",
                "Game.Services.Saves.SavedGamePlanetManifestEntry&",
                "Game.Services.Saves.ISaveObject&",
                "System.Collections.Generic.List`1<Game.Services.Saves.ISaveObject>&",
                "System.UInt32&"),
            Method(
                assembly,
                "save identity write seam",
                "Game.Services.Saves.SaveSystem",
                "SaveGame",
                "System.Void",
                true,
                "Game.Services.Saves.SaveSystem/SaveGameTrigger",
                "System.String",
                "System.String",
                "System.String&",
                "Game.Services.GameInfo",
                "Game.Planet.PlanetInfo",
                "UnityEngine.Texture2D",
                "System.Boolean",
                "System.String"),
        };
    }

    private static ContractCheckResult Method(
        Assembly assembly,
        string checkName,
        string typeName,
        string methodName,
        string returnType,
        bool isStatic,
        params string[] parameterTypes) =>
        ReflectionContractInspector.CheckMethod(
            assembly,
            checkName,
            typeName,
            methodName,
            returnType,
            isStatic,
            parameterTypes);

    private static ContractCheckResult Field(
        Assembly assembly,
        string checkName,
        string typeName,
        string fieldName,
        string fieldType,
        bool isStatic) =>
        ReflectionContractInspector.CheckField(
            assembly,
            checkName,
            typeName,
            fieldName,
            fieldType,
            isStatic);
}

internal sealed class GameBuildFingerprintResult
{
    internal GameBuildFingerprintResult(
        Core.Compatibility.GameBuildFingerprint fingerprint,
        string description)
    {
        Fingerprint = fingerprint;
        Description = description;
    }

    internal Core.Compatibility.GameBuildFingerprint Fingerprint { get; }

    internal string Description { get; }
}
