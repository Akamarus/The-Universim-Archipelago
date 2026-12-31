"""Generate the extended catalog without modifying the 0.4.6 electricity pool."""
import json
from pathlib import Path
root = Path(__file__).resolve().parents[1]
folder = root / "world/the_universim/data"
doc = json.loads((folder/"sync.json").read_text())
tree = json.loads((root/"tools/launch_tree.json").read_text())
items, locs = doc["items"], doc["locations"]
victory, event = items.pop(), locs.pop()
caps = {l["game_id"]: "reward."+str(l["id"]) for l in locs if l["category"]=="research"}
def check(name, category, key, req, era):
    detector={"building":"building_completed","research":"research_completed","production":"production_threshold"}[category]
    locs.append(dict(kind="addressable", id=35273129+(len(locs)-126), ap_name=name, category=category,
                     era=era, game_id=key, detector=detector, requires=sorted(req), release_tier="mvp"))
def need(*tech):
    return {caps[n] for n in tech}
grid = need("Primitive Tools","Water Wheel","Waterflow Study","Oldowan Toolkit","Fishing",
            "Material Refinement","Geology","Electricity")
glass = grid | need("Mining","Education","Glassblowing")
def industry():
    return glass | need("Oil Jacks","Cement Mixing")
def advanced():
    return industry() | need("Commercialized Steelmaking","Electronics","Plastic Factory")
labels={"Aero Space":"Cosmodrome Blueprint","Active Optics":"Observatory Blueprint",
        "Atmospheric Water Harvester":"Hydro Collider Cargo Blueprint",
        "Modern Chemistry":"Chemical Factory and Chemicals","Commercialized Steelmaking":"Steel Factory and Steel",
        "Electronics":"Electronics Factory and Electronics","Cement Mixing":"Cement Factory and Cement",
        "Plastic Factory":"Plastic Factory and Plastic","Oil Refinement":"Fuel Factory and Fuel",
        "Blacksmith":"Barracks Blueprint","Carriage House":"Garage Blueprint",
        "Entertainment":"Movie Theatre Blueprint","Law Enforcement":"Police Station Blueprint",
        "Aerial Commerce":"Airport Blueprint","Nuggetoid Factory":"Drone Factory Blueprint"}
# Reuse the original AP blueprints for these three vanilla unlocks.
aliases={"Logging":"LumberMill","Couriers":"CouriersHut","Domestication":"CattleFarm"}
# These leaf upgrades require a specific long-distance parent, even when
# other members of the energy choice are complete. Native rewards only.
for branch_only in ("Aerodynamic Modelling", "Motorized Running Wheel"):
    del tree[branch_only]
for key,(label,depth) in tree.items():
    era,req=("medieval",grid) if depth<27 else ("modern",industry()) if depth<45 else ("space",advanced())
    check(label,"research",key,req,era)
    cap=caps[key]="reward."+str(locs[-1]["id"])
    if key in aliases:
        continue
    doc["capabilities"].append(cap)
    items.append(dict(kind="addressable",id=35272100+len(items),ap_name=labels.get(key,"Technology - "+label),
        classification="progression" if key in labels else "useful",capability=cap,progressive_level=1,
        pool_count=1,duplicate_behavior="no_effect",release_tier="mvp"))
