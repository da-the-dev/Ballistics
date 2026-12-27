@echo off
rem Installs Ballistics into IRON NEST. Run it from the folder you unzipped.
rem You can pass the game folder as an argument if the script can't find it.
setlocal EnableExtensions DisableDelayedExpansion

set "MOD=Ballistics"
set "MOD_FOLDER=Mods"

set "SOURCE=%~dp0"
set "EXE=Iron Nest Heavy Turret Simulator.exe"
set "COMMON=steamapps\common\Iron Nest Heavy Turret Simulator"
set "MELON_URL=https://github.com/LavaGang/MelonLoader/releases/download/v0.7.3/MelonLoader.x64.zip"
set "MELON_SHA256=5b2b2f3d1cd42b59ec886c5bdc2663edae87a0097a4f4a8f58c0965a99dda416"
set "DOTNET_URL=https://dotnet.microsoft.com/en-us/download/dotnet/6.0"
set "MOD_FILE=%MOD_FOLDER%\%MOD%.Mod.dll"
set "CORE_FILE=UserLibs\%MOD%.Core.dll"

echo Installing %MOD%
echo.

if not exist "%SOURCE%%MOD_FILE%" goto not_unzipped
if not exist "%SOURCE%%CORE_FILE%" goto not_unzipped

call :find_game "%~1"
if not defined GAME goto failed
echo Game folder: "%GAME%"

rem Only the start of the name, because some tasklist versions cut long names short.
tasklist /FO CSV 2>nul | findstr /I /C:"%EXE:~0,25%" >nul
if not errorlevel 1 goto game_running
if exist "%GAME%\BepInEx\" goto has_bepinex

if not exist "%GAME%\MelonLoader\" goto need_melon
if exist "%GAME%\version.dll" goto melon_ready
if not exist "%GAME%\version.dll.off" goto need_melon
echo MelonLoader is turned off: version.dll is named version.dll.off.
echo Rename it back to version.dll, or no mod will load.
goto melon_ready

:need_melon
if exist "%GAME%\version.dll" goto unknown_version_dll
echo.
echo MelonLoader is not installed. The mod needs it.
echo This downloads MelonLoader 0.7.3 (about 20 MB) from its official page on GitHub.
set "ANSWER=n"
set /p "ANSWER=Download and install it now? [y/N] "
if /I not "%ANSWER%"=="y" goto no_melon
set "DOWNLOAD=%TEMP%\MelonLoader-0.7.3.zip"
curl -L --fail --output "%DOWNLOAD%" "%MELON_URL%"
if errorlevel 1 goto download_failed
certutil -hashfile "%DOWNLOAD%" SHA256 | findstr /I /C:"%MELON_SHA256%" >nul
if errorlevel 1 goto bad_download
tar -xf "%DOWNLOAD%" -C "%GAME%"
if errorlevel 1 goto unpack_failed
del "%DOWNLOAD%"
echo MelonLoader is installed.

:melon_ready
rem ModLoader turns a mod off by adding .disabled to its name. Keep it off.
set "TARGET=%GAME%\%MOD_FILE%"
if exist "%TARGET%.disabled" if not exist "%TARGET%" set "TARGET=%TARGET%.disabled"

if /I "%SOURCE%"=="%GAME%\" goto installed
if not exist "%GAME%\%MOD_FOLDER%\" mkdir "%GAME%\%MOD_FOLDER%"
if not exist "%GAME%\UserLibs\" mkdir "%GAME%\UserLibs"
copy /Y "%SOURCE%%CORE_FILE%" "%GAME%\%CORE_FILE%" >nul
if errorlevel 1 goto copy_failed
copy /Y "%SOURCE%%MOD_FILE%" "%TARGET%" >nul
if errorlevel 1 goto copy_failed
if exist "%SOURCE%Uninstall %MOD%.bat" copy /Y "%SOURCE%Uninstall %MOD%.bat" "%GAME%\Uninstall %MOD%.bat" >nul

:installed
echo.
echo %MOD% is installed.
if exist "%GAME%\%MOD_FILE%.disabled" echo It is turned off. Turn it on in the Mods tab.

