from pathlib import Path
import json,hashlib
root=Path(__file__).resolve().parents[1]
tree=json.loads((root/'tools/stone_tree.json').read_text())
reserved=0
items=[];locs=[];caps=set()
def item(name,cap,n=1,kind='progression'):
 caps.add(cap)
 items.append(dict(kind='addressable',id=35272100+len(items),ap_name=name,classification=kind,capability=cap,progressive_level=1,pool_count=n,duplicate_behavior='progressive' if n>1 else 'no_effect',release_tier='mvp'))
def check(name,category,key,req):
 caps.update(req)
 locs.append(dict(kind='addressable',id=35273001+len(locs)+reserved,ap_name=name,category=category,era='stone',game_id=key,detector={'research':'research_completed','building':'building_completed','population':'population_threshold','production':'production_threshold','civilization':'civilization_threshold'}[category],requires=sorted(req),release_tier='mvp'))
plans={'Farm':'Farm','HuntersHut':'Hunter Lodge','Forecaster':'Forecast Tower','DefenseTower':'Watchtower','WoodRefinery':'Wood Refinery','StoneRefinery':'Stone Refinery','University':'School','Bunker':'Bunker','MetalMine':'Metal Mine','StoneMine':'Stone Mine','GlassFactory':'Glass Factory','OilTower':'Oil Jack','FireFightersHut':'Fire Station'}
basic={'Well':204,'Pump':203,'ConstructorsHut':150,'FisherPier':72,'Eatery':161,'Hospital':176,'Warehouse':185,'Cemetery':9}
primary={**basic,'Farm':8,'HuntersHut':97,'Forecaster':28,'DefenseTower':200,'WoodRefinery':115,'StoneRefinery':115,'University':61,'Bunker':170,'MetalMine':85,'StoneMine':167,'GlassFactory':87,'OilTower':148,'FireFightersHut':164}
labels={162:'Primitive Tools - Gathering and Resources',203:'Water Pump Blueprint',204:'Well Blueprint',70:'Building Lights',72:'Fishing Pier Blueprint',150:'Engineers Hut and Tools',161:'Eatery and Cooked Food',176:'Hospital and Herbs',185:'Warehouse Blueprint',192:'Town Hall Blueprint',9:'Cemetery Blueprint',8:'Farm Blueprint',28:'Forecast Tower Blueprint',97:'Hunter Lodge and Traps',115:'Wood and Stone Refineries',200:'Watchtower Blueprint',61:'School Blueprint',85:'Metal Mine and Pump Upgrade',169:'Local Business Blueprint',170:'Bunker Blueprint',122:'Gas Mine and Gas',60:'Medium Park Blueprint',167:'Stone Mine Blueprint',87:'Glass Factory and Glass',148:'Oil Jack and Oil',164:'Fire Station Blueprint',62:'Battery and Electricity',
108:'Extra Well Water Spot',201:'Well Refill Speed',207:'Well Capacity and Refill',42:'Reduced Hunger I',43:'Eatery Cooking Speed',90:'Carry Capacity',125:'Minister of Food',132:'Minister of Water',163:'Extra Well Slot',36:'Clothing and Health',210:'Eatery Upgrade',0:'Movement Speed I',50:'Last Names',79:'Cemetery Upgrade',95:'Strength I',114:'Fishing Pier Upgrade',75:'Eatery Capacity',93:'Reduced Hunger II',116:'Engineers Hut Upgrade',136:'Medicine Prep Speed',188:'Gutting Speed',20:'Hospital Upgrade',23:'Reduced Thirst',184:'Warehouse Upgrade',24:'Farm Upgrade',56:'Twin Chance',118:'Lifespan I',11:'Lifespan II',206:'Strength II',64:'Stamina',76:'Movement Speed II'}
assert set(labels)==set(map(int,tree))
reward={i:'reward.'+str(35273001+n) for n,i in enumerate(map(int,tree))}

# Preserve the 0.3 location order for the original 85 checks.
extra={'EmploymentCenter':('Town Hall',192),'GasMine':('Gas Mine',122),
 'Park_Medium':('Medium Park',60),'PowerBattery':('Battery',62)}
primary.update({k:v[1] for k,v in extra.items()})
blueprints={'WindTurbineSmall':'Wind Turbine','KineticPlantSmall':'Kinetic Generator',
 'GasPowerPlant':'Gas Power Plant','ExpeditionCamp':'Expedition Camp','CouriersHut':'Courier Hut',
 'LumberMill':'Lumber Mill','CattleFarm':'Cattle Farm'}
