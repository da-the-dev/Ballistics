# Ballistics: implementation plan

Curved shell trajectories, with the corrections built into the game's own
artillery computer, and a fair manual method for when that computer is broken.

Environment and toolchain: see `../ModLoader/PLAN.md`. Its M0 comes first.

## Goal

- Shells fly a real arc: gravity, drag, and later wind and Earth rotation.
- The artillery computer handles the arc, so most play needs nothing new.
- When the computer is broken, a firing table still solves the shot. It takes
  more work, with no guessing.

**Not in v1:** multiplayer, BepInEx, new shell types.

## What we know

Read from the game's code (`GameAssembly.dll`) and shell data:

- Elevation 0 to 60 degrees maps to range along a straight line, from 0 to the charge's maximum.
- Charge *n* reaches 5*n* km, charges 1 to 6. So vanilla `elevation = 12 x range / charge`.
- Every shell has the same speed: 0.7 km/s times a smooth curve from 0.3 at charge 1 to 1.0 at charge 6.
- Flight time is range divided by speed.
- A fired shell is a flat animation to a point chosen at launch. Gun range decides that point.
- The game has no wind.

### Hooks

| Purpose | Patched |
|---|---|
| Impact point, marker range, stopwatch range | `GunController.MapElevationToRange`, `SetDesiredRange` |
| Flight time everywhere but the computer | `ShellBlueprint.GetAdjustedShellSpeed` |
| Computer | `ArtilleryComputer.OnCalculateButtonPressed`, through its `minElevation` and `maxElevation` |
| Computer and card flight time | `TimeToTargetCalculator.HandleCalculationSuccess`, `FireMissionCard.ApplyTimeToTarget` |
| Drift | `GunController.FireShell`, `ShellVisual.Initialize`, `ImpactMarkerManager.LateUpdate` |
| Corrected bearing | `FireMissionCard.Apply` |
| Wind in High Command's orders | `Teleprinter.SubmitLines` |
| Leaderboards | `LeaderboardManager.Leaderboard_StartRun`, `Leaderboard_CompleteRun`, `SteamLeaderboardScoreController.SubmitScoreInternal` |

## Design

### 1. One solver, used everywhere

A plain C# library with no Unity references, so it can be unit-tested on the Mac.

    Solve(shell, charge, range, bearing, conditions) -> elevation, bearing, time | unreachable
    Fly(shell, charge, elevation, bearing, conditions) -> range, drift, time

Point-mass model with drag in air that thins with height, integrated numerically.
Muzzle speed is fitted so that each charge can throw 10% past the game's own
maximum range. That keeps existing missions winnable, leaves room for a headwind,
and keeps the firing table easy to interpolate.

Flight times are scaled so that a shot at a charge's maximum range takes as long
as in the base game. The `RealFlightTime` setting turns the scaling off.

Every instrument asks this solver. If the computer, card, stopwatch, marker and
shell ever disagree, that's a bug.

### 2. The extended computer

The existing display shows the arc elevation, corrected for wind and Earth rotation. There are no modes to choose.
The computer needs one extra output, the **corrected bearing**, which is printed on the card. A second odometer on the
computer is not built.

The computer shows corrections, and the player still turns the wheels. Nothing aims for you.

### 3. When the computer is broken

A straight-line formula can't solve an arc, so the player gets a firing table:
a book on the gunnery desk, also written to a text file for printing.

- One page per shell and charge: elevation and time for each range, and what a
  10 m/s headwind and crosswind do.
- Tabs jump to a shell, and pages are dragged over to change charge.
- Steps of 1 km, so the player interpolates.

**Balance rules for a broken-computer mission**

1. Interpolating correctly must land inside the HE blast radius (0.25 km). A unit
   test proves this for every shell, charge and row.
2. Rotation and wind are off in that mission. In the story they stay on, and the player corrects by hand.
3. If playtests still drag, add time or an easier table before weakening the arc.

### 4. Working by hand

A crank calculator and a fire mission worksheet (`HandCard`, `WorksheetText`). The firing tables write a row on it, a
map measurement in the notes gives range and bearing, and a wind wheel gives what to multiply HEAD and CROSS by. The
player does every sum and types the answers, the machine finds the elevation between rows, and the game's printer turns
it into a card of its own. Nothing checks the answers.

The game's clipboard is the right page of a hand book (`HandBook`), with the worksheet on the left. The clipboard's own
object and animations stay, so notes and printed cards work as before. At the desk the book and the calculator don't
both fit, so the cursor picks which one is forward (`DeskFocus`). The book can also lie on the map station. The mock-ups are in `../design/worksheet`. The design was agreed on a Blender model (`../design/calculator-review.blend`). A gunnery
guide drawn in the manuals' style explains it.
The crank is dragged round or clicked, with Shift to turn back. A fixed arrow
shows which window of the turn counter the next turn counts in. All three are on a desk of their own, with a station like the game's
consoles that holds the view on it.

