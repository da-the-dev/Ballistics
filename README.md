<div align="center">

<img src="docs/banner.jpg" alt="High Command to Iron Nest: Ballistics. Real shell arcs, wind and Earth rotation. Lay the gun by hand." width="100%">

[![Release](https://img.shields.io/github/v/release/da-the-dev/Ballistics?style=flat-square&color=8c2f26)](https://github.com/da-the-dev/Ballistics/releases/latest)
[![Test](https://github.com/da-the-dev/Ballistics/actions/workflows/test.yml/badge.svg)](https://github.com/da-the-dev/Ballistics/actions/workflows/test.yml)
[![MelonLoader 0.7.3](https://img.shields.io/badge/MelonLoader-0.7.3-b8914e?style=flat-square)](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.3)
[![License: GPL v3](https://img.shields.io/badge/license-GPLv3-4a5240?style=flat-square)](LICENSE)

[Download](https://github.com/da-the-dev/Ballistics/releases/latest) · [Changelog](CHANGELOG.md) · [Install](#install) · [How to play](#how-to-play) · [Settings](#settings) · [For developers](#for-developers)

</div>

Ballistics is a mod for IRON NEST: Heavy Turret Simulator. Shells fly a real arc, with gravity, drag, wind and the
Earth's rotation. The campaign's story changes too: you have to earn the artillery computer, which works out the
corrected settings for you. Until you have it, or if you'd rather not use it, you lay the gun by hand with a book of
firing tables and a crank calculator.

## What's in it

- Shell types differ, so set the shell and charge dials before you press Calculate.
- A gunnery desk beside the computer holds the firing tables, the crank calculator, a wind wheel and an illustrated guide.
- The clipboard is now a book: your notes on the right page, and a fire mission sheet for hand working on the left.
- Each mission has its own wind, which High Command gives in its first orders.
- In the Uncontested Front skirmish, a gunnery report unit types out how far your shot missed and which part of your
  working caused it.
- The mod keeps your scores off the leaderboards and does nothing in multiplayer.

[ModLoader](https://github.com/da-the-dev/ModLoader) ([Nexus Mods](https://www.nexusmods.com/ironnest/mods/109)) is
optional. It adds a Mods tab to the game's settings clipboard, where you can turn Ballistics on and off and change its
settings. It asks GitHub at each start whether there is a newer ModLoader, which you can turn off.

## Install

Get the files from the [latest release](https://github.com/da-the-dev/Ballistics/releases/latest).

**Installer.** On Windows, run `Ballistics-Setup-<version>.exe` and follow the steps. It isn't signed, so Windows may
warn you: choose More info, then Run anyway.

**Zip.** If you'd rather not run an `.exe`:

1. Download the zip, right-click it and choose Extract All.
2. Close the game, open the extracted folder and double-click `Install Ballistics.bat`. It's a text file, so you can
   open it in Notepad first to see what it does.
3. If the script says MelonLoader is missing, type `y` to download it. If it says the .NET 6 Runtime is missing, install
   it from the link it shows. When it asks about ModLoader, press Enter to install it or type `n` to skip it.
4. Start the game. The first start with MelonLoader can take a few minutes.

**By hand** (the only way on Mac or Linux). Install MelonLoader 0.7.3, then copy `Ballistics.Mod.dll` into the game's
`Mods` folder and `Ballistics.Core.dll` into `UserLibs`.

To remove the mod, use Windows' list of apps if you ran the installer, or `Uninstall Ballistics.bat` in the game folder
if you used the script.

> [!NOTE]
> The mod is played and tested on a Mac, running the game in CrossOver. On Windows it has been installed and started,
> but not played. Reports are welcome.

## How to play

Set the shell and charge dials before you press Calculate. If the shell dial shows EMPTY, the computer assumes its own
reference shell.

The computer, card, stopwatch and map markers allow for gravity, drag, wind and rotation, and the card prints the
bearing to lay the turret on. The game has no weather, so each mission has its own wind, the same every time you play
it. The notebook shows it too. A mission with a broken computer is always calm.

A gunnery desk stands to the right of the artillery computer during missions. It holds the firing tables (a red book
in a brass holder), a crank calculator, a gunnery guide and a wind wheel.

| To | Do this |
|---|---|
| Pick it up | Click it |
| Open it | Click it again. After the first time, it opens by itself when you pick it up |
| Turn a page | Drag it sideways, or use the left and right arrow keys |
| Copy to your notes | Click a line, or drag up or down over several. A pencil and a frame mark the lines you can copy |
| Jump to a shell or the notes | Click the tab |
| Put it back | Click beside the book, or press Esc |

It opens at the page you left it on. The NOTES tab explains how to use the numbers and correct
for the wind by hand. Every page is also written to
`UserData/Ballistics/firing-tables.txt` in the game folder, for printing. Interpolating between two rows lands within
0.25 km.

### The book

The game's clipboard is the right page of an open book, and works as it did. The left page is the fire mission. Caps
Lock shows the right page, and Tab brings up the whole book. To leave it on the map station, drag it there by its rim.
Click the rim to take it back.

<details>
<summary><b>Working a shot by hand</b></summary>

The fire mission sheet sets out the sum in order, with a blank for each answer. The mod writes in what you look up,
and you do the arithmetic. The gunnery guide shows how: click it to hold it up, click the paper for the next of its
five sheets, and click beside it to put it down.

To work there, stand to the right of the artillery computer and press E. The view then holds on the desk, as it does at
the game's own consoles. Your book comes with you: point at it to bring it forward, and point at the bottom of the
screen to bring up the calculator.

1. Click a row in the firing tables. The sheet gets the shell, the charge, that row's elevation, the gap to the next
   row, and the row's HEAD and CROSS. Pick the row just below your range.
2. On a windy day, click the wind wheel to pick it up. Drag its needle to your target's bearing (scroll to trim it by
   0.1) and click its windows. The sheet gets the two numbers to multiply HEAD and CROSS by.
3. Click a measurement such as `99.5° / 11.03km` on the book's right page for the range and bearing. A new measurement
   clears the wind numbers, so click it before the wheel.
4. Click the calculator to pick it up. A red bracket in the sheet's margin marks what to do next.
5. Work lines 1 to 4: the metres and degrees the wind is worth, then your new range and bearing. Click a box, type the
   number and press Enter. The point is already printed, so type only the figures, and they fill the box from the
   right: `906` is 9.06 km, `28` in the cross box is 0.28 degrees. Typing the point works too.
6. Work out the elevation between the two rows (line 5, see below).
7. Click the result dials, or type the elevation in line 5 and press Enter. The printer by the computer prints it as a
   fire mission card.

| To | Do this |
|---|---|
| Set a lever | Click a number beside it, drag up or down, or scroll. The brass pointer is level with its number |
| Turn the crank | Click it, or drag it round. Shift-click or drag backwards to subtract. A scroll step turns it either way |
| Shift the carriage | Drag the red key left or right. A click moves it one place. The turn counter's lit number, under the brass arrow, is what the next turn counts for |
| Clear the result or the turn counter | Click the wing nut at that end |
| Put it back | Click beside the machine, or press Esc |

For AP at 10.15 km on charge 3, the book gives 17.18 at 10 km and 2.28 more at 11 km. You want 0.15 of that gap:

1. Set 1718 on the levers, drag the red key two places right, turn once, and clear the turn counter.
2. Set 228. Drag the key one place back and turn once. Drag it one more place back and turn five times.
3. The result reads 17.52, and the turn counter reads 15, your 0.15.

The red lever is the ones digit of an elevation, so line the numbers up on it. You can ignore the two darker result
dials when reading an elevation.

</details>

<details>
<summary><b>The gunnery report</b></summary>

In the Uncontested Front skirmish, a pedestal stands between the two printers, with a card slot and a red lever. It
tells you where a shot's miss came from.

1. Work a shot, print the card and fire.
2. Once the shell has landed, drag the card into the slot, or leave the slot empty to use the card printed last.
3. Pull the lever. The field report printer types the report. It takes about a minute, from the bottom line up, so
   the verdict comes first. The line to look at is underlined.

```
HE, charge 2. Fell 340 m SHORT and 90 m RIGHT.

                 yours      right      cost
Map range        9.57 km    9.61 km    40 m short
Map bearing      99.5       99.5       none
The book itself                        5 m short
Wind, range      +0.13 km   +0.13 km   none
Wind, bearing    0.0        0.5 left   90 m right
Elevation sum    28.18      29.58      255 m short
Gun laid         27.96      28.18      40 m short
Turret laid      99.0       99.0       none
Shell loaded     HE, 2      HE, 2      none
The gun's scatter                      10 m long

LOOK FIRST AT: elevation sum.
```

`yours` is what you wrote or set, `right` is what it should have been, going by your figures on the lines above, and
`cost` is how far that one difference moved the shell. The costs add up to the miss. "The book itself" is what working by
the book gets wrong when done perfectly, and the gun scatters every shot a little. Neither counts against you.

The report aims at the target nearest to the point on your card, as it stood when you fired, and names it. A range and bearing read
by clicking the map are judged apart from the wind. Typed by hand, the two share a line. A card from the artillery
computer is judged on what you dialled.

</details>

<details>
<summary><b>The story, mission by mission (spoilers)</b></summary>

The campaign makes you earn the artillery computer. The story goes by mission number, so replaying a mission
shows that mission again. While the computer is under its blanket, a notice stapled to the blanket says why. In mission 1
the computer's clipboard hangs below the notice and shows how to work by hand. After that it is put away until the
computer is delivered.

| Mission | Artillery computer |
|---|---|
| 1 to 3 | Under a blanket, so you lay the gun with the firing tables and the crank calculator. Mission 1 is calm, 2 adds wind, and 3 adds the Earth's rotation |
| 4 to 6 | Delivered |
| 7, The Gorge | The game breaks it |
| 8 to 15 | Broken until you buy the repair card in requisitions, for 70 points |

Replaying The Gorge breaks it again. The repair card is never written into the game's saves, but the points you pay for
it are spent like any others.

</details>

## Settings

The settings are in the `Ballistics` section of `UserData/MelonPreferences.cfg`. ModLoader can edit them, and lists
them as Wind and drag strength, Realistic flight times and Battery latitude:

| Setting | Default | Meaning |
|---|---|---|
| `AirEffect` | 3 | How hard air and wind act on shells, from 1 to 5. 1 is a real 800 mm shell, which wind hardly moves. 5 is double the drag of 3 |
| `RealFlightTime` | false | False keeps the game's flight time at each charge's maximum range. True is about twice as long at long range, and missions weren't timed for it |
| `Latitude` | 40 | Degrees north, for Earth rotation |

## For developers

[PLAN.md](PLAN.md) has the design and what is still untested.

<details>
<summary><b>Setup</b></summary>

1. Install the .NET 10 SDK. On macOS: `brew install dotnet@10 && brew link dotnet@10`.
2. Install MelonLoader 0.7.3 in the game and start the game once. That first start generates the
   assemblies this mod compiles against.
3. Copy `Local.props.example` to `Local.props` and set `GameDir` to the game folder.
4. Run `dotnet tool restore` and `dotnet restore`.

</details>

<details>
<summary><b>Commands</b></summary>

```bash
dotnet format --verify-no-changes    # style check; drop the flag to fix the files
dotnet build                         # compile, type checks and analyzers
dotnet test                          # unit tests
dotnet build src/Ballistics.Mod -t:Deploy # build and copy the mod into the game
```

For a coverage report in `coverage/index.html`:

```bash
rm -rf TestResults coverage
dotnet test --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet reportgenerator -reports:"TestResults/**/coverage.cobertura.xml" -targetdir:coverage -reporttypes:"Html;TextSummary"
```

The desk, the calculator, the book's holder, the guide's peg and the story's blanket are modelled by a Blender script. After changing
`tools/models/build.py`, export them again with the command below. The mod carries the exported file, and the tests
read it.

```bash
/Applications/Blender.app/Contents/MacOS/Blender -b -P tools/models/export.py
```

The tests cover `Ballistics.Core` and run without the game. To check that the mod loads, deploy it, start the
game and look for its startup line in `<GameDir>/MelonLoader/Latest.log`.

</details>

<details>
<summary><b>Tests inside the game</b></summary>

`Ballistics.Mod` also has a self-test that checks the patches from the main menu and then quits. It doesn't load a
mission or write a save. The copy shares its saves with the real install, so the story checks switch saving off, and the
report checks, which fire a real gun, run after them. Run it on a copy of the game, so the real install stays as it is. In zsh:

```bash
bottle="$HOME/Library/Application Support/CrossOver/Bottles/Steam x64/drive_c"
game="$bottle/Program Files (x86)/Steam/steamapps/common/Iron Nest Heavy Turret Simulator"
copy="$bottle/BallisticsTest"                  # must not exist yet
cp -Rc "$game" "$copy"                        # an APFS clone, which takes almost no space
rm -f "$copy/Mods/IronNestBallistics.dll"
[ -f "$copy/version.dll.off" ] && mv "$copy/version.dll.off" "$copy/version.dll"
printf 2950790 > "$copy/steam_appid.txt"      # stops Steam from starting the real install instead
dotnet build src/Ballistics.Mod -t:Deploy -p:SelfTest=true -p:GameDir="$copy"
"/Applications/CrossOver Preview.app/Contents/SharedSupport/CrossOver/bin/wine" --bottle "Steam x64" \
    'C:\BallisticsTest\Iron Nest Heavy Turret Simulator.exe'
```

Keep Steam running and the game closed. When it has quit, look for `SELFTEST` lines in the copy's
`MelonLoader/Latest.log` and for the `selftest-*.png` screenshots in `UserData/Ballistics`. Delete the copy
afterwards.

`SelfTest=true dotnet format --verify-no-changes` includes the self-test in the style check.

</details>

<details>
<summary><b>Installer scripts</b></summary>

`installer/` holds `Install Ballistics.bat` and `Uninstall Ballistics.bat`. Put both at the top of the release zip, beside the
folders with the DLLs. The install script finds the game through Steam, downloads MelonLoader 0.7.3 if it is missing
and copies the DLLs. It checks the download against the SHA-256 in the script, so change both when MelonLoader moves on.

The install script also offers ModLoader, with yes as the default. For that, the zip needs a `ModLoader/` folder holding
`Plugins`, `UserLibs` and `Uninstall ModLoader.bat` from ModLoader's release zip. Without that folder, the script doesn't
ask. It never replaces a ModLoader that is already installed.

ModLoader has the same two scripts, apart from the names at the top and this offer, so fix shared bugs in both.

`installer/Ballistics.iss` builds the graphical installer, `Ballistics-Setup-<version>.exe`, with [Inno Setup](https://jrsoftware.org/isinfo.php)
6.7 on Windows. It does what the script does, so change both together, and its version number with the mod's. Unzip the
release zip and run:

```bat
ISCC /DFiles=<unzipped zip> /DArt=<folder with wizard.bmp and wizard-small.bmp> installer\Ballistics.iss
```

The pictures are in `installer/`. `../design/showcase/installer/art.py` draws them from a screenshot.

Wine can't run the download or the hash check (it has no `curl` or `tar`, and its `certutil` prints nothing).

</details>

<details>
<summary><b>Releases</b></summary>

Pushing a tag such as `v1.2.3`, matching the version in the code, builds the mod on GitHub and drafts a release with
checksums and a signed record of the build. Publish the draft on the Releases page. After that it can't be changed. Check a download with `gh attestation verify <file> --repo da-the-dev/Ballistics`.
Starting the Release workflow by hand builds the same files and releases nothing.

The build has no copy of the game. It compiles against stubs of the game's assemblies from the private
`ironnest-stubs` repo, which it reads with the `STUBS_KEY` secret.

The upload to Nexus Mods starts once these are set, and then waits for approval on the run's page. The first file on a
Nexus page has to be uploaded by hand, and its ID is under API Info in the page's Files tab.

```bash
gh variable set NEXUS_FILE_ID --repo da-the-dev/Ballistics
gh secret set NEXUSMODS_API_KEY --env nexus --repo da-the-dev/Ballistics
```

The zip and installer carry the ModLoader release named in `installer/modloader-version`.

</details>

<details>
<summary><b>Layout</b></summary>

| Folder | Contents |
|---|---|
| `src/Ballistics.Core` | Logic with no Unity or game types |
| `src/Ballistics.Mod` | Entry point, Harmony patches and Unity calls |
| `src/Ballistics.Mod/SelfTest` | Tests that run inside the game. Left out of normal builds |
| `tests/Ballistics.Tests` | xUnit tests for Core |
| `tools/models` | The Blender script for the desk and calculator, and its exporter |
| `tools/guide` | Draws the gunnery guide's sheets |

</details>

## Thanks

- The [MelonLoader](https://github.com/LavaGang/MelonLoader) team, whose loader the mod runs on.
- The testers on the Iron Nest Discord.

[GNU General Public License, version 3](LICENSE).
