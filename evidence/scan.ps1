$out = "C:\VantaraOps\scan_out.txt"
function W($t){ Add-Content -Path $out -Value $t }
Set-Content $out "=== SCAN $(Get-Date) ==="

W "### OPSPORTAL DIR"
Get-ChildItem "C:\Program Files\Vantara\OperationsPortal" -Recurse -Force -ErrorAction SilentlyContinue | ForEach-Object { W ($_.FullName + " | " + $_.Length) }

W "### LICENSES.txt"
if(Test-Path "C:\Program Files\Vantara\OperationsPortal\LICENSES.txt"){ W (Get-Content "C:\Program Files\Vantara\OperationsPortal\LICENSES.txt" -Raw) } else { W "none" }

W "### C ROOT"
Get-ChildItem C:\ -Force -ErrorAction SilentlyContinue | ForEach-Object { W ($_.Mode + " " + $_.Name + " " + $_.Length) }

W "### TARGETED FLAG FILE NAMES"
foreach($d in @("C:\","C:\Users\Public","C:\Users\svc_vdi","C:\Temp","C:\Windows\Temp","C:\ProgramData","C:\Scripts","C:\VantaraOps")){
  Get-ChildItem $d -Recurse -Force -ErrorAction SilentlyContinue -File |
    Where-Object { $_.Length -lt 500000 -and $_.Name -match "flag|root|user|proof|secret|answer|todo" } |
    ForEach-Object { W ("HIT " + $_.FullName + " " + $_.Length) }
}

W "### REGISTRY VANTARA"
foreach($k in @("HKLM:\SOFTWARE\Vantara","HKLM:\SOFTWARE\WOW6432Node\Vantara","HKCU:\SOFTWARE\Vantara")){
  if(Test-Path $k){ W "-- $k"; (Get-ItemProperty $k -ErrorAction SilentlyContinue | Format-List | Out-String) | ForEach-Object { W $_ }; Get-ChildItem $k -Recurse -ErrorAction SilentlyContinue | ForEach-Object { W $_.Name } }
}

W "### AWS ARTIFACTS"
foreach($d in @("C:\Users\jmorris\.aws","C:\ProgramData\Amazon","C:\Windows\System32\config\systemprofile\.aws","C:\Scripts","C:\ProgramData\Vantara")){
  Get-ChildItem $d -Recurse -Force -ErrorAction SilentlyContinue | ForEach-Object { W ("AWS? " + $_.FullName) }
}
foreach($f in @("C:\ProgramData\Amazon\AWS\credentials","C:\Windows\System32\config\systemprofile\.aws\credentials")){ if(Test-Path $f){ W "-- $f"; W (Get-Content $f -Raw) } }

W "### CONTENT SCAN (small text files, selected dirs)"
$dirs = @("C:\VantaraOps","C:\Scripts","C:\Program Files\Vantara","C:\Users\Public","C:\Windows\Temp","C:\ProgramData\Vantara")
$hits = Get-ChildItem $dirs -Recurse -Force -File -ErrorAction SilentlyContinue |
  Where-Object { $_.Length -lt 200000 -and $_.Extension -match "\.(txt|ps1|bat|cmd|json|xml|config|cs|ini|log)$" } |
  Select-String -Pattern "THM\{|VANTARA\{|FLAG\{|flag\{|HTB\{|AKIA|SecretId|Get-SECSecretValue" -ErrorAction SilentlyContinue
foreach($h in $hits){ W ("HIT " + $h.Path + ":" + $h.LineNumber + " " + $h.Line.Trim()) }

W "=== END ==="
