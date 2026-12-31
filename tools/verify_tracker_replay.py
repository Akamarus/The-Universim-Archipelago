import csv,sys,logging,re
from pathlib import Path
import ModuleUpdate
ModuleUpdate.update=lambda:None
import worlds
from worlds.tracker.TrackerCore import TrackerCore
from NetUtils import NetworkItem
from sys import argv
replay=Path(argv[1]) if len(argv)>1 else None
t=TrackerCore(logging.getLogger('UT'),False,False)
t.set_slot_params('The Universim',1,'Player',0)
t.run_generator()
if t.gen_error:raise RuntimeError(t.gen_error)
t.player_id=1
w=t.multiworld.worlds[1]
print('rocket',w.rocket,'excluded hidden',t.hide_excluded)

assert w.rocket
from worlds.the_universim.catalog import addressable_locations
allnames={l['ap_name'] for l in addressable_locations(True)}
assert len(allnames)==316
def view(checked,items):
 t.set_items_received([NetworkItem(w.item_name_to_id[name],-2,0,int(w.create_item(name).classification)) for name in items])
 t.set_missing_locations({w.location_name_to_id[n] for n in allnames-checked})
 return set(t.updateTracker().in_logic_locations)
starters=['Primitive Tools - Gathering and Resources','Water Pump Blueprint','Well Blueprint','Creator Power - Lightning']
first=view(set(),starters)
assert {'Build Water Pump','Build Well','Primitive Tools'}<=first
assert not {'Fire','Tudor Architecture','Build Cosmodrome'}&first
# UT applies native prerequisites on top of the same 37-location AP sphere.
from BaseClasses import CollectionState
state=CollectionState(t.multiworld)
for item in starters:
 if not state.has(item,1):state.collect(w.create_item(item),True)
opening={l.name for l in t.multiworld.get_locations(1) if l.address and l.can_reach(state)}
assert len(opening)==37 and first<=opening,(len(opening),first-opening)
later={e['ap_name'] for e in addressable_locations(True) if e['category']=='research'
       and e['era']=='stone' and e['id']>w.location_name_to_id['Heauge Mahscles']}
assert len(later)==26 and not later.intersection(opening)
for name in sorted(later):
 assert name not in view(allnames-{name},starters),name
 assert name in view(allnames-{name},starters+['Engineers Hut and Tools']),name
assert 'Heauge Mahscles' in view(allnames-{'Heauge Mahscles'},starters)
print('UT opening',len(opening),'visible with native filters',len(first),'checked 26 gates before and after Engineers Hut')
allitems=list(w.item_name_to_id)
def withhold(*checks):return view(allnames-set(checks),allitems)
for gate,locked in [('First Generator Output','Tudor Architecture'),('Produce 1 Cement','Industrialisation'),('Produce 1 Plastic','Unobtanium Studies'),('Produce 1 Electronics','Build Plastic Factory'),('Build Steel Factory','Produce 1 Steel'),('Produce 1 Gas','Produce 1 Glass')]:
 assert locked not in withhold(gate,locked),(gate,locked)
 assert locked in withhold(locked),locked
for era,building in [('Tudor Architecture','Build Cement Factory'),('Tudor Architecture','Build Police Station'),
                     ('Tudor Architecture','Build Courier Hut'),('Industrialisation','Build Steel Factory'),
                     ('Industrialisation','Build Electronics Factory'),('Industrialisation','Build Cosmodrome')]:
 assert 'Technology - '+era not in allitems
 assert building not in withhold(era,building),building
 assert building in withhold(building),building
for building,material in [('Build Courier Hut','Produce 1 Glass'),('Build Metal Mine','Produce 1 Brick'),
                          ('Build Glass Factory','Produce 1 Iron'),('Build Chemical Factory','Produce 1 Electronics')]:
 assert building not in withhold(building,material)
 assert building in withhold(building)
assert 'Build Glass Factory' in withhold('Tudor Architecture','Build Glass Factory')
for research,building,reward in [
    ('Cement Mixing','Build Cement Factory','Cement Factory and Cement'),
    ('Commercialized Steelmaking','Build Steel Factory','Steel Factory and Steel'),
    ('Active Optics','Build Observatory','Observatory Blueprint'),
    ('Aerospace','Build Cosmodrome','Cosmodrome Blueprint')]:
    assert building in withhold(research,building),building
    assert building not in view(allnames-{building},[n for n in allitems if n!=reward]),building
assert 'Build Steel Factory' not in withhold('Build Steel Factory','Produce 1 Cement')
assert 'Town Hall' in withhold('Shamanism','Town Hall')
assert 'Town Hall' not in withhold('Shamanism','Storage Areas','Town Hall')
for gate,check in [
    ('Produce 1 Electronics','Farm - Upgrade 3'),
    ('Produce 1 Electronics','Warehouse - Upgrade 3'),
    ('Produce 1 Electronics','Glass Factory - Upgrade 1'),
    ('Produce 1 Plastic','Glass Factory - Upgrade 1')]:
    assert check not in withhold(gate,check), (gate,check)
    assert check in withhold(check), check
assert not any(n.startswith("Quest - ") or n in {"Build Small Park","Build Large Park"} for n in allnames)
assert "Build Medium Park" in allnames
assert all(l["id"] <= 35273336 for l in addressable_locations(True))
upgrades = {l['ap_name'] for l in addressable_locations(True) if l['game_id'].startswith('Upgrade')}
without_first = view(allnames-upgrades-{'Produce 1 Electronics'}, allitems)
without_factory = view(allnames-upgrades, [n for n in allitems if n!='Electronics Factory and Electronics'])
blocked = upgrades-without_first
assert len(blocked)==8 and blocked.isdisjoint(without_factory),blocked
assert upgrades <= view(allnames-upgrades, allitems)
print('Retired checks absent and 8 electronics upgrades passed')
if replay:
    rows=list(csv.reader(replay.read_text().splitlines(),delimiter='\t'))[1:217]
    checked={k for _,k,r in rows}|{'First Generator Output'}
    live=view(checked,starters+[r for _,k,r in rows])
    assert not {l['ap_name'] for l in addressable_locations(True) if l['era']=='space' and l['category']=='research'}&live
print('UT opening, progression and optional replay checks passed')
