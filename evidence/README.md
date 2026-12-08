# Evidence index — Edge (VantaraOps, 10.1.52.62)

All artefacts captured during the engagement. Credentials/flag values are real
for this box.

## Primary proof
| File | What it shows |
|------|----------------|
| `root.txt` | Raw `C:\Users\Administrator\Desktop\root.txt` (UTF‑16LE, 60 bytes) |
| `flag_root.txt` | Decoded flag: `1ts_N0t_a_BuG_1ts_a_F3atur3` |
| `proof_admin_root.txt` | `whoami`, `net localgroup administrators`, `root.txt` as `svc_vdi_mgmt` |
| `putty_conf.txt` | `C:\Users\svc_vdi.VANTARAOPS\Documents\putty.conf` → `svc_vdi_mgmt` / `56tyghbn%^TYGHBN` |

## Credentials recovered from target source / config
| File | Notes |
|------|-------|
| `leak_portal.cs` | `VantaraOpsPortal.cs` — kiosk portal source; hard‑codes `svc_vdi:V@ntara#Ops1`; documents the "ESCAPE VECTOR" |
| `seeder.cs` | `EdgeCredSeeder.cs` — injects the svc_vdi credential into Edge `Login Data` (shows the Edge theme) |
| `leak_build.rsp` | portal build response file |
| `scan_out.txt` | PowerShell enumeration dump (dirs, registry, AWS artefacts) |

> Compiled binaries (`payload.exe`, `VantaraMonitor.exe`) are intentionally omitted
> from this public repo; source/config that reproduces them is kept.

## Recon / enumeration
| File | Notes |
|------|-------|
| `share/` | Full download of the `VantaraOps` SMB share (IT/HR/Finance/Production/Safety/Scripts/Reports/Templates) |
| `enum.ps1` / `enum_out.txt` | Local enum as jmorris (privs, service ACLs, tasks, logs) |
| `diag2.bat` / `diag2_out.txt` | Extra service/dir checks as svc_vdi |
| `payload.c` | SYSTEM payload source for the (dead‑end) service‑swap attempt |
| `run.bat` / `sys_payload.bat` / `run_out.txt` | Service‑swap test scripts; prove svc_vdi cannot start/stop the service |
| `recon/` | Raw port/service scan outputs (nmap/rustscan) |

## Screenshots
| File | What it shows |
|------|----------------|
| `g_login.png` | Plant Operations VDI login (kiosk) |
| `g_dash.png` | Portal System Overview after `svc_vdi` login |
| `g_support.png` | Contact Support page with the Vendor Support Portal link |
| `g_edge.png` / `g_round2.png` | Edge opened as svc_vdi (escape vector) via the portal link |
| `g_opendlg.png` | Edge "Open" file dialog, location bar ready |
| `g_cmd2.png` | Interactive `cmd.exe` running as svc_vdi |
| `g_putty3.png` | `putty.conf` contents revealing `svc_vdi_mgmt` password |
| `g_admin1.png` / `g_profiles.png` | Administrator/ svc_vdi_mgmt profiles empty; profile listing |
| `rdp_screen*.png`, `rdp_vdi_*.png` | Earlier RDP session captures |

Note: many `rdp_*` files are from earlier exploratory attempts (pre‑success) and
are kept for completeness.
