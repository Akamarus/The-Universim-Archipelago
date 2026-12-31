using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Plugin.Bootstrap;

// Keep the original sync catalog digest for existing rooms. Mirror the
// APWorld glass rules for planning only. Victory still observes actual output.
public static class TrackerRequirements
{
    private static readonly string[] Plants = { "Wind Turbine", "Kinetic Generator", "Gas Power Plant" };

    private static bool Owns(SyncRules rules, string name) =>
        rules.Inventory.Contains(rules.Catalog.Items.Single(i => i.ApName == name).Capability!);

    private static List<string>[] GeneratorNeeds(SyncRules rules) =>
        Plants.Select(name => Missing(rules, rules.Catalog.Locations.Single(l => l.ApName == "Build " + name))).ToArray();

    // Shared requirements are listed once. Each alternative uses its own
    // construction check, including the glass chain only on the gas route.
    public const string GasHelp = "Gas plant needs water, gas fuel and an educated worker.";

    // AP can collect a location on another slot's goal. It does not report
    // whether the building was ever constructed or later demolished.
    public static string BuildingStatus(CatalogLocation location, HashSet<string>? standing)
    {
        if (location.Category != "building" || standing == null) return "";
        return standing.Contains(location.GameId!) ? "  /  Built" : "  /  AP only, no finished building";
    }

    public static string GasStatus(bool active, bool water, int fuel, int perCycle, bool staffed, bool working)
    {
        var issues = new List<string>();
        if (!active) issues.Add("inactive");
        if (!water) issues.Add("no water");
        if (fuel < perCycle) issues.Add($"gas {fuel}/{perCycle} for next cycle");
        if (!staffed) issues.Add("assign an educated worker");
        return (working ? "Running" : "Idle") +
            (issues.Count == 0 ? " / water, fuel and staff OK" : " / " + string.Join(", ", issues));
    }

    public static string CargoPanel(IReadOnlyDictionary<string,int> stock)
    {
        var lines=new List<string>{"FIRST FLIGHT   /   Town stock vs full order",
            "5 Nuggets + 40 food + 20 steel + 20 chemicals",
            "Pack a Pump, Well, Warehouse, Engineers Hut, Battery and Hydro Collider.",
            "Totals include the materials for all six lots."};
        foreach(var pair in new Dictionary<string,int>{{"Food",40},{"Steel",95},{"Chemicals",20},
            {"Electronics",33},{"Plastic",33},{"Glass",25},{"Cement",6}})
        {
            stock.TryGetValue(pair.Key,out int count);
            lines.Add($"{pair.Key}   {count} / {pair.Value}");
        }
        lines.Add("Allow 101 extra water and 87 power for the full base industry route.");
        lines.Add("Aim for 4 per mine and 2 trained staff per busy factory.\nOpen the School early. Reserve 5 adults for boarding.");
        lines.Add("Town stock can fall as cargo loads. Check the Cosmodrome for deliveries.");
        return string.Join("\n",lines);
    }

    public static string MissingSupplies(SyncRules rules)
    {
        var goal=rules.Catalog.Locations.Single(l=>l.Category=="event");
        return string.Join("\n",Missing(rules,goal));
    }

