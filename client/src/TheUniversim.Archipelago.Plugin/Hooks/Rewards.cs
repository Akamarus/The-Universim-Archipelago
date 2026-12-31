using Game.Research;
using TheUniversim.Archipelago.Core.Progression;
using Game.Services;
using Game.Services.Saves;
using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace TheUniversim.Archipelago.Plugin.Hooks;

internal static partial class ResearchHooks
{
    // Completed belongs to the tech tree. Gameplay queries read the AP inventory.
    private static bool Reward(Perk perk) =>
        Rules == null || perk.Config == null ? perk.Completed : Rules.RewardOwned(perk.Config.name,perk.Completed);

    private static IEnumerable<CodeInstruction> UseRewards(IEnumerable<CodeInstruction> input)
    {
        var field=AccessTools.Field(typeof(Perk),nameof(Perk.Completed));
        var getter=AccessTools.Method(typeof(ResearchHooks),nameof(Reward));
        int matches=0;
        foreach(var inst in input)
        {
            if(inst.opcode==OpCodes.Ldfld && Equals(inst.operand,field))
            {
                matches++;
                inst.opcode=OpCodes.Call;
                inst.operand=getter;
            }
            yield return inst;
        }
        if(matches!=1) throw new InvalidOperationException("Unexpected perk lookup");
    }

    // Era progression follows actual research, independent of AP deliveries.
    // Leave unlock refreshes, building availability and upgrades item-driven.
    private static bool AgeReady(ResearchController rc, List<Game.Configs.PerkConfig> requirements)
    {
        if (Rules == null) return rc.IsResearchComplete(requirements);
        return CompletedForAge(rc,requirements);
    }

    private static bool CompletedForAge(ResearchController rc, List<Game.Configs.PerkConfig> requirements)
    {
        return requirements.All(config => rc.GetPerkByConfig(config)?.Completed == true);
    }

    private static IEnumerable<CodeInstruction> GuardEraChange(IEnumerable<CodeInstruction> input)
    {
        var check=AccessTools.Method(typeof(ResearchController),"IsResearchComplete");
        var guard=AccessTools.Method(typeof(ResearchHooks),nameof(AgeReady));
        int matches=0;
        foreach (var instruction in input)
        {
            if (instruction.Calls(check))
            {
                instruction.opcode=OpCodes.Call;
                instruction.operand=guard;
                matches++;
            }
            yield return instruction;
        }
        if (matches!=1) throw new InvalidOperationException("Unexpected era requirement lookup");
    }

    // A delivered factory unlocks construction. Only this planet's native
    // research may start the alien invasion, even after AP reconnect/replay.
    private static bool InvasionReady(ResearchController rc, Game.Configs.PerkConfig required)
        => rc.GetPerkByConfig(required)?.Completed == true;

    private static IEnumerable<CodeInstruction> GuardInvasion(IEnumerable<CodeInstruction> input)
    {
        var check=AccessTools.Method(typeof(ResearchController),"IsPerkResearched",
            new[] { typeof(Game.Configs.PerkConfig) });
        var guard=AccessTools.Method(typeof(ResearchHooks),nameof(InvasionReady));
        int matches=0;
        foreach(var instruction in input)
        {
            if(instruction.Calls(check))
            {
                instruction.opcode=OpCodes.Call;
                instruction.operand=guard;
                matches++;
            }
            yield return instruction;
        }
        if(matches!=1) throw new InvalidOperationException("Unexpected alien invasion requirement lookup");
    }

    [ThreadStatic] private static Perk? _granting;
    private static bool AllowEffects(Perk __0) =>
        Rules==null || __0.Config==null || !Rules.RandomizedReward(__0.Config.name) || ReferenceEquals(_granting,__0);

