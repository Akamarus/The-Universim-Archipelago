# The Universim 0.5.4

Use the matching APWorld and game plugin. Connect from the Archipelago panel
on the main menu. Wait for Connected, then start a new standard planet.
Keep a separate planet for each seed and slot. Only load that planet after
connecting to its room. Use a fresh planet and a new room for the launch goal.

## EnergyLink

New rooms enable EnergyLink by default. Set energy_link to false to disable it for your slot before generation. With sharing enabled, F6 lets you pause transfers. After generating electricity, your town shares charge above 80% and requests power below 20% from the team pool. Only active, finished batteries with water count. The town can transfer up to 100 units every 10 real seconds.

## Pacing

| Pacing | Refining | Extraction | Building wear |
| --- | ---: | ---: | ---: |
| standard | 300% | 100% | 50% |
| sync | 500% | 300% | 25% |
| custom | 300% | 100% | 50% |

Standard uses the original AP defaults. Sync uses the faster multiplayer settings and takes precedence over individual rates. Custom starts from Standard. To customize, set pacing to custom and add only the keys you want to change. Old files with non-default rates and no pacing key still work. Non-default rates with standard are also treated as custom.

Research uses 10% of base duration, with a 2 second floor and 20 second cap. The keys are research_percent, research_floor and research_cap. A zero cap disables the maximum. Zero percent completes on the next tick. The other defaults are construction 500, gathering 300, maturation 300, movement 200 and faith 300. The table covers refining, extraction and decay (building wear). Room rates apply before item boosts. Changing them requires generating a new room.

## Personal settings

Choose Settings on the login panel or press F6 in game. Preferences control tracker side, font size, visibility on load, item notices and duration, invasion confirmation and basic construction. These settings persist locally across rooms. Keys lets you cycle through unused AP shortcuts or restore defaults. Room rates shows the generated preset, base rates and rates with boosts. The menu does not pause the game. Use Done or Esc to close it.

Enter your server, slot and optional password in the mod. Keep passwords out of the player YAML. Use practice only for your separate local game.

## Goal

Use goal: launch_rocket for the 316-check default or goal: generate_electricity for the shorter 126-check game. Set the goal under The Universim. Players in the same room can choose different goals. Older templates without a goal now select launch.

## First colony launch

Win when a colony rocket takes off from your home planet. A building site, a loaded order, a trade flight and the preparation animation do not complete this goal. Landing is optional.

The rocket game has 168 research checks, 47 construction checks, 14 population checks, 54 production milestones and 33 other checks. The last group includes 16 upgrade levels and first generator output. Quests and their Small and Large Park rewards remain available in the game without AP checks. Medium Park keeps its blueprint and check. Follow the normal research links. Choose one energy source, one of Peace or Order and one of Industrial Boom or Ecoholism. These choices have no checks. Aerodynamic Modelling and Motorized Running Wheel stay on their native branches and award no checks. Any generator blueprint works independently of your choice. Wireless Telegraphy can proceed without the antenna quest.

Generate power to open Tudor research. Produce cement to open Industrialisation and plastic to enter the last research stage. Use actual local production for each milestone. AP items grant their benefits on receipt. Research still earns checks and advances the native tree. Tudor Architecture and Industrialisation grant their era and upgrades through research alone. Neither has an AP item. Steel Factory stays in the shared randomized pool without an early placement request. The alien invasion requires actual Plastic Factory research. Logging, Couriers and Domestication use the existing building blueprints. Build a school early. Staff iron, gas and oil extraction with four each when possible and assign two trained workers to busy factories. Protect water reserves and expand power beyond the first generator.

Research through Aerospace, Planetary Engineering and Atmospheric Water Harvester. Prepare the Observatory and Cosmodrome. The first order needs five Nuggets, 40 food, 20 steel, 20 chemicals and six packed building lots. Pack one each of Pump, Well, Warehouse, Engineers Hut, Battery and Hydro Collider. With those lots included, budget 95 steel, 33 electronics, 33 plastic, 25 glass, 6 cement, 20 chemicals and 40 food.

The highest population, adult and believer checks are 100 each. There is no population target for launch. Steel checks stop at 100, electronics at 50, plastic at 40 and chemicals at 20. Keep five Nuggets available for boarding.

Save before researching Plastic. With warnings enabled, the first manual selection shows an invasion warning. Select it again within 15 seconds to queue it. The warning does not stop research already queued or chosen automatically. Starting Lightning does not prevent the first forced demand.

