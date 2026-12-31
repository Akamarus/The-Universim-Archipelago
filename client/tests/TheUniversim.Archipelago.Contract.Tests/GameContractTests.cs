using Mono.Cecil;

namespace TheUniversim.Archipelago.Contract.Tests;

public sealed class GameContractTests : IDisposable
{
    private readonly AssemblyDefinition _gameAssembly;

    public GameContractTests()
    {
        string managedDirectory = Environment.GetEnvironmentVariable("UNIVERSIM_MANAGED_DIR")
            ?? throw new InvalidOperationException(
                "UNIVERSIM_MANAGED_DIR must point to The Universim_Data\\Managed.");
        _gameAssembly = AssemblyDefinition.ReadAssembly(
            Path.Combine(managedDirectory, "Assembly-CSharp.dll"));
    }

    [Fact]
    public void EraUsesNativeCompletionAndRefreshesOnFirstBind()
    {
        var rc=RequireType("Game.Research.ResearchController");
        var update=RequireMethod(rc,"UpdateCurrentAge","System.Void");
        Assert.Single(update.Body.Instructions,i=>i.Operand is MethodReference m && m.Name=="IsResearchComplete");
        using var dll=AssemblyDefinition.ReadAssembly(Path.Combine(AppContext.BaseDirectory,"TheUniversim.Archipelago.dll"));
        var hooks=dll.MainModule.Types.Single(t=>t.Name=="ResearchHooks");
        var methods=hooks.Methods.Concat(hooks.NestedTypes.SelectMany(t=>t.Methods));
        var native=methods.Where(m=>m.Name.Contains("CompletedForAge") && m.HasBody).SelectMany(m=>m.Body.Instructions).ToList();
        Assert.Contains(native,i=>i.Operand is FieldReference f && f.Name=="Completed");
        Assert.Contains(native,i=>i.Operand is MethodReference m && m.Name=="GetPerkByConfig");
        Assert.DoesNotContain(native,i=>i.Operand is MethodReference m && (m.Name=="IsResearchComplete" || m.Name=="RewardOwned"));
        var body=hooks.Methods.Single(m=>m.Name=="Deliver").Body.Instructions;
        var fields=body.Select(i=>(i.Operand as FieldReference)?.Name).ToList();
        Assert.True(fields.IndexOf("UpdateAge")>=0 && fields.IndexOf("UpdateAge")<fields.IndexOf("MonitorBuildings"));
    }

    [Fact]
    public void InvasionHasExactlyOneNativeResearchGate()
    {
        var invasion = RequireType("Game.AlienInvasion.AlienInvasionController");
        var gate = RequireMethod(invasion, "RequiredPerkIsResearched", "System.Boolean");
        var query = RequireMethod(RequireType("Game.Research.ResearchController"),
            "IsPerkResearched", "System.Boolean", "Game.Configs.PerkConfig");
        Assert.Single(gate.Body.Instructions,i=>i.Operand is MethodReference m && m.FullName==query.FullName);
        Assert.Contains(query.Body.Instructions,i=>i.Operand is FieldReference f && f.Name=="Completed");
    }

    [Fact]
    public void Research_contract_has_exact_completion_eligibility_and_queue_seams()
    {
        TypeDefinition controller = RequireType("Game.Research.ResearchController");
        TypeDefinition perk = RequireType("Game.Research.Perk");
        var refresh = RequireMethod(controller, "MonitorBuildingLocks", "System.Void");
        var locked = RequireMethod(controller, "IsBuildingLocked", "System.Boolean", "Game.Configs.BuildingConfig");
        Assert.Contains(refresh.Body.Instructions, i => i.Operand is MethodReference m && m.FullName == locked.FullName);
        Assert.Contains(locked.Body.Instructions, i => i.Operand is MethodReference m && m.Name == "IsResearchComplete");

        RequireMethod(
            controller,
            "CompletePerk",
            "System.Void",
            "Game.Research.Perk",
            "System.Boolean");
        RequireMethod(
            controller,
            "AddPerkToQueue",
            "System.Void",
            "Game.Research.Perk",
            "System.Boolean");
        RequireMethod(perk, "get_Enabled", "System.Boolean");
        RequireMethod(RequireType("Game.UI.ResearchScreen"), "AddToQueue", "System.Void", "Game.UI.ResearchScreenPerkItem");
        RequireMethod(controller, "RemovePerkFromQueue", "System.Void", "Game.Research.Perk");
        AssertField(RequireType("Game.UI.ResearchScreenPerkItem"), "perk", "Game.Research.Perk");

        AssertField(perk, "Config", "Game.Configs.PerkConfig");
        AssertField(perk, "Completed", "System.Boolean");
        AssertField(perk, "perkUIItem", "Game.UI.ResearchScreenPerkItem");
        AssertField(
            controller,
            "Perks",
            "System.Collections.Generic.List`1<Game.Research.Perk>");
    }

