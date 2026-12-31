from __future__ import annotations

from typing import TYPE_CHECKING

from BaseClasses import ItemClassification, Region

from .catalog import addressable_locations, event_items, event_locations
from .items import TheUniversimItem
from .locations import TheUniversimLocation

if TYPE_CHECKING:
    from . import TheUniversimWorld


def create_regions(world: TheUniversimWorld) -> None:
    menu = Region("Menu", world.player, world.multiworld)
    settlement = Region("Settlement", world.player, world.multiworld)
    menu.connect(settlement, "Begin Settlement")

    settlement.add_locations(
        {entry["ap_name"]: entry["id"] for entry in addressable_locations(world.rocket)},
        TheUniversimLocation,
    )

    events = event_locations(world.rocket)
    victory_items = event_items(world.rocket)
    if len(events) != 1 or len(victory_items) != 1:
        raise ValueError("The settlement requires exactly one event location and one event item")

    event = TheUniversimLocation(world.player, events[0]["ap_name"], None, settlement)
    event.place_locked_item(
        TheUniversimItem(
            victory_items[0]["ap_name"],
            ItemClassification.progression,
            None,
            world.player,
        )
    )
    settlement.locations.append(event)
    world.multiworld.regions += [menu, settlement]

