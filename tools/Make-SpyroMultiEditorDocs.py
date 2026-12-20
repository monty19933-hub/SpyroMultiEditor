#!/usr/bin/env python3
"""Spyro Multi-Editor's packaged user guide and limitations, made from Spyro Editor's.

docs/multi-editor/release-user-guide.md   <- docs/public-user-guide.md        (packaged as support/docs/release-user-guide.md)
docs/multi-editor/known-limitations.md    <- docs/public-known-limitations.md (packaged as support/docs/known-limitations.md)

The shared documents describe every feature; the Multi-Editor's copies get its own heading, an opening section on
what makes it a separate app (its folders, copying a Spyro Editor project in, its updates, the discs it uses) and
its own names wherever the shared text names Spyro Editor's app, launcher or folders. Every replacement must find
its text exactly once, so a change to the shared documents that would leave a wrong name stops here instead.

  tools/Make-SpyroMultiEditorDocs.py           write both files
  tools/Make-SpyroMultiEditorDocs.py --check   exit 1 if either file is not what would be written (the build runs this)
"""
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PROJECT = ROOT / "src/Spyro.Editor.App/Spyro.Editor.App.csproj"
OUT = ROOT / "docs/multi-editor"


def project_value(name):
    for group in ET.parse(PROJECT).getroot().findall("PropertyGroup"):
        node = group.find(name)
        if node is not None and node.text and "$(" not in node.text:
            return node.text.strip()
    raise SystemExit(f"{PROJECT} has no {name}.")


VERSION = project_value("MultiEditorReleaseVersion")
INTERNAL = project_value("MultiEditorVersion")
NAME = f"Spyro Multi-Editor {VERSION}"
BASE = "Spyro Editor 2.6"

ABOUT = f"""## Spyro Multi-Editor and Spyro Editor

{NAME} is a separate app from Spyro Editor:

- **Its own app.** **Spyro Multi-Editor.app** on a Mac (bundle `local.spyro.multieditor`),
  **Launch Spyro Multi-Editor.bat** on Windows. It can be installed beside Spyro Editor;
  neither replaces the other.
- **Its own folders.** Projects in `Documents/Spyro Multi-Editor/Projects`; settings, update
  downloads and backups in `~/Library/Application Support/Spyro Multi-Editor` (Windows:
  `%LOCALAPPDATA%\\Spyro Multi-Editor`); logs in `~/Library/Logs/Spyro Multi-Editor`. It never
  opens a project kept in Spyro Editor's folders, so it can never change a project into
  something Spyro Editor cannot read.
- **Copying a Spyro Editor project in.** **☰ → Copy a Spyro Editor Project In…** lists the
  projects in `Documents/Spyro Editor/Projects` (or **Choose Another Folder…**) and copies
  the one you pick into the Multi-Editor as a new project, with its saved changes, its chosen
  game and what was read from the disc. The Spyro Editor project is only read: it is not
  changed, moved or locked, and Spyro Editor goes on using it. A name the Multi-Editor already
  has a project under is refused. The games it made stay where they are unless you tick
  **Also copy the games it made**. While the Multi-Editor has no project with work in it, a bar
  at the top of the window offers the same.
- **Its own game files.** **Create BIN** names the Spyro the Dragon games it makes after the
  Multi-Editor: `Spyro Multi-Editor - All Saved Edits.cue` (and `.bin`), or
  `Spyro Multi-Editor - Authored Level.cue` for a game with levels of your own, in the project's
  `output` folder. Before 1.0.1 they were called `Spyro Editor - …`; a project that still has one
  keeps it until the next Create BIN makes the new one in its place.
- **Its own updates.** **Check for Updates** reads only the releases of
  `github.com/monty19933-hub/SpyroMultiEditor` ("Spyro Multi-Editor X.Y"). Spyro Editor never
  offers the Multi-Editor, and the Multi-Editor never offers a Spyro Editor release.
- **The discs it uses**, all your own and only read: *Spyro the Dragon* (USA), needed; *Spyro 2:
  Ripto's Rage!* (USA) for the Spyro 2 tab and everything that comes from Spyro 2; *Spyro: Year of
  the Dragon* (USA, Rev 1) for the Year of the Dragon tab and everything that comes from Year of
  the Dragon; *Spyro the Dragon* (Japan) for dragonfly eggs and signs; *Crash Bandicoot: Warped*
  (USA) for Crash's boxes and enemies and Play as Crash.

Everything below is the same as in Spyro Editor (version numbers in it are Spyro Editor's:
{NAME} has everything of {BASE}), except where it names the Multi-Editor's own app and folders.

"""

GUIDE_INTRO = f"""# {NAME}

Internal build: `{INTERNAL}`.

Spyro Multi-Editor changes the levels of the original PlayStation games *Spyro the Dragon*
(USA), *Spyro 2: Ripto's Rage!* (USA) and *Spyro: Year of the Dragon* (USA) and builds new,
playable copies of the games from your changes. It is Spyro Editor for all three games:
everything {BASE} does, plus the Spyro 2 and Year of the Dragon tabs, objects, collectibles,
songs, skies and levels carried between the three games, Random Game on every tab, swimming,
Spyro 2's Spyro and the games' own buildings, trees and rocks in random levels. It never writes
to your own disc images, and it does not include any game.

## Randomizing a campaign

Open **Create → Random Game** and choose the stages to replace. Use **Choose sources** to mix gems, scenery, enemies,
music, level types, terrain and collectibles from the games you have loaded. **Chaos** enables every available source.
For a repeatable result, keep the same version, discs, selected stages, seed, difficulty and source settings.

Choose **Fit encounters** under size for more room around busy fights. After generation, expand **Campaign
settings and sources** to check the requested mix. **Check levels** shows stages to inspect, including unverified
side paths. **Copy report** includes every row, even when the list is filtered.

## Comparing individual levels

Use **Enlarge** and the map switches to see side trips, climbs and floor height. Diamonds suggest reward locations
and arrows point uphill. Lighter ground is higher in the height view. Use **Previous seed** and **Next seed** to
compare layouts with the current settings.

In Year of the Dragon, if a layout fails its checks, **Find a Fit** tries up to four more seeds with your settings.
Review the map before choosing **Make Level**. You can change your choices or cancel at any time.

Generate a fresh layout to get the new placement rules. If **Create BIN** flags a reward, move it to reachable ground
or try a different layout. Check the return trip, side areas and guidebook totals in the exported game.

"""

