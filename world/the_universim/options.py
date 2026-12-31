from dataclasses import dataclass
from Options import PerGameCommonOptions, Range, Choice, DefaultOnToggle

class ResearchPercent(Range):
    """Percentage of vanilla duration before clamping. Zero completes on the next simulation tick."""
    range_start = 0
    range_end = 100
    default = 10

class ResearchCap(Range):
    """Maximum simulation seconds per technology. Zero disables the cap."""
    range_start = 0
    range_end = 3600
    default = 20

class ResearchFloor(Range):
    """Minimum simulation seconds, limited by the cap."""
    range_start = 0
    range_end = 20
    default = 2

class Rate(Range):
    """Percentage of normal simulation rate."""
    range_start = 25
    range_end = 1000
    default = 300

class Gathering(Rate):
    """Percentage of normal resource gathering speed."""

class Refining(Rate):
    """Percentage of normal resource refining speed."""

class Extraction(Rate):
    """Mine processing speed. Deposits still contain the original amount."""
    default = 100

class Maturation(Rate):
    """Percentage of normal Nugget maturation speed."""

class Faith(Rate):
    """Percentage of normal faith generation."""

class Construction(Rate):
    """Percentage of normal construction work."""
    default = 500

class Movement(Rate):
    """Percentage of normal Nugget movement."""
    range_end = 300
    default = 200

class Decay(Rate):
    """Percentage of normal passive building damage."""
    range_start = 0
    range_end = 200
    default = 50

class Goal(Choice):
    """Launch a colony rocket from the home planet or win on first positive electricity output."""
    option_generate_electricity = 0
    option_launch_rocket = 1
    default = 1

class EnergyLink(DefaultOnToggle):
    """Automatically share surplus battery power with teammates after generating power.
    Disable to prevent both deposits and withdrawals for this slot."""
    display_name = "EnergyLink"


class Pacing(Choice):
    """Standard uses the original AP defaults. Sync accelerates refining and extraction
    and reduces building wear. Custom uses the advanced percentages and research times.
    Sync always takes precedence. Non-default rates with Standard retain legacy YAML behavior."""
    display_name = "Pacing"
    option_standard = 0
    option_sync = 1
    option_custom = 2
    default = 0


@dataclass
class TheUniversimOptions(PerGameCommonOptions):
    goal: Goal
    pacing: Pacing
    energy_link: EnergyLink
    research_percent: ResearchPercent
    research_cap: ResearchCap
    research_floor: ResearchFloor
    construction: Construction
    gathering: Gathering
    refining: Refining
    extraction: Extraction
    maturation: Maturation
    movement: Movement
    decay: Decay
    faith: Faith


RATES = tuple(k for k in TheUniversimOptions.__annotations__ if k not in ("goal", "pacing", "energy_link"))
STANDARD = {k: TheUniversimOptions.type_hints[k].default for k in RATES}
SYNC = {**STANDARD, "refining": 500, "extraction": 300, "decay": 25}


def resolved_pacing(options: TheUniversimOptions) -> dict[str, int]:
    # Send resolved numeric values through the same wire protocol as legacy rooms.
    mode = options.pacing.value
    if mode == Pacing.option_sync:
        return {"pacing": mode, **SYNC}
    rates = {k: getattr(options, k).value for k in RATES}
    # AP supplies option defaults even when an older YAML omitted pacing.
    if rates != STANDARD:
        mode = Pacing.option_custom
    return {"pacing": mode, **rates}