    // Level-zero recipes from the 1.1.16.49201 building configs. These are
    // estimates for new sites, never checks on current upgrade or hauling costs.
    private static readonly Dictionary<string,(string Era,(string Key,int Count)[] Materials)> Sites = new()
    {
        ["Airport"] = ("Industrialisation", new[] { ("Glass", 10), ("Steel", 5), ("Electronics", 5), ("Plastic", 5) }),
        ["Barracks"] = ("Tudor Architecture", new[] { ("Iron", 20), ("Cement", 15), ("Glass", 5) }),
        ["PowerBattery"] = ("", new[] { ("Planks", 10), ("Bricks", 15), ("Iron", 5), ("Glass", 2) }),
        ["Bunker"] = ("", new[] { ("Planks", 9), ("Bricks", 12) }),
        ["CattleFarm"] = ("Tudor Architecture", new[] { ("Planks", 12), ("Bricks", 10), ("Iron", 15), ("Glass", 5) }),
        ["CementFactory"] = ("Tudor Architecture", new[] { ("Planks", 5), ("Bricks", 20), ("Iron", 5), ("Glass", 5) }),
        ["Cemetery"] = ("", new[] { ("Wood", 9), ("Stone", 21) }),
        ["ChemicalFactory"] = ("Industrialisation", new[] { ("Cement", 5), ("Glass", 5), ("Steel", 5), ("Electronics", 10) }),
        ["Cosmodrome"] = ("Industrialisation", new[] { ("Steel", 15), ("Electronics", 5), ("Plastic", 5) }),
        ["CouriersHut"] = ("Tudor Architecture", new[] { ("Planks", 5), ("Bricks", 15), ("Iron", 15), ("Glass", 10) }),
        ["DroneFactory"] = ("Industrialisation", new[] { ("Steel", 5), ("Electronics", 15), ("Plastic", 5) }),
        ["Eatery"] = ("", new[] { ("Wood", 9), ("Stone", 21) }),
        ["ElectronicComponentsFactory"] = ("Industrialisation", new[] { ("Cement", 5), ("Glass", 25), ("Steel", 8) }),
        ["ConstructorsHut"] = ("", new[] { ("Wood", 12), ("Stone", 18) }),
        ["ExpeditionCamp"] = ("", new[] { ("Planks", 5), ("Bricks", 12), ("Iron", 9) }),
        ["Farm"] = ("", new[] { ("Wood", 21), ("Stone", 15) }),
        ["FireFightersHut"] = ("", new[] { ("Stone", 18), ("Wood", 12) }),
        ["FisherPier"] = ("", new[] { ("Wood", 21), ("Stone", 9) }),
        ["Forecaster"] = ("", new[] { ("Wood", 15), ("Stone", 15) }),
        ["FuelFactory"] = ("Industrialisation", new[] { ("Planks", 15), ("Cement", 2), ("Glass", 10), ("Steel", 10) }),
        ["Garage"] = ("Tudor Architecture", new[] { ("Planks", 5), ("Iron", 5), ("Cement", 15), ("Glass", 10) }),
        ["GasMine"] = ("", new[] { ("Planks", 9), ("Bricks", 6), ("Iron", 10) }),
        ["GasPowerPlant"] = ("", new[] { ("Planks", 15), ("Bricks", 15), ("Iron", 10), ("Glass", 5) }),
        ["GlassFactory"] = ("", new[] { ("Planks", 9), ("Bricks", 9), ("Iron", 6) }),
        ["Hospital"] = ("", new[] { ("Wood", 21), ("Stone", 9) }),
        ["House"] = ("", new[] { ("Wood", 5), ("Stone", 5) }),
        ["HuntersHut"] = ("", new[] { ("Wood", 15), ("Stone", 15) }),
        ["KineticPlantSmall"] = ("", new[] { ("Planks", 10), ("Bricks", 15), ("Iron", 10) }),
        ["LumberMill"] = ("Tudor Architecture", new[] { ("Planks", 20), ("Bricks", 8), ("Iron", 10), ("Glass", 2) }),
        ["Park_Medium"] = ("", new[] { ("Planks", 9), ("Bricks", 9) }),
        ["MetalMine"] = ("", new[] { ("Planks", 10), ("Bricks", 10) }),
        ["MovieTheatre"] = ("Tudor Architecture", new[] { ("Iron", 10), ("Cement", 12), ("Glass", 5) }),
        ["Observatory"] = ("Industrialisation", new[] { ("Glass", 5), ("Steel", 5), ("Electronics", 5), ("Plastic", 10) }),
        ["OilTower"] = ("", new[] { ("Planks", 12), ("Bricks", 5), ("Iron", 15) }),
        ["PlasticFactory"] = ("Industrialisation", new[] { ("Cement", 5), ("Glass", 10), ("Steel", 10), ("Electronics", 5) }),
        ["PoliceStation"] = ("Tudor Architecture", new[] { ("Planks", 20), ("Bricks", 35), ("Iron", 5) }),
        ["University"] = ("", new[] { ("Planks", 6), ("Bricks", 15) }),
        ["SteelFactory"] = ("Industrialisation", new[] { ("Iron", 25), ("Cement", 12), ("Glass", 10) }),
        ["StoneMine"] = ("", new[] { ("Planks", 9), ("Bricks", 9), ("Iron", 10) }),
        ["StoneRefinery"] = ("", new[] { ("Wood", 21), ("Stone", 21) }),
        ["EmploymentCenter"] = ("", new[] { ("Wood", 30), ("Stone", 9) }),
        ["Warehouse"] = ("", new[] { ("Wood", 21), ("Stone", 21) }),
        ["DefenseTower"] = ("", new[] { ("Wood", 12), ("Stone", 15) }),
        ["Pump"] = ("", new[] { ("Wood", 9), ("Stone", 21) }),
        ["Well"] = ("", new[] { ("Stone", 8), ("Wood", 6) }),
        ["WindTurbineSmall"] = ("", new[] { ("Planks", 10), ("Bricks", 15), ("Iron", 10) }),
        ["WoodRefinery"] = ("", new[] { ("Wood", 21), ("Stone", 21) }),
    };

