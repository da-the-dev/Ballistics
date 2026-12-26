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
- Text in Unity's default font draws nothing here, with no error. Use one of the game's fonts.
- Test patches with the self-test in [README.md](README.md), on a copy of the game folder.
- The folder is spelled "Balistics". Keep that spelling until the owner decides otherwise.
