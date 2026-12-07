# Progression maps (`Data/<game>.logic.json`), format 1

One JSON file per game, embedded in Spyro.Editor.Core (`LogicMap.Load("spyro1" | "spyro2" | "yotd")`), read by
`LogicMap.Parse`, checked by `LogicMap.Problems()` and played by `LogicChecker.Check`. Comments (`//`) and trailing commas
are allowed. Every entry may carry `"evidence"`: where the fact comes from (a disc offset or table, code address, an
emulator observation, a dialog line), or `"guessed"` (from knowledge of the game, not measured yet).

```jsonc
{
  "format": 1,
  "game": "spyro2",                       // spyro1 | spyro2 | yotd
  "name": "Spyro 2: Ripto's Rage! (USA)",
  "start": "glimmer.start",               // the region a New Game starts in
  "startWith": { "glide": 1, "flame": 1 }, // abilities Spyro has from the start (items)
  "payments": { "reduceGems": true, "evidence": "…" },
  "items":   [ { "id": "orb", "name": "orbs", "total": 64, "evidence": "…" } ],
  "regions": [ { "id": "summerforest.start", "level": "summerforest", "name": "Summer Forest, where Spyro arrives" } ],
  "connections": [
    { "id": "sf>glimmer", "from": "summerforest.start", "to": "glimmer.start", "kind": "doorway", "twoWay": true,
      "needs": null, "name": "Glimmer's doorway" }
  ],
  "locations": [
    { "id": "glimmer.talisman", "region": "glimmer.end", "kind": "talisman", "gives": { "talisman": 1 },
      "needs": null, "name": "Glimmer's talisman", "task": "reach the end", "reliesOn": ["Twitchy at the end"] }
  ],
  "costs": [
    { "id": "sf.moneybags.swim", "region": "summerforest.start", "gems": 500, "gives": { "swim": 1 },
      "needs": null, "who": "Moneybags", "name": "learn to swim underwater" }
  ],
  "cutscenes": [
    { "id": "sf.talisman-door", "name": "The talisman door opens", "level": "summerforest",
      "trigger": "Elora, with 6 talismans", "opens": ["sf>crush"], "changes": "the door's doors swing open",
      "reliesOn": ["the door object", "Elora"], "ifMoved": "…", "handling": "keep-and-move" }
  ],
  "goal": "ending",                       // the id of the goal that means "finished" (or a goal object)
  "goals": [ { "id": "ending", "name": "Ripto beaten", "needs": { "event": "ripto_beaten" } } ],
  "notes": [ "…" ]
}
```

## Entries

- **regions**: `id` (unique; by convention `<level>.<place>`), `level` (the level key: lower case, no spaces or
  punctuation, as `RandomGameSlots` / `Spyro2Levels` name them), `name` (plain words).
- **connections**: `from`, `to` (region ids), `needs` (below), `twoWay` (true: walked both ways; doorways are two-way
  because Exit Level takes Spyro back), optional `id` (default `"<from>><to>"`; random levels give a gate new needs by
  it), `kind` (doorway, portal, path, bridge, wall, ladder, whirlwind, door, boss-door, balloon, star-pad), `name`.
- **locations**: `id` (unique among locations and costs), `region`, `gives` (`{"item": count}`; gems are the item
  `"gem"` with their value: `{"gem": 25}`; an event is an item too: `{"crush_beaten": 1}`), `needs`, `kind` (gems,
  dragon, egg, orb, talisman, key, chest, ability, event, boss), `name`, `task` (what Spyro does), `reliesOn` (what it
  depends on in the ground and the objects: a race path, a ladder, switches, a person).
