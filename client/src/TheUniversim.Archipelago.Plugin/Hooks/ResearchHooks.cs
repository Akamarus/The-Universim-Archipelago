using System.Reflection;
using System.Reflection.Emit;
using Game.Actors.Pawns;
using Game.Research;
using HarmonyLib;
using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Plugin.Hooks;

internal static partial class ResearchHooks
{
    internal static SyncRules? Rules;
    internal static SyncRates? Rates;
    internal static event Action<string>? CompletionCommitted;

    internal static void Install(Harmony harmony)
    {
        void Patch(string target, string? before=null, string? after=null, string? transform=null)
        {
            HarmonyMethod? Hook(string? name) => name==null ? null :
                new HarmonyMethod(AccessTools.Method(typeof(ResearchHooks), name));
            var original=AccessTools.Method(target) ?? throw new MissingMethodException(target);
            harmony.Patch(original,Hook(before),Hook(after),Hook(transform));
        }
        Patch("Game.Configs.HouseBuildingConfig:get_CurrentLevel",after:nameof(SupplyLevel));
        Patch("Game.Configs.BuildingConfig:get_CurrentLevel",after:nameof(SupplyLevel));
        Patch("Game.Actors.ColonizationRocketActor:Launch",before:nameof(Launching),after:nameof(Launched));
        Patch("Game.Research.ResearchController:CompletePerk",after:nameof(Complete));
        Patch("Game.Research.Perk:get_Enabled",after:nameof(RestrictResearch));
        Patch("Game.UI.ResearchScreen:AddToQueue",before:nameof(AllowScreenQueue));
        Patch("Game.Research.ResearchController:AddPerkToQueue",before:nameof(AllowQueue));
        Patch("Game.Research.Perk:IsQuestRequirementsDone",after:nameof(EnergyRequirements));
        Patch("Game.Research.Perk:IsQuestRequirementDone",after:nameof(EnergyTooltip));
        Patch("Game.Research.Perk:get_DiscoveryPoints",after:nameof(DiscoveryCost));
        Patch("Game.Research.ResearchController:IsBuildingLocked",after:nameof(Blueprint));
        Patch("Game.Planet.QuestsController:BuildingIsUnlocked",after:nameof(QuestBuilding));
        Patch("Game.Planet.ElectricityController:CalculateElectricityOutputs",after:nameof(Output));
        Patch("Game.Actors.Urban.Buildings.StorageBuildingActor:AddResource",after:nameof(Produced));
        Patch("Game.Research.ResearchController:ExecutePerkEffects",before:nameof(AllowEffects));
        Patch("Game.Research.ResearchController:UpdateCurrentAge",transform:nameof(GuardEraChange));
        Patch("Game.AlienInvasion.AlienInvasionController:RequiredPerkIsResearched",transform:nameof(GuardInvasion));
        Patch("Game.Research.ResearchController:IsResearchComplete",transform:nameof(UseRewards));
        Patch("Game.Research.ResearchController:IsPerkResearched",transform:nameof(UseRewards));
        Patch("Game.Actors.Urban.Buildings.BuildingActor:GetUpgradePerks",transform:nameof(UseRewards));
        Patch("Game.UI.EmploymentCenterPanel:GetUpgradePerks",transform:nameof(UseRewards));
        Patch("Game.Services.Saves.SaveSystem:SaveGame",after:nameof(Saved));
        Patch("Game.Services.Saves.SaveSystem:LoadGame",after:nameof(Loaded));
        Patch("Game.Research.Perk:get_RequiredTime",after:nameof(Duration));
        Patch("Game.Actors.Urban.Buildings.ConstructionSiteActor:Construct",before:nameof(Construct));
        Patch("Game.Actors.Urban.Buildings.FactoryActor:UpdateProduction",before:nameof(Refine));
        Patch("Game.Actors.Urban.Buildings.MineActor:UpdateProduction",before:nameof(Extract));
        Patch("Game.Actors.Urban.Buildings.BuildingActor:BuildingDamagePerSecond",after:nameof(Decay));
        Patch("Game.Actors.Pawns.CitizenActor:UpdateAge",before:nameof(Grow));
        Patch("Game.Actors.Pawns.NuggetHover:SpeedFactor",after:nameof(Movement));
        Patch("Game.AI.NuggetGatherWoodAction:Execute",transform:nameof(ScaleGather));
        Patch("Game.AI.NuggetGatherStoneAction:Execute",transform:nameof(ScaleGather));
        Patch("Game.Faith.FaithController:UpdateFaithAndPoints",transform:nameof(ScaleFaith));
    }

    private static void SupplyLevel(Game.Configs.BuildingConfig __instance, ref int __result)
    {
        if (Rules?.BasicSupplyMode==true && _granting==null && __result>0)
            __result=Rules.SupplyLevel(__instance.Type.ToString(),__result);
    }

    // Never enable a locked parent or override the game's exclusive choice.
    // The random research picker also checks Perk.Enabled.
    private static void RestrictResearch(Perk __instance, ref bool __result)
    {
        if (__result && !AllowQueue(__instance)) __result = false;
    }

