# Spyro Multi-Editor 1.0.3

## Changes since Spyro Multi-Editor 1.0.2

### Random levels and campaigns

- Use **Choose sources** to mix gems, enemies, scenery, music, level types, terrain and collectibles from the three games. **Chaos** enables all available sources.
- Look for treasure down side paths and on high ledges. These rewards come from the existing gem budget.
- The editor checks the route back from pickups, including jumps, swimming and supercharge tracks. **Create BIN** reports unreachable rewards in saved Spyro 1 levels and rechecks repairs.
- Spyro 1 completion reports now include imported eggs and orbs. Spyro 2 checks required orbs and talismans when a layout replaces a mission. Spyro 3 checks egg identities, sub-area doors and return points.

### Sunny Villa

- Fixed a graphics stall reproduced in Iron Docks on campaign seed 3379. The level can use a larger drawing buffer when memory allows.
- The chase camera follows both runners on the new terrain. Scenery and containers leave more room for the chase and egg hatches.

### Playing the update

- Keep a backup of your project. Regenerate older layouts to use the new placement rules. A seed can produce different placements after updating.
- Use your own game discs. The editor includes no games, BIOS files or saves.
- Automated checks found routes to the full collection goals in the tested campaigns. Play through missions and optional areas before sharing a seed. The checks cannot guarantee every possible layout.

### Downloads

- **Apple silicon Mac** — Extract the entire osx-arm64 ZIP and open **Spyro Multi-Editor.app**. See MACOS-OPEN-INSTRUCTIONS.txt in the package for first-launch help.
- **Windows x64** — Extract the entire win-x64 ZIP and run **Launch Spyro Multi-Editor.bat**.