rem ModLoader is optional. It comes in its own folder, so that copying by hand doesn't take it along.
set "EXTRA=%SOURCE%ModLoader\"
if not exist "%EXTRA%Plugins\ModLoader.Mod.dll" goto check_dotnet
if not exist "%EXTRA%UserLibs\ModLoader.Core.dll" goto check_dotnet
rem A copy that is already there may be newer than this one, so leave it.
if exist "%GAME%\Plugins\ModLoader.Mod.dll" goto has_modloader
echo.
echo ModLoader adds a Mods tab to the game's settings, to turn mods on and off and change their settings.
echo It also keeps scores off the leaderboards while mods are running.
set "ANSWER=y"
set /p "ANSWER=Install ModLoader too? [Y/n] "
if /I not "%ANSWER:~0,1%"=="y" goto check_dotnet
if not exist "%GAME%\Plugins\" mkdir "%GAME%\Plugins"
if not exist "%GAME%\UserLibs\" mkdir "%GAME%\UserLibs"
copy /Y "%EXTRA%UserLibs\ModLoader.Core.dll" "%GAME%\UserLibs\ModLoader.Core.dll" >nul
if errorlevel 1 goto copy_failed
copy /Y "%EXTRA%Plugins\ModLoader.Mod.dll" "%GAME%\Plugins\ModLoader.Mod.dll" >nul
if errorlevel 1 goto copy_failed
if exist "%EXTRA%Uninstall ModLoader.bat" copy /Y "%EXTRA%Uninstall ModLoader.bat" "%GAME%\Uninstall ModLoader.bat" >nul
echo ModLoader is installed.
goto check_dotnet

:has_modloader
echo ModLoader is already installed, so it was left as it is.

:check_dotnet
rem The game is x64. Windows on Arm keeps the x64 runtime in its own folder.
set "DOTNET=%ProgramFiles%\dotnet"
if /I "%PROCESSOR_ARCHITECTURE%"=="ARM64" set "DOTNET=%ProgramFiles%\dotnet\x64"
if not exist "%DOTNET%\shared\Microsoft.NETCore.App\6.*" goto need_dotnet
echo Start the game. The first start with MelonLoader can take a few minutes.
goto done

:need_dotnet
echo.
echo One more step: MelonLoader needs the .NET 6 Runtime, which was not found.
echo Download "x64" under ".NET Runtime 6" and run it:
echo %DOTNET_URL%
goto done

:not_unzipped
echo The mod files are missing next to this script.
echo Extract the whole zip into a folder first, then run this from there.
goto failed

:game_running
echo The game is running. Close it and run this again.
goto failed

:has_bepinex
echo This game folder has BepInEx, another mod loader. MelonLoader can't run beside it.
echo Remove BepInEx first. Nothing was changed.
goto failed

:unknown_version_dll
echo The game folder already has a version.dll that isn't from a MelonLoader install.
echo Nothing was changed, because this script doesn't overwrite files it doesn't know.
goto failed

:no_melon
echo Nothing was changed. Install MelonLoader 0.7.3 and run this again.
goto failed

:download_failed
echo The download failed. Check your internet connection and run this again,
echo or install MelonLoader by hand:
echo https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.3
goto failed

:bad_download
del "%DOWNLOAD%"
echo The downloaded file is not the expected MelonLoader 0.7.3. It was deleted.
goto failed

:unpack_failed
echo MelonLoader could not be unpacked into the game folder.
goto failed

:copy_failed
echo The files could not be copied. Close the game and Vortex, then run this again.
goto failed

:done
echo.
if not defined IRONNEST_NOPAUSE pause
exit /b 0

:failed
echo.
if not defined IRONNEST_NOPAUSE pause
exit /b 1

rem Sets GAME: the argument, this folder, the Steam libraries, then ask.
:find_game
set "GAME="
if not "%~1"=="" goto try_argument
call :try "%SOURCE%."
set "STEAM="
for /f "tokens=2,*" %%A in ('reg query "HKCU\Software\Valve\Steam" /v SteamPath 2^>nul') do if /I "%%A"=="REG_SZ" set "STEAM=%%B"
if not defined STEAM set "STEAM=%ProgramFiles(x86)%\Steam"
set "STEAM=%STEAM:/=\%"
call :try "%STEAM%\%COMMON%"
set "LIBRARIES=%STEAM%\steamapps\libraryfolders.vdf"
if exist "%LIBRARIES%" for /f usebackq^ tokens^=2^,4^ delims^=^" %%A in ("%LIBRARIES%") do if "%%A"=="path" call :try_library "%%B"
if defined GAME exit /b 0
echo The game was not found. In Steam, right-click the game, then Manage, then Browse local files.
echo Paste that folder's path here and press Enter.
set "TYPED="
set /p "TYPED=Game folder: "
if not defined TYPED exit /b 1
set "TYPED=%TYPED:"=%"
call :try "%TYPED%"
if defined GAME exit /b 0
echo "%EXE%" is not in that folder.
exit /b 1

:try_argument
call :try "%~1"
if defined GAME exit /b 0
echo "%EXE%" is not in "%~1".
exit /b 1

:try_library
set "LIBRARY=%~1"
set "LIBRARY=%LIBRARY:\\=\%"
call :try "%LIBRARY%\%COMMON%"
exit /b 0

:try
if defined GAME exit /b 0
if exist "%~f1\%EXE%" set "GAME=%~f1"
exit /b 0
