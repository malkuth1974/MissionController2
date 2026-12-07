@echo off
setlocal
pushd "%~dp0"

set "TARGET_DIR=%~1"
set "TARGET_FILE=%~2"
if "%TARGET_DIR%"=="" set "TARGET_DIR=%~dp0MissionControllerEC\bin\release\"
if "%TARGET_FILE%"=="" set "TARGET_FILE=MissionControllerEC.dll"

set "GAMEDIR=Missioncontroller"
set "VERSIONFILE=%GAMEDIR%3.version"
set "RELEASE_SUFFIX=RC4"

for /f "usebackq delims=" %%V in (`powershell -NoProfile -Command "$v=(Get-Content '%VERSIONFILE%' -Raw | ConvertFrom-Json).VERSION; if ($v.BUILD -ne 0) { '{0}.{1}.{2}.{3}' -f $v.MAJOR,$v.MINOR,$v.PATCH,$v.BUILD } else { '{0}.{1}.{2}' -f $v.MAJOR,$v.MINOR,$v.PATCH }"`) do set "VERSION=%%V"

if "%VERSION%"=="" set "VERSION=0.0.0.0"
set "FULL_VERSION=%VERSION%%RELEASE_SUFFIX%"
echo Packaging Missioncontroller-%FULL_VERSION%.zip ...

set "STAGE=%TEMP%\MCE_ReleaseStage_%RANDOM%"
set "STAGE_MOD=%STAGE%\GameData\%GAMEDIR%"

if exist "%STAGE%" rmdir /S /Q "%STAGE%"
mkdir "%STAGE_MOD%"

xcopy /Y /S /I "GameData\%GAMEDIR%" "%STAGE_MOD%" >nul
copy /Y "%TARGET_DIR%%TARGET_FILE%" "%STAGE_MOD%\Plugins\" >nul
if exist "%STAGE_MOD%\Plugins\MissionControllerEC.pdb" del /F /Q "%STAGE_MOD%\Plugins\MissionControllerEC.pdb"
if exist "%STAGE_MOD%\PluginData\mceuipanels.dat" del /F /Q "%STAGE_MOD%\PluginData\mceuipanels.dat"
if exist "%STAGE_MOD%\PluginData\mcesatelliteui.dat" del /F /Q "%STAGE_MOD%\PluginData\mcesatelliteui.dat"
copy /Y "%VERSIONFILE%" "%STAGE_MOD%\" >nul
if exist "LICENSE.md" copy /Y "LICENSE.md" "%STAGE_MOD%\" >nul
if exist "README.md" copy /Y "README.md" "%STAGE_MOD%\" >nul

set "ZIP_PATH=%TARGET_DIR%Missioncontroller-%FULL_VERSION%.zip"
if exist "%ZIP_PATH%" del /F /Q "%ZIP_PATH%"

powershell -NoProfile -Command "Compress-Archive -Path '%STAGE%\GameData' -DestinationPath '%ZIP_PATH%' -CompressionLevel Optimal"
if exist "%STAGE%" rmdir /S /Q "%STAGE%"

echo Created %ZIP_PATH%
popd
endlocal