    private static readonly ConditionalWeakTable<ResearchController,HashSet<string>> Applied=new();
    private static readonly MethodInfo Execute=AccessTools.Method(typeof(ResearchController),"ExecutePerkEffects");
    private static readonly MethodInfo Monitor=AccessTools.Method(typeof(ResearchController),"MonitorGameplayUnlocks");
    private static readonly MethodInfo UpdateAge=AccessTools.Method(typeof(ResearchController),"UpdateCurrentAge");
    private static readonly MethodInfo MonitorBuildings=AccessTools.Method(typeof(ResearchController),"MonitorBuildingLocks");
    private static readonly ConditionalWeakTable<ResearchController,CapabilitySet> LastInventory=new();
    internal static void Deliver(ResearchController rc,Action<string> warn)
    {
        if(rc==null || Rules==null) return;
        var applied=Applied.GetOrCreateValue(rc);
        BindMilestones(rc);
        bool changed=false;
        foreach(var perk in rc.Perks)
        {
            if(perk?.Config==null) continue;
            string key=perk.Config.name.Trim();
            if(!Rules.RandomizedReward(key) || !Rules.RewardOwned(key,perk.Completed) || !applied.Add(key)) continue;
            try
            {
                _granting=perk;
                Execute.Invoke(rc,new object[]{perk});
                changed=true;
            }
            catch(Exception ex) { warn("Could not grant "+key+": "+ex.GetBaseException().Message); }
            finally { _granting=null; }
        }
        // Native completion normally refreshes the build menu. A delivery can
        // unlock buildings without completing a perk, including standalone
        // blueprints and inventory restored from a save. Never fake completion.
        var inventory=Rules.Inventory;
        if (!LastInventory.TryGetValue(rc,out var previous) || !inventory.Equals(previous))
        {
            try
            {
                // Re-evaluate existing planets even when every AP grant is already in the ledger.
                if(previous==null) UpdateAge.Invoke(rc,null);
                MonitorBuildings.Invoke(rc,null);
                LastInventory.Remove(rc);
                LastInventory.Add(rc,inventory);
            }
            catch(Exception ex) { warn("Building unlock refresh: "+ex.GetBaseException().Message); }
        }
        if(changed)
        {
            try { Monitor.Invoke(rc,null); }
            catch(Exception ex) { warn("Unlock refresh: "+ex.GetBaseException().Message); }
        }
    }

    // Native saves already contain active stat modifiers. Associate the exact save
    // revision with its grants, without editing the game's save format.
    private static string? Ledger(string file)
    {
        var dir=(string)AccessTools.Field(typeof(SaveSystem),"SavedGamePath").GetValue(null);
        var save=new FileInfo(Path.Combine(dir,file));
        if(!save.Exists) return null;
        string root=Path.Combine(BepInEx.Paths.ConfigPath,"UniversimAP-Rewards");
        Directory.CreateDirectory(root);
        return Path.Combine(root,save.Name+"."+save.Length+"."+save.LastWriteTimeUtc.Ticks+".txt");
    }
    private static void Saved(string __2,GameInfo __4)
    {
        try
        {
            var rc=__4.GlobalGameState.ResearchController;
            if(Applied.TryGetValue(rc,out var grants) && Ledger(__2) is string path)
                File.WriteAllLines(path,grants.Concat(Records.GetOrCreateValue(rc).Save()));
        }
        catch(Exception e) { UnityEngine.Debug.LogWarning("AP reward ledger save: "+e.Message); }
    }
    private static void Loaded(string __0,ref SavedGameTuBinaryEntry<GameStateGlobal> __2)
    {
        try
        {
            if(Ledger(__0) is string path && File.Exists(path))
            {
                var rc=__2.State.ResearchController;
                var lines=File.ReadAllLines(path);
                Applied.GetOrCreateValue(rc).UnionWith(lines.Where(x=>!x.StartsWith("@")));
                Records.GetOrCreateValue(rc).Restore(lines);
            }
        }
        catch(Exception e) { UnityEngine.Debug.LogWarning("AP reward ledger load: "+e.Message); }
    }
}
