from BaseClasses import Tutorial
from worlds.AutoWorld import WebWorld
from Options import OptionGroup
from .options import Goal, Pacing, RATES, TheUniversimOptions


class TheUniversimWebWorld(WebWorld):
    game = "The Universim"
    theme = "stone"
    option_groups = [
        OptionGroup("Game settings", [Goal, Pacing]),
        OptionGroup("Custom pacing", [TheUniversimOptions.type_hints[k] for k in RATES], start_collapsed=True),
    ]
    tutorials = [
        Tutorial(
            "Multiworld Setup Guide",
            "A guide to installing and connecting The Universim Archipelago integration.",
            "English",
            "setup_en.md",
            "setup/en",
            ["Akamarus"],
        )
    ]