    [Fact]
    public void Stable_research_id_resolves_through_PerkConfig_Unity_name()
    {
        TypeDefinition perkConfig = RequireType("Game.Configs.PerkConfig");
        TypeDefinition genericConfig = RequireType("Game.Configs.Config`1");

        Assert.Equal(
            "Game.Configs.Config`1<Game.Configs.PerkConfig>",
            perkConfig.BaseType.FullName);
        Assert.Equal("UnityEngine.ScriptableObject", genericConfig.BaseType.FullName);
    }

    [Fact]
    public void Ui_and_world_lifecycle_contract_has_exact_boundaries()
    {
        RequireMethod(
            RequireType("Game.UI.ResearchScreenPerkItem"),
            "UpdatePerkState",
            "System.Void");
        RequireMethod(
            RequireType("Game.Services.GameInfo"),
            "InitAndRun",
            "System.Void");

        TypeDefinition planetInfo = RequireType("Game.Planet.PlanetInfo");
        MethodDefinition clearStatics = RequireMethod(planetInfo, "ClearStatics", "System.Void");
        MethodDefinition onDisable = RequireMethod(planetInfo, "OnDisable", "System.Void");

        Assert.True(clearStatics.IsPrivate);
        Assert.False(clearStatics.IsStatic);
        Assert.True(onDisable.IsPrivate);
        Assert.False(onDisable.IsStatic);
    }

    [Fact]
    public void Candidate_world_identity_seam_has_exact_load_and_save_signatures()
    {
        TypeDefinition saveSystem = RequireType("Game.Services.Saves.SaveSystem");

        RequireMethod(
            saveSystem,
            "LoadGame",
            "System.Void",
            "System.String",
            "System.String",
            "Game.Services.Saves.SavedGameTuBinaryEntry`1<Game.Services.GameStateGlobal>&",
            "Game.Services.Saves.SavedGameTuBinaryEntry`1<Game.Services.GameStatePlanet>&",
            "Game.Services.Saves.SavedGamePlanetManifestEntry&",
            "Game.Services.Saves.ISaveObject&",
            "System.Collections.Generic.List`1<Game.Services.Saves.ISaveObject>&",
            "System.UInt32&");
        RequireMethod(
            saveSystem,
            "SaveGame",
            "System.Void",
            "Game.Services.Saves.SaveSystem/SaveGameTrigger",
            "System.String",
            "System.String",
            "System.String&",
            "Game.Services.GameInfo",
            "Game.Planet.PlanetInfo",
            "UnityEngine.Texture2D",
            "System.Boolean",
            "System.String");
    }

    public void Dispose() => _gameAssembly.Dispose();

    private TypeDefinition RequireType(string fullName)
    {
        TypeDefinition? type = _gameAssembly.MainModule.Types.SingleOrDefault(candidate =>
            candidate.FullName == fullName);
        return Assert.IsType<TypeDefinition>(type);
    }

    private static MethodDefinition RequireMethod(
        TypeDefinition type,
        string name,
        string returnType,
        params string[] parameterTypes)
    {
        MethodDefinition? method = type.Methods.SingleOrDefault(candidate =>
            candidate.Name == name
            && candidate.ReturnType.FullName == returnType
            && candidate.Parameters.Select(parameter => parameter.ParameterType.FullName)
                .SequenceEqual(parameterTypes, StringComparer.Ordinal));
        return Assert.IsType<MethodDefinition>(method);
    }

    private static void AssertField(TypeDefinition type, string name, string fieldType)
    {
        FieldDefinition? field = type.Fields.SingleOrDefault(candidate =>
            candidate.Name == name && candidate.FieldType.FullName == fieldType);
        Assert.NotNull(field);
        Assert.True(field!.IsPublic, $"Field {type.FullName}.{name} must remain public.");
    }
}
