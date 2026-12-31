import ModuleUpdate
ModuleUpdate.update=lambda:None
import Generate, Main
from BaseClasses import CollectionState
for i in range(60):
 count=1 if i<50 else 2
 args=Generate.mystery_argparse(['--seed',str(350000+i),'--skip_output','--player_files_path','../Players' if count==1 else '../Duo','--outputpath','../syncseed'])
 world=Main.main(*Generate.main(args))
 assert len(world.player_ids)==count
 if i == 0:
  from worlds.the_universim.rules import requirements
  from worlds.the_universim.catalog import load_catalog
  import worlds.the_universim.rules as rules
  print("Testing",rules.__file__)
  catalog=load_catalog()
  locations=[e for e in catalog["locations"] if e["kind"]=="addressable"]
  items=[e for e in catalog["items"] if e["kind"]=="addressable"]
  assert len(locations)==sum(e["pool_count"] for e in items)==126
  assert len(world.itempool)==126
  research={f"reward.{e['id']}" for e in locations if e["category"]=="research"}
  rewards=[e for e in items if e["capability"].startswith("reward.")]
  assert len(research)==58 and research=={e["capability"] for e in rewards}
  assert all(e["pool_count"]==1 for e in rewards)
  buildings={e["game_id"]:requirements(e) for e in locations if e["category"]=="building"}
  assert "Metal Mine and Pump Upgrade" in buildings["StoneMine"]
  assert "Fishing Pier Blueprint" in buildings["FisherPier"]
  slot=world.worlds[1].fill_slot_data()
  assert slot["goal"]=="generate_electricity" and slot["research_percent"]==10 and slot["research_cap"]==20
  dependent={"Produce 1 Glass","Produce 3 Glass","Build Battery","Build Gas Power Plant",
             "Build Courier Hut","Build Lumber Mill","Build Cattle Farm"}
  generators={"Wind Turbine Blueprint","Kinetic Generator Blueprint","Gas Power Plant Blueprint"}
  def without(excluded):
   state=CollectionState(world)
   for item in world.precollected_items[1]:
    if item.name in excluded:state.remove(item)
   for location in world.get_locations(1):
    if location.address is not None and location.item.name not in excluded:
     state.collect(location.item,True,location)
   assert all(not state.has(item,1) for item in excluded)
   return state
  for missing,building in [("School Blueprint","Build School"),("Gas Mine and Gas","Build Gas Mine")]:
   partial=without({missing})
   affected={e["ap_name"] for e in load_catalog()["locations"] if missing in requirements(e)}
   expected=dependent|{building}
   if missing=="Gas Mine and Gas": expected.add("Produce 1 Gas")
   assert affected==expected,(missing,affected)
   for name in expected:
    assert not world.get_location(name,1).can_reach(partial),(missing,name)
   for name in ("Build Glass Factory","Build Wind Turbine","Build Kinetic Generator"):
    assert world.get_location(name,1).can_reach(partial),(missing,name)
  goal=world.get_location("Generate Electricity",1)
  assert not goal.can_reach(without(generators))
  for generator in generators:
   assert goal.can_reach(without(generators-{generator})),generator
  print("Passed glass, school, gas and generator prerequisite checks")
  from itertools import product
  toggles=["Battery and Electricity","Kinetic Generator Blueprint","Wind Turbine Blueprint",
           "Gas Power Plant Blueprint","Gas Mine and Gas","School Blueprint","Glass Factory and Glass",
           "Metal Mine and Pump Upgrade","Creator Power - Lightning","Water Pump Blueprint"]
  for mask in product((False,True),repeat=len(toggles)):
   battery,kinetic,wind,gas,mine,school,glass,metal,lightning,pump=mask
   state=without({name for name,owned in zip(toggles,mask) if not owned})
   full=pump and metal and mine and school and glass
   assert goal.can_reach(state)==(battery and pump and metal and (wind or kinetic or (gas and full))),mask
   for name,expected in [("Build Battery",battery and full),("Build Gas Power Plant",gas and full),
                         ("Produce 1 Glass",full),("Produce 3 Glass",full),
                         ("Build Glass Factory",pump and metal and glass)]:
    assert world.get_location(name,1).can_reach(state)==expected,(name,mask)
  print("Passed 1024 inventory combinations for victory and construction")
 for player in world.player_ids:
  entries=world.get_locations(player)
  assert not {"Wind Energy","Kinetic Energy","Combustion Energy","Tudor Architecture"} & {l.name for l in entries}
  assert sum(l.item.name in generators and l.item.player==player for l in world.get_locations())==3
  starter="Primitive Tools - Gathering and Resources"
  assert sum(item.name==starter for item in world.precollected_items[player])==1
  assert CollectionState(world).has(starter,player)
  assert all(l.item.name!=starter for l in world.get_locations())
  assert sum(l.item.name=="Faith Boost" and l.item.player==player for l in world.get_locations())==12
  assert world.get_location("Primitive Tools",player).item is not None
  from worlds.the_universim.items import EARLY
  opening = next(world.get_spheres())
  for item in EARLY:
   assert any(l.item.player==player and l.item.name==item for l in opening)
  assert {"Well Blueprint","Water Pump Blueprint","Creator Power - Lightning"} <= {i.name for i in world.precollected_items[player]}
 state=CollectionState(world); seen=set()
 while True:
  wave=[l for l in world.get_locations() if l.address is not None and l not in seen and l.can_reach(state)]
  if not wave:break
  for l in wave:
   seen.add(l);state.collect(l.item,True,l)
 state.sweep_for_advancements()
 assert len(seen)==126*count and world.has_beaten_game(state),(i,len(seen))
print("Passed 50 solo and 10 two-slot seeds, full reachability and victory")

