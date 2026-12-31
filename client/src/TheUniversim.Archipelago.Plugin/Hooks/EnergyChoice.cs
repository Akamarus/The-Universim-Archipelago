using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Plugin.Hooks;

internal static class EnergyChoice
{
    internal static bool InScope(SyncRules? rules, string? name) =>
        rules == null || (name != null && ((rules.Managed(name) && rules.StageRequirement(name)=="") || IsChoice(name)
          || (rules.Rocket && name.Trim() is "Science of Peace" or "Science of Order" or "Industrial Boom" or "Ecoholism"
              or "Aerodynamic Modelling" or "Motorized Running Wheel")));

    private static bool IsChoice(string? name) =>
        name?.Trim() is "Wind Energy" or "Kinetic Energy" or "Combustion Energy";

    internal static bool SkipQuest(bool ap, string? name, bool electricityOnly) =>
        ap && electricityOnly && IsChoice(name);
}
