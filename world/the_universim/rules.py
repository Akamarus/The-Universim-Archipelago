from worlds.generic.Rules import exclusion_rules, set_rule, add_item_rule

LATE_POPULATION = {f"Reach {count} Nuggets" for count in (40, 45, 50)}
from .catalog import load_catalog, item_name_for_capability

# Keep the wire catalog compatible with existing planets. A factory can
# be built before it has an educated worker or gas for its recipe.
GLASS_CONSTRUCTION = {"PowerBattery", "CattleFarm", "CouriersHut", "LumberMill"}

def requirements(entry):
    # The legacy event lists a completed battery. Only site placement is
    # needed for demand. Generator alternatives are evaluated in set_rules.
    if entry["ap_name"] in {"Generate Electricity", "First Generator Output"}:
        return {"Battery and Electricity": 1}
    result = {}
    for token in entry["requires"]:
        cap, _, level = token.partition(".t")
        item = item_name_for_capability(cap)
        result[item] = max(result.get(item, 0), int(level or 1))
    if ((entry["category"] == "building" and entry["game_id"] in GLASS_CONSTRUCTION)
            or (entry["category"] == "production" and entry["game_id"].startswith("Glass:"))):
        result["Gas Mine and Gas"] = 1
        result["School Blueprint"] = 1
    # The gas route also needs water, fuel and trained staff during operation.
    # Keep these explicit even if the shared construction or glass chain changes.
    if entry["category"] == "building" and entry["game_id"] == "GasPowerPlant":
        result.update({"Water Pump Blueprint": 1, "Gas Mine and Gas": 1, "School Blueprint": 1})
    return result

def set_rules(world):
    player = world.player
    # These remain real checks, but no slot should wait for late growth.
    exclusion_rules(world.multiworld, player, LATE_POPULATION)
    if world.rocket:
        # Keep high-volume production and optional detours out of everybody's critical path.
        optional = {"Build " + name for name in ("Garage", "Movie Theatre", "Barracks", "Fuel Factory",
                    "Airport", "Drone Factory", "Police Station")}
        for loc in load_catalog(True)["locations"]:
            if loc["category"] == "production" and loc["era"] != "stone":
                resource, threshold = loc["game_id"].split(":")
                if resource == "Fuel" or int(threshold) > {"Gas":75, "Oil":50, "Iron":50,
                        "Glass":25, "Steel":25, "Cement":10}.get(resource, 10):
                    optional.add(loc["ap_name"])
        exclusion_rules(world.multiworld, player, optional)
        # Reserve elective checks for useful or filler rewards. This applies to
        # all slots. Unlike EXCLUDED, this also allows non-progression upgrades.
        for loc in load_catalog(True)["locations"]:
            if loc["kind"] == "event":
                continue
            if (loc["id"] >= 35273272 or loc["era"] == "space"
                    or loc["ap_name"] in {"Build Cosmodrome", "Build Observatory",
                                         "Build Chemical Factory", "Produce 1 Chemicals",
                                         "Produce 10 Chemicals"}):
                add_item_rule(world.multiworld.get_location(loc["ap_name"], player),
                              lambda item: not item.advancement)
    plants = tuple(world.multiworld.get_location(name, player) for name in
                   ("Build Wind Turbine", "Build Kinetic Generator", "Build Gas Power Plant"))
    for entry in load_catalog(world.rocket)["locations"]:
        location = world.multiworld.get_location(entry["ap_name"], player)
        needs = requirements(entry)
        # Rocket logic and UT share this rule. The game keeps its native research tree.
        # Engineers Hut can arrive from any world in the opening sphere.
        if (world.rocket
                and entry["category"] == "research" and entry["era"] == "stone"
                and entry["id"] > world.location_name_to_id["Heauge Mahscles"]):
            needs["Engineers Hut and Tools"] = 1

        def reachable(state, needs=needs, powered=entry["kind"] == "event" or entry["era"] != "stone" or entry["ap_name"] == "First Generator Output"):
            if not all(state.has(name, player, count) for name, count in needs.items()):
                return False
            return not powered or any(plant.can_reach(state) for plant in plants)

        set_rule(location, reachable)
    world.multiworld.completion_condition[player] = lambda state: state.has("Victory", player)