F9 shows the current stage, population and next production step. Missing checks list base construction shortfalls against town stock. Upgraded sites can cost more. UT checks the appropriate era research and first local production milestones, but cannot measure current stock. Cycle F10 to Cargo for town stock and use Page Down for the full missing launch item list. Town stock falls during loading. Check deliveries and boarding at the Cosmodrome.

### Rebuilding after a disaster

If a replacement plant needs the very materials it produces, open F9 and press F7 to switch supply buildings to Basic. Close and reopen construction, then place a new site. An existing site keeps its original order. Check the bill before placing it. Basic mode also caps the requested level for new homes at medieval, which uses one iron per home instead of ten for modern housing. Existing orders and completed buildings keep their own levels. Press F7 again when you want normal levels. The switch only applies in the rocket game and persists locally across sessions. The six flight lots always use their full cargo prices.

## Generate Electricity

Win on the first positive generator output. Build and run any generator.
A wind turbine needs wind. A generator needs somewhere to send its power,
such as an empty battery or an active consumer. Storage, a lightning strike,
and completing the Electricity technology do not count on their own.
There is no quest, population target, or required checklist for victory.

## Glass and power planning

A Glass Factory can be built before you have a school or gas mine. To
produce glass, staff the factory with an educated Nugget and supply gas.
Each batch uses two gas. F9 lists the School Blueprint and Gas Mine and
Gas for glass production and buildings that consume glass.

For the short goal, generation requires Battery and Electricity plus the
items to build any one generator. F9 lists the shared requirements and
the three alternatives. A kinetic generator needs a worker. A wind
turbine needs wind. Neither needs glass. A gas power plant needs glass
for construction. To run it, supply water from a pump, deliver gas for fuel,
and assign an educated Nugget. F9 shows the live plant conditions.

Place a battery site to create demand. An active generator can produce
power immediately, even before workers deliver materials. Finishing
the separate Build Battery check still requires glass. Lightning charges
a completed battery and can destroy an unfinished site. It cannot win
the game by itself.

## Checks and rewards shared by both goals

- Complete 58 technologies through Electricity using normal parent links.
  AP removes Discovery Point costs and speeds research. The research itself
  sends a check. Receive the matching item to gain the technology's benefits.
- Complete 33 different building types. An original AP building blueprint bypasses the native
  research requirement for its building. Construction still needs materials.
- Reach each multiple of five Nuggets through 50. In seeds from 0.5.3 onward,
  40, 45 and 50 Nuggets are optional checks that exclude progression
  for every player. Progression can still appear at 35 Nuggets.
- Produce 15 resource milestones. Only output added to the producing
  building counts. Spending or transporting it does not reduce the total.
- Reach 10 milestones for finished buildings, adults, believers and trees chopped.

Each player starts with Gathering and Resources, Water Pump Blueprint,
Well Blueprint and Creator Power - Lightning. Keep Creator Points in reserve
for the Sarlacc and alien attacks. Lightning consumes points as usual. The Well is the reservoir for drinking water. Place a pump
by a lake and put a well near housing. Build reserves before winter. Starting
items do not complete the research checks.

The shared early pool includes food, Hospital and Herbs, Cemetery, Engineers
Hut, Warehouse, Town Hall, Wind Turbine and the basic industrial chain.
Launch also requests Oil, Cement, Electronics and Plastic early. The generator
can use any world's opening checks. Early placement does not guarantee a
delivery time. Check hints and prioritize food, clean water and healthcare.
Cover construction sites with an Engineers Hut or use Regenerate to repair
damage. At a population peak of 20 or more, losing at least a quarter of the
town boosts Creator Point regeneration by 50% until 90% recovery.

### Optional objectives and Universal Tracker

No player's progression can land on the 47 optional locations, the final research
stage or the Observatory and Cosmodrome checks. A finished higher-level building counts for its
lower upgrade levels as well. The space branches after the launch route are
optional. The game retains the native exclusive choices.

Use the supplied tracker.apworld with the same YAML and game APWorld in
a separate Archipelago installation. It extends Universal Tracker 0.2.32 only
for worlds that provide the Universim check filter. Other games use normal
UT logic. It uses server checks to show research parents, power, cement,
plastic and factory prerequisites. It cannot see current staffing, resource
stock or native choices without AP checks. F9 reflects the
current planet. Reconnect after a reload if needed.

F9's Checked tab shows "Built" for a finished building on the current
planet. "AP only" means the server credited the check and there is no
finished copy standing. This can happen after another player finishes
or after demolition. Build or rebuild it if you need its production.

The default keys are listed here. F9 opens the tracker. F10 cycles through activity, missing checks, completed
checks, and received items. Page Up and Page Down move between pages.
F8 disconnects in game and retains AP rules until you leave the planet.
