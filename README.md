# The Universim Archipelago

Launch your first colony rocket for the full game (316 checks), or generate electricity for a shorter run (126 checks). I use Sync pacing for multiplayer.

## Install on Windows

1. Close the game and download [Universim-Mod-0.5.4.zip](https://github.com/Akamarus/The-Universim-Archipelago/releases/download/v0.5.4/Universim-Mod-0.5.4.zip). BepInEx and .NET are included.
2. In Steam, right-click **The Universim → Manage → Browse local files**.
3. Open the ZIP and drag everything inside it into that folder, alongside `The Universim.exe`.
4. Start the game and connect from the Archipelago panel. Wait for **Connected**, then start a new standard planet. Give each seed its own save and reconnect before loading it.

**Already using BepInEx 5?** In step 3, open `BepInEx` inside the ZIP and copy just `plugins` and `UniversimAP-040` into your existing `BepInEx` folder.

**F6** opens settings. **F9** opens the in-game tracker. **F10** switches tabs.

## EnergyLink

[EnergyLink](docs/EnergyLink.md) is on by default in new rooms. Use **F6 > EnergyLink** to pause sharing. I tested EnergyLink in game with two batteries, a wind turbine and a simulated teammate. Every transfer matched the balance recorded by the AP server.

## YAML options

| Option | Values | What it does |
| --- | --- | --- |
| `energy_link` | `true` (default), `false` | Share surplus battery power above 80% and request power below 20% after your first generator output. |
| `goal` | `launch_rocket` (default) | Launch your first colony rocket from your home planet. No landing required. |
| `goal` | `generate_electricity` | Get any generator producing power. Give it a battery or something to power. |
| `pacing` | `standard` (default) | Use the normal AP rates. |
| `pacing` | `sync` | Faster production and less building wear. This is what I use in the example. |
| `pacing` | `custom` | Start with Standard and change just the rates you want. |

<details>
<summary>Custom rates and research times</summary>

Use plain numbers under `The Universim:`. For percentages, `100` means vanilla speed. Sync ignores individual overrides. Changing a rate on Standard switches it to Custom.

| Option | Range | Standard | Sync | What it changes |
| --- | ---: | ---: | ---: | --- |
| `research_percent` | 0–100 | 10 | 10 | Percent of normal research time. Zero finishes on the next tick. |
| `research_floor` | 0–20 | 2 | 2 | Minimum seconds per technology, limited by the cap. |
| `research_cap` | 0–3600 | 20 | 20 | Maximum seconds per technology. Zero removes the cap. |
| `construction` | 25–1000 | 500 | 500 | Construction speed |
| `gathering` | 25–1000 | 300 | 300 | Resource gathering speed |
| `refining` | 25–1000 | 300 | 500 | Refinery production speed |
| `extraction` | 25–1000 | 100 | 300 | Mining speed. Deposits stay the same size. |
| `maturation` | 25–1000 | 300 | 300 | How fast Nuggets grow up |
| `movement` | 25–300 | 200 | 200 | Nugget movement speed |
| `decay` | 0–200 | 50 | 25 | Building wear. Lower means less damage. |
| `faith` | 25–1000 | 300 | 300 | Faith generation |

</details>

## Hosting and Universal Tracker

- **Hosts** need [the_universim.apworld](https://github.com/Akamarus/The-Universim-Archipelago/releases/download/v0.5.4/the_universim.apworld) in `custom_worlds` and Archipelago 0.6.7 or newer.
- **Optional UT** uses that same APWorld plus [tracker.apworld](https://github.com/Akamarus/The-Universim-Archipelago/releases/download/v0.5.4/tracker.apworld) in `custom_worlds`. Keep only one copy of UT installed. Put your slot file in `Players` and open **Universal Tracker** from the launcher.

[Example YAML](https://github.com/Akamarus/The-Universim-Archipelago/releases/download/v0.5.4/TheUniversim.yaml) · [Gameplay guide](https://github.com/Akamarus/The-Universim-Archipelago/blob/main/world/the_universim/docs/setup_en.md)

Built for The Universim **1.1.16.49201** on Steam (Windows x64). The optional tracker is a modified version of [FarisTheAncient’s Universal Tracker 0.2.32](https://github.com/FarisTheAncient/Archipelago/releases/tag/Tracker_v0.2.32).
