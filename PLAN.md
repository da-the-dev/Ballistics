# Balistics: implementation plan

Curved shell trajectories, with the corrections built into the game's own
artillery computer, and a fair manual method for when that computer is broken.

Environment and toolchain: see `../ModLoader/PLAN.md`. Its M0 comes first.

## Goal

- Shells fly a real arc: gravity, drag, and later wind and Earth rotation.
- The **computer** handles it. No giant brass plate.
- When the computer is broken, you can still solve the shot with a **printed
  firing table**. Harder, but never guesswork.

**Not in v1:** multiplayer, BepInEx, new shell types.

## What we know

### Base game

- Elevation maps to range along a straight line. (IronNestBallistics README)
- Charge = range / 5, rounded up. Charges 1 to 6 reach 5 to 30 km. (gamesref.com)
- So the manual formula is probably `elevation = 12 x range / charge`, assuming
  every charge tops out at 60 degrees. **Inferred; confirm in M1.**

### Hooks (names from the generated assemblies; behaviour unverified)

| Purpose | Class and members |
|---|---|
| Gun range | `GunController.MapElevationToRange`, `NotifyPredictedImpactTime`, `FireShell` |
| Computer | `ArtilleryComputer.OnCalculateButtonPressed`, `rangeDial`, `powderChargeDial`, `elevationOdometer`, `InvokeCalculationError` |
| Flight time | `TimeToTargetCalculator.TryComputeTravelTime`, `GunStopwatch`, `TimeToImpactSecondsBridge` |
| Card | `FireMissionCardPrinter`: `bearingDial`, `shellTypeDial`, `HandleCalculationSuccess` |
| Map marker | `ImpactMarkerManager.CalculateProjectedRangeFromElevation` |
| Shell data | `ShellDefinition`: `ShellSpeed`, `chargeRangeMappings`, `chargeToSpeedMultiplier` |
| Broken computer | `BallisticCalculatorSaveData.Broken`, `MissionSaveManager.FindBallisticCalculatorBrokenState` |

**The card printer already has bearing and shell dials.** So every input for a
full correction is already on the desk; no new controls are required.

## Design

### 1. One solver, used everywhere

A plain C# library with no Unity references, so it can be unit-tested on the Mac.

    Solve(shell, charge, range, bearing, conditions) -> elevation, bearing, time | unreachable
    Fly(shell, charge, elevation, bearing, conditions) -> range, drift, time

Point-mass model with drag, integrated numerically and cached in tables. Muzzle
speed is fitted so that each charge still reaches the game's own maximum range,
which keeps existing missions winnable.

Every instrument asks this solver. If the computer, card, stopwatch, marker and
shell ever disagree, that's a bug.

### 2. The extended computer

| Setting | Computer behaviour |
|---|---|
| **Standard** | Untouched game ballistics |
| **Arc** | Existing display shows the correct arc elevation |
| **Full** | Also corrects for wind and Earth rotation, using the bearing dial |

In Full, the computer needs one extra output: the **corrected bearing**. Add it as
a second odometer cloned from `elevationOdometer`, and print it on the card.
Fallback if cloning looks wrong: card only.

The computer shows corrections; the player still turns the wheels. No auto-aim.

### 3. When the computer is broken

A straight-line formula can't solve an arc, so the player gets a paper firing
table: a clipboard page at the desk, always available.

- One page per charge, for the reference HE shell: range -> elevation, time.
- A short table of per-shell adjustments.
- In Full, a second table for wind and rotation.
- Steps of 1 km, so the player interpolates.

**Balance rules for a broken-computer mission**

1. Interpolating correctly must land inside the HE blast radius (0.25 km per
   gamesref.com). Prove this with a unit test over every charge and range.
2. Rotation and wind are off by default in that mission.
3. If playtests still drag, add time or an easier table before weakening the arc.

### 4. High-angle fire

Past the peak, more elevation means less range. The computer returns the low
solution by default. Showing the high one is a later option.

## Compatibility

- **IronNestBallistics** patches the same methods. If it's loaded, disable
  ourselves and say so clearly.
- Write our own code. Using that mod to compare *results* is fine; copying its
  code needs the author's permission.
- The game has Steam leaderboards. Block score submission in Arc and Full.
- Disable the mod in multiplayer sessions.
- Implement ModLoader's toggle contract, locked while a shell is in flight.

## Milestones

**M1: Measure.** Log inputs and outputs of the hooks above during vanilla play.
*Done when* the base formula and flight time are confirmed, and we know which
missions break the computer.

**M2: Solver.** *Done when* tests pass: every charge reaches its band,
`Fly(Solve(x))` returns x, and results are stable at smaller time steps.

**M3: Arc in the game.** *Done when* computer, card, stopwatch, marker and impact
agree for all 6 charges at 3 ranges each.

**M4: Firing table.** *Done when* the broken-computer mission can be beaten using
only the table. **First release.**

**M5: Full.** Wind, rotation and the corrected-bearing display.

**M6: Tuning.** Per-shell mass and drag, then a full campaign playthrough.

## Risks

| Risk | Response |
|---|---|
| IL2CPP inlined a method, so a patch never fires | M1 tests each hook; patch the caller instead |
| Longer flights break mission timers | Log flight against deadline; scale time if needed |
| Light shells can't reach required targets | Keep the game's bands as a floor for mission-critical shells |
| A game update changes the hooks | Check hooks at startup; fall back to Standard with a message |

## Open questions

1. Which formula did you use to beat the broken-computer mission, and which
   mission was it? It gives us a check for M1 and a difficulty baseline.
2. Should Full exaggerate Earth rotation? At real scale it's about 100 m at 30 km,
   which is smaller than the HE blast. Suggestion: real scale, with wind as the
   correction that matters.
3. Is the folder spelling "Balistics" intended? The English spelling is "Ballistics".
