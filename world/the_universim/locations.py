from __future__ import annotations

from BaseClasses import Location

from .catalog import addressable_locations


LOCATION_NAME_TO_ID = {entry["ap_name"]: entry["id"] for entry in addressable_locations(True)}


class TheUniversimLocation(Location):
    game = "The Universim"