cement=industry()
steel=cement | need("Commercialized Steelmaking")
electronics=steel | need("Electronics")
plastic=advanced()
chemical=electronics | need("Modern Chemistry","Agriculture")
fuel=steel | need("Oil Refinement")
for name,key,tech,req in [
 ("Police Station","PoliceStation","Law Enforcement",grid),
 ("Cement Factory","CementFactory","Cement Mixing",glass),
 ("Garage","Garage","Carriage House",cement),
 ("Barracks","Barracks","Blacksmith",cement),
 ("Movie Theatre","MovieTheatre","Entertainment",cement),
 ("Steel Factory","SteelFactory","Commercialized Steelmaking",cement),
 ("Electronics Factory","ElectronicComponentsFactory","Electronics",steel),
 ("Fuel Factory","FuelFactory","Oil Refinement",steel),
 ("Plastic Factory","PlasticFactory","Plastic Factory",electronics),
 ("Chemical Factory","ChemicalFactory","Modern Chemistry",electronics),
 ("Airport","Airport","Aerial Commerce",plastic),
 ("Drone Factory","DroneFactory","Nuggetoid Factory",plastic),
 ("Observatory","Observatory","Active Optics",plastic),
 ("Cosmodrome","Cosmodrome","Aero Space",plastic)]:
    check("Build "+name,"building",key,req|need(tech),"modern")
for resource,req,levels in [
 ("Iron",grid,[25,50,100,150]),("Gas",grid|need("Mining"),[25,75,150,250]),
 ("Oil",grid|need("Oil Jacks"),[15,50,100,150]),("Glass",glass,[10,25,50,75]),
 ("Cement",cement,[1,10,25]),("Steel",steel,[1,5,10,25,50,100]),
 ("Electronics",electronics,[1,5,10,25,50]),("Plastic",plastic,[1,10,25,40]),
 ("Chemicals",chemical,[1,10,20]),("Fuel",fuel,[1,10])]:
    for n in levels:
        check(f"Produce {n} {resource}","production",f"{resource}:{n}",req,"modern")
# Balance additional checks with existing capped boost types, evenly distributed.
boosts=[i for i in items if i["capability"].startswith("bonus.")]
for j in range(len(locs)-sum(i["pool_count"] for i in items)):
    boosts[j%len(boosts)]["pool_count"]+=1
# Append the optional checks after the original 271 to keep network IDs stable.
optional = json.loads((root/"tools/optional_checks.json").read_text())
tracker = json.loads((folder/"tracker.json").read_text())
materials = {l["ap_name"]: l["requires"] for l in locs if l["category"] == "production"}
for e in optional:
    if e["game_id"].startswith("Upgrade"):
        costs = [materials[n] for n in tracker[e["ap_name"]] if n.startswith("Produce ")]
        e["requires"] = sorted(set(e["requires"]).union(*costs))
# Preserve the reserved quest addresses from the previous catalog.
for entry in optional:
    location_id = entry.pop("id")
    locs.append(dict(kind="addressable", id=location_id, **entry, release_tier="mvp"))
    if entry["category"] == "research":
        capability = f"reward.{location_id}"
        doc["capabilities"].append(capability)
        items.append(dict(items[0], id=35272100 + len(items), capability=capability,
                          ap_name="Technology - " + entry["ap_name"], classification="useful"))
# Remove these after assigning IDs so the remaining network IDs stay stable.
native_eras = {caps[key] for key in ("Tudor Architecture", "Industrialisation")}
items[:] = [i for i in items if i["capability"] not in native_eras]
doc["capabilities"] = [c for c in doc["capabilities"] if c not in native_eras]
for j in range(len(locs)-sum(i["pool_count"] for i in items)):
    boosts[j % len(boosts)]["pool_count"] += 1
assert len(locs) == 316
event.update(detector="launch_completed",ap_name="Launch First Colony Rocket",era="space",requires=sorted(
    plastic|chemical|need("Storage Areas","Active Optics","Aero Space","Atmospheric Water Harvester")))
assert len(locs)==sum(i["pool_count"] for i in items)
for group in (locs,items):
    assert len(group)==len(set(i["ap_name"] for i in group))
    assert len(group)==len(set(i["id"] for i in group))
assert set().union(*(set(l["requires"]) for l in locs+[event]))<=set(doc["capabilities"])
print(len(locs),"checks",sum(l["category"]=="research" for l in locs),"total research checks")
items.append(victory)
locs.append(event)
doc["capabilities"].sort()
(folder/"rocket.json").write_text(json.dumps(doc,indent=2)+"\n")
