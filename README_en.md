# Seraph Achievements

[简体中文](README.md) · [Changelog](CHANGELOG.md) · [Asset credits](ASSET-CREDITS.md) · [Copyright](LICENSE)

Press **L** to see your survival statistics and achievement journal side by side. The journal covers 240 achievements in 13 chapters, from picking up flint to driving a locomotive. Your enabled mods and the world’s lore setting determine which entries appear. You can play with just the base game.

[Browse achievements by chapter](docs/achievements_en.md) · [View the table sorted by mod ID (CSV)](docs/achievements.csv)

## Installation

Requires Vintage Story 1.22.3 or later. Place `vssamod-26.12.0.zip` in the `Mods` folder of your game data directory. Leave it zipped and remove any previous copy of the mod. In multiplayer, the server and every client need the same version.

## Using the journal

- **Survival Statistics** on the left shows time played in survival, travel, gathering, building and combat. Scroll down for a breakdown by category.
- **Achievements** on the right lets you search by title, requirement, chapter or mod. Separate terms with spaces to match them all. You can mix English and Simplified Chinese, as in `sharp 燧石`. Select an entry to see its progress, requirement and source.
- **New achievements** appear in the lower right and in chat. Click a notification or a linked title to jump to the entry. Hold **Alt** to release the mouse if needed.

The game displays items and blocks loaded in the current world. Activities such as walking and reading use representative items. When several items qualify, the icon shows one example. Check the written requirement for the full list of options. The final achievement counts only the other entries available in your world.

## Save data

Each world stores individual players’ achievement progress under `vssamod:journal`. Survival statistics accumulate per player across worlds sharing the same server data directory. Back up both the world save and `ModConfig/vssamod-lifetime-stats.json` when moving your data.

## Building from source

Use PowerShell 7 and the .NET 10 SDK in the repository root. Set `VS_GAME` to the installation folder containing `VintagestoryAPI.dll`. Release builds use the minimum supported version, 1.22.3.

```powershell
$env:VS_GAME = 'D:\MVL\Release\1.22.3'
./build.ps1
dotnet run --project tests/Rules.Tests -c Release
dotnet run --project tests/Gui.Tests -c Release -- artifacts/vssamod-26.12.0.zip
```

The build script writes the ZIP to `artifacts/`. Installation is manual.

© 2026 HansJack. An unofficial fan-made mod. All rights reserved for original work.
