# Stops the art review app started by start.ps1. Verdicts are on disk already.
$pidFile = Join-Path $PSScriptRoot '.server.pid'
if (-not (Test-Path $pidFile)) { Write-Output 'Not running (no .server.pid).'; return }
$id = [int](Get-Content $pidFile)
$p = Get-CimInstance Win32_Process -Filter "ProcessId = $id"
if ($p -and $p.CommandLine -like '*art-review*server.py*') { Stop-Process -Id $id; Write-Output "Stopped process $id." }
else { Write-Output "Process $id is not the art review app any more; nothing stopped." }
Remove-Item $pidFile