for i,cap in reward.items():
 item(labels[i],cap,1,'progression' if i in primary.values() or i==162 else 'useful')
for k,name in blueprints.items():item(name+' Blueprint','blueprint.'+k)
for k,name in [('LightingStrike','Lightning'),('Cloud','Rain Cloud'),('CheerUp','Cheer Up'),
               ('Windstorm','Windstorm'),('ProtectionDome','Protection Dome'),('CreateTree','Create Trees')]:
 item('Creator Power - '+name,'power.'+k,1,'useful')
for name,_ in tree.values():check(name,'research',name,set())
# Reachability accounts for producing the materials, but in-game checks
# always credit a completed building, even with gifted construction supplies.
tools={reward[162]}
water=tools|{reward[203],reward[204]}
town=water|{reward[72],reward[150]}
ref=town|{reward[115]}
iron=ref|{reward[85]}
glass=iron|{reward[87]}
needs={}
def building(k,name,materials):
 req=set(materials)
 if k in primary:req.add(reward[primary[k]])
 if k in blueprints:req.add('blueprint.'+k)
 needs[k]=req
 check('Build '+name,'building',k,req)
for key,name in dict(Well='Well',Pump='Water Pump',ConstructorsHut='Engineers Hut',FisherPier='Fishing Pier',Eatery='Eatery',Hospital='Hospital',Warehouse='Warehouse',Cemetery='Cemetery').items():
 building(key,name,tools)
for key,name in plans.items():
 building(key,name,iron if key in ['StoneMine','GlassFactory','OilTower'] else ref if key in ['University','Bunker','MetalMine'] else tools)
def population(n):check(f'Reach {n} Nuggets','population',str(n),town if n<=10 else town|{reward[8]})
for n in range(5,31,5):population(n)
for k,(name,_) in extra.items():building(k,name,dict(EmploymentCenter=tools,GasMine=iron,Park_Medium=ref,PowerBattery=glass)[k])
for k,name in blueprints.items():building(k,name,iron if k in ['WindTurbineSmall','KineticPlantSmall','ExpeditionCamp'] else glass)
# Retire the two quest park addresses without shifting later checks.
reserved=2
building('House','House',tools)
for n in range(35,51,5):population(n)
for key,building_key,levels in [('Planks','WoodRefinery',[1,5,10]),('Bricks','StoneRefinery',[1,5,10]),
 ('Iron','MetalMine',[1,5,10]),('Glass','GlassFactory',[1,3]),('Gas','GasMine',[1]),('Oil','OilTower',[1]),
 ('Dish','Eatery',[1]),('Medicine','Hospital',[1])]:
 for n in levels:
  name={'Planks':'Plank','Bricks':'Brick'}.get(key,key) if n==1 else key
  check(f'Produce {n} {name}','production',f'{key}:{n}',needs[building_key]|town)
for key,label,levels in [('Buildings','Finished Buildings',[5,10,15]),('Adults','Adult Nuggets',[5,10,15]),
                         ('Believers','Believers',[5,10]),('Trees','Trees Chopped',[10,25])]:
 for n in levels:check(f'Reach {n} {label}','civilization',f'{key}:{n}',town|{reward[8]} if key!='Trees' else tools)
boost=['Construction','Gathering','Refining','Research','Movement','Faith','Maintenance']
left=len(locs)-sum(x['pool_count'] for x in items)
for j,name in enumerate(boost):item(name+' Boost','bonus.'+name.lower(),left//len(boost)+int(j<left%len(boost)),'useful' if j<4 else 'filler')
# Standard route uses an empty battery for demand. The server also checks
# generator alternatives. The client only tests actual positive output.
goal=needs['PowerBattery']
caps.update(goal)
assert len(locs)==sum(i['pool_count'] for i in items)==126
assert len({l['ap_name'] for l in locs})==len(locs)
print(len(locs),len(tree),left)
items.append(dict(kind='event',id=None,ap_name='Victory',classification='progression',release_tier='mvp'))
locs.append(dict(kind='event',id=None,ap_name='Generate Electricity',category='event',era='stone',detector='generation_event',requires=sorted(goal),release_tier='mvp'))
doc=dict(catalog_version=1,game='The Universim',id_status='provisional',capabilities=sorted(caps),items=items,locations=locs)
(root/'world/the_universim/data/sync.json').write_text(json.dumps(doc,indent=2)+'\n')
print(hashlib.sha256(json.dumps(doc,sort_keys=True,separators=(',',':')).encode()).hexdigest())


