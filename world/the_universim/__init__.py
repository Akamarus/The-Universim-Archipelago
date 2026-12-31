from __future__ import annotations

from collections.abc import Mapping
from typing import Any

from worlds.AutoWorld import World

from . import items, regions, rules
from .catalog import catalog_sha256, load_catalog
from .locations import LOCATION_NAME_TO_ID
from .options import TheUniversimOptions, resolved_pacing
from .web import TheUniversimWebWorld


class TheUniversimWorld(World):
    """Native Archipelago integration for The Universim."""

    game = "The Universim"
    web = TheUniversimWebWorld()
    options_dataclass = TheUniversimOptions
    options: TheUniversimOptions
    item_name_to_id = items.ITEM_NAME_TO_ID
    location_name_to_id = LOCATION_NAME_TO_ID

    @property
    def rocket(self) -> bool:
        return self.options.goal.value == 1

    def universim_tracker_visible(self, address, missing):
        from .tracker import visible
        return visible(self.rocket, address, missing)

    def get_filler_item_name(self):
        return "Faith Boost"

    def create_regions(self) -> None:
        regions.create_regions(self)

    def create_items(self) -> None:
        items.create_items(self)

    def create_item(self, name: str) -> items.TheUniversimItem:
        return items.create_item(self, name)

    def set_rules(self) -> None:
        rules.set_rules(self)

    def fill_slot_data(self) -> Mapping[str, Any]:
        catalog = load_catalog(self.rocket)
        return {
            "catalog_version": catalog["catalog_version"],
            "catalog_sha256": catalog_sha256(self.rocket),
            "client_min_version": "0.5.4",
            "release_tier": "mvp",
            "enabled_categories": ["research","building","population","production","civilization"],
            "goal": "launch_rocket" if self.rocket else "generate_electricity",
            "rocket_goal": int(self.rocket),
            "energy_link": int(self.options.energy_link.value),
            **resolved_pacing(self.options),
            "compatibility_policy": "exact_catalog",
        }

