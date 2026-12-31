from __future__ import annotations

from typing import TYPE_CHECKING

from BaseClasses import Item, ItemClassification

from .catalog import addressable_items, addressable_locations

if TYPE_CHECKING:
    from . import TheUniversimWorld


ITEM_NAME_TO_ID = {entry["ap_name"]: entry["id"] for entry in addressable_items(True)}

ITEM_CLASSIFICATIONS = {
    "progression": ItemClassification.progression,
    "progression_skip_balancing": ItemClassification.progression_skip_balancing,
    "progression_useful": ItemClassification.progression | ItemClassification.useful,
    "useful": ItemClassification.useful,
    "filler": ItemClassification.filler,
    "trap": ItemClassification.trap,
}

ITEM_DATA = {entry["ap_name"]: entry for entry in addressable_items(True)}


UPGRADE_ITEMS = {
    token for entry in addressable_locations(True) if entry["game_id"].startswith("Upgrade")
    for token in entry["requires"]
}

class TheUniversimItem(Item):
    game = "The Universim"


def create_item(world: TheUniversimWorld, name: str) -> TheUniversimItem:
    entry = ITEM_DATA[name]
    flags = ITEM_CLASSIFICATIONS[entry["classification"]]
    if world.rocket and entry["capability"] in UPGRADE_ITEMS and not flags & ItemClassification.progression:
        flags |= ItemClassification.progression_skip_balancing
    return TheUniversimItem(
        name,
        flags,
        entry["id"],
        world.player,
    )


STARTER = "Primitive Tools - Gathering and Resources"


STARTERS = (STARTER, "Water Pump Blueprint", "Well Blueprint", "Creator Power - Lightning")


# Shared sphere-one requests. Any participating world can hold these.
EARLY = ("Engineers Hut and Tools", "Fishing Pier Blueprint", "Farm Blueprint",
         "Town Hall Blueprint", "Warehouse Blueprint", "Hospital and Herbs",
         "Cemetery Blueprint", "Wind Turbine Blueprint", "Metal Mine and Pump Upgrade",
         "Wood and Stone Refineries", "School Blueprint", "Gas Mine and Gas",
         "Glass Factory and Glass", "Battery and Electricity")
ROCKET_EARLY = ("Oil Jack and Oil", "Cement Factory and Cement",
                "Electronics Factory and Electronics", "Plastic Factory and Plastic")


def create_items(world: TheUniversimWorld) -> None:
    # Never strand water behind an optional opening check, even in another slot.
    precollected = {item.name for item in world.multiworld.precollected_items[world.player]}
    for item in STARTERS:
        if item not in precollected:
            world.multiworld.push_precollected(world.create_item(item))

    early = EARLY + (ROCKET_EARLY if world.rocket else ())
    for name in early:
        if name not in precollected:
            world.multiworld.early_items[world.player][name] = 1
    for entry in addressable_items(world.rocket):
        name = entry["ap_name"]
        if name in STARTERS:
            world.multiworld.itempool.append(world.create_filler())
        else:
            world.multiworld.itempool.extend(world.create_item(name) for _ in range(entry["pool_count"]))