The desk and calculator are modelled by `tools/models/build.py` and wear the game's own materials. The lamp, pencils,
compass, coffee can and bolts are the game's, copied while it runs, so the mod carries none of the game's files.

**The story,** always on in the main campaign (`Story.cs` has the rules). The computer is under a blanket for the first three
missions. Working by hand comes in one idea at a time: mission 1 is calm and teaches the book and the crank, mission 2
adds wind, and mission 3 the Earth's rotation. It arrives for mission 4, the first with a counter-battery
timer. The game breaks it in The Gorge, and from mission 8 it stays broken until a repair card is bought for 70
requisition points.

The blanket's shape is worked out from the computer's own outline, not simulated, so that it follows the box and the
console under it. A second copy of the cloth is pressed flat for the mission that hangs the clipboard on it.

The story puts its own things on the computer and copies the game's smoke and sparks, so the game never counts the
computer as broken or saves it so. The repair card is a copy of a game punchcard that the mod redeems itself and keeps
out of what is saved.

Agreed next: **jamming.** While a counter-battery timer runs, near misses bend levers. A hit the Nest survives breaks
the machine. It can be switched off.

**Shelved, liked by the owner: harsher weather,** as a difficulty setting.

- A wind shift: High Command warns of a front, then sends the new wind partway through the mission, so settings
  already worked out go stale.
- A gale of about 15 to 22 m/s. Check each mission's targets first, because a headwind could put one beyond reach.

### 5. The gunnery report

For practice in Uncontested Front: a pedestal with the computer's own card hatch and red lever, copied while the game
runs. The lever has the field report printer type the report through the game's teleprinter. The design was agreed on
a Blender mockup (`../design/report-review.blend`).

`ShotReport` starts from a perfect shot and changes one figure at a time into the player's, asking the one solver
where each would land. So each line is judged against the player's earlier figures, and the costs add up to the miss.
`BookWorking` is the books' method done without a slip. `ShotLog` notes each printed card and the last shot with the
targets alive at the time.

Wanted later, liked by the owner: tearing the report off to carry it to the desk.

### 6. High-angle fire

Past the peak, more elevation means less range. The computer returns the low
solution by default. Showing the high one is a later option.

## Compatibility

- **IronNestBallistics** patches the same methods. If it's loaded, disable
  ourselves and say so clearly.
- Write our own code. Using that mod to compare *results* is fine; copying its
  code needs the author's permission.
- The game has Steam leaderboards. Block score submission while the mod is on.
- Disable the mod in multiplayer sessions.
- ModLoader's toggle contract is implemented, locked while a shell is in flight.

## Milestones

| Milestone | State |
|---|---|
| M1 Measure | Done from the game's code and data, without play logs |
| M2 Solver | Done, covered by unit tests |
| M3 Arc in the game | Patches checked by the self-test. Fired in skirmishes |
| M4 Firing table | A notebook. Used in skirmishes, not yet on a broken computer |
| M4b Hand calculator | Used in skirmishes: shots laid by hand with printed cards, at a desk with its own station |
| M5 Wind and rotation | Built. The self-test checks range, time and card bearing. No second odometer |
| Gunnery report | Checked by the self-test with a real shot at a made-up target. Used in the sandbox |
| M6 Tuning | Per-shell mass and drag are estimates. No campaign playthrough yet |

### To check in a mission

The self-test can't reach these without writing campaign progress:

1. Fire at all six charges. The impact, map marker, stopwatch and card agree.
2. The shell lands on the target when laid on the card's bearing, and the
   marker sits where the shell lands.
3. The notebook can be reached and clicked, its pages can be dragged, and walking and aiming work after it is put back.
   The wind is in High Command's first orders, and a resumed save doesn't print it twice. Lines copy to the clipboard.
4. A broken-computer mission is detected and can be beaten with the table. Outside the story it stays calm there.
5. The tutorial and any step that waits for a particular elevation still advance.
6. By hand: one swipe of a trackpad moves a lever one step, and the printed card can be picked up.

## Risks

| Risk | Response |
|---|---|
| IL2CPP inlined a method, so a patch never fires | The self-test calls the game's methods; patch the caller instead |
| Longer flights break mission timers | Flight times are scaled to the game's by default |
| A mission waits for a vanilla elevation | Not checked. Turn the mod off for the tutorial if it stalls |
| Light shells can't reach required targets | Keep the game's bands as a floor for mission-critical shells |
| A game update changes the hooks | A failed patch removes them all, so the game plays as usual, and logs why |

## Open questions

1. The broken computer is in The Gorge, the seventh campaign mission. It is the one to play for M4.
2. The mod uses real Earth rotation, about 100 m at 30 km, with wind as the
   correction that matters. Should rotation be exaggerated?
