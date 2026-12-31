# EnergyLink preview for 0.5.3

Use the regular 0.5.3 APWorld and tracker. Install the preview ZIP like the normal mod with the game closed. Replace the plugin and helper together. The preview keeps the 0.5.3 version number.

After connecting and loading a planet, open **F6 > EnergyLink** and switch **Automatic sharing** on. It starts off each session. Everyone on the same AP team shares one pool, even across games.

You need a finished, active battery with water and at least one real generator output on this planet. Imported power cannot earn the electricity goal.

| Combined eligible battery charge | Action |
| --- | --- |
| Above 80% | Give the team the surplus above 80%. |
| 20% to 80% | Keep your charge. |
| Below 20% | Request enough to reach 20%, subject to available team power. |

The whole town shares a limit of 100 units every 10 real seconds. One unit is 1 MJ. The panel shows battery charge and the last confirmed transfer. The team pool can be empty. Sharing pauses when the simulation pauses.

A confirmed withdrawal waits for battery space. Fractional units carry over during the session. Leaving a session can discard undelivered charge. If a transfer times out, sharing switches off. The client never retries an uncertain transfer because the server may already have processed it.

This is a local preview. Keep the regular ZIP handy for switching back.
