@echo off
setlocal
if not exist "%~dp0Builds\Windows\FishSeaLive.exe" (
 echo Windows build is missing. Open the project in Unity and choose FISH SEA LIVE ^> 2 - Build Windows Player.
 pause
 exit /b 1
)
start "" /d "%~dp0Builds\Windows" "%~dp0Builds\Windows\FishSeaLive.exe"
