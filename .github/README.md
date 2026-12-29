# Spyro Multi-Editor

**Current release: Spyro Multi-Editor 2.1.2.** Download it from this repository's
[Releases](https://github.com/monty19933-hub/SpyroMultiEditor/releases): `SpyroMultiEditor-V2.1.2-osx-arm64.zip`
for an Apple Silicon Mac, `SpyroMultiEditor-V2.1.2-win-x64.zip` for Windows x64. Spyro Multi-Editor 2.1.1 and earlier
offer it under **Check for Updates**.

**New in 2.1.2** — two repairs for Year of the Dragon: a built game could stop as Spyro came into a level after
another one, and a level's colours could turn into garbage while our own words stood on the screen. Press
**Create BIN** again for a game built with 2.1.1.

**New in 2.1.1** — **Play as Ripto** in all three games, with red lightning from his scepter; Hunter swings his bow and
Ripto slams his scepter instead of only running into things. The people of made levels in Spyro 2 and Year of the
Dragon **ask you for help** and pay with an orb or an egg. Random games of Year of the Dragon made with an earlier
version should be made again: a fault that could spoil a save is mended.
[Read the release notes](docs/multi-editor/CHANGELOG.md).

Spyro Multi-Editor is [Spyro Editor](https://github.com/monty19933-hub/Spyro1Editor), the level editor for the
PlayStation game *Spyro the Dragon*, for all three games. It has everything Spyro Editor 2.6 has, and adds:

- a **Spyro 2: Ripto's Rage!** tab and a **Spyro: Year of the Dragon** tab, laid out like Spyro the Dragon's: open
  every level of your disc, move, copy and remove its objects, give a level a new ground, place random objects, and
  build a playable game with **Create BIN**;
- **crossovers** between all three games: each game's objects, collectibles (counted by the host's inventory,
  Guidebook or Atlas), songs, skies and levels in the other two;
- **Random Game** on every tab: one seed makes the whole game anew (with **Everything new**, entirely new levels and
  homeworlds on Spyro 2 and Year of the Dragon), with checks for reachable rewards and return routes;
- **swimming** in levels brought from Spyro 2 and Year of the Dragon and in random levels, with Spyro 2's own swims
  and clear water;
- **Spyro's look**: Spyro 2's own Spyro in the whole game, with Spyro 2's animations in step with every move
  (swimming, the hover and flying too);
- the games' **own buildings, trees, rocks and bridges** in random levels;
- **brand-new songs** in nine moods, made from single sounds in the games' own music;
- **Play as Hunter or Ripto** in all three games, with their own moves, weapons and life counter;
- **skill points** in every level of Spyro the Dragon, and Sparx points to treasure there;
- supercharge tracks, power-ups, power shrines and fly-ins on every tab.

The [CHANGELOG](https://github.com/monty19933-hub/SpyroMultiEditor/blob/main/docs/multi-editor/CHANGELOG.md) lists all of it. What it adds is newer and less played than the rest,
so keep copies of work you care about.

## A separate app from Spyro Editor

Spyro Multi-Editor installs beside Spyro Editor and shares nothing with it:

| | Spyro Multi-Editor | Spyro Editor |
|---|---|---|
| Mac app | `Spyro Multi-Editor.app` (`local.spyro.multieditor`) | `Spyro Editor.app` (`local.spyro.editor`) |
| Windows | `Launch Spyro Multi-Editor.bat` | `Launch Spyro Editor.bat` |
| Projects | `Documents/Spyro Multi-Editor/Projects` | `Documents/Spyro Editor/Projects` |
| Settings, backups (Mac) | `~/Library/Application Support/Spyro Multi-Editor` | `~/Library/Application Support/Spyro Editor` |
| Settings, backups (Windows) | `%LOCALAPPDATA%\Spyro Multi-Editor` | `%LOCALAPPDATA%\Spyro Editor` |
| Logs (Mac) | `~/Library/Logs/Spyro Multi-Editor` | `~/Library/Logs/Spyro Editor` |
| Updates from | this repository (`SpyroMultiEditor`) | `Spyro1Editor` |

Spyro Multi-Editor keeps its own projects so that it can never change a project into something Spyro Editor
cannot read: it never opens a project kept in Spyro Editor's folders.

### Bringing a Spyro Editor project over

Choose **☰ → Copy a Spyro Editor Project In…** (the editor also offers it at the top of the window while it has no
project with work in it). It lists the projects in `Documents/Spyro Editor/Projects`, or choose another folder, and
copies the one you pick into Spyro Multi-Editor as a new project, with its saved changes, its chosen game and what was
read from the disc.

- The Spyro Editor project is only read: it is not changed, moved or locked, and Spyro Editor goes on using it.
- A name Spyro Multi-Editor already has a project under is refused: a copy never replaces a project.
- The games the project made (its `output` folder, often several GB) stay where they are unless you tick
  **Also copy the games it made**.
- A copy that fails, or a project that changes while it is copied (Spyro Editor saving it), leaves nothing behind.
- A project changed in Spyro Multi-Editor is not meant to go back to Spyro Editor.

## The discs it uses

Your own disc images, which the editor only reads (it never changes them, and this repository and its releases contain
no game data):

- *Spyro the Dragon* (USA): needed.
- *Spyro 2: Ripto's Rage!* (USA): for the Spyro 2 tab and everything from Spyro 2 (choose it on the Spyro 2 tab).
- *Spyro: Year of the Dragon* (USA, Rev 1): for the Year of the Dragon tab and everything from Year of the Dragon.
- *Spyro the Dragon* (Japan): for dragonfly eggs and signs.
- *Crash Bandicoot: Warped* (USA): for Crash's boxes and enemies and Play as Crash.

## Updates

**Check for Updates** reads only this repository's releases, named "Spyro Multi-Editor X.Y" (tags `vX.Y`, normal
releases rather than pre-releases), and accepts a package only when its name, manifest, changelog, app and SHA-256
digest all say Spyro Multi-Editor and agree. Spyro Editor never offers a Spyro Multi-Editor release, and Spyro
Multi-Editor never offers a Spyro Editor one. Before downloading, the editor makes a verified snapshot of your project;
a downloaded update is installed by hand.

## Opening it

- **Mac (Apple Silicon):** unzip and open `Spyro Multi-Editor.app`. If macOS blocks the first launch, see
  `MACOS-OPEN-INSTRUCTIONS.txt` in the download. macOS asks once whether the editor may use your Documents folder;
  choose Allow.
- **Windows x64:** unzip and open `Launch Spyro Multi-Editor.bat`.

The full guide is `support/docs/release-user-guide.md` in the download
([source](https://github.com/monty19933-hub/SpyroMultiEditor/blob/main/docs/multi-editor/release-user-guide.md)); what is supported and verified is in
`support/docs/known-limitations.md` ([source](https://github.com/monty19933-hub/SpyroMultiEditor/blob/main/docs/multi-editor/known-limitations.md)).

## Building from source

This repository is the same code as Spyro Editor; a build-time switch makes the Multi-Editor:

```sh
dotnet build src/Spyro.Editor.App/Spyro.Editor.App.csproj -c Release -p:SpyroProduct=MultiEditor
SPYRO_EDITOR_MAC_BUILD_MODE=signed-only DIST_DIR=<folder> tools/Build-SpyroMultiEditorRelease.sh SpyroMultiEditor-V2.1.2
SPYRO_EDITOR_ALLOW_UNNOTARIZED=1 DIST_DIR=<folder> tools/Verify-SpyroMultiEditorRelease.sh SpyroMultiEditor-V2.1.2
```

Without `-p:SpyroProduct=MultiEditor` the same code builds Spyro Editor. Every name, folder and repository of each app
is in `src/Spyro.Editor.Core/Product/ProductIdentity.cs` (and `tools/ReleaseProduct.sh` for the release scripts); the
Multi-Editor's version is `MultiEditorReleaseVersion` in `src/Spyro.Editor.App/Spyro.Editor.App.csproj`.
`python3 tools/Run-SpyroEditorRegression.py --build-all` (Python 3.11 or newer) runs the source-free regression gate.
