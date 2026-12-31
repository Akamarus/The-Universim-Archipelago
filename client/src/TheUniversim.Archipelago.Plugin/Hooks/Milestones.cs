using System.Runtime.CompilerServices;
using Game.Research;
using Game.Configs;
using Game.Actors.Urban.Buildings;
using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Plugin.Hooks;

internal static partial class ResearchHooks
{
    private static readonly ConditionalWeakTable<ResearchController,ProductionRecord> Records=new();
    private static void BindMilestones(ResearchController rc)
    {
        Records.GetOrCreateValue(rc).Replay(Rules!);
        var faith=Game.Faith.FaithController.Instance;
        if(faith==null) return;
        foreach(GodPowerConfig.Data.Type type in Enum.GetValues(typeof(GodPowerConfig.Data.Type)))
            if(Rules!.Inventory.Contains("power."+type) && !faith.IsPowerUnlocked(type))
                faith.QuestUnlockPower(type);
    }
    internal static int ProducedTotal(string resource)
    {
        var rc=ResearchController.Instance;
        return rc==null ? 0 : Records.GetOrCreateValue(rc).Total(resource);
    }
    internal static string Progress(string id)
    {
        var p=id.Split(':');
        var rc=ResearchController.Instance;
        return rc==null?"":Records.GetOrCreateValue(rc).Total(p[0])+" / "+p[1];
    }
    private static void Blueprint(BuildingConfig __0,ref bool __result)
    {
        if(Rules!=null && __0!=null) __result=Rules.BuildingLocked(__0.Type.ToString(),__result);
    }
    private static void QuestBuilding(BuildingConfig __0,ref bool __result)
    {
        if(Rules!=null && __0!=null && Rules.Inventory.Contains("blueprint."+__0.Type)) __result=true;
    }
    private static void Launching(Game.Actors.ColonizationRocketActor __instance, out bool __state)
        => __state=__instance.HasTakenOff;

    private static void Launched(Game.Actors.ColonizationRocketActor __instance, bool __state)
    {
        var rules=Rules;
        var planet=__instance.Cosmodrome?.Planet;
        var rc=ResearchController.Instance;
        if (rules==null || rc==null || planet==null || !planet.IsMotherPlanet ||
            !ReferenceEquals(planet,Game.Planet.PlanetInfo.Instance?.PlanetActor)) return;
        if (rules.ObserveLaunch(__state,__instance.HasTakenOff,true))
            Records.GetOrCreateValue(rc).RecordFlight(rules.FlightKey!);
    }

    private static void Output(Game.Planet.ElectricityController __instance)
    {
        if(Rules==null || __instance.ActualOutput<=0 ||
            !ReferenceEquals(Game.Planet.PlanetInfo.Instance?.PlanetActor?.ElectricityController,__instance)) return;
        Rules.ObserveOutput(__instance.ActualOutput);
        Records.GetOrCreateValue(ResearchController.Instance).Output(__instance.ActualOutput);
    }
    private static void Produced(StorageBuildingActor __instance,ResourceConfig.ResourceType __0,int __1,int __result)
    {
        if(Rules==null || __1<=__result || !__instance.IsFinished || __instance.IsDestroyed ||
            !ReferenceEquals(__instance.Planet,Game.Planet.PlanetInfo.Instance?.PlanetActor)) return;
        var rc=ResearchController.Instance;
        if(rc==null) return;
        var record=Records.GetOrCreateValue(rc);
        string key=__0.ToString();
        if(record.Produce(__instance.GetBuildingType().ToString(),key,__1,__result))
            Rules.ObserveMilestone(key,record.Total(key));
    }
}