    public static string SiteNeeds(string key,ISet<string> research,IReadOnlyDictionary<string,int> stock)
    {
        if(!Sites.TryGetValue(key,out var recipe)) return "";
        var parts=new List<string>();
        if(recipe.Era.Length>0 && !research.Contains(recipe.Era)) parts.Add("Research "+recipe.Era);
        var missing=new List<string>();
        foreach(var (resource,amount) in recipe.Materials)
        {
            stock.TryGetValue(resource,out int have);
            if(have<amount) missing.Add((amount-have)+" "+resource);
        }
        if(missing.Count>0) parts.Add("Base site short "+string.Join(", ",missing));
        return string.Join(" / ",parts);
    }

    public static bool InvasionRisk(ISet<string> research) =>
        research.Contains("Modern Chemistry") && !research.Contains("Plastic Factory");

    private static readonly (string Key,string Item,string Output,string Inputs)[] Route =
    {
        ("WoodRefinery","Wood and Stone Refineries","Planks","wood"),
        ("StoneRefinery","Wood and Stone Refineries","Bricks","stone"),
        ("MetalMine","Metal Mine and Pump Upgrade","Iron","an iron deposit"),
        ("GasMine","Gas Mine and Gas","Gas","a gas deposit"),
        ("University","School Blueprint","",""),
        ("GlassFactory","Glass Factory and Glass","Glass","2 gas and an educated worker"),
        ("OilTower","Oil Jack and Oil","Oil","an oil deposit"),
        ("CementFactory","Cement Factory and Cement","Cement","1 brick and 1 oil"),
        ("SteelFactory","Steel Factory and Steel","Steel","1 iron and 2 gas"),
        ("ElectronicComponentsFactory","Electronics Factory and Electronics","Electronics","2 iron, 1 gas and 3 oil"),
        ("PlasticFactory","Plastic Factory and Plastic","Plastic","3 oil and 3 gas"),
        ("ChemicalFactory","Chemical Factory and Chemicals","Chemicals","3 food, 2 oil and 1 gas"),
        ("Observatory","Observatory Blueprint","",""),
        ("Cosmodrome","Cosmodrome Blueprint","","")
    };

    public static string NextStep(SyncRules rules,ISet<string> research,ISet<string> standing,
        IReadOnlyDictionary<string,int> stock,Func<string,int> produced)
    {
        // Use this planet's state only. Server checks may belong to a previous planet.
        foreach(var (key,item,output,inputs) in Route)
        {
            if(key=="GasMine" && !rules.Powered)
            {
                if(!Owns(rules,"Battery and Electricity")) return "Missing AP item: Battery and Electricity";
                if(!Owns(rules,"Kinetic Generator Blueprint") && !Owns(rules,"Wind Turbine Blueprint"))
                {
                    if(!Owns(rules,"Gas Power Plant Blueprint")) return "Need a generator blueprint from AP.";
                }
                else
                {
                    if(standing.Contains("WindTurbineSmall") || standing.Contains("KineticPlantSmall"))
                        return "Run the generator under load. A battery site works.";
                    bool wind=Owns(rules,"Wind Turbine Blueprint");
                    var bill=SiteNeeds(wind ? "WindTurbineSmall" : "KineticPlantSmall",research,stock);
                    return (wind ? "Build Wind Turbine" : "Build Kinetic Generator")+
                        (bill.Length==0 ? " / base materials available" : " / "+bill);
                }
            }
            if(key=="CementFactory" && !rules.Powered)
            {
                if(standing.Contains("GasPowerPlant")) return "Run the gas plant with water, gas, trained staff and demand.";
                var bill=SiteNeeds("GasPowerPlant",research,stock);
                return "Build Gas Power Plant / "+(bill.Length==0 ? "base materials available" : bill);
            }
            if(output.Length>0 && produced(output)>0) continue;
            bool built=standing.Contains(key);
            if(built && output.Length==0) continue;
            string name=rules.Catalog.Locations.First(l=>l.Category=="building" && l.GameId==key).ApName;
            if(built) return "Produce "+output+" using "+inputs+". Check water, power and staff.";
            var detail=SiteNeeds(key,research,stock);
            if(!Owns(rules,item)) return "Missing AP item: "+item+(detail.Length>0 ? "\\n"+detail : "");
            return name+(detail.Length>0 ? " / "+detail : " / base materials available");
        }
        if(!Owns(rules,"Hydro Collider Cargo Blueprint")) return "Missing AP item: Hydro Collider Cargo Blueprint";
        if(!research.Contains("Aero Space")) return "Research Aerospace for the launch route.";
        if(!research.Contains("Atmospheric Water Harvester")) return "Research Atmospheric Water Harvester.";
        return "Check the Cargo tab for flight supplies and crew.";
    }

