# EnergyLink preview for 0.5.3

Use the preview APWorld when generating the room and the matching preview mod to play. The 0.5.3 tracker still works. With the game closed, update both the plugin and the helper. The preview keeps the 0.5.3 version number.

EnergyLink is on by default for new rooms. Set `energy_link: false` under `The Universim:` before generation to disable all transfers for your slot. The setting is independent of pacing.

Open **F6 > EnergyLink** to pause or resume sharing. Automatic reconnects keep your choice. Older rooms without this setting start with sharing off and allow manual opt-in. Everyone on the same AP team shares one pool, even across games.

You need a finished, active battery with water and at least one real generator output on this planet. Imported power cannot earn the electricity goal.

| Combined eligible battery charge | Action |
| --- | --- |
| Above 80% | Give the team the surplus above 80%. |
| 20% to 80% | Keep your charge. |
| Below 20% | Request enough to reach 20%, subject to available team power. |

The whole town shares a limit of 100 units every 10 real seconds. One unit is 1 MJ. The panel shows battery charge and the last confirmed transfer. The team pool can be empty. Sharing pauses when the simulation pauses.

A confirmed withdrawal waits for battery space. Fractional units carry over during the session. Leaving a session can discard undelivered charge. If a transfer times out, sharing switches off. The client never retries an uncertain transfer because the server may already have processed it.

This is a local preview. Keep the regular ZIP handy for switching back.
