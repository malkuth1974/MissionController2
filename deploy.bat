@echo off
pushd "%~dp0"

rem H is the destination game folder
rem GAMEDIR is the name of the mod folder (usually the mod name)
rem GAMEDATA is the name of the local GameData
rem VERSIONFILE is the name of the version file, usually the same as GAMEDATA,
rem    but not always

set "H=%KSPDIR%"
if "%H%"=="" set "H=C:\Program Files (x86)\Steam\steamapps\common\Kerbal Space Program"

set GAMEDIR=Missioncontroller
set GAMEDATA=GameData
set VERSIONFILE=%GAMEDIR%3.version

if exist "%GAMEDATA%\%GAMEDIR%\Plugins" if not exist "%GAMEDATA%\%GAMEDIR%\Plugins\*" del /F /Q "%GAMEDATA%\%GAMEDIR%\Plugins"
if not exist "%GAMEDATA%\%GAMEDIR%\Plugins" mkdir "%GAMEDATA%\%GAMEDIR%\Plugins"

copy /Y "%~1%~2" "%GAMEDATA%\%GAMEDIR%\Plugins\"
if exist "%~1%~3.pdb" copy /Y "%~1%~3.pdb" "%GAMEDATA%\%GAMEDIR%\Plugins\"

copy /Y "%VERSIONFILE%" "%GAMEDATA%\%GAMEDIR%\"

xcopy /y /s /I "%GAMEDATA%\%GAMEDIR%" "%H%\GameData\%GAMEDIR%"
popd


