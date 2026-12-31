using System.Reflection;
using HarmonyLib;

namespace TheUniversim.Archipelago.Plugin.Hooks;

internal static class GameLifecycleHooks
{
    internal static event Action<Game.Services.GameInfo>? WorldReady;

    internal static event Action? WorldTeardown;

    internal static void Install(Harmony harmony)
    {
        PatchPostfix(
            harmony,
            "Game.Services.GameInfo:InitAndRun",
            nameof(AfterWorldReady));
        PatchPrefix(
            harmony,
            "Game.Planet.PlanetInfo:ClearStatics",
            nameof(BeforeWorldTeardown));
        PatchPrefix(
            harmony,
            "Game.Planet.PlanetInfo:OnDisable",
            nameof(BeforeWorldTeardown));
    }

    internal static void Uninstall(Harmony harmony) => harmony.UnpatchSelf();

    private static void PatchPostfix(
        Harmony harmony,
        string targetName,
        string patchName)
    {
        MethodBase original = RequireMethod(targetName);
        MethodInfo patch = AccessTools.Method(typeof(GameLifecycleHooks), patchName)
            ?? throw new MissingMethodException(typeof(GameLifecycleHooks).FullName, patchName);
        harmony.Patch(original, postfix: new HarmonyMethod(patch));
    }

    private static void PatchPrefix(
        Harmony harmony,
        string targetName,
        string patchName)
    {
        MethodBase original = RequireMethod(targetName);
        MethodInfo patch = AccessTools.Method(typeof(GameLifecycleHooks), patchName)
            ?? throw new MissingMethodException(typeof(GameLifecycleHooks).FullName, patchName);
        harmony.Patch(original, prefix: new HarmonyMethod(patch));
    }

    private static MethodBase RequireMethod(string targetName) =>
        AccessTools.Method(targetName)
        ?? throw new MissingMethodException($"Required lifecycle target is missing: {targetName}");

    private static void AfterWorldReady(Game.Services.GameInfo __instance) =>
        WorldReady?.Invoke(__instance);

    private static void BeforeWorldTeardown() => WorldTeardown?.Invoke();
}
