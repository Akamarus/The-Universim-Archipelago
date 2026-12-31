using TheUniversim.Archipelago.Core.Catalog;

namespace TheUniversim.Archipelago.Core.Progression;

public sealed class SyncRules
{
    public static CatalogDocument Load(bool rocket=false)
    {
        using var stream = typeof(SyncRules).Assembly.GetManifestResourceStream(rocket ? "Rocket.json" : "Sync.json")
            ?? throw new InvalidDataException("Missing sync catalog");
        return new CatalogLoader("The Universim", 1, null).Load(stream);
    }

    private readonly Dictionary<string,CatalogLocation> research;
    private readonly Dictionary<string,CatalogLocation> buildings;
    private readonly Dictionary<int,long> population;
    private readonly HashSet<long> reached = new HashSet<long>();
    private readonly Dictionary<string,long> names;
    public readonly CatalogDocument Catalog;
    public CapabilitySet Inventory { get; private set; } = CapabilitySet.Empty;
    public IReadOnlyCollection<long> Reached => reached;
    public bool Rocket { get; }
    public string GoalName => Rocket ? "Launch First Colony Rocket" : "Generate Electricity";
    public bool Goal {get; private set;}
    // A disaster can destroy the sole glass supply after the modern recipe
    // becomes available. Only override new supply building level requests.
    public bool WarnBeforeInvasion { get; set; } = true;
    public bool BasicSupplyMode { get; private set; }
    public void ToggleSupplyMode() => BasicSupplyMode = Rocket && !BasicSupplyMode;
    public int SupplyLevel(string building, int normal)
    {
        if (!BasicSupplyMode || normal<=0) return normal;
        return building switch {
            // Keep new homes at the medieval recipe to protect industrial iron.
            "House" => Math.Min(1,normal),
            "MetalMine" or "GasMine" or "OilTower" or "GlassFactory" or "CementFactory" or
            "WoodRefinery" or "StoneRefinery" or "University" or "ConstructorsHut" or
            "Farm" or "Warehouse" or "Pump" or "Well" or "PowerBattery" or
            "WindTurbineSmall" or "KineticPlantSmall" or "GasPowerPlant" => 0,
            _ => normal
        };
    }
    // Observe only the active settlement. Server checks may predate the current
    // planet, so never infer a population crisis from checked locations.
    private int populationPeak;
    public bool Recovering { get; private set; }
    public float RecoveryMultiplier => Recovering ? 1.5f : 1f;

    private void ObservePopulation(int count)
    {
        if (count <= 0) return;
        populationPeak = Math.Max(populationPeak, count);
        if (populationPeak < 20) return;
        if (count * 4L <= populationPeak * 3L) Recovering = true;
        else if (count * 10L >= populationPeak * 9L) Recovering = false;
    }

    public bool Powered {get; private set;}
    public bool CementMade {get; private set;}
    public bool PlasticMade {get; private set;}
    public string? FlightKey { get; private set; }

    public void BindSlot(string seed, int team, int slot)
    {
        string key=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(seed))+"."+team+"."+slot;
        if (FlightKey!=null && FlightKey!=key) throw new InvalidOperationException("Slot changed");
        FlightKey=key;
    }

    public bool ObserveLaunch(bool alreadyFlying, bool tookOff, bool home)
    {
        if (!Rocket || FlightKey==null || alreadyFlying || !tookOff || !home) return false;
        Goal=true;
        return true;
    }

    public void RestoreFlight(string? key)
    {
        if (Rocket && key!=null && key==FlightKey) Goal=true;
    }

    public string StageRequirement(string id)
    {
        if (!Rocket || !research.TryGetValue(id.Trim(),out var loc) || loc.Era=="stone") return "";
        if (!Powered) return "Generate electricity";
        if (loc.Era!="medieval" && !CementMade) return "Produce cement";
        if (loc.Era=="space" && !PlasticMade) return "Produce plastic";
        return "";
    }
    public void ObserveOutput(int actualOutput)
    {
        if(actualOutput<=0) return;
        Powered=true;
        ObserveMilestone("Generated",1);
        if (!Rocket) Goal=true;
    }

    private readonly Dictionary<string,List<KeyValuePair<int,long>>> milestones=new();
    public void ObserveMilestone(string key,int value)
    {
        if (value>0 && key=="Cement") CementMade=true;
        if (value>0 && key=="Plastic") PlasticMade=true;
        if(!milestones.TryGetValue(key,out var levels)) return;
        foreach(var pair in levels)
            if(value>=pair.Key) reached.Add(pair.Value);
    }

    public bool HasCheck(string name) => reached.Contains(names[name]);

    public SyncRules(CatalogDocument catalog)
    {
        Catalog = catalog;
        Rocket = catalog.Locations.Any(l=>l.ApName=="Launch First Colony Rocket");
        var all = catalog.Locations.Where(l=>l.Id.HasValue).ToArray();
        research = all.Where(l=>l.Category=="research").ToDictionary(l=>l.GameId!);
        buildings = all.Where(l=>l.Category=="building").ToDictionary(l=>l.GameId!);
        population = all.Where(l=>l.Category=="population").ToDictionary(l=>int.Parse(l.GameId!),l=>l.Id!.Value);
        foreach(var loc in all.Where(l=>l.Category=="production" || l.Category=="civilization"))
        {
            var parts=loc.GameId!.Split(':');
            if(!milestones.TryGetValue(parts[0],out var levels))
                milestones.Add(parts[0],levels=new());
            levels.Add(new KeyValuePair<int,long>(int.Parse(parts[1]),loc.Id!.Value));
        }
        names = all.ToDictionary(l=>l.ApName,l=>l.Id!.Value);
        foreach(var loc in research.Values)
            if (RandomizedReward(loc.GameId!) && !catalog.Capabilities.Contains(RewardKey(loc)))
                throw new InvalidDataException("Missing reward for "+loc.ApName);
    }

    public bool Managed(string id)=>research.ContainsKey(id.Trim());
    // The research check stays in AP. Vanilla applies era effects once, on completion.
    public bool RandomizedReward(string id) => Managed(id) &&
        id.Trim() is not ("Tudor Architecture" or "Industrialisation");

    private float? invasionPrompt;
    public bool ConfirmResearch(string name, float now)
    {
        if (!WarnBeforeInvasion || !Rocket || name.Trim()!="Plastic Factory") return true;
        if (invasionPrompt is float start && now>=start && now-start<15f)
        {
            if (now-start<0.5f) return false;
            invasionPrompt=null;
            return true;
        }
        invasionPrompt=now;
        return false;
    }
    public bool InvasionPromptActive(float now) =>
        WarnBeforeInvasion && invasionPrompt is float start && now>=start && now-start<15f;

    private static string RewardKey(CatalogLocation loc) => loc.GameId switch {
        "Couriers" => "blueprint.CouriersHut",
        "Logging" => "blueprint.LumberMill",
        "Domestication" => "blueprint.CattleFarm",
        _ => "reward."+loc.Id
    };
    public bool RewardOwned(string id,bool vanilla)
    {
        if (!RandomizedReward(id)) return vanilla;
        var loc=research[id.Trim()];
        // Gameplay benefits follow delivery, independent of the research check.
        return Inventory.Contains(RewardKey(loc));
    }

    public void Restore(IEnumerable<long> checks) => reached.UnionWith(checks);
    public void Replace(CapabilitySet inventory) => Inventory = inventory;
    public bool Meets(CatalogLocation loc)
    {
        foreach (string token in loc.RequiredCapabilities)
        {
            int i = token.LastIndexOf(".t",StringComparison.Ordinal);
            if (i < 0 ? !Inventory.Contains(token) :
                Inventory.Level(token.Substring(0,i)) < int.Parse(token.Substring(i+2))) return false;
        }
        return true;
    }

    public bool BuildingLocked(string type,bool vanilla)
    {
        string key="blueprint."+type;
        return Catalog.Capabilities.Contains(key) ? !Inventory.Contains(key) : vanilla;
    }

    public void Observe(IEnumerable<string> completed, IEnumerable<string> built, int count)
    {
        foreach(var key in built)
            if (buildings.TryGetValue(key,out var loc)) reached.Add(loc.Id!.Value);
        foreach(var key in completed)
            if (research.TryGetValue(key.Trim(),out var loc)) reached.Add(loc.Id!.Value);
        ObservePopulation(count);
        foreach(var pair in population) if(count>=pair.Key) reached.Add(pair.Value);
    }
}