- **costs**: gem payments (Moneybags): `id`, `region`, `gems` (the price), `gives` (what paying opens: an item or an
  event the connections/locations need), `needs` (besides the gems), `who`, `name`. A price is compared with the gems
  **in hand**; `payments.reduceGems` says whether paying takes gems from that count (Spyro 2: yes; the levels' own counts,
  100% and Dragon Shores' gate count found gems and do not go down).
- **cutscenes**: `id`, `name`, `level`, `trigger` (what starts it), `opens` (connection ids or events it opens),
  `changes` (what it changes, in words), `reliesOn` (camera path, objects, ground pieces it needs), `ifMoved` (what
  happens when those move or are gone), `handling`: `keep-and-move` (move the scene with its gate), `keep-ground` (keep
  the original ground piece it needs), `skip-open-same` (skip it and open the gate on the same condition), `keep` (it
  relies on nothing a random level changes).
- **goals**: `id`, `name`, `needs`. `goal` names the one that means the game is finished (each boss, 100% … are more).

## Needs

A need is JSON; nothing (missing, `null`, `true`, `{}`) needs nothing; `false` never opens.

| need | meaning |
|---|---|
| `{"all": [n1, n2]}` | every one (a bare list `[n1, n2]` means the same) |
| `{"any": [n1, n2]}` | at least one |
| `{"item": "climb"}` | has the item (an ability, a key, an event); `{"item": "key", "n": 2}` at least 2 |
| `{"event": "crush_beaten"}` | the event happened (events are items given by locations) |
| `{"count": {"item": "talisman", "n": 6}}` | at least 6 of the item; `{"count": {"items": ["a", "b"], "n": 6}}` sums several |
| `{"gems": 400}` | at least 400 gems in hand (found, less what was paid when `payments.reduceGems`) |
| `{"gemsFound": 8000}` | at least 8,000 gems found, whatever was paid |
| `{"reach": "region.id"}` | Spyro can reach that region |
| `{"never": "why"}` | can never be done (a task that no longer works; used by random-level plans) |

An object has one need key (plus `"note"` for words, ignored). Item and event names are free text; `Problems()` reports
any need for an item that nothing gives.

## The checker (`LogicChecker.Check(map, options)`)

Starts with `startWith`, reaches every region the open ways lead to, gets every location there whose needs are met (one
**sphere**), and repeats; when nothing more can be got it pays one price whose needs are met and whose gems are in hand
(first one that opens something at once: a shut way out of a reached region or a thing in one; then one that anything still shut needs; then the cheapest; then the first listed). It
stops when nothing changes. The result: `Finishable` (the `goal` is met), each goal met or not and at which step, the
blocks (ways still shut, things not got, prices not paid, regions nothing leads to, each with what is missing), and the
steps (a route a player could follow). Deterministic: the same map gives the same result. Options: `PayOnlyWhenStuck`
(default true), `NeverPay`, `Skip`.

## Plugging in a random level (`LogicMap.WithLevel(plan)`)

`LogicLevelPlan(level, entry)` with its own regions, connections, locations (and costs, or `KeepCosts` to keep the
level's Moneybags as a new ground keeps its standing objects). The level's old regions, locations and inner
connections go; ways into the level lead to the entry (or to a region of the same id the plan keeps), ways out leave
from `Exit` (default the entry); `Gates` gives a way new needs by its key. When the map's `start` lies in the level, the start becomes the plan's entry; a `reach` need for one of the level's old regions asks for the plan's region of that id, else its entry. `LogicLevelPlan.FromReach(LogicReach)` makes
a plan from a random level's reachability: groups of things got the same way, `How` = "foot", "never" (with `Why`) or
the ability/item needed ("glide", "swim", "climb", "headbash"), or any `Needs`.

## Random games (`RandomGameLogic`, shared by the three tabs)

`RandomGameLogic.cs` is what each tab's Random Game uses; a tab adds only its own side (Spyro the Dragon's is
`RandomGameLogicSpyro1.cs`: `Spyro1RandomGameLogic`, `Spyro1Carry`).

1. **Build.** `RandomGameLogic.Build(original, plans, adjust, host, seed)` → `RandomGameLogicGame(Baseline, Map, Remade)`:
   `Map` is the shipped map with each remade place's `LogicLevelPlan` plugged in (`WithLevel`), `Baseline` the game without
   random levels. `adjust` is the tab's own change of a map, applied to both and free to read the map it is given (Spyro the
   Dragon: the doorway to Gnasty's Loot asks for every dragon, egg and orb the map holds, as Create BIN writes the totals).
   A plan comes from the place's **real contents** (what stands in it, what Spyro can reach: `LogicLevelPlan.FromReach`).
2. **Check.** `RandomGameLogic.Check(game, rules)` → `RandomGameLogicVerdict`: what the baseline reaches is what the random
   game must reach: the map's `goal`, the `rules.Goals` (Spyro the Dragon: the five bosses) and, with `EveryLevel`, every
   level (`MayMiss` excepted). `Finishable`; `Problems` (kind `way` | `level` | `goal`, each in plain words: "CRAY's balloon
   from Beast Makers to Dream Weavers needs 50 dragons; only 47 can be reached before it.", "So … cannot be reached.",
   "Gnasty Gnorc beaten (the ending) can never happen: nothing in the game gives it any more (Gnasty Gnorc made anew).");
   `Offending`: the remade levels the problems are laid to, most to blame first (a way's need: the levels that give less of
   what it asks than the game's own did, `Shortfalls`; a way that can never open: the remade level it belongs to; a goal
   nothing gives: the level whose own gave it); `Line` ("This game can be finished: the 5 bosses and the ending (…) reached
   in N steps; every level can be reached (35 levels).") or `Refusal` ("This game cannot be finished. …"). A whole check is
   about a millisecond.
3. **Fix.** `RandomGameLogic.FixAsync(host, rules, tries = 2)` with the tab's `IRandomGameLogicHost` (`Logic()`: the game
   as it stands; three steps, each returning what it did in words or null): (1) `MoveCollectiblesAsync` (treasure, orbs,
   eggs, a locked chest with its key, by the tab's rules), (2) `RemakeAsync(level, attempt)` for each offending level,
   `tries` other seeds, (3) `KeepOriginalAsync(level)`. Stops as soon as the game can be finished →
   `RandomGameLogicOutcome(Verdict, Done)`; `Words` is the line with what was changed, or the refusal.
4. **Route.** `RandomGameRoute.From(verdict, done)` → `Save(projectRoot)`: `random-game-route.json` (Spyro 2
   `random-game-route-spyro2.json`, Year of the Dragon `random-game-route-yotd.json`; `PathFor(root, host)`): `finishable`,
   `line`, `steps`, `remade`, `problems`, `fixed`, `goals` (each met at which step, `required`), `route` (each step: `words`,
   `reach` region names, `levels` newly reached, `got` (id, name, kind, level, gives), `paid`, gems, `has`).

Spyro the Dragon (`Spyro1RandomGameLogic`): a place is `Spyro1LogicPlace` (treasure, dragons, egg thieves' eggs, Year of
the Dragon eggs, orbs, locked chest with key, a homeworld's doorways and balloonist) `FromRecord` (random-game.json),
`FromPlan` or `FromScene` (a saved level as Create BIN takes it, counted from its objects); everything in it is got on foot
(Random objects places on the walk). Rules: the ending, the five bosses and every level. Carry rule (`Spyro1Carry`): what a
full place cannot hold goes to a later place of its own world only; what is left goes to its world's or an earlier
world's places (`Takers`), never a later one.

## Changes

- Format 1 (2026-11-22): first version.
- 2026-11-22 (format unchanged): the checker pays a price that opens something at once before the cheapest; `WithLevel` moves the start and `reach` needs with the level.
- 2026-11-22 (format unchanged): `RandomGameLogic` (build, check, fix loop, route file) for the tabs' Random Games.
