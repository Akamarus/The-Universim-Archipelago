namespace TheUniversim.Archipelago.Core.Progression;

// A planet's accepted production is cumulative, independent of current storage.
public sealed class ProductionRecord
{
    private readonly Dictionary<string,int> totals=new();
    private readonly HashSet<string> flights=new();
    public void RecordFlight(string key) => flights.Add(key);
    public bool Generated {get; private set;}
    public void Output(int watts) { if(watts>0) Generated=true; }
    public int Total(string key)=>totals.TryGetValue(key,out int n)?n:0;
    public bool Produce(string building,string resource,int quantity,int overflow)
    {
        if(quantity<=0 || overflow<0 || overflow>=quantity) return false;
        var source=resource switch {
            "Planks"=>"WoodRefinery","Bricks"=>"StoneRefinery","Iron"=>"MetalMine",
            "Glass"=>"GlassFactory","Oil"=>"OilTower","Gas"=>"GasMine",
            "Steel"=>"SteelFactory","Electronics"=>"ElectronicComponentsFactory",
            "Cement"=>"CementFactory","Plastic"=>"PlasticFactory",
            "Chemicals"=>"ChemicalFactory","Fuel"=>"FuelFactory",
            "Dish"=>"Eatery","Medicine"=>"Hospital",_=>null
        };
        if(source==null || source!=building) return false;
        totals[resource]=(int)Math.Min(int.MaxValue,(long)Total(resource)+quantity-overflow);
        return true;
    }
    public void Replay(SyncRules rules)
    {
        foreach(var pair in totals) rules.ObserveMilestone(pair.Key,pair.Value);
        foreach(var key in flights) rules.RestoreFlight(key);
        if(Generated) rules.ObserveOutput(1);
    }
    public IEnumerable<string> Save()
    {
        foreach(var pair in totals) yield return "@"+pair.Key+"="+pair.Value;
        foreach(var key in flights) yield return "@Flight:"+key;
        if(Generated) yield return "@Generated=1";
    }
    public void Restore(IEnumerable<string> lines)
    {
        foreach(string line in lines)
        {
            if(!line.StartsWith("@")) continue;
            if (line.StartsWith("@Flight:",StringComparison.Ordinal)) { flights.Add(line.Substring(8)); continue; }
            var parts=line.Substring(1).Split('=');
            if(parts.Length!=2 || !int.TryParse(parts[1],out var n) || n<=0) continue;
            if(parts[0]=="Generated") Generated=true;
            else totals[parts[0]]=Math.Max(Total(parts[0]),n);
        }
    }
}
