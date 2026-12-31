# Development

Build the UniversimAP.Host project in Release and place its net8.0 output
in BepInEx/UniversimAP-040, outside the plugins folder. The client needs
.NET 8 for the helper. Keep the APWorld and game client versions together.

- The catalogs are world/the_universim/data/sync.json and rocket.json. The original
  catalog.json and its loader remain as regression fixtures. The live loader
  is SyncRules.Load. The plugin and APWorld validate the digest for the selected goal.
- Run python tools/build_sync.py followed by python tools/build_rocket.py to rebuild both catalogs from the reviewed
  tree and definitions. Keep the tree order stable to preserve location IDs.
- Run python tools/package_sync.py the_universim.apworld to package the world.
- Run python tools/package_tracker.py path/to/original/tracker.apworld path/to/new/tracker.apworld with Universal Tracker 0.2.32. Use the local tracker alongside the game APWorld.
- Set UNIVERSIM_MANAGED_DIR to the installed game's The Universim_Data/Managed
  folder and run dotnet test client -c Release. The plugin outputs to
  client/src/TheUniversim.Archipelago.Plugin/bin/Release/netstandard2.0.
- The older compatibility documents and prototype tests describe original
  development. Use contracts/the-universim-1.1.16.49201.json for this build.
  The version check is deliberately exact. Do not ship game assemblies.
