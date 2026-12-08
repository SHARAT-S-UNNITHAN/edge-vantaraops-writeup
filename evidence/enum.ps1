$out = "C:\VantaraOps\enum_out.txt"
function W($t){ Add-Content -Path $out -Value $t }
Set-Content -Path $out -Value "=== ENUM START $(Get-Date) ==="

W "### WHOAMI"
W (whoami)
W "### PRIV"
W ((whoami /priv) -join "`n")

W "### SVC REG VantaraMonitor"
$k = Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Services\VantaraMonitor" -ErrorAction SilentlyContinue
W ("Start=" + $k.Start + " ObjectName=" + $k.ObjectName + " ImagePath=" + $k.ImagePath + " Type=" + $k.Type)
W ("FailureActions=" + ($k.FailureActions -join ","))
W ("FailureActionsOnNonCrashFailures=" + $k.FailureActionsOnNonCrashFailures)
$fa = Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Services\VantaraMonitor" -Name FailureActions -ErrorAction SilentlyContinue

W "### ACL Monitor DIR"
W ((icacls "C:\ProgramData\Vantara\Monitor") -join "`n")

W "### svc_vdi STARTUP ACL"
$startup = "C:\Users\svc_vdi\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup"
if(Test-Path $startup){ W ((icacls $startup) -join "`n") } else { W "NO STARTUP" }

W "### TRY WRITE svc_vdi STARTUP"
try { Set-Content -Path (Join-Path $startup "zz_test.txt") -Value "test" -ErrorAction Stop; W "WRITE OK"; Remove-Item (Join-Path $startup "zz_test.txt") -Force } catch { W ("WRITE FAIL: " + $_.Exception.Message) }

W "### ALL VANTARA SERVICES"
Get-ChildItem "HKLM:\SYSTEM\CurrentControlSet\Services" -ErrorAction SilentlyContinue | ForEach-Object {
  $p = Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue
  if($p.ImagePath -match "Vantara|Kiosk|ProgramData" ){ W ($_.PSChildName + " | " + $p.ObjectName + " | " + $p.Start + " | " + $p.ImagePath) }
}

W "### TASKS mentioning Monitor/Vantara"
$tasks = @("Vantara_WorkstationHealthCheck","Vantara_EdgeSetup","Vantara_ProfileSetup")
foreach($t in $tasks){ W ("-- " + $t); W ((schtasks /query /tn $t /fo LIST /v 2>&1 | Select-String -Pattern "Task To Run|Run As User|Schedule Type|Repeat: Every|TaskName") -join "`n") }

W "### PORTAL LOGS"
$lg = "C:\Program Files\Vantara\OperationsPortal\logs"
if(Test-Path $lg){ Get-ChildItem $lg -Force | ForEach-Object { W ("-- " + $_.Name + " (" + $_.Length + ")"); W ((Get-Content $_.FullName -ErrorAction SilentlyContinue) -join "`n") } } else { W "no logs dir" }

W "### EDGE PROFILE default/Login Data existence"
$paths = @("C:\Users\svc_vdi\AppData\Local\Microsoft\Edge\User Data\Default\Login Data","C:\Users\Default\AppData\Local\Microsoft\Edge\User Data\Default\Login Data")
foreach($p in $paths){ if(Test-Path $p){ W ("FOUND " + $p + " " + (Get-Item $p).Length) } else { W ("MISS " + $p) } }

W "=== ENUM END ==="
