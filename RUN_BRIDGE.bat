@echo off
setlocal
cd /d "%~dp0"
where node >nul 2>nul
if errorlevel 1 (
 echo Node.js 22 or newer is required. Install Node.js LTS from https://nodejs.org/
 pause
 exit /b 1
)
node -e "process.exit(Number(process.versions.node.split('.')[0]) < 22 ? 1 : 0)"
if errorlevel 1 (
 echo Node.js 22 or newer is required.
 pause
 exit /b 1
)
node Bridge\server.js
if errorlevel 1 pause