    private static bool AllowQueue(Perk __0) =>
        Rules == null || (__0?.Config != null && EnergyChoice.InScope(Rules, __0.Config.name));

    // Block before the screen tries to animate a nonexistent queue slot.
    private static bool AllowScreenQueue(Game.UI.ResearchScreenPerkItem __0)
    {
        if (Rules==null) return true;
        if (__0==null || !AllowQueue(__0.perk)) return false;
        // Only intercept explicit screen clicks. Enabled, saved queues and the
        // random research picker must never consume confirmation.
        return Rules.ConfirmResearch(__0.perk.Config.name,UnityEngine.Time.realtimeSinceStartup);
    }

    internal static void CheckSavedQueue(ResearchController rc)
    {
        if (Rules == null || rc.PerkQueue == null) return;
        // Native cancellation returns resources and advances the queue.
        // Remove future entries before the active one, preserving completed tech.
        foreach (var perk in rc.PerkQueue.ToArray().Reverse())
            if (perk?.Config != null && !perk.Completed && !AllowQueue(perk))
                rc.RemovePerkFromQueue(perk);
    }

    // The AP graph does not assume an active School or optional quest rewards.
    private static void DiscoveryCost(Perk __instance, ref int __result)
    {
        if (__result>0 && __instance.Config!=null && Rules!=null)
            __result=0;
    }

    // Bypass only the specified quest gates. SetEnabled still checks native research
    // parents and SetCompleted retains the mutually exclusive energy choice.
    internal static bool IsEnergyChoice(Perk perk)
    {
        if(Rules==null || perk?.Config==null) return false;
        var quests=perk.Config.QuestRequirements;
        return EnergyChoice.SkipQuest(true,perk.Config.name,
            quests!=null && quests.Count==1 && quests[0]==Game.Configs.QuestName.Electricity);
    }

    internal static bool AntennaGate(Perk perk) =>
        Rules?.Rocket==true && perk?.Config!=null && perk.Config.name.Trim()=="Wireless Telegraphy" &&
        perk.Config.QuestRequirements.Count==1 && (int)perk.Config.QuestRequirements[0]==18;

    private static void EnergyRequirements(Perk __instance,ref bool __result)
    {
        if(!__result && (IsEnergyChoice(__instance) || AntennaGate(__instance))) __result=true;
    }

    private static void EnergyTooltip(Perk __instance,Game.Configs.QuestName __0,ref bool __result)
    {
        if((__0==Game.Configs.QuestName.Electricity && IsEnergyChoice(__instance)) || ((int)__0==18 && AntennaGate(__instance))) __result=true;
    }

    private static void Complete(Perk __0)
    {
        if(Rules!=null && __0?.Completed==true && __0.Config!=null) CompletionCommitted?.Invoke(__0.Config.name);
    }
    private static void Duration(ref float __result)
    {
        if(Rules==null || Rates==null || __result<=0 || ResearchController.Instance==null) return;
        float speed=Math.Max(.01f,ResearchController.Instance.ResearchSpeedFactor);
        __result=Rates.Duration(__result/speed,Rules.Inventory)*speed;
    }
    private static float Rate(string key) => Rules==null || Rates==null ? 1 : Rates.Multiplier(key,Rules.Inventory);
    private static void Construct(ref float __0) => __0*=Rate("construction");
    private static void Extract(ref float __0) => __0*=Rate("extraction");
    private static void Refine(ref float __0) => __0*=Rate("refining");
    private static void Decay(ref float __result) => __result*=Rate("decay");
    private static void Grow(CitizenActor __instance,ref float __0)
    { if (!__instance.IsAdult) __0*=Rate("maturation"); }
    private static void Movement(PawnActor __0,ref float __result)
    { if (__0 is CitizenActor) __result*=Rate("movement"); }
    private static float Gather(float delta) => delta*Rate("gathering");
    private static float Regen(float rate) => rate*Rate("faith")*(Rules?.RecoveryMultiplier ?? 1f);

    // Change only elapsed work and point income. Never advance the shared game clock.
    private static IEnumerable<CodeInstruction> ScaleGather(IEnumerable<CodeInstruction> instructions)
    {
        bool previous=false;
        int matches=0;
        foreach(var inst in instructions)
        {
            yield return inst;
            if(previous && inst.opcode==OpCodes.Sub)
            {
                matches++;
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(ResearchHooks),nameof(Gather)));
            }
            previous=inst.opcode==OpCodes.Ldfld && (inst.operand as FieldInfo)?.Name=="LastWorkingTime";
        }
        if(matches!=1) throw new InvalidOperationException("Gather time hook changed");
    }
    private static IEnumerable<CodeInstruction> ScaleFaith(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        int index = code.FindLastIndex(i => i.opcode==OpCodes.Ldfld &&
            (i.operand as FieldInfo)?.Name=="CurrentRegenerationRate");
        if(index<0 || code[index+1].opcode!=OpCodes.Ldarg_1 || code[index+2].opcode!=OpCodes.Mul)
            throw new InvalidOperationException("Creator point hook changed");
        code.Insert(index+1,new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(ResearchHooks),nameof(Regen))));
        return code;
    }
}