    private static string LaunchPanel(SyncRules rules)
    {
        var goal=rules.Catalog.Locations.Single(l=>l.Category=="event");
        var need=Missing(rules,goal);
        string stage=!rules.Powered ? "Generate power to open Tudor research." :
            !rules.CementMade ? "Produce cement to open Industrialisation." :
            !rules.PlasticMade ? "Produce plastic to open late research." :
            "Research Aerospace and Atmospheric Water Harvester.";
        var lines=new List<string>{stage};
        if (!rules.Powered)
        {
            lines.Add("Run a generator with demand. An unfinished battery site works.");
            lines.Add(GasHelp);
        }
        if (need.Count>0)
        {
            lines.Add("Missing AP items ("+need.Count+")");
            lines.AddRange(need.Take(3));
            if(need.Count>3) lines.Add("Check missing supplies on the Cargo tab.");
        }
        else lines.Add("AP supplies unlocked. Finish the research and construction.");
        lines.Add("Basic mode limits new homes to 1 iron and enables basic supply buildings.");
        lines.Add("Blueprints unlock on receipt. Research earns checks and advances the tree.");
        return string.Join("\n",lines);
    }
    public static string GoalPanel(SyncRules rules)
    {
        string safety = rules.Recovering
            ? "Recovery +50% Creator Points. Check water, food, Hospital and Cemetery."
            : "Cover sites with an Engineers Hut or repair them with Regenerate.";
        if (rules.Rocket) return safety+"\n"+LaunchPanel(rules);
        var routes = GeneratorNeeds(rules);
        var common = routes[0].Where(n => routes.All(route => route.Contains(n))).ToArray();
        var lines = new List<string>
        {
            "Win when a generator delivers power to the grid.",
            safety,
            "Any active power consumer can create demand.",
            Owns(rules, "Battery and Electricity")
                ? "Battery site unlocked. Place it for demand. No need to finish it."
                : "An unfinished battery site works once you have Battery and Electricity.",
            "",
            "GENERATORS   /   Choose one"
        };
        if (common.Length > 0) lines.Add("All need " + string.Join(", ", common));
        for (int i = 0; i < Plants.Length; i++)
        {
            var remaining = routes[i].Except(common).ToList();
            string blueprint = Plants[i] + " Blueprint";
            if (remaining.Remove(blueprint)) remaining.Insert(0, "blueprint");
            string status = remaining.Count > 0 ? "Need " + string.Join(", ", remaining) :
                common.Length > 0 ? "Blueprint owned" : "AP ready";
            if (Plants[i] == "Gas Power Plant" && routes[i].Count == 0) status = "Items owned";
            lines.Add(Plants[i] + "   /   " + status);
        }
        lines.Add(GasHelp);
        return string.Join("\n", lines);
    }

    public static List<string> Missing(SyncRules rules, CatalogLocation location)
    {
        var needs = new List<string>();
        if (location.Category == "event" && !rules.Rocket)
        {
            if (!Owns(rules, "Battery and Electricity")) needs.Add("Battery and Electricity");
            var routes = GeneratorNeeds(rules);
            if (routes.All(route => route.Count > 0))
                needs.Add("One generator (" + string.Join(" or ", routes.Select(r => string.Join(", ", r))) + ")");
            return needs;
        }
        foreach (string token in location.RequiredCapabilities)
        {
            int idx = token.LastIndexOf(".t", StringComparison.Ordinal);
            string cap = idx < 0 ? token : token.Substring(0, idx);
            int n = idx < 0 ? 1 : int.Parse(token.Substring(idx + 2));
            if (rules.Inventory.Level(cap) >= n) continue;
            string item = rules.Catalog.Items.First(i => i.Capability == cap).ApName;
            needs.Add(item.Replace("Progressive ", "") + (idx < 0 ? "" : " " + n));
        }

        if ((location.Category == "building" && location.GameId is
                "PowerBattery" or "CattleFarm" or "CouriersHut" or "LumberMill") ||
            (location.Category == "production" && location.GameId!.StartsWith("Glass:", StringComparison.Ordinal)))
        {
            foreach (var name in new[] { "School Blueprint", "Gas Mine and Gas" })
            {
                if (!Owns(rules, name)) needs.Add(name);
            }
        }
        if (location.GameId == "GasPowerPlant")
            foreach (var name in new[] { "Water Pump Blueprint", "School Blueprint", "Gas Mine and Gas" })
                if (!Owns(rules, name)) needs.Add(name);
        if (rules.Rocket && location.Era!="stone" && GeneratorNeeds(rules).All(route=>route.Count>0))
            needs.Add("One generator route");
        return needs.Distinct().ToList();
    }
}

