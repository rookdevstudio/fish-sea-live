@echo off
setlocal
cd /d "%~dp0"
where node >nul 2>nul
if errorlevel 1 (
 echo Install Node.js 22 or newer from https://nodejs.org/ to open the host panel.
 pause
 exit /b 1
)
node -e "process.exit(Number(process.versions.node.split('.')[0]) < 22 ? 1 : 0)"
if errorlevel 1 (
 echo Node.js 22 or newer is required.
 pause
 exit /b 1
)
node -e "fetch('http://127.0.0.1:8778/health',{signal:AbortSignal.timeout(600)}).then(r=>r.json()).then(d=>process.exit(d.app==='FISH SEA LIVE'?0:1)).catch(()=>process.exit(1))"
if errorlevel 1 (
 start "Fish Sea Live Bridge" /min cmd.exe /d /c RUN_BRIDGE.bat
 node -e "async function wait(){for(let i=0;i<18;i++){try{const r=await fetch('http://127.0.0.1:8778/health',{signal:AbortSignal.timeout(350)});if((await r.json()).app==='FISH SEA LIVE')return;}catch{}await new Promise(r=>setTimeout(r,250));}process.exitCode=1;}wait()"
 if errorlevel 1 (
  echo The host bridge did not start. Check the Fish Sea Live Bridge window.
  pause
  exit /b 1
 )
)
start "" "http://127.0.0.1:8778/host"