public sealed class SyncRates
{
    private readonly Dictionary<string,int> values = new Dictionary<string,int>();
    public string Preset { get; }
    public SyncRates(IReadOnlyDictionary<string,object> data)
    {
        Preset = data.TryGetValue("pacing",out var preset) ? preset?.ToString() switch
        {
            "0" => "Standard", "1" => "Sync", "2" => "Custom",
            _ => throw new InvalidDataException("Invalid pacing preset")
        } : "Legacy";
        foreach(string key in new[]{"research_percent","research_floor","research_cap","construction","gathering",
            "refining","extraction","maturation","movement","decay","faith"})
        {
            // Rooms generated before extraction was configurable used native timing.
            if (key=="extraction" && !data.ContainsKey(key))
            {
                values[key]=100;
                continue;
            }
            int max = key=="research_cap" ? 3600 : key=="research_floor" ? 20 : key=="research_percent" ? 100 :
                key=="movement" ? 300 : key=="decay" ? 200 : 1000;
            int min = key.StartsWith("research_") || key=="decay" ? 0 : 25;
            if (!data.TryGetValue(key,out var raw) || !int.TryParse(raw?.ToString(),out int value)
                || value<min || value>max) throw new InvalidDataException("Invalid AP setting " + key);
            values[key] = value;
        }
    }

    public string Describe(CapabilitySet inventory, bool recovering)
    {
        var rows=new List<string> { Preset+" pacing   /   Room base  →  With boosts" };
        foreach(var key in new[]{"construction","gathering","refining","extraction","maturation","movement","decay","faith"})
        {
            float actual=100f*Multiplier(key,inventory)*(key=="faith" && recovering ? 1.5f : 1f);
            string label=key=="decay" ? "Building wear" : char.ToUpperInvariant(key[0])+key.Substring(1);
            rows.Add($"{label}    {values[key]}%  →  {actual:0.#}%");
        }
        var cap=values["research_cap"]==0 ? "off" : values["research_cap"]+" s";
        rows.Add($"Research duration    {values["research_percent"]}%");
        rows.Add($"Floor {values["research_floor"]} s    /    Cap {cap}");
        rows.Add(values["research_percent"]==0 ? "Research on next tick" :
            $"100 s example with boosts    {Duration(100,inventory):0.##} s");
        return string.Join("\n",rows);
    }

    public float Multiplier(string name, CapabilitySet inv)
    {
        float factor=values[name]/100f;
        return name=="decay" ? factor/(1+inv.Level("bonus.maintenance")*.1f)
            : factor*(1+inv.Level("bonus."+name)*.05f);
    }

    public float Duration(float vanilla, CapabilitySet inv)
    {
        if (values["research_percent"]==0) return .01f;
        float time=vanilla*values["research_percent"]/100f/(1+.1f*inv.Level("bonus.research"));
        time=Math.Max(values["research_floor"],time);
        return values["research_cap"]==0 ? time : Math.Min(values["research_cap"],time);
    }
}
