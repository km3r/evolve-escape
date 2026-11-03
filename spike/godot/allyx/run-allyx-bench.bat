@echo off
rem ======================================================================
rem  Evolve spike - Windows handheld benchmark (spike plan P5)
rem
rem  Before running:
rem   1. Set the lowest power mode (Armoury Crate SE: "Silent", about 13 W).
rem   2. Unplug the charger if you can (battery = realistic handheld case).
rem   3. Close other apps. Don't touch the device while it runs (~4 minutes).
rem
rem  Windows will open and close by themselves. When it says "Done",
rem  send back allyx-results.md (in this folder).
rem ======================================================================
cd /d "%~dp0"
set OUT=%~dp0allyx-results.md
set GAME=EvolveSpike.console.exe

if not exist "%GAME%" (
  echo Could not find %GAME% in this folder. Unzip the whole kit first.
  pause
  exit /b 1
)

echo # handheld run %DATE% %TIME% >> "%OUT%"
echo Power mode / plugged in: (write it here) >> "%OUT%"

%GAME% --resolution 1280x800  -- --bench --enemies 300  --projectiles 2000 --warmup 8 --seconds 20 --label allyx-300-800p        --out "%OUT%"
%GAME% --resolution 1280x800  -- --bench --enemies 300  --projectiles 2000 --warmup 8 --seconds 20 --label allyx-300-800p-noshd  --shadows off --out "%OUT%"
%GAME% --resolution 1280x800  -- --bench --enemies 600  --projectiles 2000 --warmup 8 --seconds 20 --label allyx-600-800p        --out "%OUT%"
%GAME% --resolution 1280x800  -- --bench --enemies 1000 --projectiles 2000 --warmup 8 --seconds 20 --label allyx-1000-800p       --out "%OUT%"
%GAME% --resolution 1920x1080 -- --bench --enemies 300  --projectiles 2000 --warmup 8 --seconds 20 --label allyx-300-1080p       --out "%OUT%"

echo.
echo Done. Send back: %OUT%
pause
