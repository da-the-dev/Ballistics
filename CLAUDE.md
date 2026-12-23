# Balistics

The rules shared by all Iron Nest mods are in `../CLAUDE.md`. Setup and commands are in [README.md](README.md), and
the design is in [PLAN.md](PLAN.md).

## Specific to this mod

- Shells fly a real arc, and the game's own artillery computer gives the corrected settings.
- One solver in Core answers every ballistics question. If two instruments disagree, that is a bug.
- The IronNestBallistics mod patches the same methods. If it is loaded, stay off and say so in the log.
- Write our own code. Comparing results with IronNestBallistics is fine; copying its code needs the author's permission.
- No leaderboard scores in Arc or Full mode, and the mod is off in multiplayer.
- `PowderCharge` uses a rule from gamesref.com that milestone M1 still has to confirm in the game.
- The folder is spelled "Balistics". Keep that spelling until the owner decides otherwise.
