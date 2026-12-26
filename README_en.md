# Seraph Achievements

[简体中文](README.md) · [Changelog](CHANGELOG.md) · [Asset credits](ASSET-CREDITS.md)

A Vintage Story mod by HansJack. Mod ID `vssamod`, version `26.12.8`. Journal controls, statistics and notifications support English and Simplified Chinese. Achievement titles and descriptions are currently in Chinese.

## Installation and play

Place `vssamod-26.12.8.zip` in the game data directory's `Mods` folder. Multiplayer requires the same version on the server and clients. The minimum declared game version is 1.22.7. Development uses 1.22.8.

Press **L** in a world. Scroll through the cards on the left and select one to see its requirements, progress, flavor text and source. Search by title, condition, flavor text, chapter, branch, achievement ID, mod ID or mod name. Separate terms with spaces to require every term.

The catalog spans 13 chapters, 80 branches and 240 achievements, covering the base game and 152 mods in the reference pack. Every achievement has its own illustration. Titles use varied forms, including short phrases, questions, conversational lines and idioms. Optional mods can be installed individually. Enabled client and server mods and the world's lore setting determine which entries appear. The final milestone counts only the other active achievements.

Press **L** to open two side-by-side windows in the game's native style. The left window tracks each player's survival time, days experienced, walking, swimming and riding distance, furthest distance from spawn, highest and deepest points, blocks placed and mined, interactions, creatures defeated, deaths, rides and lore discoveries across worlds. The server stores these statistics in its mod configuration. Creative mode is excluded.

Rail challenges cover track, engines, rolling stock, signals and tools. Acquisition goals check inventory, so traded or found items count. For utility mods, follow the activity described on the card. Replace the old package on both sides when upgrading. Existing unlocks retain their original IDs.

Unlocks appear in the lower right with an icon, title and condition. Up to three cards appear at once, with the rest queued in order. Each stays fully visible for five seconds, then fades over half a second. Each batch plays the game's tutorial success sound once. Hold **Alt** if the mouse is locked and left-click a card to open the journal, clear the search and jump to that achievement.

Achievements unlocked together share one chat message. Click any title to open its journal entry and see the requirements. The server saves progress per player in the world's `vssamod:journal` mod data. Syncing existing progress does not replay chat messages, notifications or sounds.

## Build and verify

Use PowerShell 7, an SDK targeting .NET 10 and a local game installation. Run these commands from the repository root, adjusting the game path as needed.

```powershell
$env:VS_GAME = 'D:\MVL\Release\1.22.8'
dotnet build SeraphAchievements.slnx -c Release
dotnet run --project tests/Rules.Tests -c Release
dotnet run --project tests/Gui.Tests -c Release
./build.ps1
```

For packaging alone, run `./build.ps1 -VsGamePath $env:VS_GAME`. The script uses existing PNGs and writes `artifacts/vssamod-26.12.8.zip` without deploying it.

- `src/` contains the client, server, protocol and [catalog](src/achievements.txt).
- `assets/vssamod/` contains the runtime language files and icons.
- `icons/` and `scripts/` contain the [artwork and tooling](icons/README.md).
- `tests/` contains the rule checks, native list checks and test server registry exporter.

Run `python -X utf8 scripts/coverage.py <mod-zip-directory>` to compare the reference pack with the catalog and write `artifacts/achievements.csv`. The script skips this mod. For item and entity checks, load `tests/RegistryProbe/bin/Release/net10.0/RegistryProbe.dll` on an isolated test server and pass its generated `check` directory as the second argument.

## License

Copyright (c) 2026 HansJack. All rights reserved. HansJack's original code and documentation may not be redistributed without prior written permission. Artwork, game assets and third-party materials remain subject to their respective rights and notices. Review the [asset credits](ASSET-CREDITS.md) and [source index](THIRD-PARTY-NOTICES/SOURCES.txt).