GUIDE_REPLACEMENTS = [
    ("1. Open **Spyro Editor.app** on an Apple Silicon Mac, or **Launch Spyro Editor.bat**",
     "1. Open **Spyro Multi-Editor.app** on an Apple Silicon Mac, or **Launch Spyro Multi-Editor.bat**"),
    ("`Documents/Spyro Editor`), so replacing the app with a newer one keeps your work.",
     "`Documents/Spyro Multi-Editor`, apart from Spyro Editor's), so replacing the app with a newer one keeps your work."),
    ("On a Mac, macOS asks once whether Spyro Editor may use your Documents folder;",
     "On a Mac, macOS asks once whether Spyro Multi-Editor may use your Documents folder;"),
    ("**Open Created\n  Level…**, **Start Blank",
     "**Open Created\n  Level…**, **Copy a Spyro Editor Project In…**, **Start Blank"),
    ("(for the usual project: Documents › Spyro Editor › Old projects)",
     "(for the usual project: Documents › Spyro Multi-Editor › Old projects)"),
]

LIMITATIONS_INTRO = f"""# {NAME} — supported scope and limitations

- The route checker uses collision and collectible data to estimate what Spyro can reach. Test scripted missions,
  enemy encounters, save and reload, and optional areas in the game before sharing a randomized campaign.
- {NAME} is made from Spyro Editor's code: it has everything of {BASE}, and what
  it adds (the Spyro 2 and Year of the Dragon tabs, crossovers between the three games,
  Random Game on every tab, swimming, Spyro 2's Spyro, the games' own buildings, trees and
  rocks) is newer and less played than the rest. Keep copies of work you care about.
- It keeps its own projects (`Documents/Spyro Multi-Editor/Projects`) and settings, and never
  opens a project in Spyro Editor's folders. **☰ → Copy a Spyro Editor Project In…** copies one
  in; the copy leaves out Spyro Editor's own files in the project, the compiled stages Create
  BIN rebuilds and (unless asked) the games it made, and it is refused while the Spyro Editor
  project changes under it (close Spyro Editor first). A project copied in and changed here is
  not meant to go back to Spyro Editor.
- Its updates come only from `github.com/monty19933-hub/SpyroMultiEditor`. Automatic
  replacement of the app is not offered (as in Spyro Editor): a downloaded update is installed
  by hand.
- The notes below are Spyro Editor's and hold for the Multi-Editor too; the version numbers in
  them are Spyro Editor's.

"""


def make_guide(text):
    start = text.index("## The short version")
    body = text[start:]
    for old, new in GUIDE_REPLACEMENTS:
        if body.count(old) != 1:
            raise SystemExit(f"docs/public-user-guide.md: expected exactly one {old!r} (found {body.count(old)}); update {Path(__file__).name}.")
        body = body.replace(old, new)
    for left in ("Spyro Editor.app", "Launch Spyro Editor.bat", "`Documents/Spyro Editor`", "› Spyro Editor ›"):
        if left in body:
            raise SystemExit(f"docs/public-user-guide.md: {left!r} would be left in the Multi-Editor's guide; update {Path(__file__).name}.")
    return GUIDE_INTRO + ABOUT + body


def make_limitations(text):
    first, _, rest = text.partition("\n")
    if not first.startswith("# Spyro Editor ") or "supported scope and limitations" not in first:
        raise SystemExit("docs/public-known-limitations.md: its first line is not the expected heading.")
    rest = rest.lstrip("\n")
    for left in ("Spyro Editor.app", "Launch Spyro Editor.bat", "`Documents/Spyro Editor`"):
        if left in rest:
            raise SystemExit(f"docs/public-known-limitations.md: {left!r} would be left in the Multi-Editor's limitations.")
    return LIMITATIONS_INTRO + rest


def main():
    check = sys.argv[1:] == ["--check"]
    if sys.argv[1:] not in ([], ["--check"]):
        raise SystemExit(__doc__)
    outputs = {
        OUT / "release-user-guide.md": make_guide((ROOT / "docs/public-user-guide.md").read_text(encoding="utf-8")),
        OUT / "known-limitations.md": make_limitations((ROOT / "docs/public-known-limitations.md").read_text(encoding="utf-8")),
    }
    stale = [path for path, text in outputs.items() if not path.exists() or path.read_text(encoding="utf-8") != text]
    if check:
        for path in stale:
            print(f"stale: {path.relative_to(ROOT)}", file=sys.stderr)
        return 1 if stale else 0
    OUT.mkdir(parents=True, exist_ok=True)
    for path, text in outputs.items():
        path.write_text(text, encoding="utf-8")
        print(f"wrote {path.relative_to(ROOT)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
