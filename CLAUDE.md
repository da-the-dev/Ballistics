# Balistics

The rules shared by all Iron Nest mods are in `../CLAUDE.md`. Setup and commands are in [README.md](README.md), and
the design is in [PLAN.md](PLAN.md).

## Specific to this mod

- Shells fly a real arc, and the game's own artillery computer gives the corrected settings.
- One solver in Core answers every ballistics question. If two instruments disagree, that is a bug.
- The IronNestBallistics mod patches the same methods. If it is loaded, stay off and say so in the log.
- Write our own code. Comparing results with IronNestBallistics is fine; copying its code needs the author's permission.
- No leaderboard scores in Arc or Full mode, and the mod is off in multiplayer.
- `PowderCharge` and the flight-time scale come from the game's shell data and code. Recheck them after a game update.
- Shell mass and drag in `ShellCatalog` are our estimates. The game has no such data.
- The guns are 800 mm but `ShellCatalog` describes 203 mm shells. `Shell.WithAirEffect` turns one into the other.
- The notebook is a copy of the game's calculator manual with our own shapes in it. The design file, with the game's
  models as a backdrop, is `../design/notebook-review.blend`. Never commit it.
- `DeskItem` turns a copy of the manual into something to pick up; the notebook and calculator are two. What a click
  hits is worked out in Core (`CalculatorLayout`, `CardLayout`), from the same numbers the models are built with. The
  calculator's design file is `../design/calculator-review.blend`. Never commit it.
- `tools/models/build.py` models the desk, calculator, holder, peg and the story's blanket. Run `export.py` after changing it. `blanket.py` is written by `../design/blanket/cover.py`, which wraps
  the computer's outline in Blender: `Blender -b -P cover.py -- ../design <folder for renders> <path to blanket.py>`.
  Never commit the design files.
  `MeshFileTests` holds the exported file to `CalculatorLayout`.
- The gunnery report's card slot and drag surface are copies of the multiplayer card desk's, and its hatch and lever
  of the computer's. A card only drops into a slot in its own `slotRefs`, so `ReportUnit` adds ours to every card. The
  slot leaves a card's angle and size as they were, so `ReportUnit` sets both.
- Map positions (`EntityLocation`, `turretBase`, where a shell lands) are local to the map board, one unit to the
  kilometre. The gun scatters each shot, so a perfect card still misses by a little.
- The mod borrows the game's materials and props by name (`Shapes.Surface`, `GameProps`). After a game update, look
  for "Not found in the game" in the log.
- Don't place a borrowed prop by `mesh.bounds`: the game gives the coffee can a box ten metres wide. `GameProps` has
  each prop's middle.
- The guide's sheets and the story's sheet for the computer's clipboard are drawn by `tools/guide/draw.py`. The paper in the game is 0.707 as wide as it is high.
- `Station` copies the artillery computer's `CameraZoneTrigger` and camera. The space it uses has the multiplayer card
  desk in multiplayer, where the mod is off.
- Text in Unity's default font draws nothing here, with no error. Use one of the game's fonts.
- The compiler folded some small methods into their callers, so a patch on them never fires even though calling them
  from a test works. Test through what the player does, such as the Calculate button.
- In the main menu the clipboard is far off screen, so the self-test brings its notes into view to click them.
- A campaign mission is told apart by `MissionManager.CurrentMission`, not its scene: missions 5 to 15 share one.
- The story must not set the game's broken computer or put its card where a save records it (`RepairCard`,
  `Patches.cs`). A test copy shares saves with the real game, so tests that could save patch saving out.
- Test patches with the self-test in [README.md](README.md), on a copy of the game folder.
- The folder is spelled "Balistics". Keep that spelling until the owner decides otherwise.
